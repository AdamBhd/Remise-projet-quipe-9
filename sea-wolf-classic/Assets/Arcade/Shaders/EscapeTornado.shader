// Tornade de Sea Wolf Escape : entonnoir de vent semi-transparent. Des traînées de nuages s'enroulent autour de
// l'axe et montent en tournant ; les bords (vus de biais) sont plus denses que le cœur, la base s'efface dans les
// embruns. Le tronc ondule un peu (plus haut, plus fort). Calculé en coordonnées objet cylindriques : pas de texture.
// La rotation d'ensemble est donnée par le script (EscapeTornado) ; fondu dans le brouillard.
Shader "Arcade/Escape Tornado"
{
    Properties
    {
        _DarkColor ("Couleur sombre", Color) = (0.32, 0.35, 0.4, 1)
        _LightColor ("Couleur claire", Color) = (0.86, 0.88, 0.9, 1)
        _Opacity ("Opacité", Range(0, 1)) = 0.85
        _StreakCount ("Nombre de traînées", Float) = 7
        _Twist ("Enroulement des traînées", Float) = 2.2
        _RiseSpeed ("Montée des traînées", Float) = 0.9
        _Height ("Hauteur du modèle (unités objet)", Float) = 1.71
        _BaseFade ("Fondu de la base", Range(0.01, 0.5)) = 0.12
        _Sway ("Ondulation du tronc", Float) = 0.06
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Tornado"
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex TornadoVertex
            #pragma fragment TornadoFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _DarkColor;
                half4 _LightColor;
                half _Opacity;
                float _StreakCount;
                float _Twist;
                float _RiseSpeed;
                float _Height;
                half _BaseFade;
                float _Sway;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float3 positionOS : TEXCOORD2;
                float fogFactor : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings TornadoVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 p = input.positionOS.xyz;
                // Modèle exporté Y en haut ; le tronc ondule de plus en plus vers le haut
                float h = saturate(p.y / _Height);
                p.x += sin(_Time.y * 1.7 + h * 3.0) * _Sway * h * h * _Height;
                p.z += cos(_Time.y * 1.3 + h * 2.5) * _Sway * h * h * _Height;
                float3 positionWS = TransformObjectToWorld(p);
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionOS = input.positionOS.xyz;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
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

            half4 TornadoFragment(Varyings input, bool frontFace : SV_IsFrontFace) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 p = input.positionOS;
                float h = saturate(p.y / _Height);
                float angle = atan2(p.z, p.x) / 6.2831853;

                // Traînées enroulées en spirale, qui montent avec le temps (périodiques autour de l'axe)
                float2 uv = float2(angle * _StreakCount + h * _Twist * _StreakCount * 0.25, h * 6.0 - _Time.y * _RiseSpeed);
                float streak = Noise(float2(uv.x, uv.y * 0.35)) * 0.65 + Noise(uv * float2(2.0, 1.3)) * 0.35;
                float wrapped = Noise(float2(frac(angle) * _StreakCount, uv.y * 0.35));
                streak = lerp(streak, wrapped, smoothstep(0.85, 1.0, frac(angle)));

                float3 n = normalize(input.normalWS) * (frontFace ? 1.0 : -1.0);
                float3 v = normalize(GetCameraPositionWS() - input.positionWS);
                half rim = 1.0 - saturate(abs(dot(n, v)));

                // Traînées bien marquées : creux presque transparents, crêtes denses
                half bands = smoothstep(0.3, 0.75, streak);
                half density = saturate(0.12 + bands * 0.95) * (0.45 + 0.55 * rim);
                density *= smoothstep(0.0, _BaseFade, h); // la pointe se perd dans les embruns
                density *= 1.0 - smoothstep(0.92, 1.0, h) * 0.5;

                // Éclairage doux : plus clair en haut et du côté du soleil
                Light sun = GetMainLight();
                half lit = 0.55 + 0.45 * saturate(dot(n, sun.direction) * 0.5 + 0.5);
                half3 color = lerp(_DarkColor.rgb, _LightColor.rgb, saturate(bands * 0.7 + h * 0.3)) * lit;
                color = MixFog(color, input.fogFactor);
                return half4(color, saturate(density * _Opacity));
            }
            ENDHLSL
        }
    }
}
