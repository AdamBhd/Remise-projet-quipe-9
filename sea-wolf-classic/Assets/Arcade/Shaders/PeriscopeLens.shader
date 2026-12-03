// Lunette de la vue du périscope (voir PeriscopeLens), dessinée par-dessus tout le reste. Couleur : un noir qui
// s'éclaircit près de l'image (lueur de l'écran) ; le cadre reçoit la même couleur aux deux, d'où un noir uni.
// L'alpha vient des couleurs de sommets (fenêtre transparente du cadre). Le fond, dessiné avec _StencilComp = NotEqual,
// recouvre tout sauf l'écran LCD (marqué dans le stencil par Arcade/LCD Screen) : même décor autour de tous les jeux.
Shader "Arcade/Periscope Lens"
{
    Properties
    {
        _BaseColor ("Noir loin de l'écran", Color) = (0.035, 0.037, 0.045, 1)
        _GlowColor ("Lueur au bord de l'écran", Color) = (0.17, 0.18, 0.21, 1)
        _GlowFalloff ("Portée de la lueur (m)", Float) = 1.2
        _Darken ("Assombrissement (fondu au noir)", Range(0, 1)) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _StencilComp ("Test du stencil", Float) = 8
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Transparent"
            "Queue" = "Overlay"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "Lens"
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off

            Stencil
            {
                Ref 64
                ReadMask 64
                Comp [_StencilComp]
            }

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex LensVertex
            #pragma fragment LensFragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _GlowColor;
                float _GlowFalloff;
                half _Darken;
                float _StencilComp;
                float4 _ScreenCenter;
                float4 _ScreenRight;
                float4 _ScreenUp;
                float4 _ScreenHalfSize;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half4 color : COLOR;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings LensVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.color = input.color;
                return output;
            }

            half4 LensFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                // Point du plan de l'écran vu à travers ce pixel, puis distance au bord de l'image
                float3 ray = input.positionWS - _WorldSpaceCameraPos;
                float3 normal = cross(_ScreenRight.xyz, _ScreenUp.xyz);
                float facing = dot(ray, normal);
                float t = abs(facing) > 1e-5 ? dot(_ScreenCenter.xyz - _WorldSpaceCameraPos, normal) / facing : -1.0;

                half glow = 0;
                if (t > 0)
                {
                    float3 offset = _WorldSpaceCameraPos + ray * t - _ScreenCenter.xyz;
                    float2 local = float2(dot(offset, _ScreenRight.xyz), dot(offset, _ScreenUp.xyz));
                    float distance = length(max(abs(local) - _ScreenHalfSize.xy, 0.0));
                    glow = exp(-distance / max(_GlowFalloff, 0.01));
                }

                half3 color = lerp(_BaseColor.rgb, _GlowColor.rgb, glow) * (1 - _Darken);
                return half4(color, input.color.a);
            }
            ENDHLSL
        }
    }
}
