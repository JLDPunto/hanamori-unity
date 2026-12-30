Shader "Hanamori/CharacterOverlay"
{
    Properties
    {
        [NoScaleOffset] _MainTex ("Atlas", 2D) = "white" {}
        _FlashColor ("Flash colour", Color) = (1,0.95,0.9,1)
        _Tint ("Tint", Color) = (1,1,1,1)
        _BaseTint ("Base", Color) = (1,1,1,1)
        _Flash ("Flash", Range(0,1)) = 0
        _Dissolve ("Dissolve", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-100" }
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
            // eyelashes, brows and blush: see-through layers on the face
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            CBUFFER_START(UnityPerMaterial)
            float4 _FlashColor; float4 _Tint; float4 _BaseTint; float _Flash; float _Dissolve;
            CBUFFER_END
            struct A { float4 vertex : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float3 wp : TEXCOORD0; float2 uv : TEXCOORD1; };
            V vert(A v)
            {
                V o;
                o.wp = TransformObjectToWorld(v.vertex.xyz);
                o.pos = TransformWorldToHClip(o.wp);
                o.uv = v.uv;
                return o;
            }
            half4 frag(V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * _BaseTint;
                return half4(WithFog(lerp(t.rgb * _Tint.rgb, _FlashColor.rgb, _Flash), i.wp), t.a * (1.0 - _Dissolve));
            }
            ENDHLSL
        }
    }
}
