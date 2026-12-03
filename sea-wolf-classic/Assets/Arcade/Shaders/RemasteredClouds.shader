// Couche de nuages de Sea Wolf Remastered (voir RemasteredClouds) : un grand plan horizontal, très haut au-dessus de
// la mer, sur lequel défilent des nuages faits d'un bruit répétable (texture créée par RemasteredClouds), lu à trois
// échelles qui glissent à des vitesses différentes : les nuages dérivent et changent lentement de forme.
// Éclairage simple : les nuages prennent la couleur du soleil de la phase en cours (blancs de jour, orangés au
// couchant, sombres la nuit), plus sombres là où ils sont épais ; au loin ils s'effacent dans le ciel de l'horizon
// et ont disparu avant le bord du plan.
// Dessinés après le ciel et les objets opaques, avant la mer ; ils n'écrivent pas dans la profondeur : les bateaux,
// les montagnes et les oiseaux, plus proches, passent toujours devant.
Shader "Arcade/Remastered Clouds"
{
    Properties
    {
        _LitColor ("Nuage éclairé (multiplié par le soleil)", Color) = (1, 1, 1, 1)
        _ShadeColor ("Nuage épais (multiplié par le soleil)", Color) = (0.62, 0.66, 0.74, 1)
        _Ambient ("Lumière minimale (nuit)", Color) = (0.1, 0.12, 0.17, 1)
        _Brightness ("Luminosité (multiplie l'intensité du soleil)", Range(0, 3)) = 1.25
        _SunTint ("Part de la couleur du soleil", Range(0, 1)) = 0.3
        _Opacity ("Opacité", Range(0, 1)) = 0.9
        _Softness ("Douceur des bords", Range(0.01, 0.5)) = 0.16
        _Tile ("Taille du motif (m)", Float) = 900
        _Wind ("Vent (m/s en x et z)", Vector) = (9, 3, 0, 0)
        _FadeStart ("Début du fondu vers l'horizon (m)", Float) = 300
        _FadeEnd ("Fin du fondu (m)", Float) = 960
        // Donné par RemasteredClouds
        _Coverage ("Couverture nuageuse", Range(0, 1)) = 0.5
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-100"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Clouds"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex CloudVertex
            #pragma fragment CloudFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_CloudNoise);
            SAMPLER(sampler_CloudNoise);

            CBUFFER_START(UnityPerMaterial)
                half4 _LitColor;
                half4 _ShadeColor;
                half4 _Ambient;
                half _Brightness;
                half _SunTint;
                half _Opacity;
                half _Softness;
                float _Tile;
                float4 _Wind;
                float _FadeStart;
                float _FadeEnd;
                half _Coverage;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
            };

            Varyings CloudVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            half4 CloudFragment(Varyings input) : SV_Target
            {
                float2 uv = input.positionWS.xz / max(1.0, _Tile);
                float2 drift = _Time.y * _Wind.xy / max(1.0, _Tile);

                // Grandes masses, formes moyennes, détail : chaque échelle glisse à sa vitesse
                half big = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv + drift).r;
                half mid = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv * 2.3 + drift * 1.6 + float2(0.37, 0.11)).r;
                half fine = SAMPLE_TEXTURE2D(_CloudNoise, sampler_CloudNoise, uv * 6.1 + drift * 2.6 + float2(0.71, 0.53)).r;
                half n = big * 0.58 + mid * 0.3 + fine * 0.12;

                half threshold = 1.0 - _Coverage;
                half density = smoothstep(threshold - _Softness, threshold + _Softness, n);
                half thick = smoothstep(threshold, threshold + 0.35, n);

                // La lumière de la scène est très colorée (bleutée de jour) : on en garde surtout l'intensité, et un
                // peu de teinte seulement, sinon les nuages de jour seraient bleu foncé au lieu de blancs
                Light sun = GetMainLight();
                half strength = max(sun.color.r, max(sun.color.g, sun.color.b));
                half3 hue = sun.color / max(strength, 0.001);
                half3 light = max(saturate(strength * _Brightness) * lerp(half3(1.0, 1.0, 1.0), hue, _SunTint), _Ambient.rgb);
                half3 color = lerp(_LitColor.rgb, _ShadeColor.rgb, thick) * light;

                // Au loin : les nuages s'effacent peu à peu dans le ciel de l'horizon, et ont disparu avant le bord du plan.
                // (Pas de teinte de brouillard : elle est plus sombre que le ciel et donnerait des nuages gris de jour.)
                float dist = distance(input.positionWS, GetCameraPositionWS());
                half far = saturate((dist - _FadeStart) / max(1.0, _FadeEnd - _FadeStart));
                half alpha = density * _Opacity * (1.0 - far) * (1.0 - far * far);

                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
