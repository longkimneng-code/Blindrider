Shader "Hidden/BlindRide/DriverContours"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        Pass
        {
            ZTest Always ZWrite Off Cull Off

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float EyeDepth(float2 uv)
            {
                float raw = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).r;
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 stepUV = _BlitTexture_TexelSize.xy * max(2.0, _BlitTexture_TexelSize.w * 0.007);
                float center = EyeDepth(uv);
                float farthest = max(max(EyeDepth(uv + float2(stepUV.x, 0)), EyeDepth(uv - float2(stepUV.x, 0))),
                                     max(EyeDepth(uv + float2(0, stepUV.y)), EyeDepth(uv - float2(0, stepUV.y))));
                // Keep the near side of silhouettes. Distant curbs shouldn't draw a route.
                float edge = smoothstep(0.14, 0.75, (farthest - center) / max(center, 0.1));
                float nearFade = 1.0 - smoothstep(2.5, 10.0, center);
                float glow = edge * nearFade * 0.52;
                return half4(glow, glow, glow, 1);
            }
            ENDHLSL
        }
    }
}
