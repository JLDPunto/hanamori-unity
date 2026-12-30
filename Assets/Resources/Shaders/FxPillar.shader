Shader "Hanamori/FxPillar"
{
    Properties
    {
        _Color ("Colour", Color) = (1,0.85,0.5,1)
        _Alpha ("Alpha", Float) = 1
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
            float4 _Color; float _Alpha;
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
                float s = 0.55 + 0.45 * sin(i.uv.x * 50.0 + _Time.y * 6.0) * sin(i.uv.x * 21.0 - _Time.y * 4.0);
                return half4(_Color.rgb, pow(saturate(1.0 - i.uv.y), 1.6) * s * _Alpha * _Color.a);
            }
            ENDHLSL
        }
    }
}
