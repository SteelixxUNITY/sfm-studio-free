// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;
using M = MdlUnityImporter.SourceParticleMath;

namespace MdlUnityImporter
{
    /// <summary>
    /// Vertex layout consumed by Source/SpriteCard. Billboard expansion happens on the GPU, just like
    /// Source's SpriteCard vertex shader, so the same mesh is valid for every camera.
    /// </summary>
    [StructLayout(LayoutKind.Sequential)]
    internal struct SourceParticleVertex
    {
        public Vector3 position;   // POSITION   world-space center, corner, or ribbon point (Unity)
        public Color32 color;      // COLOR      Source tint (gamma) + alpha
        public Vector4 uv0;        // TEXCOORD0  sequence 1: frame A uv (xy), frame B uv (zw)
        public Vector4 uv1;        // TEXCOORD1  sequence 2: frame A uv (xy), frame B uv (zw)
        public Vector4 uv2;        // TEXCOORD2  corner.x, corner.y, mode, frame blend 1
        public Vector4 uv3;        // TEXCOORD3  radius (meters), rotation (radians), frame blend 2, unused
        public Vector4 uv4;        // TEXCOORD4  ribbon tangent (Unity world), unused
    }

    internal sealed class SourceParticleMeshBuilder
    {
        public const float ModeScreen = 0f;
        public const float ModeScreenZ = 1f;
        public const float ModeWorld = 2f;
        public const float ModeRibbon = 3f;

        private static readonly VertexAttributeDescriptor[] Layout =
        {
            new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord2, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord3, VertexAttributeFormat.Float32, 4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord4, VertexAttributeFormat.Float32, 4)
        };

        private const MeshUpdateFlags UpdateFlags = MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontRecalculateBounds |
                                                    MeshUpdateFlags.DontNotifyMeshUsers | MeshUpdateFlags.DontResetBoneBounds;

        public SourceParticleVertex[] Vertices = new SourceParticleVertex[256];
        public int[] Indices = new int[384];
        public int VertexCount;
        public int IndexCount;
        public int[] Order = new int[64];
        public float[] SortKeys = new float[64];
        private Vector3 boundsMin;
        private Vector3 boundsMax;

        public void Clear()
        {
            VertexCount = 0;
            IndexCount = 0;
            boundsMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
            boundsMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        }

        public void Reserve(int vertices, int indices)
        {
            if (VertexCount + vertices > Vertices.Length)
                Array.Resize(ref Vertices, Mathf.Max(VertexCount + vertices, Vertices.Length * 2));
            if (IndexCount + indices > Indices.Length)
                Array.Resize(ref Indices, Mathf.Max(IndexCount + indices, Indices.Length * 2));
        }

        public int AddVertex(ref SourceParticleVertex v, float extent)
        {
            Vector3 p = v.position;
            boundsMin = Vector3.Min(boundsMin, p - new Vector3(extent, extent, extent));
            boundsMax = Vector3.Max(boundsMax, p + new Vector3(extent, extent, extent));
            Vertices[VertexCount] = v;
            return VertexCount++;
        }

        public void AddQuad(int a, int b, int c, int d)
        {
            Indices[IndexCount++] = a;
            Indices[IndexCount++] = b;
            Indices[IndexCount++] = c;
            Indices[IndexCount++] = a;
            Indices[IndexCount++] = c;
            Indices[IndexCount++] = d;
        }

        /// <summary>Returns particle indices in render order. Back-to-front when depth sorting is requested.</summary>
        public int[] BuildOrder(SourceParticleCollection c, SourceRenderContext ctx, bool sortByDepth, bool interpolate)
        {
            int n = c.Count;
            if (Order.Length < n)
            {
                Order = new int[Mathf.Max(n, Order.Length * 2)];
                SortKeys = new float[Order.Length];
            }
            for (int i = 0; i < n; i++) Order[i] = i;
            if (!sortByDepth || n < 2) return Order;
            Vector3 cam = ctx.cameraPositionSource;
            Vector3 forward = M.UnityToSourceDir(ctx.cameraForwardUnity);
            for (int i = 0; i < n; i++)
            {
                Vector3 p = interpolate ? Vector3.LerpUnclamped(c.RenderPrevXyz[i], c.Xyz[i], ctx.interpolation) : c.Xyz[i];
                SortKeys[i] = -Vector3.Dot(p - cam, forward);
            }
            Array.Sort(SortKeys, Order, 0, n);
            return Order;
        }

