// VMT material proxies (Sine, LinearRamp, TextureTransform, noise...) played back from a small table the importer made:
// time runs across, one setting per row (see SourceVmtMotion.cs). No script needed, so it also works in VRChat.
#ifndef SOURCE_PROXIES_INCLUDED
#define SOURCE_PROXIES_INCLUDED

#if defined(UNITY_SEPARATE_TEXTURE_SAMPLER)
Texture2D<float4> _ProxyTex;
#define SOURCE_PROXY_LOAD(tableX, tableY) _ProxyTex.Load(int3(tableX, tableY, 0))
#else
sampler2D _ProxyTex;
#define SOURCE_PROXY_LOAD(tableX, tableY) tex2Dlod(_ProxyTex, float4(((tableX) + 0.5) * _ProxyTex_TexelSize.x, ((tableY) + 0.5) * _ProxyTex_TexelSize.y, 0, 0))
#endif
float4 _ProxyTex_TexelSize;
float _ProxyOn, _ProxyPeriod, _ProxySpeed;
float4 _ProxyUseA; // base, normal, detail and second texture transform
float4 _ProxyUseB; // colour + alpha, colour 2 + detail blend, self-illum tint, reflection tint + phong boost
float4 _ProxyUseC; // emissive tint + strength, frames, refract tint + amount

void SourceProxyColumns(out float a, out float b, out float blend)
{
    float width = max(_ProxyTex_TexelSize.z, 1.0);
    float at = frac(_Time.y * _ProxySpeed / max(_ProxyPeriod, 1e-3)) * width;
    a = min(floor(at), width - 1.0);
    b = a + 1.0 < width ? a + 1.0 : 0.0;
    blend = saturate(at - a);
}

float4 SourceProxyRow(float row)
{
    float a, b, blend;
    SourceProxyColumns(a, b, blend);
    return lerp(SOURCE_PROXY_LOAD(a, row), SOURCE_PROXY_LOAD(b, row), blend);
}

// Frame numbers jump, they do not blend.
float4 SourceProxyFrames()
{
    float a, b, blend;
    SourceProxyColumns(a, b, blend);
    return SOURCE_PROXY_LOAD(a, 13);
}

// A mesh UV through the animated texture transform saved in rows row and row + 1. Offsets wrap around: take the short way.
float2 SourceProxyUv(float2 uv, float row)
{
    float a, b, blend;
    SourceProxyColumns(a, b, blend);
    float3 u0 = SOURCE_PROXY_LOAD(a, row).xyz, u1 = SOURCE_PROXY_LOAD(b, row).xyz, v0 = SOURCE_PROXY_LOAD(a, row + 1.0).xyz, v1 = SOURCE_PROXY_LOAD(b, row + 1.0).xyz;
    u1.z -= round(u1.z - u0.z);
    v1.z -= round(v1.z - v0.z);
    float3 p = float3(uv, 1.0);
    return float2(dot(lerp(u0, u1, blend), p), dot(lerp(v0, v1, blend), p));
}
#endif
