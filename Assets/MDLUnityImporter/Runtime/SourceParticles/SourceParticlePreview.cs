// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>One mesh + material pair produced for a preview camera.</summary>
    public struct SourceParticlePreviewDraw
    {
        public Mesh mesh;
        public Material material;
        public MaterialPropertyBlock properties;
    }

    /// <summary>
    /// Self-contained simulation of one PCF particle system for editor previews (no GameObject needed).
    /// Control point 0 sits at the origin; other control points are placed 1 m apart along +Z.
    /// </summary>
    public sealed class SourceParticlePreview : IDisposable
    {
        private readonly SourcePcfAsset asset;
        private readonly int definition;
        private readonly SourceParticleSpace space = new SourceParticleSpace { enableCollision = false };
        private readonly SourceParticleMeshBuilder builder = new SourceParticleMeshBuilder();
        private readonly SourceRenderContext context = new SourceRenderContext();
        private readonly List<Mesh> meshes = new List<Mesh>();
        private readonly List<int[]> capacities = new List<int[]>();
        private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
        private SourceParticleCollection root;
        private float accumulator;
        private uint seed;
        // Child-only systems ("Position From Parent Particles" etc.) emit nothing on their own. Like SFM shows them
        // inside the effect, the preview runs the top parent and draws only this system (and its own children).
        private readonly int simulated;
        private readonly List<SourceParticleCollection> shown = new List<SourceParticleCollection>();
        private float emptyTime;
        private bool hadParticles;

        public float SimulationRate = 30f;
        public float Time { get; private set; }
        public int ParticleCount { get { int n = 0; foreach (SourceParticleCollection c in shown) n += c.Count; return n; } }
        public bool IsFinished { get { return root == null || root.IsFinished(); } }
        public int DefinitionIndex { get { return definition; } }
        /// <summary>True when it is worth restarting: finished, or nothing drawn for a while after the effect played.</summary>
        public bool WantsRestart { get { return IsFinished || (hadParticles && emptyTime > 0.3f) || (!hadParticles && Time > 12f) || Time > 60f; } }
        /// <summary>The definition actually simulated (a parent effect for child-only systems).</summary>
        public int SimulatedDefinition { get { return simulated; } }

        public SourceParticlePreview(SourcePcfAsset asset, int definition, uint seed = 1u)
        {
            this.asset = asset;
            this.definition = definition;
            this.seed = seed;
            simulated = TopParent(asset, definition);
            Restart();
        }

        /// <summary>The top-most system that spawns <paramref name="definition"/> as a child (itself if none).</summary>
        public static int TopParent(SourcePcfAsset asset, int definition)
        {
            if (asset == null || asset.definitions == null) return definition;
            int current = definition;
            HashSet<int> seen = new HashSet<int> { current };
            while (true)
            {
                int parent = -1;
                for (int i = 0; i < asset.definitions.Length; i++)
                {
                    SourcePcfDefinition d = asset.definitions[i];
                    if (d == null || d.children == null || seen.Contains(i)) continue;
                    foreach (SourcePcfChild c in d.children)
                        if (c != null && c.definition == current) { parent = i; break; }
                    if (parent >= 0) break;
                }
                if (parent < 0) return current;
                seen.Add(parent);
                current = parent;
            }
        }

        public void Restart()
        {
            root = null;
            Time = 0f;
            accumulator = 0f;
            if (asset == null || asset.GetDefinition(definition) == null) return;
            space.unitScale = 0.01f;
            root = new SourceParticleCollection(asset, simulated, space, seed++ * 2654435761u + (uint)definition);
            for (int i = 0; i < 16; i++)
                root.SetControlPoint(i, new Vector3(i == 0 ? 0f : 100f * i, 0f, 0f), new Vector3(1f, 0f, 0f), new Vector3(0f, 1f, 0f), new Vector3(0f, 0f, 1f), null);
            root.ResetControlPointHistory();
            emptyTime = 0f;
            hadParticles = false;
            shown.Clear();
            Collect(root, simulated == definition);
        }

        /// <summary>The random seed of the current run: a new preview made with it plays the same run again.</summary>
        public uint Seed { get { return seed - 1u; } }

        /// <summary>Plays the current run again from the start up to a time, so scrubbing and editing don't reshuffle the particles.</summary>
        public void Seek(float seconds)
        {
            seed--;
            Restart();
            float step = 1f / Mathf.Max(1f, SimulationRate);
            while (root != null && Time < seconds)
            {
                root.Simulate(step);
                Time += step;
                TrackEmpty(step);
            }
        }

        private void Collect(SourceParticleCollection c, bool inside)
        {
            inside |= c.DefinitionIndex == definition;
            if (inside) shown.Add(c);
            foreach (SourceParticleCollection child in c.Children) Collect(child, inside);
        }

        private void TrackEmpty(float dt)
        {
            if (ParticleCount > 0) { hadParticles = true; emptyTime = 0f; }
            else emptyTime += dt;
        }

        /// <summary>Advances at a fixed rate; returns false if nothing is simulated.</summary>
        public bool Simulate(float deltaTime)
        {
            if (root == null) return false;
            float step = 1f / Mathf.Max(1f, SimulationRate);
            accumulator += Mathf.Min(deltaTime, 0.25f);
            bool any = false;
            while (accumulator >= step)
            {
                root.Simulate(step);
                Time += step;
                accumulator -= step;
                TrackEmpty(step);
                any = true;
            }
            return any;
        }

        /// <summary>Simulates straight to a time (used to show a representative frame in thumbnails).</summary>
        public void Warm(float seconds)
        {
            float step = 1f / Mathf.Max(1f, SimulationRate);
            for (float t = 0f; t < seconds; t += step)
            {
                if (root == null) return;
                root.Simulate(step);
                Time += step;
            }
        }

        /// <summary>World-space (Unity) bounds of the live particles, including their radius.</summary>
        public Bounds ComputeBounds()
        {
            bool has = false;
            Bounds bounds = new Bounds(Vector3.zero, Vector3.one * 0.5f);
            if (root == null) return bounds;
            shown.ForEach(c =>
            {
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 p = space.ToUnity(c.Xyz[i]);
                    float r = Mathf.Min(c.Radius[i] * space.unitScale, 50f);
                    Bounds b = new Bounds(p, Vector3.one * r * 2f);
                    if (!has) { bounds = b; has = true; }
                    else bounds.Encapsulate(b);
                }
            });
            return bounds;
        }

        /// <summary>Builds the meshes for one camera. The results stay valid until the next call.</summary>
        public void BuildDraws(Camera camera, List<SourceParticlePreviewDraw> output)
        {
            output.Clear();
            if (root == null || camera == null) return;
            Transform t = camera.transform;
            context.camera = camera;
            context.cameraPositionUnity = t.position;
            context.cameraForwardUnity = t.forward;
            context.cameraRightUnity = t.right;
            context.cameraUpUnity = t.up;
            context.cameraPositionSource = space.ToSource(t.position);
            context.interpolation = 1f;
            context.interpolate = false;
            space.cameraPositionUnity = t.position;
            space.cameraForwardUnity = t.forward;
            space.hasCamera = true;
            properties.SetFloat("_SourceUnitScale", space.unitScale);

            int index = 0;
            foreach (SourceParticleCollection c in shown)
            {
                if (c.Count == 0) continue;
                builder.Clear();
                float strength;
                for (int r = 0; r < c.Renderers.Length; r++)
                    if (c.Renderers[r].ShouldRun(c, out strength)) c.Renderers[r].Render(c, builder, context, strength);
                if (builder.IndexCount == 0) continue;
                while (meshes.Count <= index)
                {
                    meshes.Add(new Mesh { name = "SourceParticlePreview", hideFlags = HideFlags.HideAndDontSave });
                    capacities.Add(new int[2]);
                }
                int[] capacity = capacities[index];
                if (!builder.Apply(meshes[index], ref capacity[0], ref capacity[1])) continue;
                Material material = c.MaterialInfo != null && c.MaterialInfo.material != null ? c.MaterialInfo.material : SourceParticleSystem.GetFallbackMaterial();
                output.Add(new SourceParticlePreviewDraw { mesh = meshes[index], material = material, properties = properties });
                index++;
            }
        }

        public void Dispose()
        {
            foreach (Mesh mesh in meshes) if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
            meshes.Clear();
            root = null;
        }
    }
}
