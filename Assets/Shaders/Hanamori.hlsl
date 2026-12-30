#ifndef HANAMORI_INCLUDED
#define HANAMORI_INCLUDED
// Shared by all shaders of the game. The project uses gamma colour space, so colours here are
// the ones you see on screen; light and fog are worked out in linear values.
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

float4 _SunDir;
float4 _SunColor;
float4 _ShadeColor;
float4 _HeroPos;

#define SUN_DIR _SunDir.xyz
static const float3 AMBIENT = float3(0.366, 0.418, 0.672);
static const float3 SUNLIGHT = float3(0.230, 0.195, 0.079);
static const float3 FOG = float3(0.507, 0.787, 0.933);

TEXTURE2D(_NoiseTex); SAMPLER(sampler_NoiseTex);
// the patterns were drawn for a map with south pointing down, so flip both the place and the picture
#define NOISE(uv) SAMPLE_TEXTURE2D(_NoiseTex, sampler_NoiseTex, float2((uv).x, -(uv).y))
#define NOISE_LOD(uv) SAMPLE_TEXTURE2D_LOD(_NoiseTex, sampler_NoiseTex, float2((uv).x, -(uv).y), 0)
float3 MapPos(float3 wp) { return float3(wp.x, wp.y, -wp.z); }

float FogAmount(float3 wp) { return smoothstep(45.0, 260.0, distance(wp, _WorldSpaceCameraPos)) * 0.72; }

float3 WithFog(float3 c, float3 wp)
{
    return FastLinearToSRGB(lerp(FastSRGBToLinear(c), FOG, FogAmount(wp)));
}

float SunShadow(float3 wp)
{
    float s = MainLightRealtimeShadow(TransformWorldToShadowCoord(wp));
    return lerp(s, 1.0, GetMainLightShadowFade(wp));
}

// Sky light and sun light are added after they are turned into screen colours, which keeps the bright, flat look.
float3 Lit(float3 albedo, float3 glow, float sun, float3 wp)
{
    float fog = FogAmount(wp);
    float3 a = FastSRGBToLinear(albedo);
    return FastLinearToSRGB(lerp(a * AMBIENT + FastSRGBToLinear(glow), FOG, fog)) + FastLinearToSRGB(a * SUNLIGHT * sun * (1.0 - fog));
}

float3 ViewDir(float3 wp) { return normalize(_WorldSpaceCameraPos - wp); }

float Hash(float2 p) { return frac(sin(dot(floor(p), float2(12.9898, 78.233))) * 43758.5453); }

float3 _LightDirection; // set by the pipeline while it draws shadows
float4 ShadowClip(float3 wp, float3 n)
{
    float4 p = TransformWorldToHClip(ApplyShadowBias(wp, n, _LightDirection));
#if UNITY_REVERSED_Z
    p.z = min(p.z, UNITY_NEAR_CLIP_VALUE);
#else
    p.z = max(p.z, UNITY_NEAR_CLIP_VALUE);
#endif
    return p;
}
#endif
