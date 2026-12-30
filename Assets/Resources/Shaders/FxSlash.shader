Shader "Hanamori/FxSlash"
{
    Properties
    {
        _Color ("Colour", Color) = (0.7,0.85,1,1)
        _T ("Time", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha One
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/Shaders/Hanamori.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _T;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float4 color : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float2 uv : TEXCOORD1; float4 c : TEXCOORD2; };
            V vert(A v)
            {
                V o;
                o.wp = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.uv = v.uv;
                o.c = v.color;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                // uv.x along the sweep, uv.y from the inner to the outer edge
                float head = _T * 1.7;
                float a = smoothstep(head - 0.95, head - 0.1, i.uv.x) * step(i.uv.x, head);
                float edge = smoothstep(0.0, 0.85, i.uv.y) * (1.0 - smoothstep(0.93, 1.0, i.uv.y));
                float streak = 0.6 + 0.4 * sin(i.uv.y * 40.0 + i.uv.x * 3.0);
                float k = a * edge * streak * (1.0 - smoothstep(0.7, 1.0, _T));
                return half4(lerp(_Color.rgb, 1.0, smoothstep(0.6, 0.95, i.uv.y) * 0.8), k * _Color.a);
            }
            ENDHLSL
        }
    }
}
