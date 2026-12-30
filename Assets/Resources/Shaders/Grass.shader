Shader "Hanamori/Grass"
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
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Assets/Shaders/Hanamori.hlsl"
            TEXTURE2D(_SplatTex); SAMPLER(sampler_SplatTex);
            struct A { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 c : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                const float far = 38.0;
                float3 w = TransformObjectToWorld(v.vertex.xyz);
                float3 root = UNITY_MATRIX_M._m03_m13_m23;
                float2 plan = MapPos(root).xz;
                float h = v.uv.y;
                float n = NOISE_LOD(plan * 0.013 + float2(_Time.y * 0.045, _Time.y * 0.02)).r;
                float gust = smoothstep(0.35, 0.75, n);
                w.xz += float2(0.8, -0.45) * h * h * (gust * 0.34 + sin(_Time.y * 2.6 + plan.x * 1.3 + plan.y) * 0.05);
                float2 d = w.xz - _HeroPos.xz;
                float push = (1.0 - smoothstep(0.25, 0.95, length(d))) * step(abs(root.y - _HeroPos.y), 1.2);
                w.xz += normalize(d + 0.001) * push * h * 0.35;
                w.y -= push * h * 0.22;
                float fade = 1.0 - smoothstep(far * 0.7, far, distance(root.xz, _WorldSpaceCameraPos.xz));
                w.y = lerp(root.y - 0.05, w.y, fade);
                o.wp = w;
                o.pos = TransformWorldToHClip(w);
                // the same tone as the ground it grows on
                float ground = SAMPLE_TEXTURE2D_LOD(_SplatTex, sampler_SplatTex, (root.xz + 129.0) / 258.0, 0).a;
                float tone = ground + (NOISE_LOD(plan * 0.018).r - 0.5) * 0.9;
                float3 c = lerp(float3(0.30, 0.61, 0.33), float3(0.44, 0.74, 0.31), smoothstep(0.25, 0.5, tone));
                c = lerp(c, float3(0.60, 0.84, 0.36), smoothstep(0.55, 0.8, tone));
                float3 tip = lerp(c * 1.25 + float3(0.04, 0.05, 0.0), float3(0.86, 0.95, 0.55), 0.28 + gust * 0.25);
                o.c = lerp(c * 0.92, tip, h * h);
                return o;
            }
            half4 frag(V i) : SV_Target { return half4(Lit(i.c, 0.0, 1.0, i.wp), 1); }
            ENDHLSL
        }
    }
}
