#ifndef ARCADE_OCCLUSION_UNLIT_FORWARD_PASS_INCLUDED
#define ARCADE_OCCLUSION_UNLIT_FORWARD_PASS_INCLUDED

// Passe Unlit d'URP simplifiée (texture x couleur, alpha test, brouillard) avec l'occlusion par le monde réel.
// La passe d'origine ne transmet la position monde qu'en mode debug, d'où cette version dédiée.
#include "Packages/com.unity.render-pipelines.universal/Shaders/UnlitInput.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Unlit.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
#if defined(LOD_FADE_CROSSFADE)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/LODCrossFade.hlsl"
#endif
#include "ArcadeEnvironmentOcclusion.hlsl"

struct OcclusionUnlitAttributes
{
    float4 positionOS : POSITION;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct OcclusionUnlitVaryings
{
    float2 uv : TEXCOORD0;
    float fogCoord : TEXCOORD1;
    float3 positionWS : TEXCOORD2;
    float4 positionCS : SV_POSITION;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

OcclusionUnlitVaryings OcclusionUnlitPassVertex(OcclusionUnlitAttributes input)
{
    OcclusionUnlitVaryings output = (OcclusionUnlitVaryings)0;

    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    VertexPositionInputs vertexInput = GetVertexPositionInputs(input.positionOS.xyz);
    output.positionCS = vertexInput.positionCS;
    output.positionWS = vertexInput.positionWS;
    output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
    output.fogCoord = ComputeFogFactor(vertexInput.positionCS.z);
    return output;
}

void OcclusionUnlitPassFragment(
    OcclusionUnlitVaryings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    half4 texColor = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv);
    half3 color = texColor.rgb * _BaseColor.rgb;
    half alpha = texColor.a * _BaseColor.a;

    alpha = AlphaDiscard(alpha, _Cutoff);
    color = AlphaModulate(color, alpha);

#ifdef LOD_FADE_CROSSFADE
    LODFadeCrossFade(input.positionCS);
#endif

    half4 finalColor = half4(MixFog(color, input.fogCoord), OutputAlpha(alpha, IsSurfaceTypeTransparent()));
    outColor = finalColor * ArcadeEnvironmentOcclusion(input.positionWS);

#ifdef _WRITE_RENDERING_LAYERS
    outRenderingLayers = EncodeMeshRenderingLayer();
#endif
}

#endif
