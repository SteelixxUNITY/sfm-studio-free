// Shared code for "Source/Baked Timeline Sprites" and "Source/Baked Timeline Rope".
//
// HOW IT WORKS (no scripts: works in plain Unity and on VRChat PC avatars)
// The PCF -> Unity converter runs the effect through the Source particle runtime (every emitter, initializer,
// operator, force, child system and control-point operator, at SFM's step rate) and records EVERY particle of a
// system: its birth time, its life and its state at every simulation step. The GPU replays exactly that.
//
//   _HeadTex (RGBAFloat), 2 texels per particle p (linear index 2p, 2p+1):
//       (birth seconds, life seconds, first data texel, sample count)
//       (age of the first sample, rope texture v, 0, 0)
//   _BakeTex (RGBAHalf/Float), per sample s of particle p, _Texels texels starting at first + s * _Texels:
//       k0 = position (frame space, metres; z is a fraction of the beam when _Stretch = 1) + radius (metres)
//       k1 = tint rgb (Source gamma 0-1) + alpha
//       k2 = (rotation radians, sheet cycle, sheet sequence, 0)
//       k3 = sprite trail vector head -> tail (metres)  or  particle normal (orientation_type 3)
//   Linear index i lives at texel (i mod width, i / width).
//
// The mesh is one triangle per particle (or per rope segment); uv.x = particle index. Its three corners give the
// frame of the effect: v0 = origin (control point), v1 = forward (+Z, or the end control point of a beam),
// v2 = up (+Y) at distance _UpLen. Two clocks:
//   _Clock 0: the mesh is a Unity ParticleSystem mesh particle (1 particle = the whole system); its age is the
//             effect time, so enabling the object replays the effect from the start (one-shot explosions).
//   _Clock 1: Unity time (looping systems, skinned beams between control points).
// _Loop > 0 replays a recorded window of that many seconds forever (seamless continuous emitters).
//
// WORLD SPACE (_World 1): a ParticleSystem in World simulation drops one mesh particle ("carrier") per emission tick.
// Each carrier keeps the place and direction the effect had at that moment and draws only the particles Source made
// in that tick, so older particles stay behind when the effect moves. Beams (_Stretch 1) run _BeamLength metres
// along the carrier's forward: a carrier can not see the end control point, only where the start was and its aim.

#ifndef SOURCE_BAKED_TIMELINE
#define SOURCE_BAKED_TIMELINE

#include "UnityCG.cginc"

sampler2D _HeadTex;
float4 _HeadTex_TexelSize;
sampler2D _BakeTex;
float4 _BakeTex_TexelSize;
float _DualTexel, _ZoomAnimateSeq2, _SequenceBlendMode, _MaxLumFrameBlend2;
float _Count, _Texels, _Step, _Loop, _Clock, _Stretch, _UpLen, _SimRate, _Duration;
float _SizeMul, _AlphaMul, _SpeedMul;
// world space (one carrier per emission tick, see BuildWorldCarrier): _TickTex texel k = (first particle, count)
sampler2D _TickTex;
float4 _TickTex_TexelSize;
float _World, _Tick, _Ticks, _LifeBase, _NoWrapJoin, _BeamLength;

// ---- extra settings on top of the recording (defaults change nothing)
float _SpreadMul, _SizeStart, _SizeEnd, _FadeInTime, _FadeOutTime, _Density, _Spin;
float4 _Wind;
float _Gravity, _NoiseAmount, _NoiseSpeed, _FlickerAmount, _FlickerSpeed;
float _HueShift, _Saturation, _Brightness, _RecolorAmount;
fixed4 _Recolor;

// ---- SpriteCard material values (copied from the imported Source material)
sampler2D _MainTex;
sampler2D _BaseTexture2;
sampler2D _RampTexture;
sampler2D _SheetLUT;
float4 _SheetLUT_TexelSize;
float _SheetRows;
fixed4 _Color;
float _UseRamp, _OverbrightFactor, _AddSelf, _AddSelfAccurate, _AddBaseTexture2, _ExtractGreenAlpha, _Mod2x;
float _BlendFrames, _MaxLumFrameBlend1, _BlendMode, _SrcBlend, _NoFog, _TextureRotation;
float _MinSize, _MaxSize, _StartFadeSize, _EndFadeSize, _MaxDistance, _FarFadeInterval, _SourceUnitScale;
float _DepthBlendScale, _InverseDepthBlend, _AllowHDR;
UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

