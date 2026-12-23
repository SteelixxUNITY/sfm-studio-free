// Source "render_rope", replayed from a baked Source simulation (see SourceBakedTimeline.cginc). The real rope
// particles are joined in creation order by a camera-facing Catmull-Rom ribbon, exactly like C_OP_RenderRope,
// so lasers and arcs keep SFM's shape instead of a guessed one. Script-free (VRChat PC safe).
Shader "Source/Baked Timeline Rope"
{
    Properties
    {
        [Header(Quick edit . 1 means as converted)]
        _SizeMul ("Width", Range(0, 10)) = 1
        _AlphaMul ("Opacity", Range(0, 4)) = 1
        _SpeedMul ("Playback speed", Range(0, 4)) = 1

        [Header(Extra settings . these defaults change nothing)]
        _SpreadMul ("Spread", Range(0, 5)) = 1
        _SizeStart ("Width at birth", Range(0, 5)) = 1
        _SizeEnd ("Width at death", Range(0, 5)) = 1
        _FadeInTime ("Fade in (part of life)", Range(0, 1)) = 0
        _FadeOutTime ("Fade out (part of life)", Range(0, 1)) = 0
        _Wind ("Push (world metres per second)", Vector) = (0,0,0,0)
        _Gravity ("Gravity (metres per second squared)", Range(-10, 10)) = 0
        _NoiseAmount ("Wobble (metres)", Range(0, 2)) = 0
        _NoiseSpeed ("Wobble speed", Range(0, 20)) = 3
        _FlickerAmount ("Flicker", Range(0, 1)) = 0
        _FlickerSpeed ("Flicker speed", Range(0, 60)) = 12
        _HueShift ("Hue shift (degrees)", Range(-180, 180)) = 0
        _Saturation ("Saturation", Range(0, 3)) = 1
        _Brightness ("Brightness", Range(0, 4)) = 1
        _Recolor ("Recolour to", Color) = (1,1,1,1)
        _RecolorAmount ("Recolour amount", Range(0, 1)) = 0

        [Header(Baked simulation . written by the converter)]
        [NoScaleOffset] _HeadTex ("Particle headers", 2D) = "black" {}
        [NoScaleOffset] _BakeTex ("Particle samples", 2D) = "black" {}
        _Count ("Particles", Float) = 0
        _Texels ("Texels per sample", Float) = 3
        _Step ("Seconds per sample", Float) = 0.0416667
        _Loop ("Loop length (0 = play once)", Float) = 0
        _Duration ("Effect length (seconds)", Float) = 1
        [Enum(Particle Age,0,Unity Time,1)] _Clock ("Clock", Float) = 0
        [Toggle] _Stretch ("Positions follow the beam length", Float) = 0
        [Toggle] _World ("World space . particles stay where they were born", Float) = 0
        [NoScaleOffset] _TickTex ("World carriers . particles per tick", 2D) = "black" {}
        _Tick ("World carrier interval (seconds)", Float) = 0.0416667
        _Ticks ("World carriers per window", Float) = 0
        _LifeBase ("World carrier base lifetime", Float) = 0
        _BeamLength ("World beam length (metres)", Float) = 1
        [Toggle] _NoWrapJoin ("Rope . do not join across the loop seam", Float) = 0
        _UpLen ("Frame size", Float) = 1
        _SimRate ("Step rate (0 = smooth, SFM = 24)", Float) = 0
        _Subdiv ("subdivision_count", Float) = 3
        [Enum(Source Texel Size,0,Stretch Along Rope,1)] _TexMode ("Texture mapping", Float) = 0
        _TexSpan ("Texture repeat length (metres)", Float) = 1
        _ScrollRate ("texture_scroll_rate (metres per second)", Float) = 0
        _AlphaTrailFade ("$alphatrailfade", Float) = 1
        _RadiusTrailFade ("$radiustrailfade", Float) = 1

        [Header(Source material)]
        [NoScaleOffset] _MainTex ("$basetexture", 2D) = "white" {}
        [NoScaleOffset] _BaseTexture2 ("$basetexture2", 2D) = "black" {}
        [NoScaleOffset] _RampTexture ("$ramptexture", 2D) = "white" {}
        [Toggle] _UseRamp ("Use $ramptexture", Float) = 0
        [Enum(Normal,0,Rotate 90,1,Rotate 180,2,Rotate 270,3)] _TextureRotation ("Texture Orientation", Float) = 0
        _Color ("Tint (Unity extra)", Color) = (1,1,1,1)
        _OverbrightFactor ("$overbrightfactor", Float) = 1
        _AddSelf ("$addself", Float) = 0
        [Toggle] _AddSelfAccurate ("$addself: Source-accurate", Float) = 0
        _AddBaseTexture2 ("$addbasetexture2", Float) = 0
        [Toggle] _ExtractGreenAlpha ("$extractgreenalpha", Float) = 0
        [Toggle] _Mod2x ("$mod2x", Float) = 0
        [Toggle] _AllowHDR ("Allow HDR (off = clamp like Source)", Float) = 0
        [Toggle(_DEPTHBLEND)] _DepthBlend ("$depthblend", Float) = 0
        _DepthBlendScale ("$depthblendscale (Source units)", Float) = 50
        [Toggle] _InverseDepthBlend ("$inversedepthblend", Float) = 0
        _MaxDistance ("$maxdistance (Source units)", Float) = 100000
        _FarFadeInterval ("$farfadeinterval (Source units)", Float) = 400
        [Toggle] _NoFog ("$nofog", Float) = 0
        _SourceUnitScale ("Unity metres per Source unit", Float) = 0.01
        [Enum(Translucent,0,Additive,1,AddOverBlend,2,Premultiplied,3,Mod2x,4,Opaque,5)] _BlendMode ("Source Blend Mode", Float) = 1
        [Enum(UnityEngine.Rendering.BlendMode)] _SrcBlend ("Src Blend", Float) = 5
        [Enum(UnityEngine.Rendering.BlendMode)] _DstBlend ("Dst Blend", Float) = 1
        [Enum(Off,0,On,1)] _ZWrite ("Z Write", Float) = 0
        [Enum(UnityEngine.Rendering.CompareFunction)] _ZTest ("Z Test", Float) = 4
    }

    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "VRCFallback"="Hidden" "DisableBatching"="True" "PreviewType"="Plane" }
        Blend [_SrcBlend] [_DstBlend]
        ZWrite [_ZWrite]
        ZTest [_ZTest]
        Cull Off

        Pass
        {
            CGPROGRAM
            #pragma target 4.0
            #pragma vertex vert
            #pragma geometry geom
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma shader_feature_local _DEPTHBLEND
            #define SOURCE_BAKED_ROPE
            #include "SourceBakedTimeline.cginc"

            #define MAX_SUB 16
            float _Subdiv, _TexMode, _TexSpan, _ScrollRate, _AlphaTrailFade, _RadiusTrailFade;

            struct g2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                half4 color : COLOR;
                float4 screenPos : TEXCOORD1;
                UNITY_FOG_COORDS(2)
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float3 CatmullRom(float3 p0, float3 p1, float3 p2, float3 p3, float t)
            {
                float t2 = t * t, t3 = t2 * t;
                return 0.5 * (2.0 * p1 + (-p0 + p2) * t + (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t2 + (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t3);
            }

            float3 CatmullRomTangent(float3 p0, float3 p1, float3 p2, float3 p3, float t)
            {
                float t2 = t * t;
                return 0.5 * ((-p0 + p2) + 2.0 * (2.0 * p0 - 5.0 * p1 + 4.0 * p2 - p3) * t + 3.0 * (-p0 + 3.0 * p1 - 3.0 * p2 + p3) * t2);
            }

            float2 RopeUv(float across, float along)
            {
                int turns = ((int)round(_TextureRotation)) & 3;
                if (turns == 1) return float2(along, 1.0 - across);
                if (turns == 2) return float2(1.0 - across, -along);
                if (turns == 3) return float2(-along, across);
                return float2(across, along);
            }

            // index of the next / previous particle in creation order (wraps when looping). shift = birth offset
            // of that copy (+/- _Loop across the seam); -1 when there is none (or the seam must not be joined)
            int Neighbour(int p, int d, out float shift)
            {
                shift = 0.0;
                int n = max(1, (int)round(_Count));
                int q = p + d;
                if (q >= 0 && q < n) return q;
                if (_Loop <= 0.0 || _NoWrapJoin > 0.5) return -1;
                if (q >= n) { shift = _Loop; return q - n; }
                shift = -_Loop;
                return q + n;
            }

            // two particles are rope neighbours right now when they are both alive and the same "cycle" of the loop
            bool Joined(int a, int b, float shiftA, float shiftB, Particle pa, Particle pb)
            {
                if (pa.alive < 0.5 || pb.alive < 0.5) return false;
                if (a < 0 || b < 0) return false;
                float ba = Head((uint)a, 0u).x + shiftA, bb = Head((uint)b, 0u).x + shiftB;
                float expected = bb - ba;
                return abs((pa.age - pb.age) - expected) < 1e-3 + 0.25 * _Step;
            }

            [maxvertexcount(34)]
            void geom(triangle v2g input[3], inout TriangleStream<g2f> stream)
            {
                UNITY_SETUP_INSTANCE_ID(input[0]);
                SetupFrame(input);
                int i1 = ParticleIndex(input[0].uv.x);
                if (i1 < 0) return;
                float s2, s0, s3;
                int i2 = Neighbour(i1, 1, s2);
                if (i2 < 0) return;
                Particle a = Evaluate((uint)i1);
                Particle b = EvaluateShift((uint)i2, s2);
                if (!Joined(i1, i2, 0.0, s2, a, b)) return;

                int i0 = Neighbour(i1, -1, s0);
                int i3 = Neighbour(i2, 1, s3);
                s3 += s2;
                Particle before = NoParticle(), after = NoParticle();
                bool beforeOk = false, afterOk = false;
                if (i0 >= 0) { before = EvaluateShift((uint)i0, s0); beforeOk = Joined(i0, i1, s0, 0.0, before, a); }
                if (i3 >= 0) { after = EvaluateShift((uint)i3, s3); afterOk = Joined(i2, i3, s2, s3, b, after); }
                float3 q0 = beforeOk ? before.pos : a.pos;
                float3 q3 = afterOk ? after.pos : b.pos;

                // texture along the rope: Source distance / (texel_size * texture height), or stretched over the rope
                float vA, vB;
                float metresPerScale = max(gScale, 1e-6);
                if (_TexMode > 0.5)
                {
                    vA = 1.0 - saturate(a.age / max(a.life, 1e-4));
                    vB = 1.0 - saturate(b.age / max(b.life, 1e-4));
                }
                else
                {
                    float span = max(_TexSpan, 1e-4);
                    vA = a.ropeV / span;
                    vB = b.ropeV / span;
                    if (vB < vA) vB = vA + length(b.pos - a.pos) / (span * metresPerScale);
                }
                float vOffset = _ScrollRate * gTime / max(_TexMode > 0.5 ? 1.0 : _TexSpan, 1e-4);

                int sub = clamp((int)round(_Subdiv), 1, MAX_SUB);
                float3 cam = _WorldSpaceCameraPos;
                float3 prevSide = 0;
                for (int s = 0; s <= MAX_SUB; s++)
                {
                    if (s > sub) break;
                    float u = s / (float)sub;
                    float3 p = CatmullRom(q0, a.pos, b.pos, q3, u);
                    float3 tangent = CatmullRomTangent(q0, a.pos, b.pos, q3, u);
                    float3 chord = b.pos - a.pos;
                    if (dot(chord, chord) < 1e-12) chord = gZ;
                    if (dot(tangent, tangent) < 0.0625 * dot(chord, chord)) tangent = chord;
                    float3 side = cross(tangent, cam - p);
                    if (dot(side, side) < 1e-14) side = cross(chord, cam - p);
                    side = normalize(side + 1e-9);
                    if (dot(side, s == 0 ? cross(chord, cam - p) : prevSide) < 0.0) side = -side;
                    prevSide = side;

                    // $alphatrailfade / $radiustrailfade: C_OP_RenderRope fades from the oldest particle (0) to the
                    // newest (1); the radius is the full beam width
                    float along = 1.0 - saturate(lerp(a.age / max(a.life, 1e-4), b.age / max(b.life, 1e-4), u));
                    float halfW = 0.5 * lerp(a.radius, b.radius, u) * lerp(1.0, _RadiusTrailFade, along);
                    float4 c = lerp(a.color, b.color, u);
                    c.a *= lerp(1.0, _AlphaTrailFade, along) * FarFade(p);
                    half4 vc = VertexColor(c);
                    float v = lerp(vA, vB, u) + vOffset;

                    for (int k = 0; k < 2; k++)
                    {
                        g2f o;
                        UNITY_INITIALIZE_OUTPUT(g2f, o);
                        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                        float3 w = p + side * (k == 0 ? -halfW : halfW);
                        o.pos = mul(UNITY_MATRIX_VP, float4(w, 1.0));
                        o.uv = RopeUv(k, v);
                        o.color = vc;
                        o.screenPos = ScreenPosOf(o.pos, w);
                        UNITY_TRANSFER_FOG(o, o.pos);
                        stream.Append(o);
                    }
                }
                stream.RestartStrip();
            }

            half4 frag(g2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                half4 color = SpriteCardColor(float4(i.uv, i.uv), 0.0, float4(i.uv, i.uv), 0.0, i.color, i.screenPos);
                if (_NoFog < 0.5)
                {
                    if (_BlendMode > 0.5 && _BlendMode < 3.5) { UNITY_APPLY_FOG_COLOR(i.fogCoord, color, half4(0, 0, 0, 0)); }
                    else { UNITY_APPLY_FOG(i.fogCoord, color); }
                }
                return color;
            }
            ENDCG
        }
    }
    Fallback Off
    CustomEditor "MdlUnityImporter.SourceBakedTimelineShaderGUI"
}
