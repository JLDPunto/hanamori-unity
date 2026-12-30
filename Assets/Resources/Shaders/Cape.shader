Shader "Hanamori/Cape"
{
    Properties
    {
        _Tint ("Tint", Color) = (1,1,1,1)
        _Sway ("Sway", Float) = 1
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
            CBUFFER_START(UnityPerMaterial)
            float4 _Tint; float _Sway;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float3 normal : NORMAL; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float3 n : TEXCOORD1; float3 c : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                float t = v.uv.y, time = _Time.y;
                float w = sin(time * 3.1 + t * 4.0 + v.uv.x * 1.7) * 0.035 + sin(time * 5.3 + v.uv.x * 4.0 + t * 7.0) * 0.012;
                float3 p = v.vertex.xyz;
                p.z -= t * t * (0.05 + w * 2.2) * _Sway;
                p.x += t * sin(time * 2.0 + t * 3.0) * 0.012;
                o.wp = TransformObjectToWorld(p);
                o.pos = TransformWorldToHClip(o.wp);
                o.n = TransformObjectToWorldNormal(normalize(v.normal + float3(cos(v.uv.x * 9.0 + time * 2.5) * 0.45, 0, 0) * t));
                o.c = v.color.rgb;
                return o;
            }
            half4 frag(V i, FRONT_FACE_TYPE face : FRONT_FACE_SEMANTIC) : SV_Target
            {
                float l = smoothstep(-0.05, 0.05, dot(normalize(i.n) * IS_FRONT_VFACE(face, 1.0, -1.0), SUN_DIR));
                float3 c = i.c * _Tint.rgb * lerp(_ShadeColor.rgb * float3(0.72, 0.7, 0.82), 1.0, l);
                return half4(WithFog(c, i.wp), 1);
            }
            ENDHLSL
        }
    }
}
