// Écran LCD de la vue du périscope (voir PeriscopeScreen) : l'image du jeu entourée d'un contour aux coins arrondis,
// avec la grille de pixels de la dalle, la lueur du rétroéclairage dans les noirs, l'ombre du contour sur la dalle,
// un léger reflet de la vitre et un filtre coloré propre au jeu.
// Les UV de 0 à 1 couvrent l'image ; au-delà, le maillage s'étend sous le contour.
Shader "Arcade/LCD Screen"
{
    Properties
    {
        [MainTexture] _BaseMap("Image", 2D) = "black" {}
        _Tint("Filtre coloré", Color) = (1, 1, 1, 1)
        _Brightness("Luminosité", Range(0.5, 2)) = 1.1
        _Backlight("Lueur du rétroéclairage", Color) = (0.015, 0.02, 0.03, 1)
        _PixelGrid("Grille de pixels (colonnes, lignes)", Vector) = (480, 300, 0, 0)
        _GridStrength("Intensité de la grille", Range(0, 1)) = 0.35
        _BezelColor("Couleur du contour", Color) = (0.045, 0.045, 0.05, 1)
        _LcdSize("Taille de l'image (m)", Vector) = (6.4, 4, 0, 0)
        _BezelWidth("Largeur du contour (m)", Float) = 0.22
        _CornerRadius("Rayon des coins (m)", Float) = 0.15
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "RenderPipeline" = "UniversalPipeline"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _Tint;
            half _Brightness;
            half4 _Backlight;
            float4 _PixelGrid;
            half _GridStrength;
            half4 _BezelColor;
            float4 _LcdSize;
            float _BezelWidth;
            float _CornerRadius;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings LcdVertex(Attributes input)
        {
            Varyings output;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
            output.uv = input.uv;
            return output;
        }

        // Distance signée à un rectangle aux coins arrondis (négative à l'intérieur)
        float RoundedBox(float2 p, float2 halfSize, float radius)
        {
            float2 q = abs(p) - halfSize + radius;
            return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - radius;
        }

        // Position en mètres depuis le centre de l'image ; les coins hors du contour sont découpés
        float2 ClipToBezel(float2 uv)
        {
            float2 p = (uv - 0.5) * _LcdSize.xy;
            clip(-RoundedBox(p, _LcdSize.xy * 0.5 + _BezelWidth, _CornerRadius));
            return p;
        }
        ENDHLSL

        Pass
        {
            Name "Unlit"
            Cull Off

            // Marque l'écran, même caché par un objet devant lui : le fond de la lunette ne le recouvre pas
            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
                ZFail Replace
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LcdVertex
            #pragma fragment LcdFragment
            #pragma multi_compile_instancing

            half4 LcdFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 uv = input.uv;
                float2 p = ClipToBezel(uv);
                float2 halfScreen = _LcdSize.xy * 0.5;
                float screenDistance = RoundedBox(p, halfScreen, _CornerRadius * 0.3);

                // Contour : plastique sombre, un peu plus clair en haut et sur le biseau autour de la dalle
                if (screenDistance > 0.0)
                {
                    half top = saturate(p.y / (halfScreen.y + _BezelWidth) * 0.5 + 0.5);
                    half bevel = 1.0 - saturate(screenDistance / max(_BezelWidth * 0.2, 0.001));
                    half3 bezel = _BezelColor.rgb * (0.75 + 0.5 * top) + bevel * 0.035;
                    return half4(bezel, 1.0);
                }

                half3 color = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, saturate(uv)).rgb * _Brightness;
                color *= _Tint.rgb;

                // Grille de la dalle : sous-pixels rouge / vert / bleu séparés par de fines lignes sombres.
                // Elle s'efface quand les pixels LCD deviennent plus petits que ceux du casque (évite le moiré).
                float2 cell = uv * _PixelGrid.xy;
                float2 f = frac(cell);
                float x3 = f.x * 3.0;
                half red = step(x3, 1.0);
                half blue = step(2.0, x3);
                half3 subpixel = half3(red, 1.0 - red - blue, blue);
                half rowGap = smoothstep(0.0, 0.12, f.y) * smoothstep(1.0, 0.88, f.y);
                half visibility = saturate(1.0 - max(fwidth(cell.x), fwidth(cell.y)) * 2.0);
                color *= lerp(half3(1.0, 1.0, 1.0), (0.55 + 0.9 * subpixel) * rowGap, _GridStrength * visibility);

                // Les noirs d'un LCD ne sont jamais tout à fait noirs
                color += _Backlight.rgb;

                // La dalle est en retrait : le contour y projette une ombre douce
                color *= lerp(0.55, 1.0, saturate(-screenDistance / 0.06));

                // Léger reflet en diagonale sur la vitre
                color += smoothstep(0.35, 0.0, abs(uv.x * 0.6 + uv.y - 1.2)) * 0.025;

                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Off

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LcdVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            half4 DepthFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                ClipToBezel(input.uv);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
