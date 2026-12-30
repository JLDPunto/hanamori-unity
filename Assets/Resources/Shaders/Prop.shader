Shader "Hanamori/Prop"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Sheen ("Sheen", Float) = 0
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
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Assets/Shaders/Hanamori.hlsl"
            // Shared look for buildings, weapons, armour and rocks: flat vertex colours, two-tone light.
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint; float _Sheen;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float4 c : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                o.wp = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(v.normal);
                o.c = v.color;
                return o;
            }
            half4 frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float3 n = normalize(i.n) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 c = i.c.rgb * _Tint.rgb;
                float glow = 1.0 - i.c.a;
                float3 vn = TransformWorldToViewDir(n);
                float f = 1.0 - saturate(dot(n, ViewDir(i.wp)));
                c += _Sheen * (f * f * f * 0.4 + smoothstep(0.55, 0.6, frac(vn.y * 0.7 + vn.x * 0.6 + 0.2)) * 0.13);
                float l = smoothstep(-0.04, 0.10, dot(n, SUN_DIR)) * SunShadow(i.wp);
                return half4(Lit(c * (1.0 - glow), c * glow * 1.08, l, i.wp), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual ColorMask 0 Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "Assets/Shaders/Hanamori.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint; float _Sheen;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION;  };
            V vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.vertex.xyz); o.pos = ShadowClip(wp, TransformObjectToWorldNormal(v.normal));
                return o;
            }
            half4 frag(V i) : SV_Target { return 0; }
            ENDHLSL
        }
    }
}
