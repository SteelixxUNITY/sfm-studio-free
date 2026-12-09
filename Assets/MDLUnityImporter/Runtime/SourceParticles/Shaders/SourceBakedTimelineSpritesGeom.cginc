// Geometry stage shared by "Source/Baked Timeline Sprites" and "Source/Baked Timeline Refract":
// one recorded particle (mesh triangle) -> one quad, exactly like C_OP_RenderSprites / C_OP_RenderSpriteTrail.
#ifndef SOURCE_BAKED_TIMELINE_SPRITES_GEOM
#define SOURCE_BAKED_TIMELINE_SPRITES_GEOM
#include "SourceBakedTimeline.cginc"

float _Orientation, _Trail, _AlphaTrailFade, _RadiusTrailFade;

struct g2f
{
    float4 pos : SV_POSITION;
    float4 uv : TEXCOORD0;     // xy = frame A, zw = frame B
    float blend : TEXCOORD1;
    half4 color : COLOR;
    float4 screenPos : TEXCOORD2;
    UNITY_FOG_COORDS(3)
    float4 uv2 : TEXCOORD4;    // $dualsequence frames
    float blend2 : TEXCOORD5;
    float4 grabPos : TEXCOORD6;
    UNITY_VERTEX_OUTPUT_STEREO
};

static float4 gRect2A, gRect2B;
static float gBlend2;

void Emit(inout TriangleStream<g2f> stream, float3 w, float2 tc, float4 rectA, float4 rectB, float blend, half4 color)
{
    g2f o;
    UNITY_INITIALIZE_OUTPUT(g2f, o);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
    o.pos = mul(UNITY_MATRIX_VP, float4(w, 1.0));
    o.uv = float4(RectUv(rectA, tc), RectUv(rectB, tc));
    o.blend = blend;
    o.uv2 = float4(RectUv(gRect2A, tc), RectUv(gRect2B, tc));
    o.blend2 = gBlend2;
    o.color = color;
    o.screenPos = ScreenPosOf(o.pos, w);
    o.grabPos = ComputeGrabScreenPos(o.pos);
    UNITY_TRANSFER_FOG(o, o.pos);
    stream.Append(o);
}

[maxvertexcount(4)]
void geom(triangle v2g input[3], inout TriangleStream<g2f> stream)
{
    UNITY_SETUP_INSTANCE_ID(input[0]);
    SetupFrame(input);
    int index = ParticleIndex(input[0].uv.x);
    if (index < 0) return;
    Particle p = Evaluate((uint)index);
    if (p.alive < 0.5 || p.radius <= 0.0 || p.color.a <= 0.0) return;

    float4 rectA, rectB;
    float blend;
    SheetFrames(p.sequence, p.cycle, rectA, rectB, blend);
    gRect2A = rectA; gRect2B = rectB; gBlend2 = blend;
    if (_DualTexel > 0.5) SheetFrames2(p.sequence2, p.cycle2, gRect2A, gRect2B, gBlend2);
    float3 cam = _WorldSpaceCameraPos;
    float far = FarFade(p.pos);
    if (far <= 0.0) return;

    if (_Trail > 0.5)
    {
        // render_sprite_trail: camera-facing quad from the particle back along its motion
        float3 trail = FrameDir(p.extra);
        if (dot(trail, trail) < 1e-14) return;
        float3 head = p.pos, tail = p.pos - trail;
        float3 side = normalize(cross(head - tail, cam - head) + 1e-9);
        half4 headColor = VertexColor(float4(p.color.rgb, p.color.a * far));
        half4 tailColor = VertexColor(float4(p.color.rgb, p.color.a * far * _AlphaTrailFade));
        for (int t = 0; t < 4; t++)
        {
            float2 corner = float2((t & 1) ? 1.0 : -1.0, (t & 2) ? 1.0 : -1.0);
            bool isHead = corner.y > 0.0;
            float r = isHead ? p.radius : p.radius * _RadiusTrailFade;
            float3 w = (isHead ? head : tail) + side * corner.x * r;
            Emit(stream, w, RotateCorner(corner), rectA, rectB, blend, isHead ? headColor : tailColor);
        }
        stream.RestartStrip();
        return;
    }

    float3 viewForward = -UNITY_MATRIX_V[2].xyz;
    float radius = p.radius;
    float alpha = p.color.a * far;
    float3 right, up;
    if (_Orientation > 1.5)
    {
        // world-aligned planes: orientation 2 = control point XY plane, 3 = particle normal
        if (_Orientation < 2.5)
        {
            right = gZ * gScale;   // Source forward
            up = -gX * gScale;     // Source left
        }
        else
        {
            float3 n = FrameDir(p.extra);
            n = dot(n, n) > 1e-12 ? normalize(n) : gY;
            right = normalize(cross(n, abs(dot(n, gY)) > 0.99 ? gZ : gY));
            up = cross(n, right);
        }
        right = normalize(right);
        up = normalize(up);
    }
    else
    {
        // $minsize / $maxsize clamp and $startfadesize / $endfadesize, like SpriteCard
        float depth = max(1e-4, dot(p.pos - cam, viewForward));
        float sizeFactor = radius / depth;
        float clamped = clamp(sizeFactor, _MinSize, _MaxSize > 0.0 ? _MaxSize : 1e6);
        radius *= clamped / max(sizeFactor, 1e-8);
        if (_EndFadeSize > _StartFadeSize)
            alpha *= saturate((_EndFadeSize - sizeFactor) / (_EndFadeSize - _StartFadeSize));
        right = UNITY_MATRIX_V[0].xyz;
        up = UNITY_MATRIX_V[1].xyz;
        if (_Orientation > 0.5)
        {
            up = gY;
            float3 toCamera = cam - p.pos;
            toCamera -= up * dot(toCamera, up);
            float len = length(toCamera);
            toCamera = len > 1e-5 ? toCamera / len : -viewForward;
            right = normalize(cross(toCamera, up));
        }
    }
    if (alpha <= 0.0) return;
    float sn, cs;
    sincos(p.rotation, sn, cs);
    half4 vc = VertexColor(float4(p.color.rgb, alpha));
    for (int k = 0; k < 4; k++)
    {
        float2 corner = float2((k & 1) ? 1.0 : -1.0, (k & 2) ? 1.0 : -1.0);
        float2 rc = float2(corner.x * cs - corner.y * sn, corner.x * sn + corner.y * cs);
        Emit(stream, p.pos + (right * rc.x + up * rc.y) * radius, RotateCorner(corner), rectA, rectB, blend, vc);
    }
    stream.RestartStrip();
}

#endif