struct appdata
{
    float4 vertex : POSITION;
    float4 uv : TEXCOORD0;     // mesh: (index, 0); particle carrier: (index, 0, age 0-1, 1 / lifetime)
    float3 velocity : TEXCOORD1;   // world carriers: velocity inherited from the emitter at birth
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct v2g
{
    float3 world : TEXCOORD0;
    float4 uv : TEXCOORD1;
    float3 velocity : TEXCOORD2;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

v2g vert(appdata v)
{
    v2g o;
    UNITY_SETUP_INSTANCE_ID(v);
    UNITY_TRANSFER_INSTANCE_ID(v, o);
    o.world = mul(unity_ObjectToWorld, float4(v.vertex.xyz, 1.0)).xyz;
    o.uv = v.uv;
    o.velocity = v.velocity;
    return o;
}

float4 FetchLinearTick(uint k)
{
    uint width = max(1u, (uint)round(_TickTex_TexelSize.z));
    float2 uv = (float2(k % width, k / width) + 0.5) * _TickTex_TexelSize.xy;
    return tex2Dlod(_TickTex, float4(uv, 0, 0));
}

// ---- frame + clock
static float3 gOrigin, gBeam, gX, gY, gZ;
static float gScale, gTime;
static int gFirst, gOwned;   // world: particles this carrier owns
static float3 gVel;          // world: emitter velocity at the carrier's birth (world metres / second)
static float gEmit;          // world: the carrier's emission time in the effect

void SetupFrame(v2g input[3])
{
    gOrigin = input[0].world;
    gBeam = input[1].world - input[0].world;
    float3 upRaw = input[2].world - input[0].world;
    gScale = max(length(upRaw) / max(_UpLen, 1e-6), 1e-6);
    gZ = dot(gBeam, gBeam) > 1e-12 ? normalize(gBeam) : float3(0, 0, 1);
    float3 up = normalize(upRaw + 1e-9);
    gX = normalize(cross(up, gZ) + 1e-9);
    gY = cross(gZ, gX);

    gFirst = 0;
    gOwned = 0x7fffffff;
    gVel = 0;
    gEmit = 0;
    float t;
    if (_World > 0.5)
    {
        // world carrier: lifetime = _LifeBase + emission time within the window, so it knows which tick it is
        float life = 1.0 / max(input[0].uv.w, 1e-8);
        float emitted = max(0.0, life - _LifeBase);
        float k = floor(emitted / max(_Tick, 1e-5) + 0.05);
        gOwned = 0;
        if (k < _Ticks)
        {
            float4 row = FetchLinearTick((uint)k);
            gFirst = (int)round(row.r);
            gOwned = (int)round(row.g);
        }
        float carrierAge = input[0].uv.z * life;
        // the carrier drifted with its inherited velocity: move the frame back to where it was born
        gVel = input[0].velocity;
        gOrigin -= gVel * carrierAge;
        // Unity's "align to direction" makes a mesh particle face backwards: turn the frame around its up axis
        gZ = -gZ;
        gX = -gX;
        gBeam = _Stretch > 0.5 ? gZ * (max(_BeamLength, 1e-4) * gScale) : -gBeam;
        // the lifetime curve is read at the frame the burst landed in; the burst itself (position, age) belongs
        // to its exact tick time, so use that
        gEmit = min(k, max(_Ticks - 1.0, 0.0)) * _Tick;
        gTime = gEmit + carrierAge * max(_SpeedMul, 0.0);
        return;
    }
    if (_Clock < 0.5)
    {
        // carrier particle: AgePercent * lifetime
        float inv = max(input[0].uv.w, 1e-8);
        t = input[0].uv.z / inv;
    }
    else t = _Time.y;
    t *= max(_SpeedMul, 0.0);
    if (_Loop > 0.0) t = fmod(t, _Loop);
    gTime = t;
}

// recorded particle drawn by mesh triangle `slot`, or -1 (world carriers only own their tick's particles)
int ParticleIndex(float slot)
{
    int i = (int)round(slot);
    if (i >= gOwned) return -1;
    return gFirst + i;
}

float3 FrameDir(float3 v) { return (gX * v.x + gY * v.y + gZ * v.z) * gScale; }

float3 FramePoint(float3 p)
{
    if (_Stretch > 0.5) return gOrigin + gBeam * p.z + (gX * p.x + gY * p.y) * gScale;
    return gOrigin + FrameDir(p);
}

float4 FetchLinear(sampler2D tex, float4 texel, uint index)
{
    uint width = (uint)round(texel.z);
    float2 uv = (float2(index % width, index / width) + 0.5) * texel.xy;
    return tex2Dlod(tex, float4(uv, 0, 0));
}

float4 Head(uint p, uint k) { return FetchLinear(_HeadTex, _HeadTex_TexelSize, p * 2u + k); }
float4 Data(uint i) { return FetchLinear(_BakeTex, _BakeTex_TexelSize, i); }

struct Particle
{
    float alive;
    float age, life;
    float3 pos;        // world
    float radius;      // world metres
    float4 color;      // Source tint (gamma) + alpha
    float rotation, cycle, sequence;
    float cycle2, sequence2;   // $dualsequence: second sheet sequence
    float3 extra;      // world: trail vector or normal
    float ropeV;
};

float Hash1(float n) { return frac(sin(n * 12.9898) * 43758.5453); }

// The extra settings (spread is applied to the recorded position before this). Neutral values change nothing.
void ApplyExtras(inout Particle o, uint p, float birth)
{
    float life01 = saturate(o.age / max(o.life, 1e-4));
    o.radius *= lerp(_SizeStart, _SizeEnd, life01);
    if (_FadeInTime > 0.0) o.color.a *= saturate(life01 / _FadeInTime);
    if (_FadeOutTime > 0.0) o.color.a *= saturate((1.0 - life01) / _FadeOutTime);
    o.pos += (_Wind.xyz * o.age - float3(0, 0.5 * _Gravity * o.age * o.age, 0)) * gScale;

    #ifdef SOURCE_BAKED_ROPE
    // neighbours along a rope must move and flicker together: whole waves per loop, so the seam stays closed
    float phase = _Loop > 0.0 ? birth / _Loop * 6.2831853 * max(1.0, round(_Loop * 4.0)) : birth * 25.0;
    float id = 0.0;
    #else
    float id = (float)(p % 4096u) + 1.0;
    float phase = Hash1(id) * 6.2831853;
    if (_Density < 1.0 && Hash1(id + 0.37) >= _Density) o.alive = 0.0;
    o.rotation += radians(_Spin) * o.age;
    #endif

    if (_NoiseAmount > 0.0)
    {
        float t = _Time.y * _NoiseSpeed;
        float3 wobble = float3(sin(t + phase), sin(t * 1.31 + phase * 2.0 + 1.7), sin(t * 0.87 + phase * 3.0 + 4.1));
        o.pos += wobble * (_NoiseAmount * gScale * saturate(o.age * 6.0));   // starts at the emitter, then wanders
    }
    if (_FlickerAmount > 0.0)
    {
        float f = _Time.y * _FlickerSpeed;
        float n = lerp(Hash1(floor(f) % 1024.0 + id * 7.13), Hash1((floor(f) + 1.0) % 1024.0 + id * 7.13), smoothstep(0.0, 1.0, frac(f)));
        o.color.a *= 1.0 - saturate(_FlickerAmount) * n;
    }
}

// Age of particle p at the current time (looping: the most recent copy of it).
float AgeOf(float birth)
{
    float a = gTime - birth;
    if (_World > 0.5) return a;   // each carrier has its own continuous clock
    if (_Loop > 0.0) a = a - floor(a / _Loop) * _Loop;
    return a;
}

Particle NoParticle()
{
    Particle o;
    o.alive = 0.0;
    o.age = 0.0;
    o.life = 0.0;
    o.pos = float3(0, 0, 0);
    o.radius = 0.0;
    o.color = float4(0, 0, 0, 0);
    o.rotation = 0.0;
    o.cycle = 0.0;
    o.sequence = 0.0;
    o.cycle2 = 0.0;
    o.sequence2 = 0.0;
    o.extra = float3(0, 0, 0);
    o.ropeV = 0.0;
    return o;
}

// birthShift: rope neighbours across the loop seam are the next (+_Loop) or previous (-_Loop) copy
Particle EvaluateShift(uint p, float birthShift)
{
    Particle o = NoParticle();
    float4 h0 = Head(p, 0u);
    float4 h1 = Head(p, 1u);
    o.life = h0.y;
    o.age = AgeOf(h0.x + birthShift);
    o.ropeV = h1.y;
    o.alive = (o.age >= 0.0 && o.age < o.life && p < (uint)round(_Count)) ? 1.0 : 0.0;
    if (o.alive > 0.5)
    {

    int samples = max(1, (int)round(h0.w));
    float age = o.age;
    if (_SimRate > 0.0) age = floor(age * _SimRate + 1e-3) / _SimRate;   // SFM steps the simulation
    float si = clamp((age - h1.x) / max(_Step, 1e-5), 0.0, samples - 1.0);
    int s0 = (int)floor(si);
    int s1 = min(s0 + 1, samples - 1);
    float f = si - s0;
    uint texels = (uint)round(_Texels);
    uint c0 = (uint)round(h0.z) + (uint)s0 * texels;
    uint c1 = (uint)round(h0.z) + (uint)s1 * texels;

    float4 a = lerp(Data(c0), Data(c1), f);
    if (_Stretch > 0.5) a.xy *= _SpreadMul; else a.xyz *= _SpreadMul;   // beams: sideways only
    o.pos = FramePoint(a.xyz);
    // world: where the effect was when Source created this particle (between two carriers)
    if (_World > 0.5) o.pos += gVel * ((h0.x + birthShift) - gEmit);
    o.radius = max(a.w, 0.0) * gScale * _SizeMul;
    o.color = lerp(Data(c0 + 1u), Data(c1 + 1u), f);
    o.color.a *= _AlphaMul;
    float4 e0 = Data(c0 + 2u), e1 = Data(c1 + 2u);
    o.rotation = lerp(e0.x, e1.x, f);
    // sheet cycle: interpolate, unless it wrapped between the two samples
    o.cycle = abs(e1.y - e0.y) < 0.5 ? lerp(e0.y, e1.y, f) : (f < 0.5 ? e0.y : e1.y);
    o.sequence = e0.z;
    uint dual = (uint)round(_DualTexel);
    if (texels > 3u && dual != 3u) o.extra = lerp(Data(c0 + 3u).xyz, Data(c1 + 3u).xyz, f);
    if (dual > 0u)
    {
        float4 d0 = Data(c0 + dual), d1 = Data(c1 + dual);
        o.cycle2 = abs(d1.x - d0.x) < 0.5 ? lerp(d0.x, d1.x, f) : (f < 0.5 ? d0.x : d1.x);
        o.sequence2 = d0.y;
    }
    ApplyExtras(o, p, h0.x);
    }
    return o;
}

Particle Evaluate(uint p) { return EvaluateShift(p, 0.0); }

// ---- sprite sheet (CSheet samples baked into _SheetLUT: 3 rows per sequence, 512 samples per cycle)
void SheetFrames(float sequence, float cycle, out float4 rectA, out float4 rectB, out float blend)
{
    rectA = float4(0, 0, 1, 1);
    rectB = rectA;
    blend = 0.0;
    float rows = round(_SheetRows);
    if (rows < 0.5) return;
    float seq = fmod(max(0.0, floor(sequence + 0.001)), rows);
    float3 info = tex2Dlod(_SheetLUT, float4(0.5 * _SheetLUT_TexelSize.x, (seq * 3.0 + 2.5) * _SheetLUT_TexelSize.y, 0, 0)).yzw;
    float scaled = max(cycle, 0.0) * 512.0;
    float smp = floor(scaled);
    if (info.y > 0.5) smp = min(smp, 511.0);      // clamp flag
    else smp = smp - floor(smp / 512.0) * 512.0;
    float u = (smp + 0.5) * _SheetLUT_TexelSize.x;
    rectA = tex2Dlod(_SheetLUT, float4(u, (seq * 3.0 + 0.5) * _SheetLUT_TexelSize.y, 0, 0));
    rectB = tex2Dlod(_SheetLUT, float4(u, (seq * 3.0 + 1.5) * _SheetLUT_TexelSize.y, 0, 0));
    blend = tex2Dlod(_SheetLUT, float4(u, (seq * 3.0 + 2.5) * _SheetLUT_TexelSize.y, 0, 0)).x;
    if (_BlendFrames < 0.5) blend = 0.0;
}

float2 RotateCorner(float2 c)
{
    int turns = ((int)round(_TextureRotation)) & 3;
    if (turns == 1) return float2(c.y, -c.x);
    if (turns == 2) return -c;
    if (turns == 3) return float2(-c.y, c.x);
    return c;
}

float2 RectUv(float4 rect, float2 c) { return float2(lerp(rect.x, rect.z, c.x * 0.5 + 0.5), lerp(rect.y, rect.w, c.y * 0.5 + 0.5)); }

// $maxdistance / $farfadeinterval
float FarFade(float3 world)
{
    if (_FarFadeInterval <= 0.0) return 1.0;
    float d = distance(world, _WorldSpaceCameraPos) / max(_SourceUnitScale, 1e-6);
    return saturate((_MaxDistance - d) / _FarFadeInterval);
}

// Source tint stays in gamma: SpriteCardColor does Source's maths in gamma and converts once at the end
half4 VertexColor(float4 c) { return half4(saturate(c.rgb), saturate(c.a)); }

// ---- SpriteCard fragment (same maths as Source/SpriteCard)
float Luminance601(float3 c) { return dot(c, float3(0.3, 0.59, 0.11)); }

float4 SampleFrames(float4 uv, float blend, float maxLum)
{
    float4 t0 = tex2D(_MainTex, uv.xy);
    float4 t1 = tex2D(_MainTex, uv.zw);
    float b = _BlendFrames > 0.5 ? blend : 0.0;
    float4 result = lerp(t0, t1, b);
    if (maxLum > 0.5)
    {
        float l0 = Luminance601(t0.rgb * (1.0 - b));
        float l1 = Luminance601(t1.rgb * b);
        result = l0 > l1 ? t0 : t1;
    }
    return result;
}

// $dualsequence second sheet: rects zoomed by $zoomanimateseq2 like C_OP_RenderSprites
void SheetFrames2(float sequence, float cycle, out float4 rectA, out float4 rectB, out float blend)
{
    SheetFrames(sequence, cycle, rectA, rectB, blend);
    float zoom = _ZoomAnimateSeq2;
    if (zoom > 0.0 && abs(zoom - 1.0) > 1e-4)
    {
        float za = lerp(1.0, zoom, blend), zb = lerp(1.0 / zoom, 1.0, blend);
        float2 ca = (rectA.xy + rectA.zw) * 0.5, ha = (rectA.zw - rectA.xy) * 0.5 / za;
        float2 cb = (rectB.xy + rectB.zw) * 0.5, hb = (rectB.zw - rectB.xy) * 0.5 / zb;
        rectA = float4(ca - ha, ca + ha);
        rectB = float4(cb - hb, cb + hb);
    }
}

// Source shades particles in GAMMA space (its framebuffer and textures are gamma). In a Linear Unity project the
// SpriteCard maths (premultiply, $addself, overbright) must be done on gamma values and converted once at the end,
// otherwise every half-transparent texel comes out ~2x too bright and soft fireballs turn into solid white blobs.
half3 SrcGamma(half3 c)
{
    #ifdef UNITY_COLORSPACE_GAMMA
    return c;
    #else
    return pow(max(c, 0.0), 1.0 / 2.2);
    #endif
}

half3 SrcLinear(half3 c)
{
    #ifdef UNITY_COLORSPACE_GAMMA
    return c;
    #else
    return pow(max(c, 0.0), 2.2);
    #endif
}

// Hue, saturation, brightness and recolour, on the colour as you see it (gamma, after Source's clamp)
half3 AdjustColor(half3 c)
{
    if (_RecolorAmount > 0.0)
    {
        // keep how bright each pixel is and its white-hot core, swap the colour
        half top = max(c.r, max(c.g, c.b));
        half white = min(c.r, min(c.g, c.b)) / max(top, 1e-4);
        c = lerp(c, top * lerp(SrcGamma(_Recolor.rgb), half3(1, 1, 1), white), saturate(_RecolorAmount));
    }
    if (abs(_HueShift) > 0.01)
    {
        float sn, cs;
        sincos(radians(_HueShift), sn, cs);
        half3 k = half3(0.57735, 0.57735, 0.57735);
        c = max(c * cs + cross(k, c) * sn + k * dot(k, c) * (1.0 - cs), 0.0);
    }
    c = max(lerp(Luminance601(c).xxx, c, _Saturation), 0.0) * _Brightness;
    return _AllowHDR < 0.5 ? saturate(c) : c;
}

half4 SpriteCardColor(float4 uv, float blend, float4 uv2, float blend2, half4 vertexColor, float4 screenPos)
{
    float4 base = SampleFrames(uv, blend, _MaxLumFrameBlend1);
    base.rgb = SrcGamma(base.rgb);
    if (_ExtractGreenAlpha > 0.5) base = float4(base.ggg, base.a);
    #ifdef _DUALSEQUENCE
    float4 second = SampleFrames(uv2, blend2, _MaxLumFrameBlend2);
    second.rgb = SrcGamma(second.rgb);
    if (_ExtractGreenAlpha > 0.5) second = float4(second.ggg, second.a);
    if (_SequenceBlendMode < 0.5) base = 0.5 * (base + second);
    else if (_SequenceBlendMode < 1.5) base.rgb = second.rgb;
    else base.rgb = lerp(second.rgb, base.rgb, base.a);
    #endif
    if (_UseRamp > 0.5) base.rgb = SrcGamma(tex2D(_RampTexture, float2(saturate(base.r), 0.5)).rgb);
    half4 tint = vertexColor;   // gamma (see VertexColor)
    half4 color = base * tint * half4(SrcGamma(_Color.rgb), _Color.a);
    bool premultiplied = _SrcBlend < 1.5;
    if (_AddBaseTexture2 > 0.0)
    {
        color.rgb *= color.a;
        color.rgb += _AddBaseTexture2 * tint.a * SrcGamma(tex2D(_BaseTexture2, uv.xy).rgb);
    }
    else if (_AddSelf > 0.0)
    {
        half3 straight = color.rgb;
        if (_AddSelfAccurate > 0.5)
        {
            color.rgb = straight * color.a;
            color.rgb += _AddSelf * tint.a * color.rgb;
        }
        else color.rgb = straight * color.a + _AddSelf * straight * tint.a;
    }
    color.rgb *= _OverbrightFactor;
    #ifdef _DEPTHBLEND
    float sceneDepth = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture, UNITY_PROJ_COORD(screenPos)));
    float fade = saturate((sceneDepth - screenPos.z) / max(1e-5, _DepthBlendScale * max(_SourceUnitScale, 1e-6)));
    if (_InverseDepthBlend > 0.5) fade = 1.0 - fade;
    color.a *= fade;
    if (premultiplied) color.rgb *= fade;
    #endif
    if (_Mod2x > 0.5)
    {
        // Source clamps to LDR: a mod2x sprite can at most double the scene
        half3 modulate = lerp(half3(0.5, 0.5, 0.5), saturate(color.rgb), saturate(color.a));
        #ifndef UNITY_COLORSPACE_GAMMA
        modulate = 0.5 * pow(max(2.0 * modulate, 0.0), 2.2);
        #endif
        return half4(modulate, 1.0);
    }
    if (_AllowHDR < 0.5) color = saturate(color);   // Source renders particles in LDR
    color.rgb = AdjustColor(color.rgb);
    color.rgb = SrcLinear(color.rgb);
    return color;
}

float4 ScreenPosOf(float4 clip, float3 world)
{
    float4 s = ComputeScreenPos(clip);
    s.z = -mul(UNITY_MATRIX_V, float4(world, 1.0)).z;
    return s;
}

#endif
