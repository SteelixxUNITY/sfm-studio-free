#ifndef SOURCE_UNITY_PARTICLE_SHEET_INCLUDED
#define SOURCE_UNITY_PARTICLE_SHEET_INCLUDED

// Source sprite sheet lookup for Unity ParticleSystem shaders.
// _SheetLUT is 512 x (3 * sequences): per sequence, row 0 = current frame rect (uMin, vMin, uMax, vMax),
// row 1 = next frame rect, row 2 = (blend, frame count, clamp, 0). Baked by the PCF -> Unity converter.

sampler2D _SheetLUT;
float4 _SheetLUT_TexelSize;
float _SheetRows;
float _TextureRotation;

float4 SourceSheetTexel(float column, float row)
{
    return tex2Dlod(_SheetLUT, float4((column + 0.5) * _SheetLUT_TexelSize.x, (row + 0.5) * _SheetLUT_TexelSize.y, 0, 0));
}

// corner: particle quad UV (0..1). Returns (frameUV.xy, nextFrameUV.xy) and the frame blend.
float4 SourceSheetUV(float2 corner, float sequence, float rate, float rateMode, float agePercent, float invLifetime, out float blend)
{
    // $TextureRotation (Unity extra): turn upright textures sideways.
    float r = fmod(round(_TextureRotation), 4.0);
    if (r > 0.5 && r < 1.5) corner = float2(corner.y, 1.0 - corner.x);
    else if (r > 1.5 && r < 2.5) corner = 1.0 - corner;
    else if (r > 2.5) corner = float2(1.0 - corner.y, corner.x);

    blend = 0.0;
    if (_SheetRows < 0.5) return float4(corner, corner);

    float seq = fmod(max(0.0, floor(sequence)), _SheetRows);
    float4 info = SourceSheetTexel(0.0, seq * 3.0 + 2.0);
    float frames = max(1.0, info.y);
    float life = invLifetime > 1e-6 ? 1.0 / invLifetime : 0.0;
    float age = agePercent * life;
    // Same as C_OP_RenderSprites: rate * age, fit to lifetime, or rate as frames per second.
    float cycle = rateMode < 0.5 ? age * rate : (rateMode < 1.5 ? agePercent : age * rate / frames);

    float scaled = cycle * 512.0;
    float sample = scaled > 0.0 ? floor(scaled) : 0.0;
    sample = info.z > 0.5 ? min(sample, 511.0) : fmod(sample, 512.0);

    float4 rectA = SourceSheetTexel(sample, seq * 3.0);
    float4 rectB = SourceSheetTexel(sample, seq * 3.0 + 1.0);
    blend = SourceSheetTexel(sample, seq * 3.0 + 2.0).x;
    return float4(lerp(rectA.xy, rectA.zw, corner), lerp(rectB.xy, rectB.zw, corner));
}

#endif