        public bool Apply(Mesh mesh, ref int vertexCapacity, ref int indexCapacity)
        {
            if (mesh == null || IndexCount == 0) return false;
            if (VertexCount > vertexCapacity)
            {
                vertexCapacity = Mathf.NextPowerOfTwo(VertexCount);
                mesh.SetVertexBufferParams(vertexCapacity, Layout);
            }
            if (IndexCount > indexCapacity)
            {
                indexCapacity = Mathf.NextPowerOfTwo(IndexCount);
                mesh.SetIndexBufferParams(indexCapacity, IndexFormat.UInt32);
            }
            mesh.SetVertexBufferData(Vertices, 0, 0, VertexCount, 0, UpdateFlags);
            mesh.SetIndexBufferData(Indices, 0, 0, IndexCount, UpdateFlags);
            Bounds bounds = new Bounds();
            bounds.SetMinMax(boundsMin, boundsMax);
            mesh.subMeshCount = 1;
            mesh.SetSubMesh(0, new SubMeshDescriptor(0, IndexCount, MeshTopology.Triangles)
            {
                bounds = bounds,
                firstVertex = 0,
                vertexCount = VertexCount
            }, UpdateFlags);
            mesh.bounds = bounds;
            return true;
        }

        public static Color32 ToColor(Vector3 tint, float alpha)
        {
            return new Color32(
                (byte)(Mathf.Clamp01(tint.x) * 255f + 0.5f),
                (byte)(Mathf.Clamp01(tint.y) * 255f + 0.5f),
                (byte)(Mathf.Clamp01(tint.z) * 255f + 0.5f),
                (byte)(Mathf.Clamp01(alpha) * 255f + 0.5f));
        }

        public static Vector2 RectUv(Vector4 rect, float cornerX, float cornerY)
        {
            return new Vector2(Mathf.Lerp(rect.x, rect.z, cornerX * 0.5f + 0.5f), Mathf.Lerp(rect.y, rect.w, cornerY * 0.5f + 0.5f));
        }

        /// <summary>Rotates a quad corner by quarter turns so the texture can be laid sideways ("Texture Orientation").</summary>
        public static void RotateCorner(int quarterTurns, ref float cornerX, ref float cornerY)
        {
            float x = cornerX, y = cornerY;
            switch (quarterTurns & 3)
            {
                case 1: cornerX = y; cornerY = -x; break;
                case 2: cornerX = -x; cornerY = -y; break;
                case 3: cornerX = -y; cornerY = x; break;
            }
        }

        private static readonly int TextureRotationId = Shader.PropertyToID("_TextureRotation");
        private static readonly int RopeModeId = Shader.PropertyToID("_RopeTextureMode");
        private static readonly int RopeRepeatId = Shader.PropertyToID("_RopeRepeatUnits");

        public static int GetTextureRotation(SourcePcfMaterial info)
        {
            Material m = info != null ? info.material : null;
            return m != null && m.HasProperty(TextureRotationId) ? Mathf.RoundToInt(m.GetFloat(TextureRotationId)) & 3 : 0;
        }

