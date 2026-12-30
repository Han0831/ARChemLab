// The soft shadow the foam lays on the table: vertex alpha says how dark.
Shader "AR ChemLab/Foam Shadow"
{
    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-50" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct A { float4 p : POSITION; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; half4 c : TEXCOORD0; };
            V Vert(A v) { V o; o.p = TransformObjectToHClip(v.p.xyz); o.c = v.c; return o; }
            half4 Frag(V i) : SV_Target { return half4(0.02, 0.012, 0.03, i.c.a); }
            ENDHLSL
        }
    }
}
