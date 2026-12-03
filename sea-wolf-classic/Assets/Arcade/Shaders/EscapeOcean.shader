// Surface de la mer de Sea Wolf Escape (voir EscapeOcean) : les sommets d'une grille sont soulevés par les vagues
// pré-calculées de l'asset « water-waves » (flipbook : hauteur, pentes, écume), jouées à deux échelles (houle, clapot) ;
// un troisième passage, très fin, n'ajoute que des reflets. Les pentes donnent la normale de chaque pixel.
// Éclairage : reflet du ciel (Fresnel), éclats du soleil, eau sombre au creux des vagues et plus claire sur les crêtes
// traversées par la lumière, écume sur les crêtes. La transparence dépend de la profondeur de ce qui est sous l'eau
// (texture de profondeur de la caméra) : les hauts-fonds et le sous-marin en plongée se voient, teintés par l'eau,
// le fond lointain disparaît dans le bleu. Vue de dessous (attract mode), l'eau laisse passer la lumière du ciel.
Shader "Arcade/Escape Ocean"
{
    Properties
    {
        _DeepColor ("Eau sombre", Color) = (0.012, 0.09, 0.14, 1)
        _ShallowColor ("Eau claire", Color) = (0.04, 0.33, 0.38, 1)
        _ScatterColor ("Lumière traversant les crêtes", Color) = (0.12, 0.62, 0.55, 1)
        _SkyZenith ("Ciel au zénith (reflets)", Color) = (0.28, 0.5, 0.78, 1)
        _FoamColor ("Écume", Color) = (0.9, 0.95, 0.97, 1)
        _FoamAmount ("Quantité d'écume", Range(0, 2)) = 1
        _SunShininess ("Netteté des éclats du soleil", Float) = 700
        _SunStrength ("Intensité des éclats du soleil", Float) = 5
        _Clarity ("Absorption de l'eau (par mètre de profondeur)", Float) = 0.28
        _AlphaMin ("Opacité minimale de la surface", Range(0, 1)) = 0.22
        _UnderColor ("Surface vue de dessous", Color) = (0.1, 0.42, 0.48, 1)
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent-1"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Ocean"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex OceanVertex
            #pragma fragment OceanFragment
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            TEXTURE2D_ARRAY(_WaveTex);
            SAMPLER(sampler_WaveTex);

            // Donnés chaque image par EscapeOcean (MaterialPropertyBlock)
            float4 _WaveTile;   // période de la houle, du clapot, des reflets (m)
            float4 _WaveFrame;  // image de la houle, du clapot, des reflets ; nombre d'images
            float4 _WaveAmp;    // hauteur de la houle, du clapot ; intensité des reflets
            float4 _WaveRot;    // cos, sin de l'orientation du clapot
            float _WaveScroll;  // distance parcourue : le motif recule avec le décor
            float4 _WaveDecode; // plage des hauteurs et des pentes (en périodes)

            CBUFFER_START(UnityPerMaterial)
                half4 _DeepColor;
                half4 _ShallowColor;
                half4 _ScatterColor;
                half4 _SkyZenith;
                half4 _FoamColor;
                half _FoamAmount;
                float _SunShininess;
                half _SunStrength;
                float _Clarity;
                half _AlphaMin;
                half4 _UnderColor;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float4 uv12 : TEXCOORD1;   // coordonnées de la houle (xy) et du clapot (zw)
                float3 uv3Height : TEXCOORD2; // coordonnées des reflets (xy), hauteur de l'eau (z)
                float fogFactor : TEXCOORD3;
                float4 screenPos : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float4 Decode(float4 c)
            {
                return float4((c.r * 2.0 - 1.0) * _WaveDecode.x, (c.g * 2.0 - 1.0) * _WaveDecode.y, (c.b * 2.0 - 1.0) * _WaveDecode.y, c.a);
            }

            // Hauteur, pentes, écume, interpolées entre deux images du flipbook
            float4 WavesLod(float2 uv, float frame)
            {
                float f0 = floor(frame);
                float f1 = f0 + 1.0 >= _WaveFrame.w ? 0.0 : f0 + 1.0;
                float4 a = SAMPLE_TEXTURE2D_ARRAY_LOD(_WaveTex, sampler_WaveTex, uv, f0, 0);
                float4 b = SAMPLE_TEXTURE2D_ARRAY_LOD(_WaveTex, sampler_WaveTex, uv, f1, 0);
                return Decode(lerp(a, b, frame - f0));
            }

            float4 Waves(float2 uv, float frame)
            {
                float f0 = floor(frame);
                float f1 = f0 + 1.0 >= _WaveFrame.w ? 0.0 : f0 + 1.0;
                float4 a = SAMPLE_TEXTURE2D_ARRAY(_WaveTex, sampler_WaveTex, uv, f0);
                float4 b = SAMPLE_TEXTURE2D_ARRAY(_WaveTex, sampler_WaveTex, uv, f1);
                return Decode(lerp(a, b, frame - f0));
            }

            // Mêmes coordonnées que EscapeOcean.GetOctaves (CPU), pour que les objets flottants suivent l'eau rendue
            void Octaves(float3 positionWS, out float2 uv1, out float2 uv2, out float2 uv3)
            {
                float2 p = float2(positionWS.x, positionWS.z + _WaveScroll);
                uv1 = p / _WaveTile.x;
                float2 r = float2(_WaveRot.x * p.x - _WaveRot.y * p.y, _WaveRot.y * p.x + _WaveRot.x * p.y);
                uv2 = r / _WaveTile.y + float2(0.31, 0.67);
                uv3 = float2(p.y, -p.x) / _WaveTile.z + float2(0.53, 0.19);
            }

            Varyings OceanVertex(Attributes input)
            {
                Varyings output;
                // VR (single-pass instanced) : œil courant, nécessaire à la lecture de la texture de profondeur
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float2 uv1, uv2, uv3;
                Octaves(positionWS, uv1, uv2, uv3);
                float height = WavesLod(uv1, _WaveFrame.x).x * _WaveTile.x * _WaveAmp.x
                             + WavesLod(uv2, _WaveFrame.y).x * _WaveTile.y * _WaveAmp.y;
                positionWS.y += height;

                output.positionWS = positionWS;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.uv12 = float4(uv1, uv2);
                output.uv3Height = float3(uv3, height);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                output.screenPos = ComputeScreenPos(output.positionCS);
                return output;
            }

            half4 OceanFragment(Varyings input, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float4 swell = Waves(input.uv12.xy, _WaveFrame.x);
                // Qualité réduite au loin (VR) : clapot et reflets fins ignorés, seule la houle est lue
                float camDist = distance(GetCameraPositionWS(), input.positionWS);
                float4 chop = float4(0.0, 0.0, 0.0, 0.0);
                float4 detail = float4(0.0, 0.0, 0.0, 0.0);
                [branch] if (camDist < 90.0)
                {
                    chop = WavesLod(input.uv12.zw, _WaveFrame.y);
                    chop.yz *= saturate((90.0 - camDist) / 30.0);
                    chop.w *= saturate((90.0 - camDist) / 30.0);
                }
                [branch] if (camDist < 55.0)
                {
                    detail = WavesLod(input.uv3Height.xy, _WaveFrame.z);
                    detail *= saturate((55.0 - camDist) / 20.0);
                }

                // Pentes ramenées au repère du monde (le clapot et les reflets sont tournés)
                float2 slope = swell.yz * _WaveAmp.x;
                float2 c = chop.yz * _WaveAmp.y;
                slope += float2(c.x * _WaveRot.x + c.y * _WaveRot.y, -c.x * _WaveRot.y + c.y * _WaveRot.x);
                slope += float2(-detail.z, detail.y) * _WaveAmp.z;
                float3 normalWS = normalize(float3(-slope.x, 1.0, -slope.y));

                float3 viewWS = normalize(GetCameraPositionWS() - input.positionWS);
                Light sun = GetMainLight();
                half3 horizon = unity_FogColor.rgb;

                bool above = IS_FRONT_VFACE(face, true, false);
                if (!above)
                {
                    // Vue de dessous : la lumière du ciel passe au-dessus, réflexion totale ailleurs
                    float3 n = -normalWS;
                    float up = saturate(dot(-viewWS, float3(0.0, 1.0, 0.0)));
                    half3 color = lerp(_UnderColor.rgb * 0.55, _UnderColor.rgb * 1.6 + sun.color * 0.15, smoothstep(0.55, 0.95, up));
                    color += sun.color * pow(saturate(dot(refract(-viewWS, n, 1.33), sun.direction)), 60.0) * 0.8;
                    color = MixFog(color, input.fogFactor);
                    return half4(color, 0.85);
                }

                float nDotV = saturate(dot(normalWS, viewWS));
                half fresnel = 0.02 + 0.98 * pow(1.0 - nDotV, 5.0);
                // Opacité due au reflet calculée sur une normale adoucie : les vagues ne cachent pas ce qui est dessous
                float3 calmNormal = normalize(lerp(normalWS, float3(0.0, 1.0, 0.0), 0.6));
                half calmFresnel = 0.02 + 0.98 * pow(1.0 - saturate(dot(calmNormal, viewWS)), 5.0);

                // Reflet du ciel : de l'horizon (couleur du brouillard) au zénith
                float3 reflected = reflect(-viewWS, normalWS);
                reflected.y = max(reflected.y, 0.0);
                half3 sky = lerp(horizon, _SkyZenith.rgb, saturate(reflected.y * 1.8));
                half3 glints = sun.color * pow(saturate(dot(reflected, sun.direction)), _SunShininess) * _SunStrength;

                // Corps de l'eau : sombre au creux, plus clair et traversé par la lumière sur les crêtes
                float crest = saturate(input.uv3Height.z / max(0.05, _WaveTile.x * _WaveAmp.x * _WaveDecode.x) * 0.5 + 0.5);
                half3 body = lerp(_DeepColor.rgb, _ShallowColor.rgb, crest);
                half scatter = pow(saturate(dot(viewWS, -sun.direction) * 0.5 + 0.5), 4.0) * crest * crest;
                body += _ScatterColor.rgb * scatter * 0.9;
                body *= 0.55 + 0.45 * saturate(dot(normalWS, sun.direction));
                body *= sun.color;

                half3 color = lerp(body, sky, fresnel) + glints;

                // Écume sur les crêtes de la houle et du clapot
                half foam = saturate(swell.w * 1.1 + chop.w * 0.7) * _FoamAmount;
                foam *= smoothstep(0.15, 0.6, foam);
                color = lerp(color, _FoamColor.rgb * (0.7 + 0.3 * saturate(sun.direction.y)) * sun.color, foam * 0.85);

                // Transparence selon la profondeur d'eau sous ce point : point de la scène derrière la surface, sur le
                // même rayon, retrouvé grâce à la texture de profondeur ; opaque aux angles rasants (reflet du ciel)
                // Au loin (VR) : pas de lecture de la profondeur, l'eau y est de toute façon presque opaque
                float depthBelow = 10.0;
                [branch] if (camDist < 60.0)
                {
                    float2 screenUV = input.screenPos.xy / input.screenPos.w;
                    float sceneEye = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                    float3 ray = input.positionWS - GetCameraPositionWS();
                    float sceneY = GetCameraPositionWS().y + ray.y * sceneEye / max(0.001, input.screenPos.w);
                    depthBelow = lerp(max(0.0, input.positionWS.y - sceneY), 10.0, saturate((camDist - 40.0) / 20.0));
                }
                half alpha = max(_AlphaMin, 1.0 - exp(-depthBelow * _Clarity));
                alpha = saturate(max(alpha, calmFresnel));
                alpha = max(alpha, foam);

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
