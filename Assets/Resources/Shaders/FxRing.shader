Shader "Hanamori/FxRing"
{
    Properties
    {
        _Color ("Colour", Color) = (1,0.3,0.25,1)
        _Fill ("Fill", Range(0,1)) = 0
        _Alpha ("Alpha", Float) = 1
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Name "Forward"
            Tags { "LightMode"="UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Assets/Shaders/Hanamori.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Color; float _Fill; float _Alpha;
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
                float r = length(i.uv - 0.5) * 2.0;
                float rim = smoothstep(0.90, 0.94, r) * (1.0 - smoothstep(0.98, 1.0, r));
                float inner = (1.0 - smoothstep(_Fill - 0.04, _Fill, r)) * 0.45 + 0.13 * step(r, 0.97);
                return half4(_Color.rgb, saturate(rim + inner) * _Color.a * _Alpha * step(r, 1.0));
            }
            ENDHLSL
        }
    }
}
