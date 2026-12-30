Shader "Hanamori/Character"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Atlas", 2D) = "white" {}
        _FlashColor ("Flash colour", Color) = (1,0.95,0.9,1)
        _Tint ("Tint", Color) = (1,1,1,1)
        _Aura ("Aura", Color) = (0,0,0,0)
        _BaseTint ("Base", Color) = (1,1,1,1)
        _Flash ("Flash", Range(0,1)) = 0
        _Dissolve ("Dissolve", Range(0,1)) = 0
        _Kind ("Kind (below 0: from the mesh)", Float) = -1
        _OutlineWidth ("Outline", Float) = 0.0032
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
            #include "Assets/Shaders/Hanamori.hlsl"
            // Anime look for VRoid characters: two flat tones, warm rim light, hair shine.
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _FlashColor; float4 _Tint; float4 _Aura; float4 _BaseTint; float _Flash; float _Dissolve; float _Kind; float _OutlineWidth;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; float2 uv1 : TEXCOORD1; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float3 uv : TEXCOORD2; float3 shade : TEXCOORD3; };
            V vert(A v)
            {
                V o;
                o.wp = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(v.normal);
                bool own = _Kind >= 0.0; // a character from the player's own file
                float kind = own ? _Kind : v.uv1.x * 3.0;
                o.uv = float3(v.uv, kind);
                o.shade = own ? (kind < 0.5 ? float3(1.0, 0.90, 0.92) : float3(0.93, 0.89, 0.93)) : v.color.rgb;
                return o;
            }
            half4 frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy) * _BaseTint;
                clip(t.a - 0.45);
                if (_Dissolve > 0.0) clip(Hash(i.pos.xy * 0.5) - _Dissolve);
                float kind = i.uv.z;
                float3 n = normalize(i.n) * IS_FRONT_VFACE(face, 1.0, -1.0);
                float3 v = ViewDir(i.wp);
                float soft = kind < 0.5 ? 0.12 : 0.04;
                float lit = smoothstep(-0.12 - soft, -0.12 + soft, dot(n, SUN_DIR));
                float3 c = t.rgb * lerp(i.shade * _ShadeColor.rgb, _SunColor.rgb, lit);
                float edge = 1.0 - saturate(dot(n, v));
                if (kind > 2.5)
                {
                    c = t.rgb * lerp(0.94, 1.0, lit);
                }
                else
                {
                    c += edge * edge * edge * edge * lit * 0.35 * _SunColor.rgb * (0.25 + t.rgb);
                    if (kind > 1.5)
                    {
                        float s = dot(normalize(float3(n.x, n.y * 0.55, n.z)), normalize(v + SUN_DIR));
                        c += t.rgb * smoothstep(0.90, 0.97, s) * 0.45 * lit;
                    }
                }
                c = c * _Tint.rgb + _Aura.rgb * edge * edge * _Aura.a * 2.0;
                return half4(WithFog(lerp(c, _FlashColor.rgb, _Flash), i.wp), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "Outline"
            Tags { "LightMode"="SRPDefaultUnlit" }
            Cull Front
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/Shaders/Hanamori.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _FlashColor; float4 _Tint; float4 _Aura; float4 _BaseTint; float _Flash; float _Dissolve; float _Kind; float _OutlineWidth;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float2 uv : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                float3 wp = TransformObjectToWorld(v.vertex.xyz);
                float wide = _Kind >= 0.0 ? 1.0 : v.color.a;
                wp += TransformObjectToWorldNormal(v.normal) * _OutlineWidth * wide * clamp(distance(wp, _WorldSpaceCameraPos) * 0.32, 0.45, 2.4);
                o.wp = wp;
                o.pos = TransformWorldToHClip(wp);
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv);
                clip(min(t.a - 0.5, 0.02 - _Dissolve));
                return half4(WithFog(lerp(float3(0.30, 0.16, 0.22), t.rgb * 0.35, 0.55), i.wp), 1);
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
            #include "Assets/Shaders/Hanamori.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _FlashColor; float4 _Tint; float4 _Aura; float4 _BaseTint; float _Flash; float _Dissolve; float _Kind; float _OutlineWidth;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct V { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v)
            {
                V o = (V)0;
                UNITY_SETUP_INSTANCE_ID(v);
                float3 wp = TransformObjectToWorld(v.vertex.xyz); o.pos = ShadowClip(wp, TransformObjectToWorldNormal(v.normal)); o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target { clip(SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv).a - 0.45); if (_Dissolve > 0.0) clip(Hash(i.pos.xy * 0.5) - _Dissolve); return 0; }
            ENDHLSL
        }
    }
}