        public static int GetRopeMode(SourcePcfMaterial info, out float repeatUnits)
        {
            Material m = info != null ? info.material : null;
            repeatUnits = m != null && m.HasProperty(RopeRepeatId) ? Mathf.Max(0.001f, m.GetFloat(RopeRepeatId)) : 100f;
            return m != null && m.HasProperty(RopeModeId) ? Mathf.Clamp(Mathf.RoundToInt(m.GetFloat(RopeModeId)), 0, 3) : 0;
        }
    }

    internal static class SourceParticleRenderers
    {
        public static void Register(Dictionary<string, Func<SourceRendererFunction>> r)
        {
            r["render_animated_sprites"] = () => new RenderSprites();
            r["render_sprites"] = () => new RenderSprites();
            r["render_sprite_trail"] = () => new RenderSpriteTrail();
            r["render_rope"] = () => new RenderRope();
            r["render_screen_velocity_rotate"] = () => new RenderScreenVelocityRotate();
        }

        private static readonly float[] CornerX = { -1f, 1f, 1f, -1f };
        private static readonly float[] CornerY = { -1f, -1f, 1f, 1f };

        /// <summary>Animation cycle position the way C_OP_RenderSprites computes its sheet age scale.</summary>
        private static float Cycles(SourceSheet sheet, int sequence, float age, float life, float rate, bool fitLifetime, bool fps)
        {
            if (fitLifetime) return life > 0f ? age / life : 0f;
            if (fps)
            {
                float frames = sheet != null ? sheet.GetSequenceFrames(sequence) : 0f;
                return frames > 0 ? age * rate / frames : 0f;
            }
            return age * rate;
        }

        private static Vector3 RenderPosition(SourceParticleCollection c, SourceRenderContext ctx, int i)
        {
            return ctx.interpolate ? Vector3.LerpUnclamped(c.RenderPrevXyz[i], c.Xyz[i], ctx.interpolation) : c.Xyz[i];
        }

        /// <summary>C_OP_RenderSprites (render_animated_sprites).</summary>
        private sealed class RenderSprites : SourceRendererFunction
        {
            private float rate, rate2;
            private bool fitLifetime, fps;
            private int orientation, orientationCp;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                rate = f.GetFloat("animation rate", 0.1f);
                rate2 = f.GetFloat("second sequence animation rate", 0f);
                fps = f.GetBool("use animation rate as FPS", false);
                fitLifetime = f.GetBool("animation_fit_lifetime", false) && !fps;   // SFM: "use animation rate as FPS" wins over fit-to-lifetime (fluid explosions: fast fire, long smoke)
                orientation = f.GetInt("orientation_type", 0);
                orientationCp = f.GetInt("orientation control point", -1);
                ConfigureVisibility(f);
            }

            public override void Render(SourceParticleCollection c, SourceParticleMeshBuilder b, SourceRenderContext ctx, float strength)
            {
                float alphaScale, radiusScale;
                ComputeVisibility(c, ctx, out alphaScale, out radiusScale);
                float alphaMul = strength * alphaScale;
                if (alphaMul <= 0f) return;
                SourcePcfMaterial info = c.MaterialInfo;
                SourceSheet sheet = info != null && info.sheet != null && info.sheet.IsValid ? info.sheet : null;
                bool dual = info != null && info.dualSequence && sheet != null;
                bool blendFrames = info == null || info.blendFrames;
                float unit = c.Space.unitScale;
                bool sort = c.SortParticles && (info == null || !info.additive);
                int[] order = b.BuildOrder(c, ctx, sort, ctx.interpolate);
                int textureRotation = SourceParticleMeshBuilder.GetTextureRotation(info);
                b.Reserve(c.Count * 4, c.Count * 6);

                Vector3 planeU = Vector3.forward;
                Vector3 planeV = Vector3.left;
                bool worldPlane = orientation == 2 || orientation == 3;
                if (orientation == 2)
                {
                    if (orientationCp >= 0)
                    {
                        SourceControlPoint cp = c.GetControlPoint(ClampCp(orientationCp));
                        planeU = M.SourceToUnityDir(cp.forward).normalized;
                        planeV = M.SourceToUnityDir(cp.left).normalized;
                    }
                    else
                    {
                        planeU = M.SourceToUnityDir(new Vector3(1f, 0f, 0f));
                        planeV = M.SourceToUnityDir(new Vector3(0f, 1f, 0f));
                    }
                }

                SourceParticleVertex v = new SourceParticleVertex();
                for (int k = 0; k < c.Count; k++)
                {
                    int i = order[k];
                    float alpha = c.Alpha[i] * c.Alpha2[i] * alphaMul;
                    Color32 color = SourceParticleMeshBuilder.ToColor(c.Tint[i], alpha);
                    if (color.a == 0) continue;
                    float radius = c.Radius[i] * radiusScale * unit;
                    if (!(radius > 0f)) continue;
                    Vector3 position = c.Space.ToUnity(RenderPosition(c, ctx, i));

                    float age = c.CurTime - c.CreationTime[i];
                    Vector4 rectA = new Vector4(0f, 0f, 1f, 1f), rectB = rectA, rect2A = rectA, rect2B = rectA;
                    float blend = 0f, blend2 = 0f;
                    if (sheet != null)
                    {
                        int sequence = (int)c.Sequence[i];
                        sheet.Sample(sequence, Cycles(sheet, sequence, age, c.Life[i], rate, fitLifetime, fps), out rectA, out rectB, out blend);
                        if (dual)
                        {
                            int sequence2 = (int)c.Sequence1[i];
                            sheet.Sample(sequence2, Cycles(sheet, sequence2, age, c.Life[i], rate2, fitLifetime, fps), out rect2A, out rect2B, out blend2);
                            float zoom = info.zoomAnimateSeq2;
                            if (zoom != 1f && zoom > 0f)
                            {
                                rect2A = Zoom(rect2A, Mathf.Lerp(1f, zoom, blend2));
                                rect2B = Zoom(rect2B, Mathf.Lerp(1f / zoom, 1f, blend2));
                            }
                        }
                        else
                        {
                            rect2A = rectA;
                            rect2B = rectB;
                            blend2 = blend;
                        }
                    }
                    if (!blendFrames)
                    {
                        blend = 0f;
                        blend2 = 0f;
                    }

                    float rotation = c.Rotation[i];
                    Vector3 axisU = Vector3.zero, axisV = Vector3.zero;
                    if (worldPlane)
                    {
                        if (orientation == 3)
                        {
                            Vector3 n = M.SourceToUnityDir(c.Normal[i]);
                            if (n.sqrMagnitude < 1e-8f) n = Vector3.up;
                            n.Normalize();
                            axisU = Vector3.Cross(n, Mathf.Abs(n.y) > 0.99f ? Vector3.forward : Vector3.up).normalized;
                            axisV = Vector3.Cross(n, axisU);
                        }
                        else
                        {
                            axisU = planeU;
                            axisV = planeV;
                        }
                        rotation += c.Yaw[i];
                    }
                    float sin = Mathf.Sin(rotation), cos = Mathf.Cos(rotation);

                    int first = b.VertexCount;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        float cx = CornerX[corner], cy = CornerY[corner];
                        float ux = cx, uy = cy;
                        SourceParticleMeshBuilder.RotateCorner(textureRotation, ref ux, ref uy);
                        Vector2 a = SourceParticleMeshBuilder.RectUv(rectA, ux, uy);
                        Vector2 bb = SourceParticleMeshBuilder.RectUv(rectB, ux, uy);
                        Vector2 a2 = SourceParticleMeshBuilder.RectUv(rect2A, ux, uy);
                        Vector2 b2 = SourceParticleMeshBuilder.RectUv(rect2B, ux, uy);
                        v.color = color;
                        v.uv0 = new Vector4(a.x, a.y, bb.x, bb.y);
                        v.uv1 = new Vector4(a2.x, a2.y, b2.x, b2.y);
                        v.uv3 = new Vector4(radius, rotation, blend2, 0f);
                        v.uv4 = Vector4.zero;
                        if (worldPlane)
                        {
                            float rx = cx * cos - cy * sin;
                            float ry = cx * sin + cy * cos;
                            v.position = position + (axisU * rx + axisV * ry) * radius;
                            v.uv2 = new Vector4(cx, cy, SourceParticleMeshBuilder.ModeWorld, blend);
                            b.AddVertex(ref v, 0f);
                        }
                        else
                        {
                            v.position = position;
                            v.uv2 = new Vector4(cx, cy, orientation == 1 ? SourceParticleMeshBuilder.ModeScreenZ : SourceParticleMeshBuilder.ModeScreen, blend);
                            b.AddVertex(ref v, radius * 1.4143f);
                        }
                    }
                    b.AddQuad(first, first + 1, first + 2, first + 3);
                }
            }

            private static Vector4 Zoom(Vector4 rect, float zoom)
            {
                if (zoom <= 0f) return rect;
                Vector2 center = new Vector2((rect.x + rect.z) * 0.5f, (rect.y + rect.w) * 0.5f);
                Vector2 half = new Vector2((rect.z - rect.x) * 0.5f, (rect.w - rect.y) * 0.5f) / zoom;
                return new Vector4(center.x - half.x, center.y - half.y, center.x + half.x, center.y + half.y);
            }
        }

        /// <summary>C_OP_RenderSpriteTrail: a camera-facing quad stretched behind the particle along its velocity.</summary>
        private sealed class RenderSpriteTrail : SourceRendererFunction
        {
            private float rate, lengthFadeIn, maxLength, minLength;
            private bool constrainRadius;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                rate = f.GetFloat("animation rate", 0.1f);
                lengthFadeIn = f.GetFloat("length fade in time", 0f);
                maxLength = f.GetFloat("max length", 2000f);
                minLength = f.GetFloat("min length", 0f);
                constrainRadius = f.GetBool("constrain radius to length", true);
                ConfigureVisibility(f);
            }

            public override void Render(SourceParticleCollection c, SourceParticleMeshBuilder b, SourceRenderContext ctx, float strength)
            {
                if (c.Dt <= 0f) return;
                float alphaScale, radiusScale;
                ComputeVisibility(c, ctx, out alphaScale, out radiusScale);
                float alphaMul = strength * alphaScale;
                if (alphaMul <= 0f) return;
                SourcePcfMaterial info = c.MaterialInfo;
                SourceSheet sheet = info != null && info.sheet != null && info.sheet.IsValid ? info.sheet : null;
                float alphaTail = info != null ? info.alphaTrailFade : 1f;
                float radiusTail = info != null ? info.radiusTrailFade : 1f;
                bool blendFrames = info == null || info.blendFrames;
                float unit = c.Space.unitScale;
                bool sort = c.SortParticles && (info == null || !info.additive);
                int[] order = b.BuildOrder(c, ctx, sort, ctx.interpolate);
                int textureRotation = SourceParticleMeshBuilder.GetTextureRotation(info);
                b.Reserve(c.Count * 4, c.Count * 6);
                SourceParticleVertex v = new SourceParticleVertex();

                for (int k = 0; k < c.Count; k++)
                {
                    int i = order[k];
                    float alpha = c.Alpha[i] * c.Alpha2[i] * alphaMul;
                    Color32 headColor = SourceParticleMeshBuilder.ToColor(c.Tint[i], alpha);
                    if (headColor.a == 0) continue;
                    Vector3 delta = c.Xyz[i] - c.PrevXyz[i];
                    float magnitude = delta.magnitude;
                    if (magnitude <= 1e-6f) continue;
                    float age = c.CurTime - c.CreationTime[i];
                    float lengthScale = lengthFadeIn > 0f && age < lengthFadeIn ? age / lengthFadeIn : 1f;
                    float length = lengthScale * (magnitude / c.Dt) * c.TrailLength[i];
                    if (length <= 0f) continue;
                    length = Mathf.Clamp(length, minLength, maxLength);
                    float radius = c.Radius[i] * radiusScale;
                    if (constrainRadius) radius = Mathf.Min(radius, length * 0.5f);
                    if (radius <= 0f) continue;

                    Vector3 headSource = RenderPosition(c, ctx, i);
                    Vector3 direction = delta / magnitude;
                    Vector3 head = c.Space.ToUnity(headSource);
                    Vector3 tail = c.Space.ToUnity(headSource - direction * length);
                    Vector3 tangent = M.SourceToUnityDir(direction);

                    Vector4 rectA = new Vector4(0f, 0f, 1f, 1f), rectB = rectA;
                    float blend = 0f;
                    if (sheet != null)
                    {
                        int sequence = (int)c.Sequence[i];
                        sheet.Sample(sequence, age * rate, out rectA, out rectB, out blend);
                        if (!blendFrames) blend = 0f;
                    }
                    Color32 tailColor = headColor;
                    tailColor.a = (byte)Mathf.Clamp(Mathf.RoundToInt(headColor.a * alphaTail), 0, 255);
                    float headRadius = radius * unit;
                    float tailRadius = radius * radiusTail * unit;

                    int first = b.VertexCount;
                    for (int corner = 0; corner < 4; corner++)
                    {
                        float cx = CornerX[corner], cy = CornerY[corner];
                        bool isHead = cy > 0f;
                        float ux = cx, uy = cy;
                        SourceParticleMeshBuilder.RotateCorner(textureRotation, ref ux, ref uy);
                        Vector2 a = SourceParticleMeshBuilder.RectUv(rectA, ux, uy);
                        Vector2 bb = SourceParticleMeshBuilder.RectUv(rectB, ux, uy);
                        float r = isHead ? headRadius : tailRadius;
                        v.position = isHead ? head : tail;
                        v.color = isHead ? headColor : tailColor;
                        v.uv0 = new Vector4(a.x, a.y, bb.x, bb.y);
                        v.uv1 = v.uv0;
                        v.uv2 = new Vector4(cx, cy, SourceParticleMeshBuilder.ModeRibbon, blend);
                        v.uv3 = new Vector4(r, 0f, blend, 0f);
                        v.uv4 = new Vector4(tangent.x, tangent.y, tangent.z, 0f);
                        b.AddVertex(ref v, r);
                    }
                    b.AddQuad(first, first + 1, first + 2, first + 3);
                }
            }
        }

        /// <summary>C_OP_RenderRope: a Catmull-Rom ribbon through the particles in creation order.</summary>
        private sealed class RenderRope : SourceRendererFunction
        {
            private int subdivisions;
            private float texelSize, scrollRate, textureOffset;
            private int[] ids = new int[64];
            private int[] order = new int[64];

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                subdivisions = Mathf.Max(1, f.GetInt("subdivision_count", 3));
                texelSize = f.GetFloat("texel_size", 4f);
                if (texelSize <= 0f) texelSize = 1f;
                scrollRate = f.GetFloat("texture_scroll_rate", 0f);
                textureOffset = f.GetFloat("texture_offset", 0f);
                ConfigureVisibility(f);
            }

            public override void Render(SourceParticleCollection c, SourceParticleMeshBuilder b, SourceRenderContext ctx, float strength)
            {
                int n = c.Count;
                if (n < 2) return;
                float alphaScale, radiusScale;
                ComputeVisibility(c, ctx, out alphaScale, out radiusScale);
                float alphaMul = strength * alphaScale;
                if (alphaMul <= 0f) return;
                if (ids.Length < n)
                {
                    ids = new int[Mathf.Max(n, ids.Length * 2)];
                    order = new int[ids.Length];
                }
                for (int i = 0; i < n; i++)
                {
                    ids[i] = c.ParticleId[i];
                    order[i] = i;
                }
                Array.Sort(ids, order, 0, n);

                SourcePcfMaterial info = c.MaterialInfo;
                float alphaTail = info != null ? info.alphaTrailFade : 1f;
                float radiusTail = info != null ? info.radiusTrailFade : 1f;
                float textureHeight = info != null && info.textureHeight > 0 ? info.textureHeight : 256f;
                float unit = c.Space.unitScale;
                int textureRotation = SourceParticleMeshBuilder.GetTextureRotation(info);
                float repeatUnits;
                int mapping = SourceParticleMeshBuilder.GetRopeMode(info, out repeatUnits);

                // Pass 1: sample the Catmull-Rom spline through the particles.
                int samples = (n - 1) * subdivisions + 1;
                if (points.Length < samples)
                {
                    points = new Vector3[Mathf.Max(samples, points.Length * 2)];
                    distances = new float[points.Length];
                }
                float total = 0f;
                for (int s = 0; s < samples; s++)
                {
                    int segment = Mathf.Min(s / subdivisions, n - 2);
                    float t = (s - segment * subdivisions) / (float)subdivisions;
                    points[s] = CatmullRom(RenderPosition(c, ctx, order[Mathf.Max(segment - 1, 0)]), RenderPosition(c, ctx, order[segment]),
                        RenderPosition(c, ctx, order[segment + 1]), RenderPosition(c, ctx, order[Mathf.Min(segment + 2, n - 1)]), t);
                    if (s > 0) total += (points[s] - points[s - 1]).magnitude;
                    distances[s] = total;
                }

                // Texture coordinate along the rope. Source scales by texel_size * texture height; very small
                // texel sizes squash the texture into a flat bar, so Auto stretches it along the rope instead.
                float sourceSpan = texelSize * textureHeight;
                if (mapping == 0) mapping = sourceSpan < 1f ? 2 : 1;
                float span = mapping == 2 ? Mathf.Max(total, 1f) : mapping == 3 ? repeatUnits : sourceSpan;
                float vOffset = (scrollRate * c.CurTime + (mapping == 1 ? textureOffset : 0f)) / span;

                // Pass 2: build the camera-facing ribbon.
                b.Reserve(samples * 2, (samples - 1) * 6);
                SourceParticleVertex v = new SourceParticleVertex();
                int previousFirst = -1;
                for (int s = 0; s < samples; s++)
                {
                    int segment = Mathf.Min(s / subdivisions, n - 2);
                    float t = (s - segment * subdivisions) / (float)subdivisions;
                    int i1 = order[segment];
                    int i2 = order[segment + 1];
                    Vector3 p = points[s];
                    Vector3 tangentSource = s + 1 < samples ? points[s + 1] - p : p - points[Mathf.Max(0, s - 1)];

                    float along = samples > 1 ? s / (float)(samples - 1) : 0f;
                    // Source ropes (CBeamSegDraw) use the particle radius as the full beam width.
                    float radius = 0.5f * Mathf.Lerp(c.Radius[i1], c.Radius[i2], t) * radiusScale * Mathf.Lerp(1f, radiusTail, along) * unit;
                    Vector3 tint = Vector3.Lerp(c.Tint[i1], c.Tint[i2], t);
                    float alpha = Mathf.Lerp(c.Alpha[i1] * c.Alpha2[i1], c.Alpha[i2] * c.Alpha2[i2], t) * alphaMul * Mathf.Lerp(1f, alphaTail, along);
                    Color32 color = SourceParticleMeshBuilder.ToColor(tint, alpha);
                    Vector3 tangent = M.SourceToUnityDir(tangentSource);
                    if (tangent.sqrMagnitude > 1e-12f) tangent.Normalize();
                    Vector3 position = c.Space.ToUnity(p);
                    float vCoord = distances[s] / span + vOffset;

                    int first = b.VertexCount;
                    for (int side = 0; side < 2; side++)
                    {
                        float cx = side == 0 ? -1f : 1f;
                        Vector2 uv = RopeUv(textureRotation, side, vCoord);
                        v.position = position;
                        v.color = color;
                        v.uv0 = new Vector4(uv.x, uv.y, uv.x, uv.y);
                        v.uv1 = v.uv0;
                        v.uv2 = new Vector4(cx, 0f, SourceParticleMeshBuilder.ModeRibbon, 0f);
                        v.uv3 = new Vector4(radius, 0f, 0f, 0f);
                        v.uv4 = new Vector4(tangent.x, tangent.y, tangent.z, 0f);
                        b.AddVertex(ref v, radius);
                    }
                    if (previousFirst >= 0) b.AddQuad(previousFirst, previousFirst + 1, first + 1, first);
                    previousFirst = first;
                }
            }

            private Vector3[] points = new Vector3[64];
            private float[] distances = new float[64];

            /// <summary>Rope UVs: u across the rope, v along it, optionally turned by Texture Orientation.</summary>
            private static Vector2 RopeUv(int quarterTurns, float across, float along)
            {
                switch (quarterTurns & 3)
                {
                    case 1: return new Vector2(along, 1f - across);
                    case 2: return new Vector2(1f - across, -along);
                    case 3: return new Vector2(-along, across);
                    default: return new Vector2(across, along);
                }
            }

            private static Vector3 CatmullRom(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, float t)
            {
                float t2 = t * t;
                float t3 = t2 * t;
                return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3);
            }
        }

        /// <summary>C_OP_RenderScreenVelocityRotate: points sprites along their on-screen motion.</summary>
        private sealed class RenderScreenVelocityRotate : SourceRendererFunction
        {
            private float rate, forwardAngle;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                rate = f.GetFloat("rotate_rate(dps)", 0f) * Mathf.Deg2Rad;
                forwardAngle = f.GetFloat("forward_angle", -90f) * Mathf.Deg2Rad;
            }

            public override void Render(SourceParticleCollection c, SourceParticleMeshBuilder b, SourceRenderContext ctx, float strength)
            {
                if (ctx.camera == null) return;
                Matrix4x4 view = ctx.camera.worldToCameraMatrix;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 screen = view.MultiplyVector(M.SourceToUnityDir(c.Xyz[i] - c.PrevXyz[i]));
                    if (screen.x * screen.x + screen.y * screen.y < 1e-12f) continue;
                    float target = Mathf.Atan2(screen.y, screen.x) + forwardAngle;
                    if (rate <= 0f) c.Rotation[i] = target;
                    else c.Rotation[i] = Mathf.MoveTowardsAngle(c.Rotation[i] * Mathf.Rad2Deg, target * Mathf.Rad2Deg, rate * Mathf.Rad2Deg * c.Dt) * Mathf.Deg2Rad;
                }
            }
        }
    }

    /// <summary>Unity-side helpers for model sampling (Position on Model) and light sampling (Color Random tint).</summary>
    internal static class SourceParticleModelSampler
    {
        private sealed class Cache
        {
            public int frame = -1;
            public Renderer renderer;
            public Mesh baked;
            public Vector3[] vertices;
            public int[] triangles;
            public Matrix4x4 localToWorld;
        }

        private static readonly Dictionary<Transform, Cache> caches = new Dictionary<Transform, Cache>();

        public static bool TrySample(SourceParticleCollection c, int cp, ref SourceRandom rng, out Vector3 sourcePoint)
        {
            sourcePoint = Vector3.zero;
            Transform owner = cp >= 0 && cp < SourceParticleCollection.MaxControlPoints ? c.ControlPointObjects[cp] : null;
            if (owner == null) return false;
            Cache cache;
            if (!caches.TryGetValue(owner, out cache))
            {
                cache = new Cache();
                caches[owner] = cache;
            }
            if (cache.frame != Time.frameCount)
            {
                cache.frame = Time.frameCount;
                if (!Refresh(owner, cache)) return false;
            }
            if (cache.vertices == null || cache.triangles == null || cache.triangles.Length < 3) return false;
            int triangle = (int)(rng.NextUInt() % (uint)(cache.triangles.Length / 3)) * 3;
            Vector3 a = cache.vertices[cache.triangles[triangle]];
            Vector3 b = cache.vertices[cache.triangles[triangle + 1]];
            Vector3 d = cache.vertices[cache.triangles[triangle + 2]];
            float u = rng.Float01(), w = rng.Float01();
            if (u + w > 1f)
            {
                u = 1f - u;
                w = 1f - w;
            }
            Vector3 local = a + (b - a) * u + (d - a) * w;
            sourcePoint = c.Space.ToSource(cache.localToWorld.MultiplyPoint3x4(local));
            return true;
        }

        private static bool Refresh(Transform owner, Cache cache)
        {
            try
            {
                if (cache.renderer == null)
                {
                    cache.renderer = owner.GetComponentInChildren<SkinnedMeshRenderer>();
                    if (cache.renderer == null)
                    {
                        MeshFilter filter = owner.GetComponentInChildren<MeshFilter>();
                        if (filter != null) cache.renderer = filter.GetComponent<MeshRenderer>();
                    }
                }
                if (cache.renderer == null) return false;
                SkinnedMeshRenderer skinned = cache.renderer as SkinnedMeshRenderer;
                if (skinned != null)
                {
                    if (cache.baked == null) cache.baked = new Mesh { name = "SourceParticleModelSample", hideFlags = HideFlags.HideAndDontSave };
                    skinned.BakeMesh(cache.baked, true);
                    cache.vertices = cache.baked.vertices;
                    if (cache.triangles == null) cache.triangles = cache.baked.triangles;
                    Transform t = skinned.transform;
                    cache.localToWorld = Matrix4x4.TRS(t.position, t.rotation, Vector3.one);
                    return true;
                }
                MeshFilter mf = cache.renderer.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) return false;
                if (cache.vertices == null)
                {
                    cache.vertices = mf.sharedMesh.vertices;
                    cache.triangles = mf.sharedMesh.triangles;
                }
                cache.localToWorld = mf.transform.localToWorldMatrix;
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static Color SampleLighting(Vector3 unityPosition)
        {
            try
            {
                UnityEngine.Rendering.SphericalHarmonicsL2 sh;
                LightProbes.GetInterpolatedProbe(unityPosition, null, out sh);
                Vector3[] directions = { Vector3.up };
                Color[] results = new Color[1];
                sh.Evaluate(directions, results);
                Color c = results[0];
                if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.gamma;
                return c;
            }
            catch (Exception)
            {
                return RenderSettings.ambientLight;
            }
        }
    }
}
