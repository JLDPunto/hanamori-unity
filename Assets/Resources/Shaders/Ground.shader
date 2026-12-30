Shader "Hanamori/Ground"
{
    Properties
    {

    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Assets/Shaders/Hanamori.hlsl"
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 c : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                o.wp = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(v.normal);
                o.c = v.color;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                // colour: r = path, g = rock, b = sand, a = grass tone
                float3 wp = MapPos(i.wp);
                float3 n = normalize(i.n);
                float3 a = NOISE(wp.xz * 0.018).rgb;
                float3 b = NOISE(wp.xz * 0.11).rgb;
                float tone = i.c.a + (a.r - 0.5) * 0.9;
                float3 c = lerp(float3(0.30, 0.61, 0.33), float3(0.44, 0.74, 0.31), smoothstep(0.25, 0.5, tone));
                c = lerp(c, float3(0.60, 0.84, 0.36), smoothstep(0.55, 0.8, tone));
                c *= 0.93 + 0.14 * smoothstep(0.45, 0.55, b.g);
                float3 path = float3(0.87, 0.75, 0.56) * (0.95 + 0.075 * smoothstep(0.42, 0.62, b.g));
                float rn = NOISE(float2(wp.x + wp.z, wp.y * 1.6) * 0.012).r * 0.7 + NOISE(float2(wp.x - wp.z, wp.y * 3.0) * 0.03).r * 0.3;
                float3 rock = lerp(float3(0.56, 0.60, 0.72), float3(0.74, 0.76, 0.82), smoothstep(0.44, 0.50, rn));
                rock = lerp(rock, float3(0.86, 0.87, 0.90), smoothstep(0.58, 0.62, rn));
                rock = lerp(rock, float3(0.50, 0.70, 0.46), smoothstep(0.55, 0.62, a.r) * smoothstep(0.35, 0.6, n.y) * 0.8);
                float e = (b.r - 0.5) * 0.7;
                c = lerp(c, float3(0.95, 0.88, 0.70), smoothstep(0.4, 0.55, i.c.b + e * 0.5));
                c = lerp(c, path, smoothstep(0.42, 0.56, i.c.r + e));
                c = lerp(c, rock, smoothstep(0.42, 0.52, i.c.g + e * 0.6));
                float l = smoothstep(0.05, 0.35, dot(n, SUN_DIR)) * SunShadow(i.wp);
                return half4(Lit(c, 0.0, l, i.wp), 1);
            }
            ENDHLSL
        }
    }
}
