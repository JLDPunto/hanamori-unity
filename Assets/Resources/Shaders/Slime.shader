Shader "Hanamori/Slime"
{
    Properties
    {
        _Color ("Colour", Color) = (0.5,0.9,0.55,1)
        _Flash ("Flash", Float) = 0
        _Chill ("Chill", Float) = 0
        _Squash ("Squash", Float) = 0
        _Seed ("Seed", Float) = 0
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
            #include "Assets/Shaders/Hanamori.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Flash; float _Chill; float _Squash; float _Seed;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                float w = sin(_Time.y * 4.0 + _Seed + v.vertex.y * 4.0) * 0.03;
                float3 p = v.vertex.xyz;
                p.xz *= 1.0 + w + _Squash * 0.45 * (1.0 - p.y);
                p.y *= 1.0 - _Squash * 0.4 - w;
                o.wp = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(v.normal);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float3 n = normalize(i.n), v = ViewDir(i.wp);
                float l = dot(n, SUN_DIR);
                float3 base = lerp(_Color.rgb, float3(0.75, 0.93, 1.0), _Chill * 0.6);
                float3 c = lerp(base * float3(0.62, 0.70, 0.86), base, smoothstep(-0.05, 0.05, l));
                c = lerp(c, min(base * 1.18 + 0.12, 1.0), smoothstep(0.55, 0.6, l));
                c += pow(1.0 - saturate(dot(n, v)), 2.5) * 0.35;
                c = lerp(c, 1.0, smoothstep(0.955, 0.965, dot(n, normalize(SUN_DIR + v * 0.7))));
                return half4(WithFog(lerp(c, 1.0, _Flash), i.wp), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Back
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/Shaders/Hanamori.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Flash; float _Chill; float _Squash; float _Seed;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION;  };
            V vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float w = sin(_Time.y * 4.0 + _Seed + v.vertex.y * 4.0) * 0.03;
                float3 p = v.vertex.xyz;
                p.xz *= 1.0 + w + _Squash * 0.45 * (1.0 - p.y);
                p.y *= 1.0 - _Squash * 0.4 - w;
                o.pos = ShadowClip(TransformObjectToWorld(p), TransformObjectToWorldNormal(v.normal));
                return o;
            }
            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
