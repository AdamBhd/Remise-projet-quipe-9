#ifndef ARCADE_ENVIRONMENT_OCCLUSION_INCLUDED
#define ARCADE_ENVIRONMENT_OCCLUSION_INCLUDED

// Occlusion du contenu virtuel par le monde réel (Depth API du Quest 3, via AR Foundation).
// Un pixel virtuel situé derrière un objet réel (mains, manettes, meubles) devient transparent : le passthrough
// reste visible devant lui.
//
// - Textures et matrices de profondeur : ARShaderOcclusion (AR Foundation), sur la Main Camera.
// - Mode, biais et passage monde -> espace de suivi : MixedRealityOcclusion, sur la même caméra.
// Sans ces composants (Mac, éditeur sans casque, autres scènes), _ArcadeOcclusionMode vaut 0
// et le shader se comporte exactement comme l'original d'URP.

TEXTURE2D_ARRAY_FLOAT(_EnvironmentDepthTexture);
SAMPLER(sampler_EnvironmentDepthTexture);
TEXTURE2D_ARRAY_FLOAT(_EnvironmentDepthTexturePreprocessed);
SAMPLER(sampler_EnvironmentDepthTexturePreprocessed);

float4x4 _EnvironmentDepthProjectionMatrices[2];
float4x4 _ArcadeWorldToTrackingSpace;
float _ArcadeOcclusionMode; // 0 : aucune, 1 : dure, 2 : douce
float _ArcadeOcclusionBias; // tolérance relative : 0.03 = le virtuel peut être 3 % plus loin que le réel
float _ArcadeUnoccludedDistance; // en deçà (m) des yeux, le virtuel n'est jamais caché (mains au contact)
float _ArcadeUnoccludedFade; // largeur (m) de la transition vers l'occlusion normale

// Profondeur douce : largeur relative de la transition entre visible et caché
#define ARCADE_SOFT_OCCLUSION_RANGE 0.04

uint ArcadeOcclusionEyeIndex()
{
#if defined(USING_STEREO_MATRICES)
    return unity_StereoEyeIndex;
#else
    return 0;
#endif
}

// Visibilité (0 à 1) d'un fragment dont la profondeur non linéaire [0, 1] dans la caméra de profondeur vaut
// sceneDepth. Avec la projection de la Depth API, 1 - profondeur est proportionnel à 1 / distance :
// un écart relatif de distance e correspond donc à un écart de profondeur d'environ e * (1 - sceneDepth).
float ArcadeHardOcclusion(float2 uv, uint eye, float sceneDepth)
{
    float environmentDepth = SAMPLE_TEXTURE2D_ARRAY_LOD(_EnvironmentDepthTexture, sampler_EnvironmentDepthTexture, uv, eye, 0).r;
    return environmentDepth > sceneDepth ? 1.0 : 0.0;
}

float ArcadeSoftOcclusion(float2 uv, uint eye, float sceneDepth)
{
    // Le pré-traitement d'AR Foundation échantillonne avec un décalage d'un demi-texel
    uint width, height, slices;
    _EnvironmentDepthTexturePreprocessed.GetDimensions(width, height, slices);
    uv -= 0.5 / float2(width, height);

    // x = 1 - min, y = 1 - max, z = moyenne - min, w = max - min (voisinage de 5 échantillons)
    float4 encoded = SAMPLE_TEXTURE2D_ARRAY_LOD(_EnvironmentDepthTexturePreprocessed, sampler_EnvironmentDepthTexturePreprocessed, uv, eye, 0);
    float nearest = 1.0 - encoded.x;
    float farthest = 1.0 - encoded.y;
    float average = nearest + encoded.z;

    float transition = max(ARCADE_SOFT_OCCLUSION_RANGE * (1.0 - sceneDepth), 1e-6);
    float3 visibility = saturate((float3(nearest, farthest, average) - sceneDepth) / transition);

    // Bord d'un objet réel (le voisinage mêle premier plan et fond) : on fond entre les deux
    if (visibility.y - visibility.x > 0.03 && encoded.w > 1e-6)
    {
        return lerp(visibility.x, visibility.y, smoothstep(0.2, 0.8, encoded.z / encoded.w));
    }
    return visibility.z;
}

// Facteur à multiplier à la couleur (alpha prémultiplié) : 1 = visible, 0 = caché par le monde réel.
half ArcadeEnvironmentOcclusion(float3 positionWS)
{
    if (_ArcadeOcclusionMode < 0.5)
    {
        return 1.0;
    }

    // Tout près des yeux, la profondeur réelle (mains, manettes au contact) est trop imprécise : rien n'est caché
    float distanceToEye = distance(positionWS, _WorldSpaceCameraPos);
    half alwaysVisible = saturate((_ArcadeUnoccludedDistance - distanceToEye) / max(_ArcadeUnoccludedFade, 1e-4));
    if (alwaysVisible >= 1.0)
    {
        return 1.0;
    }

    uint eye = ArcadeOcclusionEyeIndex();

    // Les poses de la caméra de profondeur sont exprimées dans l'espace de suivi (parent de la caméra XR)
    float3 positionTS = mul(_ArcadeWorldToTrackingSpace, float4(positionWS, 1.0)).xyz;
    float4 depthClip = mul(_EnvironmentDepthProjectionMatrices[eye], float4(positionTS, 1.0));
    if (depthClip.w <= 0.0)
    {
        return 1.0;
    }

    float3 depthNdc = depthClip.xyz / depthClip.w;
    float2 uv = depthNdc.xy * 0.5 + 0.5;
    if (any(uv < 0.0) || any(uv > 1.0))
    {
        // Hors du champ du capteur de profondeur : rien ne peut cacher le virtuel
        return 1.0;
    }

    float sceneDepth = depthNdc.z * 0.5 + 0.5;
    // Rapproche légèrement le virtuel pour éviter le scintillement au contact des surfaces réelles (sol, murs)
    sceneDepth -= _ArcadeOcclusionBias * (1.0 - sceneDepth);

    half visibility = _ArcadeOcclusionMode < 1.5
        ? ArcadeHardOcclusion(uv, eye, sceneDepth)
        : ArcadeSoftOcclusion(uv, eye, sceneDepth);
    return max(visibility, alwaysVisible);
}

#endif
