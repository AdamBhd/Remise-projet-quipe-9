// Ciel de Sea Wolf Escape, sur une sphère accrochée à la caméra du jeu et vue de l'intérieur : dégradé de l'horizon
// (couleur du brouillard, pour que le décor s'y fonde) au zénith, halo et disque du soleil (lumière principale),
// nuages doux qui défilent lentement avec la distance parcourue. Sous l'eau (_EscapeUnderwater, donné par
// EscapeWaterAmbience), il prend la couleur de l'eau.
Shader "Arcade/Escape Sky"
{
    Properties
    {
        _ZenithColor ("Zénith", Color) = (0.2, 0.42, 0.72, 1)
        _SunGlow ("Halo du soleil", Color) = (1, 0.9, 0.7, 1)
        _CloudColor ("Nuages", Color) = (0.95, 0.97, 1, 1)
        _CloudCover ("Couverture nuageuse", Range(0, 1)) = 0.45
        _CloudScale ("Taille des nuages", Float) = 1.6
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Background"
            "Queue" = "Background"
            "IgnoreProjector" = "True"
            "PreviewType" = "Skybox"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Sky"
            ZWrite Off
            Cull Front

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex SkyVertex
            #pragma fragment SkyFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Globales : sous l'eau (0 à 1, EscapeWaterAmbience), distance parcourue (EscapeWorldScroller)
            float _EscapeUnderwater;
            float _EscapeScroll;

            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _SunGlow;
                half4 _CloudColor;
                half _CloudCover;
                float _CloudScale;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 directionWS : TEXCOORD0;
            };

            Varyings SkyVertex(Attributes input)
            {
                Varyings output;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.directionWS = positionWS - GetCameraPositionWS();
                return output;
            }

            float Hash(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x), lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
            }

            float Clouds(float2 p)
            {
                float v = 0.0;
                float a = 0.55;
                for (int k = 0; k < 4; k++)
                {
                    v += Noise(p) * a;
                    p = p * 2.03 + float2(17.1, 3.7);
                    a *= 0.5;
                }
                return v;
            }

            half4 SkyFragment(Varyings input) : SV_Target
            {
                float3 direction = normalize(input.directionWS);
                Light sun = GetMainLight();
                half3 horizon = unity_FogColor.rgb;

                float up = saturate(direction.y);
                half3 color = lerp(horizon, _ZenithColor.rgb, pow(up, 0.55));

                // Nuages projetés sur un plafond, plus fins vers l'horizon ; ils glissent lentement vers l'arrière
                float2 plane = direction.xz / max(0.08, direction.y) * _CloudScale + float2(0.0, _EscapeScroll * 0.004);
                float cloud = smoothstep(1.0 - _CloudCover, 1.05 - _CloudCover * 0.6, Clouds(plane * 0.35));
                cloud *= smoothstep(0.02, 0.25, direction.y);
                color = lerp(color, _CloudColor.rgb * (0.75 + 0.25 * sun.color), cloud * 0.85);

                float toSun = saturate(dot(direction, sun.direction));
                color += _SunGlow.rgb * (pow(toSun, 12.0) * 0.25 + pow(toSun, 180.0) * 0.6) * (1.0 - cloud * 0.6);
                color += sun.color * smoothstep(0.9993, 0.9997, toSun) * 3.0;

                color = lerp(color, horizon, saturate(_EscapeUnderwater));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
