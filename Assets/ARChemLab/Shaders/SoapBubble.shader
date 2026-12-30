// A cartoon soap bubble: clear in the middle, a bright ring and one round glint.
Shader "AR ChemLab/Soap Bubble"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; float3 n : NORMAL; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; };
            V Vert(A v) { V o; o.w = TransformObjectToWorld(v.p.xyz); o.p = TransformWorldToHClip(o.w); o.n = TransformObjectToWorldNormal(v.n); return o; }
            half4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), e = normalize(GetWorldSpaceViewDir(i.w));
                float3 s = TransformWorldToViewDir(n);
                half ring = smoothstep(0.62, 0.28, dot(n, e));
                half glint = smoothstep(0.24, 0.17, length(s.xy - float2(-0.36, 0.42)));
                half3 colour = lerp(half3(0.42, 0.78, 0.98), 1, max(glint, ring * 0.45));
                return half4(colour, max(max(ring * 0.85, glint), 0.16));
            }
            ENDHLSL
        }
    }
}
