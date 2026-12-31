// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>
    /// The baked ambient light of an imported Source map: VRAD's per-leaf ambient cubes (LUMP_LEAF_AMBIENT_LIGHTING),
    /// looked up exactly like the engine does for models - find the BSP leaf the point is in, then blend that leaf's
    /// samples by 1 / (distance^2 + 1). This is what makes a prop inside a dark shack dark in SFM while the same
    /// prop outside gets the blue sky fill. <see cref="SourceBspAmbientReceiver"/> feeds it to renderers as their
    /// own spherical-harmonics ambient, so Unity's single flat scene ambient no longer lights everything the same.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class SourceBspAmbientLighting : MonoBehaviour
    {
        [Tooltip("Ambient cubes, leaves and the BSP tree, written by the map importer (<map>_Ambient.bytes).")]
        public TextAsset ambientData;
        [Tooltip("Source units -> Unity units used when the map was imported.")]
        public float sourceScale = 0.01f;
        [Tooltip("Multiplies the map's ambient (1 = as baked by VRAD).")]
        [Range(0f, 4f)] public float intensity = 1f;

        [Header("Ambient boost (Source r_ambientboost)")]
        [Tooltip("Like Source's r_ambientboost (on by default in SFM): a model standing somewhere dark gets its ambient " +
                 "raised so it stays readable, instead of turning black.")]
        public bool ambientBoost = true;
        [Tooltip("r_ambientmin: average ambient below which the boost starts.")]
        [Range(0f, 1f)] public float ambientMin = 0.3f;
        [Tooltip("r_ambientfactor: the most the ambient is multiplied by.")]
        [Range(1f, 10f)] public float ambientFactor = 5f;
        [Tooltip("Least ambient brightness for a model where VRAD baked (almost) none (sealed rooms). Only its brightness " +
                 "is used: it is added as grey, so it never tints props. Set by the importer from light_environment's ambient.")]
        public Color ambientFloor = new Color(0.03f, 0.04f, 0.06f, 1f);

        private static readonly List<SourceBspAmbientLighting> Active = new List<SourceBspAmbientLighting>();

        // Decoded caches: NonSerialized, or the editor's domain reload would carry them (stale) across recompiles
        // and they would be written into scenes and prefabs.
        [NonSerialized] private bool loaded;
        [NonSerialized] private Vector4[] planes;      // xyz normal, w dist (Source space)
        [NonSerialized] private int[] nodes;           // plane, child0, child1
        [NonSerialized] private int[] leafFirst, leafCount;
        [NonSerialized] private Vector3[] samplePos;   // Source space
        [NonSerialized] private Vector3[] sampleCube;  // 6 per sample: +X -X +Y -Y +Z -Z, linear
        [NonSerialized] private int headNode;

        private void OnEnable() { if (!Active.Contains(this)) Active.Add(this); }
        private void OnDisable() { Active.Remove(this); }

        // Editing intensity / boost in the inspector re-lights every prop and character straight away.
        private void OnValidate() { SourceBspAmbientReceiver.RefreshAll(); }

        /// <summary>The map ambient that should light a point: the map it is inside, else the first active one.</summary>
        public static SourceBspAmbientLighting Find(Vector3 worldPosition)
        {
            // Outside Play mode OnDisable does not run, so deleted maps (an import's temporary copy, a closed scene) stay
            // in the list; with only dead entries left the live map was never looked for and everything stayed grey.
            for (int i = Active.Count - 1; i >= 0; i--) if (Active[i] == null) Active.RemoveAt(i);
            if (Active.Count == 0)
                foreach (SourceBspAmbientLighting map in FindObjectsOfType<SourceBspAmbientLighting>())
                    if (map.isActiveAndEnabled && !Active.Contains(map)) Active.Add(map);
            SourceBspAmbientLighting fallback = null;
            for (int i = 0; i < Active.Count; i++)
            {
                SourceBspAmbientLighting map = Active[i];
                if (map == null || !map.EnsureLoaded()) continue;
                if (fallback == null) fallback = map;
                if (map.LeafSampleCount(map.ToSource(map.transform, worldPosition)) > 0) return map;
            }
            return fallback;
        }

        public bool IsReady { get { return EnsureLoaded(); } }

        /// <summary>
        /// Fills <paramref name="cube"/> (6 colours, Source axis order) with the ambient at a point. frame is the
        /// transform whose local space is the map's own space (the map root, or the 3D-skybox room when it is drawn
        /// scaled up around the map).
        /// </summary>
        public bool SampleCube(Transform frame, Vector3 worldPosition, Vector3[] cube)
        {
            if (!EnsureLoaded() || cube == null || cube.Length < 6) return false;
            Vector3 p = ToSource(frame != null ? frame : transform, worldPosition);
            int leaf = FindLeaf(p);
            int first = 0, count = 0;
            if (leaf >= 0 && leaf < leafFirst.Length) { first = leafFirst[leaf]; count = leafCount[leaf]; }
            for (int k = 0; k < 6; k++) cube[k] = Vector3.zero;
            float total = 0f;
            if (count > 0)
            {
                for (int s = first; s < first + count; s++) Accumulate(s, p, cube, ref total);
            }
            else
            {
                // A leaf without samples (small leaves next to brushes, or inside solid): blend the few nearest
                // samples, which belong to the neighbouring leaves of the same room in practice.
                const int Nearest = 4;
                int[] best = { -1, -1, -1, -1 };
                float[] bestDistance = { float.MaxValue, float.MaxValue, float.MaxValue, float.MaxValue };
                for (int s = 0; s < samplePos.Length; s++)
                {
                    float d = (samplePos[s] - p).sqrMagnitude;
                    if (d >= bestDistance[Nearest - 1]) continue;
                    int slot = Nearest - 1;
                    while (slot > 0 && d < bestDistance[slot - 1]) { bestDistance[slot] = bestDistance[slot - 1]; best[slot] = best[slot - 1]; slot--; }
                    bestDistance[slot] = d;
                    best[slot] = s;
                }
                for (int i = 0; i < Nearest; i++) if (best[i] >= 0) Accumulate(best[i], p, cube, ref total);
            }
            if (total <= 0f) return false;
            float scale = intensity / total;
            for (int k = 0; k < 6; k++) cube[k] *= scale;
            if (ambientBoost) Boost(cube);
            return true;
        }

        private void Boost(Vector3[] cube)
        {
            float average = 0f;
            for (int k = 0; k < 6; k++) average += (cube[k].x * 0.2126f + cube[k].y * 0.7152f + cube[k].z * 0.0722f) / 6f;
            if (average >= ambientMin) return;
            if (average > 1e-4f)
            {
                float factor = Mathf.Min(ambientFactor, ambientMin / average);
                for (int k = 0; k < 6; k++) cube[k] *= factor;
            }
            // The floor only lifts brightness, in grey: a per-channel max with a sky-coloured floor tinted every
            // prop in a dark room blue (the blue channel was clamped up while red and green came from VRAD).
            float floor = Luminance(ambientFloor) * intensity;
            for (int k = 0; k < 6; k++)
            {
                float lum = cube[k].x * 0.2126f + cube[k].y * 0.7152f + cube[k].z * 0.0722f;
                if (lum < floor) cube[k] += Vector3.one * (floor - lum);
            }
        }

        private static float Luminance(Color c) { return c.r * 0.2126f + c.g * 0.7152f + c.b * 0.0722f; }

        /// <summary>The dark-room floor for a map whose light_environment ambient (sky light, linear) is <paramref name="sky"/>: grey, a quarter of its brightness.</summary>
        public static Color FloorFromSky(Color sky)
        {
            float l = Luminance(sky) * 0.25f;
            return new Color(l, l, l, 1f);
        }

        /// <summary>
        /// The flat scene ambient (gamma, for RenderSettings) for things the map's ambient cubes do not light. The
        /// light_environment ambient is the SKY's light - deep blue on day maps - which Source only bakes into the
        /// ambient cubes where the sky is seen. Used flat, from every side, it turned everything blue; keep its
        /// brightness and a hint of its colour.
        /// </summary>
        public static Color SceneAmbientFromSky(Color sky)
        {
            float l = Luminance(sky);
            Color grey = new Color(l, l, l, 1f);
            Color c = Color.Lerp(grey, new Color(sky.r, sky.g, sky.b, 1f), 0.25f) * 0.6f;
            c = c.gamma;
            c.a = 1f;
            return c;
        }

        private void Accumulate(int sample, Vector3 p, Vector3[] cube, ref float total)
        {
            float w = 1f / ((samplePos[sample] - p).sqrMagnitude + 1f);
            for (int k = 0; k < 6; k++) cube[k] += sampleCube[sample * 6 + k] * w;
            total += w;
        }

        private Vector3 ToSource(Transform frame, Vector3 worldPosition)
        {
            Vector3 local = frame.InverseTransformPoint(worldPosition) / Mathf.Max(1e-6f, sourceScale);
            // Unity (x, y, z) = Source (-y, z, x)
            return new Vector3(local.z, -local.x, local.y);
        }

        private int LeafSampleCount(Vector3 sourcePoint)
        {
            int leaf = FindLeaf(sourcePoint);
            return leaf >= 0 && leaf < leafCount.Length ? leafCount[leaf] : 0;
        }

        private int FindLeaf(Vector3 p)
        {
            int node = headNode, guard = 0;
            int nodeCount = nodes.Length / 3;
            while (node >= 0)
            {
                if (node >= nodeCount || guard++ > 8192) return -1;
                int plane = nodes[node * 3];
                if (plane < 0 || plane >= planes.Length) return -1;
                Vector4 pl = planes[plane];
                float d = pl.x * p.x + pl.y * p.y + pl.z * p.z - pl.w;
                node = d >= 0f ? nodes[node * 3 + 1] : nodes[node * 3 + 2];
            }
            return -node - 1;
        }

        private bool EnsureLoaded()
        {
            if (loaded) return samplePos != null;
            loaded = true;
            if (ambientData == null) return false;
            try { Parse(ambientData.bytes); }
            catch (Exception exception)
            {
                Debug.LogWarning("SFM Studio: could not read the map ambient data: " + exception.Message, this);
                samplePos = null;
            }
            return samplePos != null;
        }

        /// <summary>Re-reads <see cref="ambientData"/> (after a re-import).</summary>
        public void Reload() { loaded = false; samplePos = null; }

        // Layout (little endian): "SBAL", version 1, headNode, planeCount, nodeCount, leafCount, sampleCount,
        // planes (4 floats), nodes (3 ints), leaves (first, count as ints), samples (3 floats + 6 x RGBE32).
        private void Parse(byte[] data)
        {
            int at = 0;
            if (data == null || data.Length < 28 || data[0] != 'S' || data[1] != 'B' || data[2] != 'A' || data[3] != 'L')
                throw new FormatException("not an SFM Studio ambient file");
            at = 4;
            int version = I32(data, ref at);
            if (version != 1) throw new FormatException("unknown version " + version);
            headNode = I32(data, ref at);
            int planeCount = I32(data, ref at), nodeCount = I32(data, ref at), leafs = I32(data, ref at), samples = I32(data, ref at);
            planes = new Vector4[planeCount];
            for (int i = 0; i < planeCount; i++) planes[i] = new Vector4(F32(data, ref at), F32(data, ref at), F32(data, ref at), F32(data, ref at));
            nodes = new int[nodeCount * 3];
            for (int i = 0; i < nodes.Length; i++) nodes[i] = I32(data, ref at);
            leafFirst = new int[leafs];
            leafCount = new int[leafs];
            for (int i = 0; i < leafs; i++) { leafFirst[i] = I32(data, ref at); leafCount[i] = I32(data, ref at); }
            samplePos = new Vector3[samples];
            sampleCube = new Vector3[samples * 6];
            for (int i = 0; i < samples; i++)
            {
                samplePos[i] = new Vector3(F32(data, ref at), F32(data, ref at), F32(data, ref at));
                for (int k = 0; k < 6; k++)
                {
                    // Ambient cubes decode like the engine's ColorRGBExp32ToVector: rgb * 2^exp, WITHOUT the /255
                    // lightmaps use (their exponents are 8 lower to make up for it).
                    float m = Mathf.Pow(2f, (sbyte)data[at + 3]);
                    sampleCube[i * 6 + k] = new Vector3(data[at] * m, data[at + 1] * m, data[at + 2] * m);
                    at += 4;
                }
            }
        }

        private static int I32(byte[] d, ref int at) { int v = BitConverter.ToInt32(d, at); at += 4; return v; }
        private static float F32(byte[] d, ref int at) { float v = BitConverter.ToSingle(d, at); at += 4; return v; }

        // ------------------------------------------------------------------ ambient cube -> spherical harmonics

        private static Vector3[] fitDirections;
        private static float[,] fitSolve; // 9 x N least-squares solve matrix

        /// <summary>
        /// The L2 spherical harmonics whose Unity evaluation (ShadeSH9, what surface shaders use as ambient) equals
        /// Source's ambient-cube shading: sum over axes of n_i^2 * cube[axis, sign]. That function is quadratic in the
        /// normal, so L2 represents it exactly; the fit is a small least-squares solve against Unity's own
        /// evaluation, so it matches whatever constants Unity bakes into the shader coefficients.
        /// </summary>
        public static SphericalHarmonicsL2 CubeToSH(Vector3[] cube)
        {
            EnsureFit();
            SphericalHarmonicsL2 sh = new SphericalHarmonicsL2();
            int n = fitDirections.Length;
            for (int channel = 0; channel < 3; channel++)
            {
                for (int k = 0; k < 9; k++)
                {
                    float c = 0f;
                    for (int i = 0; i < n; i++) c += fitSolve[k, i] * CubeAt(cube, fitDirections[i])[channel];
                    sh[channel, k] = c;
                }
            }
            return sh;
        }

        private static Vector3 CubeAt(Vector3[] cube, Vector3 unityNormal)
        {
            // Unity normal -> Source axes: Source (x, y, z) = Unity (z, -x, y)
            Vector3 n = new Vector3(unityNormal.z, -unityNormal.x, unityNormal.y);
            Vector3 sq = new Vector3(n.x * n.x, n.y * n.y, n.z * n.z);
            return sq.x * (n.x >= 0f ? cube[0] : cube[1]) + sq.y * (n.y >= 0f ? cube[2] : cube[3]) + sq.z * (n.z >= 0f ? cube[4] : cube[5]);
        }

        private static void EnsureFit()
        {
            if (fitSolve != null) return;
            List<Vector3> dirs = new List<Vector3>();
            for (int x = -1; x <= 1; x++)
                for (int y = -1; y <= 1; y++)
                    for (int z = -1; z <= 1; z++)
                        if (x != 0 || y != 0 || z != 0) dirs.Add(new Vector3(x, y, z).normalized);
            fitDirections = dirs.ToArray();
            int n = fitDirections.Length;
            // B[i, k] = Unity evaluation of basis coefficient k at direction i.
            float[,] b = new float[n, 9];
            Color[] results = new Color[n];
            for (int k = 0; k < 9; k++)
            {
                SphericalHarmonicsL2 basis = new SphericalHarmonicsL2();
                basis[0, k] = 1f;
                basis.Evaluate(fitDirections, results);
                for (int i = 0; i < n; i++) b[i, k] = results[i].r;
            }
            // solve = (B^T B)^-1 B^T
            double[,] m = new double[9, 18];
            for (int r = 0; r < 9; r++)
            {
                for (int c = 0; c < 9; c++)
                {
                    double s = 0;
                    for (int i = 0; i < n; i++) s += b[i, r] * b[i, c];
                    m[r, c] = s;
                }
                m[r, 9 + r] = 1;
            }
            for (int col = 0; col < 9; col++)
            {
                int pivot = col;
                for (int r = col + 1; r < 9; r++) if (Math.Abs(m[r, col]) > Math.Abs(m[pivot, col])) pivot = r;
                for (int c = 0; c < 18; c++) { double t = m[col, c]; m[col, c] = m[pivot, c]; m[pivot, c] = t; }
                double div = m[col, col];
                if (Math.Abs(div) < 1e-12) div = 1e-12;
                for (int c = 0; c < 18; c++) m[col, c] /= div;
                for (int r = 0; r < 9; r++)
                {
                    if (r == col) continue;
                    double f = m[r, col];
                    if (f == 0) continue;
                    for (int c = 0; c < 18; c++) m[r, c] -= f * m[col, c];
                }
            }
            fitSolve = new float[9, n];
            for (int k = 0; k < 9; k++)
                for (int i = 0; i < n; i++)
                {
                    double s = 0;
                    for (int j = 0; j < 9; j++) s += m[k, 9 + j] * b[i, j];
                    fitSolve[k, i] = (float)s;
                }
        }
    }
}
