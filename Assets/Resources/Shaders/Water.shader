Shader "Hanamori/Water"
{
    Properties
    {
        [NoScaleOffset] _SkyTex ("Sky", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/Shaders/Hanamori.hlsl"
            TEXTURE2D(_SkyTex); SAMPLER(sampler_SkyTex);
            struct A { float4 vertex : POSITION; float4 color : COLOR; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float d : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                o.wp = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.d = v.color.r;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float t = _Time.y, d = i.d;
                float2 u = MapPos(i.wp).xz * 0.05;
                float n1 = NOISE(u + float2(t * 0.012, t * 0.008)).r;
                float cell = NOISE(u * 1.9 + n1 * 0.18 + float2(-t * 0.01, t * 0.013)).b;
                float cell2 = NOISE(u * 1.3 - n1 * 0.2 + float2(t * 0.014, -t * 0.006)).b;
                float3 c = lerp(float3(0.55, 0.92, 0.88), float3(0.18, 0.62, 0.86), smoothstep(0.05, 0.55, d));
                c = lerp(c, float3(0.12, 0.42, 0.78), smoothstep(0.5, 1.0, d));
                float3 v = MapPos(ViewDir(i.wp));
                float3 r = reflect(-v, normalize(float3((n1 - 0.5) * 0.16, 1.0, (cell - 0.5) * 0.02)));
                float2 suv = float2(atan2(r.x, -r.z) / 6.2831853 + 0.5, 1.0 - acos(clamp(r.y, -1.0, 1.0)) / 3.14159265);
                float3 sky = SAMPLE_TEXTURE2D_LOD(_SkyTex, sampler_SkyTex, suv, 1).rgb;
                float fr = pow(1.0 - saturate(v.y), 2.5);
                c = lerp(c, sky, 0.15 + fr * 0.6);
                c += smoothstep(0.55, 0.75, cell * cell2 * 1.6) * 0.35;
                float foam = 1.0 - smoothstep(0.12, 0.17, d + (n1 - 0.5) * 0.12 + sin(t * 0.9 + d * 30.0) * 0.015);
                c = lerp(c, 1.0, foam * 0.85);
                float a = clamp(0.55 + d * 0.9 + foam, 0.0, 0.96) * smoothstep(0.0, 0.03, d);
                return half4(WithFog(c, i.wp), a);
            }
            ENDHLSL
        }
    }
}
