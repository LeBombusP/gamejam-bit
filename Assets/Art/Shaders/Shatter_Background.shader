Shader "FullScreen/Shatter/Background"
{
    HLSLINCLUDE
    #pragma vertex Vert
    #pragma target 4.5
    #pragma only_renderers d3d11 playstation xboxone xboxseries vulkan metal switch

    #include "Packages/com.unity.render-pipelines.high-definition/Runtime/RenderPipeline/RenderPass/CustomPass/CustomPassCommon.hlsl"

    float4 _SH_BackdropColor;
    float _SH_Fade, _SH_ScreenShards, _SH_Seed;

    float4 ScreenShards(float2 position)
    {
        float2 uv = position * _ScreenSize.zw;
        float2 gridSize = float2(_ScreenSize.x * _ScreenSize.w, 1.0) * 18.0;
        float2 gridPosition = uv * gridSize;
        float2 cell = floor(gridPosition);
        float2 local = frac(gridPosition);
        float triangleSide = step(1.0, local.x + local.y);
        float seed = frac(sin(dot(cell, float2(12.9898, 78.233)) + triangleSide * 47.1 + _SH_Seed) * 43758.5453);
        float progress = saturate((_SH_Fade - seed * 0.45) / 0.55);
        float2 center = lerp(1.0 / 3.0, 2.0 / 3.0, triangleSide);
        float2 direction;
        sincos(seed * 6.2831853, direction.y, direction.x);
        float2 source = center + (local - center - direction * progress * 0.7) / max(1.0 - progress, 0.001);
        float2 sourceUv = (cell + source) / gridSize;
        if (any(source < 0.0) || any(source > 1.0) || any(sourceUv >= 1.0) || step(1.0, source.x + source.y) != triangleSide)
            return float4(_SH_BackdropColor.rgb, 1.0);

        float3 color = CustomPassSampleCustomColor(sourceUv).rgb;
        return float4(lerp(color, _SH_BackdropColor.rgb, progress), 1.0);
    }

    float4 FullScreenPass(Varyings varyings) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(varyings);
        if (_SH_ScreenShards > 0.5 && _SH_Fade > 0.0 && _SH_Fade < 1.0)
            return ScreenShards(varyings.positionCS.xy);
        return float4(_SH_BackdropColor.rgb, _SH_Fade);
    }
    float4 CopyScenePass(Varyings varyings) : SV_Target
    {
        UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(varyings);
        float2 uv = varyings.positionCS.xy * _ScreenSize.zw;
        return float4(CustomPassSampleCameraColor(uv, 0), 1);
    }
    ENDHLSL

    SubShader
    {
        Pass
        {
            Name "Shatter Background"
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            Cull Off

            HLSLPROGRAM
                #pragma fragment FullScreenPass
            ENDHLSL
        }

        Pass
        {
            Name "Copy Scene"
            ZWrite Off
            ZTest Always
            Blend Off
            Cull Off

            HLSLPROGRAM
                #pragma fragment CopyScenePass
            ENDHLSL
        }
    }
    Fallback Off
}
