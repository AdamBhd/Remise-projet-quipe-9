#ifndef ARCADE_OCCLUSION_LIT_FORWARD_PASS_INCLUDED
#define ARCADE_OCCLUSION_LIT_FORWARD_PASS_INCLUDED

// Passe ForwardLit d'URP inchangée, suivie de l'occlusion par le monde réel
#include "Packages/com.unity.render-pipelines.universal/Shaders/LitForwardPass.hlsl"
#include "ArcadeEnvironmentOcclusion.hlsl"

void OcclusionLitPassFragment(
    Varyings input
    , out half4 outColor : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    LitPassFragment(input
        , outColor
#ifdef _WRITE_RENDERING_LAYERS
        , outRenderingLayers
#endif
    );

    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    outColor *= ArcadeEnvironmentOcclusion(input.positionWS);
}

#endif
