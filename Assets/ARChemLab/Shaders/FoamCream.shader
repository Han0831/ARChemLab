// Cartoon foam: smooth as whipped cream, two soft steps of light, a tinted shade and a bright edge.
// Vertex colour: the colouring (linear), and in alpha how open the place is to the light.
Shader "AR ChemLab/Foam Cream"
{
    Properties
    {
        _Shade ("Shade tint", Color) = (0.5, 0.7, 0.93, 1)
        _Gloss ("Highlight", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }
        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _Shade;
                half _Gloss;
            CBUFFER_END
            struct A { float4 p : POSITION; float3 n : NORMAL; half4 c : COLOR; };
            struct V { float4 p : SV_POSITION; float3 w : TEXCOORD0; float3 n : TEXCOORD1; float3 l : TEXCOORD2; half4 c : TEXCOORD3; };
            V Vert(A v)
            {
                V o;
                o.w = TransformObjectToWorld(v.p.xyz);
                o.p = TransformWorldToHClip(o.w);
                o.n = TransformObjectToWorldNormal(v.n);
                o.l = TransformObjectToWorldDir(float3(-0.5, 0.78, -0.38));
                o.c = v.c;
                return o;
            }
            half4 Frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), l = normalize(i.l), e = normalize(GetWorldSpaceViewDir(i.w));
                half open = saturate(i.c.a);
                half d = dot(n, l) * 0.5 + 0.5;
                // Light, half light and shade, with soft borders between them.
                half light = smoothstep(0.34, 0.5, d) * 0.55 + smoothstep(0.64, 0.82, d) * 0.45;
                light *= smoothstep(0.1, 0.75, open);
                half3 shade = i.c.rgb * lerp(_Shade.rgb, 1, 0.12) * lerp(0.72, 1, open);
                half3 colour = lerp(shade, i.c.rgb, light);
                half edge = pow(1 - saturate(dot(n, e)), 3) * open;
                colour += edge * 0.16 * (0.4 + 0.6 * n.y);
                half spot = smoothstep(0.955, 0.985, dot(n, normalize(l + e)));
                colour = lerp(colour, 1, spot * _Gloss * open);
                return half4(colour, 1);
            }
            ENDHLSL
        }
    }
}
