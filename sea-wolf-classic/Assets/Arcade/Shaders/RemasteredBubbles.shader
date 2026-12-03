// Bulles du sillage des jetskis de Sea Wolf Remastered (asset bubbles_5.glb, voir BubbleTrailEffect).
// La mer (Arcade/Escape Ocean) est transparente et n'écrit pas dans la profondeur : elle ne peut pas cacher les bulles
// qui passent sous sa surface. Ce shader le fait à sa place : plus une bulle est profonde sous le niveau de la mer,
// plus elle prend la couleur de l'eau et s'efface. Les bulles semblent ainsi s'enfoncer dans l'eau au lieu d'être
// posées par-dessus.
Shader "Arcade/Remastered Bubbles"
{
    Properties
    {
        _BaseColor ("Couleur des bulles", Color) = (0.8, 0.93, 1, 0.35)
        _RimColor ("Bord des bulles", Color) = (1, 1, 1, 0.9)
        _RimPower ("Finesse du bord", Range(0.5, 8)) = 2.5
        _Ambient ("Lumière minimale", Range(0, 1)) = 0.35
        _WaterLevel ("Niveau de la mer (y monde)", Float) = 0
        _WaterColor ("Couleur de l'eau sur les bulles immergées", Color) = (0.03, 0.3, 0.4, 1)
        _Absorption ("Effacement sous l'eau (par mètre)", Float) = 3.5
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
            Name "Bubbles"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex BubbleVertex
            #pragma fragment BubbleFragment
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _RimColor;
                half _RimPower;
                half _Ambient;
                float _WaterLevel;
                half4 _WaterColor;
                float _Absorption;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float fogFactor : TEXCOORD2;
            };

            Varyings BubbleVertex(Attributes input)
            {
                Varyings output;
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 BubbleFragment(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float3 viewWS = normalize(GetCameraPositionWS() - input.positionWS);
                Light sun = GetMainLight();

                // Bulle : presque transparente de face, claire et opaque sur le bord
                half rim = pow(1.0 - saturate(dot(normalWS, viewWS)), _RimPower);
                half light = _Ambient + (1.0 - _Ambient) * saturate(dot(normalWS, sun.direction) * 0.5 + 0.5);
                half3 color = lerp(_BaseColor.rgb, _RimColor.rgb, rim) * sun.color * light;
                half alpha = saturate(lerp(_BaseColor.a, _RimColor.a, rim));

                // Sous la surface : teintée par l'eau, puis effacée avec la profondeur
                float depth = max(0.0, _WaterLevel - input.positionWS.y);
                half visible = exp(-depth * _Absorption);
                color = lerp(_WaterColor.rgb * sun.color, color, visible);
                alpha *= visible;

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
