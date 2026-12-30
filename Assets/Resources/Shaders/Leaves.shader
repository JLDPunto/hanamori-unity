Shader "Hanamori/Leaves"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Leaf", 2D) = "white" {}
        _Lit ("Lit", Color) = (1,0.76,0.85,1)
        _Mid ("Middle", Color) = (0.96,0.58,0.72,1)
        _Dark ("Dark", Color) = (0.7,0.38,0.62,1)
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest" }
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
            // Fluffy foliage: every leaf card turns to the camera and is shaded as part of one round crown.
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _Lit; float4 _Mid; float4 _Dark;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                UNITY_SETUP_INSTANCE_ID(v);
                // vertex = middle of the card, uv1 = corner, colour = height in the crown and turn
                float3 c = TransformObjectToWorld(v.vertex.xyz);
                float s = length(UNITY_MATRIX_M._m00_m10_m20);
                float w = sin(_Time.y * 1.7 + c.x * 0.8 - c.z * 0.6) * 0.07 + sin(_Time.y * 3.1 + c.y * 2.0 + c.x) * 0.03;
                c += float3(w, w * 0.4, -w * 0.6);
                float a = v.color.g * 6.2831853 + w * 1.5;
                float2 q = float2(cos(a) * v.uv1.x - sin(a) * v.uv1.y, sin(a) * v.uv1.x + cos(a) * v.uv1.y) * s;
                float3 wp = c + UNITY_MATRIX_V[0].xyz * q.x + UNITY_MATRIX_V[1].xyz * q.y;
                o.wp = wp;
                o.pos = TransformWorldToHClip(wp);
                o.n = TransformObjectToWorldDir(v.normal);
                o.uv = float3(v.uv, v.color.r);
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                clip(t.a - 0.45);
                // thin out leaves that would hide the hero or fill the screen
                float3 cam = _WorldSpaceCameraPos;
                float3 ray = _HeroPos.xyz + float3(0.0, 1.0, 0.0) - cam;
                float len = length(ray);
                float k = saturate(dot(i.wp - cam, ray) / (len * len));
                float close = min(distance(i.wp, cam) - 1.5, (distance(i.wp, cam + ray * k) - 1.0) * 1.6 + step(0.98, k) * 9.0);
                if (len < 14.0 && close < 2.0)
                {
                    float2 g = floor(fmod(i.pos.xy, 4.0));
                    float h = fmod(g.x * 5.0 + g.y * 7.0 + g.x * g.y * 3.0, 16.0) / 16.0;
                    clip(close * 0.5 - h - 0.12);
                }
                float d = dot(normalize(i.n), SUN_DIR) * 0.55 + (i.uv.z - 0.5) * 0.7 + (t.r - 0.78) * 1.3;
                float3 c = lerp(_Dark.rgb, _Mid.rgb, smoothstep(-0.28, -0.16, d));
                c = lerp(c, _Lit.rgb, smoothstep(0.16, 0.30, d));
                return half4(WithFog(c, i.wp), 1);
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
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _Lit; float4 _Mid; float4 _Dark;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 c = TransformObjectToWorld(v.vertex.xyz);
                float s = length(UNITY_MATRIX_M._m00_m10_m20);
                float w = sin(_Time.y * 1.7 + c.x * 0.8 - c.z * 0.6) * 0.07 + sin(_Time.y * 3.1 + c.y * 2.0 + c.x) * 0.03;
                c += float3(w, w * 0.4, -w * 0.6);
                float a = v.color.g * 6.2831853 + w * 1.5;
                float2 q = float2(cos(a) * v.uv1.x - sin(a) * v.uv1.y, sin(a) * v.uv1.x + cos(a) * v.uv1.y) * s;
                float3 wp = c + UNITY_MATRIX_V[0].xyz * q.x + UNITY_MATRIX_V[1].xyz * q.y;
                o.pos = ShadowClip(wp, _LightDirection);
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - 0.45); return 0; }
            ENDHLSL
        }
    }
}
