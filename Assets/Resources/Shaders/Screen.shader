Shader "Hanamori/Screen"
{
    // shapes, pictures and letters on the screen. uv.z: 0 plain colour, 1 picture, 2 letters; uv.w: extra width of a letter
    Properties
    {
        [NoScaleOffset] _MainTex ("Picture", 2D) = "white" {}
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest Always
            Cull Off
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_TexelSize;

            struct A { float4 vertex : POSITION; float4 color : COLOR; float4 uv : TEXCOORD0; };
            struct V { float4 pos : SV_POSITION; float4 c : TEXCOORD0; float4 uv : TEXCOORD1; };

            V vert(A v)
            {
                V o;
                o.pos = TransformObjectToHClip(v.vertex.xyz);
                o.c = v.color;
                o.uv = v.uv;
                return o;
            }

            half4 frag(V i) : SV_Target
            {
                float4 t = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv.xy);
                // how many pixels of the letter picture one pixel of the screen covers
                float2 d = fwidth(i.uv.xy) * _MainTex_TexelSize.zw;
                float per = max(0.0001, max(d.x, d.y));
                float ink = saturate(((t.a - 0.5) * 16.0 + i.uv.w) / per + 0.5);
                float4 c = i.c;
                if (i.uv.z > 1.5) c.a *= ink;
                else if (i.uv.z > 0.5) c *= t;
                return c;
            }
            ENDHLSL
        }
    }
}
