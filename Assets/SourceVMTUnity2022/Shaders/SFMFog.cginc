// Shared SFM fog for shaders that draw AFTER the SFMStyle/DepthFog quad (translucent / additive
// Source materials). The values are published as globals by the SfmFogLink component, which copies
// them from the scene's SFM Fog material, so transparent surfaces fade into the same fog as the
// solid geometry behind them. With no SfmFogLink in the scene every value is 0 and this is a no-op.
#ifndef SFM_FOG_INCLUDED
#define SFM_FOG_INCLUDED

float4 _SFMFogColor;    // rgb = fog colour, a = colour alpha
float4 _SFMFogLinear;   // x = start, y = end, z = max density, w = 1 while a fog link is active (2 = SFM curve)
float4 _SFMFogHeight;   // x = height density, y = base height, z = falloff
float4 _SFMFogSunDir;   // xyz = light travel direction, w = glow tightness
float4 _SFMFogSunColor; // rgb = glow colour * intensity, a = fog strength

// rgb = fog colour toward this point, a = how much of the surface the fog hides (0..1)
half4 SFMFogAt(float3 worldPos)
{
    if (_SFMFogLinear.w < 0.5)
        return half4(0.0, 0.0, 0.0, 0.0);

    float3 ray = worldPos - _WorldSpaceCameraPos;
    float rayLength = max(length(ray), 1e-4);
    float3 dir = ray / rayLength;

    // exponential height fog, integrated along the ray (same maths as SFM_DepthFog.shader)
    float base = _SFMFogHeight.x * exp(clamp(-_SFMFogHeight.z * (_WorldSpaceCameraPos.y - _SFMFogHeight.y), -20.0, 20.0));
    float k = clamp(_SFMFogHeight.z * dir.y * rayLength, -30.0, 30.0);
    float opticalDepth = abs(k) < 1e-3 ? base * rayLength : base * rayLength * (1.0 - exp(-k)) / k;

    // Source-style linear fog
    float lin;
    if (_SFMFogLinear.w > 1.5)
    {
        float viewDepth = -mul(UNITY_MATRIX_V, float4(worldPos, 1.0)).z;
        lin = min(saturate((viewDepth - _SFMFogLinear.x) / max(_SFMFogLinear.y - _SFMFogLinear.x, 0.01)), _SFMFogLinear.z);
        lin *= lin;
    }
    else lin = saturate((rayLength - _SFMFogLinear.x) / max(_SFMFogLinear.y - _SFMFogLinear.x, 0.01)) * _SFMFogLinear.z;

    float amount = 1.0 - exp(-opticalDepth) * (1.0 - lin);
    float3 sunDir = normalize(-_SFMFogSunDir.xyz + float3(0.0, 1e-5, 0.0));
    float sun = pow(saturate(dot(dir, sunDir)), max(_SFMFogSunDir.w, 1.0));
    half3 fogColor = _SFMFogColor.rgb + _SFMFogSunColor.rgb * sun;
    return half4(fogColor, saturate(amount * _SFMFogSunColor.a) * _SFMFogColor.a);
}

#endif
