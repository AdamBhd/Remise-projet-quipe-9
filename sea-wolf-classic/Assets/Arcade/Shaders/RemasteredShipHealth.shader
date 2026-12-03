// Points de vie d'un bateau de Sea Wolf Remastered (voir ShipHealthPips) : des feux de mât, comme les feux de
// navigation d'un vrai navire. Un feu allumé par coup que le bateau peut encore encaisser ; un feu s'éteint à chaque
// coup reçu (il ne reste alors que son boîtier sombre). Les feux sont empilés à la verticale, en tête de mât, et
// dessinés sur un seul quad, sans texture : cœur clair et petit halo.
// Le quad fait toujours face à la caméra qui le dessine, et sa taille suit un peu la distance pour que les feux
// restent perceptibles sur un bateau lointain, tout en restant petits.
Shader "Arcade/Remastered Ship Health"
{
    Properties
    {
        [HDR] _LampColor ("Feu allumé", Color) = (1, 0.55, 0.12, 1)
        _OffColor ("Boîtier du feu", Color) = (0.03, 0.035, 0.04, 0.85)
        _AngularSize ("Taille à l'écran (diamètre / distance)", Float) = 0.026
        _MinSize ("Diamètre minimal (m)", Float) = 0.5
        _MaxSize ("Diamètre maximal (m)", Float) = 2.2
        // Donnés par ShipHealthPips (MaterialPropertyBlock)
        _Count ("Nombre de feux", Float) = 2
        _Filled ("Feux allumés", Float) = 2
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+60"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ShipHealth"
            Tags { "LightMode" = "UniversalForward" }
            // Couleur prémultipliée : alpha = part opaque (cœur, boîtier), le reste s'additionne (halo)
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex LampVertex
            #pragma fragment LampFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _LampColor;
                half4 _OffColor;
                float _AngularSize;
                float _MinSize;
                float _MaxSize;
                float _Count;
                float _Filled;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0; // x : 0 → 1 ; y : 0 → nombre de feux (de bas en haut)
            };

            Varyings LampVertex(Attributes input)
            {
                Varyings output;
                float count = max(1.0, _Count);
                // Le bas de la pile est posé sur le centre de l'objet (tête de mât) ; coins du quad en ±0,5
                float3 centerVS = TransformWorldToView(TransformObjectToWorld(float3(0.0, 0.0, 0.0)));
                float size = clamp(-centerVS.z * _AngularSize, _MinSize, _MaxSize);
                float3 positionVS = centerVS + float3(input.positionOS.x * size, (input.positionOS.y + 0.5) * count * size, 0.0);
                output.positionCS = TransformWViewToHClip(positionVS);
                output.uv = float2(input.positionOS.x + 0.5, (input.positionOS.y + 0.5) * count);
                return output;
            }

            half4 LampFragment(Varyings input) : SV_Target
            {
                float index = floor(input.uv.y);
                float2 p = float2(input.uv.x, frac(input.uv.y)) * 2.0 - 1.0;
                float d = length(p);
                float aa = max(fwidth(d), 0.001);

                // Le feu du haut s'éteint en premier
                if (index < _Filled - 0.5)
                {
                    half halo = saturate(1.0 - d);
                    halo = halo * halo * halo;
                    half core = 1.0 - smoothstep(0.2 - aa, 0.26 + aa, d);
                    // Boîtier sombre autour de la lampe : il détache le feu d'un ciel clair en plein jour
                    half rim = (1.0 - smoothstep(0.36 - aa, 0.36 + aa, d)) * (1.0 - core) * _OffColor.a;
                    half3 color = _LampColor.rgb * (halo * 1.1 + core * 0.75) + half3(1.0, 0.97, 0.9) * core * 0.35;
                    color = lerp(color, _OffColor.rgb, rim);
                    return half4(color, saturate(core + rim + halo * 0.2));
                }

                half housing = (1.0 - smoothstep(0.36 - aa, 0.36 + aa, d)) * _OffColor.a;
                return half4(_OffColor.rgb * housing, housing);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
