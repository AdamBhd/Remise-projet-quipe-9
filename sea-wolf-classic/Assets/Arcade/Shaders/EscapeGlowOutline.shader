// Contour lumineux de Sea Wolf Escape : coque gonflée le long des normales (inverted hull), vue de l'intérieur, en
// additif. Elle dessine un liseré qui brille au ras de la silhouette et s'estompe vers l'extérieur, pour repérer les
// obstacles du fond à travers l'eau sans les éclairer en entier. Pulsation douce ; avec _Flicker, le liseré
// grésille par plaques comme un arc électrique (anguille).
// À poser sur un maillage aux normales lissées (sinon la coque se déchire aux arêtes vives), en matériau
// supplémentaire ou sur un renderer enfant. Fondu dans le brouillard comme le reste du décor.
Shader "Arcade/Escape Glow Outline"
{
    Properties
    {
        [HDR] _GlowColor ("Couleur", Color) = (1.6, 0.75, 0.25, 1)
        _Width ("Épaisseur (m)", Float) = 0.14
        _Falloff ("Dégradé vers l'extérieur", Range(0.2, 6)) = 1.6
        _PulseSpeed ("Pulsation (Hz)", Float) = 0.8
        _PulseAmount ("Amplitude de la pulsation", Range(0, 1)) = 0.3
        _Flicker ("Grésillement électrique", Range(0, 1)) = 0
        _FlickerScale ("Taille des plaques de grésillement", Float) = 2.5
        _FlickerSpeed ("Vitesse du grésillement", Float) = 9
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
            Name "GlowOutline"
            Cull Front
            ZWrite Off
            ZTest LEqual
            Blend One One

            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex OutlineVertex
            #pragma fragment OutlineFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _GlowColor;
                float _Width;
                half _Falloff;
                half _PulseSpeed;
                half _PulseAmount;
                half _Flicker;
                float _FlickerScale;
                float _FlickerSpeed;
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

            Varyings OutlineVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                // Épaisseur en mètres, quelle que soit l'échelle de l'objet
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz) + normalWS * _Width;
                output.positionCS = TransformWorldToHClip(positionWS);
                output.positionWS = positionWS;
                output.normalWS = normalWS;
                output.positionOS = input.positionOS.xyz;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            float Hash(float3 p)
            {
                p = frac(p * 0.3183099 + 0.1);
                p *= 17.0;
                return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
            }

            float Noise(float3 p)
            {
                float3 i = floor(p);
                float3 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(lerp(Hash(i), Hash(i + float3(1, 0, 0)), f.x),
                                 lerp(Hash(i + float3(0, 1, 0)), Hash(i + float3(1, 1, 0)), f.x), f.y),
                            lerp(lerp(Hash(i + float3(0, 0, 1)), Hash(i + float3(1, 0, 1)), f.x),
                                 lerp(Hash(i + float3(0, 1, 1)), Hash(i + float3(1, 1, 1)), f.x), f.y), f.z);
            }

            half4 OutlineFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 viewDir = normalize(GetCameraPositionWS() - input.positionWS);
                // Faces arrière de la coque : la normale fuit l'observateur. Près de l'objet, elle lui tourne le dos
                // (fort) ; au bord extérieur du liseré, elle devient rasante (nul) : dégradé vers l'extérieur.
                half facing = saturate(-dot(normalize(input.normalWS), viewDir));
                half glow = pow(facing, _Falloff);

                half pulse = 1.0 - _PulseAmount * (0.5 + 0.5 * sin(_Time.y * _PulseSpeed * 6.2831853));

                // Grésillement : plaques de bruit qui s'allument et s'éteignent très vite
                float n = Noise(input.positionOS * _FlickerScale + float3(0, 0, _Time.y * _FlickerSpeed));
                float n2 = Noise(input.positionOS * _FlickerScale * 2.3 - float3(_Time.y * _FlickerSpeed * 1.7, 0, 0));
                half arcs = saturate((n * 0.6 + n2 * 0.4 - 0.42) * 4.0);
                half electric = lerp(1.0, 0.25 + 2.2 * arcs, _Flicker);

                half3 color = _GlowColor.rgb * glow * pulse * electric;
                // Additif : le brouillard l'éteint (fondu vers le noir, pas vers la couleur du brouillard)
                color = MixFogColor(color, half3(0, 0, 0), input.fogFactor);
                return half4(color, 1);
            }
            ENDHLSL
        }
    }
}
