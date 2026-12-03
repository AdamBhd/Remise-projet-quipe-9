// Feu d'alerte des bateaux de Sea Wolf Remastered (voir ShipWarningLight) : un halo lumineux qui s'allume sur le
// bateau juste avant qu'il tire sa torpille. Le quad fait toujours face à la caméra qui le dessine (casque ou
// caméra du périscope) ; le halo est calculé dans le shader, sans texture : cœur presque blanc, couronne colorée.
// Le cœur est opaque pour rester visible de jour sur un ciel clair ; la couronne s'ajoute à l'image (lueur).
Shader "Arcade/Remastered Warning Light"
{
    Properties
    {
        [HDR] _Color ("Couleur du feu", Color) = (1, 0.01, 0.01, 1)
        _Intensity ("Intensité", Float) = 1
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+50"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "WarningLight"
            Tags { "LightMode" = "UniversalForward" }
            // Couleur prémultipliée : alpha = part opaque (cœur), le reste s'additionne (halo)
            Blend One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Off

            HLSLPROGRAM
            #pragma vertex LightVertex
            #pragma fragment LightFragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings LightVertex(Attributes input)
            {
                Varyings output;
                // Quad de Unity : coins en ±0,5. Centre de l'objet dans le repère de la caméra, puis coins dans le plan
                // de l'écran ; le diamètre est l'échelle de l'objet.
                float3 centerWS = TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                float size = length(float3(UNITY_MATRIX_M[0].x, UNITY_MATRIX_M[1].x, UNITY_MATRIX_M[2].x));
                float3 positionVS = TransformWorldToView(centerWS) + float3(input.positionOS.xy * size, 0.0);
                output.positionCS = TransformWViewToHClip(positionVS);
                output.uv = input.positionOS.xy * 2.0;
                return output;
            }

            half4 LightFragment(Varyings input) : SV_Target
            {
                half d = length(input.uv);
                half halo = saturate(1.0 - d);
                halo = halo * halo * halo;
                half core = smoothstep(0.32, 0.0, d);

                half3 color = _Color.rgb * halo * 1.6 + half3(1.0, 0.3, 0.25) * core * core;
                half alpha = saturate(core * 0.9 + halo * 0.35);
                return half4(color * _Intensity, alpha * saturate(_Intensity));
            }
            ENDHLSL
        }
    }
    Fallback Off
}
