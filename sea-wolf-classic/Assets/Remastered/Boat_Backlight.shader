Shader "Custom/ShipOutlineGlowURP"
{
    Properties
    {
        [HDR] _OutlineColor("Couleur de l'Aura (HDR)", Color) = (0.0, 0.9, 1.0, 1.0)
        _OutlineThickness("Épaisseur de l'Aura", Range(0.001, 0.2)) = 0.05
        // 0 : épaisseur dans le repère du mesh (elle grandit avec l'échelle de l'objet).
        // 1 : épaisseur en mètres, identique quelle que soit l'échelle du mesh (torpille ennemie).
        [Toggle] _WorldSpaceThickness("Épaisseur en mètres (repère du monde)", Float) = 0
    }

        SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Transparent+100"
            "RenderPipeline" = "UniversalPipeline"
        }
        LOD 100

        Pass
        {
            Name "Outline"
            Tags { "LightMode" = "UniversalForward" }

            Cull Front
            ZWrite On
            ZTest LEqual
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            // 1 pendant les écrans de début et de fin (RebornMenus) : les glows disparaissent derrière le menu
            float _SeaWolfMenuOpen;

            struct Attributes
            {
                float4 positionOS   : POSITION;
                float3 normalOS     : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS   : SV_POSITION;
            };

            CBUFFER_START(UnityPerMaterial)
                half4 _OutlineColor;
                float _OutlineThickness;
                float _WorldSpaceThickness;
            CBUFFER_END

            Varyings vert(Attributes input)
            {
                Varyings output;

                if (_WorldSpaceThickness > 0.5)
                {
                    float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                    float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                    output.positionCS = TransformWorldToHClip(positionWS + normalWS * _OutlineThickness);
                }
                else
                {
                    float3 normal = normalize(input.normalOS);
                    float3 extrudedPos = input.positionOS.xyz + normal * _OutlineThickness;
                    output.positionCS = TransformObjectToHClip(extrudedPos);
                }
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                clip(0.5 - _SeaWolfMenuOpen);
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
        FallBack Off
}