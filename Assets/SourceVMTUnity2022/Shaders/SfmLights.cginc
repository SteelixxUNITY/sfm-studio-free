#ifndef SFM_LIGHTS_INCLUDED
#define SFM_LIGHTS_INCLUDED
// Source Filmmaker session lights (DmeProjectedLight) in Unity's forward-add pass.
// Unity's own spot falloff is much softer near the lamp and ends differently, so an imported SFM light
// carries a SourceSfmLight component that publishes its real numbers here. Formula taken from SFM's
// compiled flashlight / skin shaders:
//   saturate(constant + linear / d + quadratic / d^2) * saturate((farZ - d) / (0.4 * farZ)) * saturate(N.L)
// Without the component (e.g. stripped by VRChat) nothing matches and Unity's normal falloff is used.
#define SFM_MAX_LIGHTS 64
float _SfmLightCount;                       // 0 when no SFM light is in the scene
float4 _SfmLightPos[SFM_MAX_LIGHTS];        // xyz world position, w = factor already baked into Light.intensity
float4 _SfmLightDir[SFM_MAX_LIGHTS];        // xyz world forward,  w = farZ falloff distance (metres)
float4 _SfmLightAtten[SFM_MAX_LIGHTS];      // x constant, y linear, z quadratic (metres), w coloured gobo slice + 1 (0 = none)

// Unity's light cookies are brightness only. The colour of a coloured SFM gobo comes from this array.
#if defined(UNITY_SEPARATE_TEXTURE_SAMPLER)
Texture2DArray _SfmGobos;
#define SFM_GOBO_TINT(index, uv, samp) (_SfmLightAtten[index].w > 0.5 ? _SfmGobos.SampleLevel(samp, float3(uv, _SfmLightAtten[index].w - 1.0), 0).rgb : float3(1.0, 1.0, 1.0))
#else
#define SFM_GOBO_TINT(index, uv, samp) float3(1.0, 1.0, 1.0)
#endif

// Index of the SFM light this pass is drawing, or -1.
int SfmFindLight(float3 lightPos, float3 lightDir)
{
    int count = min((int)(_SfmLightCount + 0.5), SFM_MAX_LIGHTS);
    int found = -1;
    [loop] for (int i = 0; i < count; i++)
    {
        float3 d = _SfmLightPos[i].xyz - lightPos;
        if (found < 0 && dot(d, d) < 1e-5 && dot(_SfmLightDir[i].xyz, lightDir) > 0.9999)
            found = i;
    }
    return found;
}

float SfmFalloff(int index, float dist)
{
    float4 a = _SfmLightAtten[index];
    float farZ = max(_SfmLightDir[index].w, 1e-4);
    dist = max(dist, 1e-4);
    return saturate(a.x + a.y / dist + a.z / (dist * dist)) * saturate((farZ - dist) / (0.4 * farZ));
}
#endif
