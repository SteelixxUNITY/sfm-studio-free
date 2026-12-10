// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>
    /// Lights the renderers under this object with the Source map's baked ambient (see
    /// <see cref="SourceBspAmbientLighting"/>) instead of Unity's one flat scene ambient - like Source lights
    /// models with the ambient cube of the spot they stand in. Map props get one per prop (static);
    /// an imported SFM session gets one that follows its animated characters (dynamic, per renderer).
    /// The sun and map lights still light them in real time, as in Source.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("SFM Studio/Source Map Ambient Receiver")]
    public sealed class SourceBspAmbientReceiver : MonoBehaviour
    {
        public enum SampleMode
        {
            [Tooltip("One ambient for everything below, at the centre of its bounds (a prop).")]
            WholeObject,
            [Tooltip("Each renderer gets the ambient at its own centre (a whole session with several characters).")]
            EachRenderer
        }

        public SampleMode mode = SampleMode.WholeObject;
        [Tooltip("Follow moving / animated renderers. Off: sampled once (static map props).")]
        public bool dynamic;
        [Tooltip("Optional: the map to sample. Empty = the map the object stands in.")]
        public SourceBspAmbientLighting map;
        [Tooltip("Turn off the Source shader's constant 'Source Ambient Fill' - the map ambient replaces it.")]
        public bool replaceAmbientFill = true;
        [Tooltip("A map static prop whose meshes carry VRAD's baked vertex lighting (vertex colours): it is lit by that " +
                 "alone, like Source draws static props, instead of the ambient cube and real-time lights.")]
        public bool bakedStaticLighting;

        // Every enabled receiver: dynamic ones re-sample when they move, static ones until they have been lit once
        // (a prop can be enabled before the map's ambient is, e.g. after a reload).
        private static readonly List<SourceBspAmbientReceiver> DynamicReceivers = new List<SourceBspAmbientReceiver>();
        [System.NonSerialized] private bool applied;
        private static bool hooked;
        private static readonly int AmbientLiftId = Shader.PropertyToID("_AmbientLift");
        private static readonly int StaticLightingId = Shader.PropertyToID("_SourceStaticLighting");
        private static readonly int AmbientCubeId = Shader.PropertyToID("_SourceAmbientCube");
        private static readonly int[] CubeIds =
        {
            Shader.PropertyToID("_SourceAmbientPX"), Shader.PropertyToID("_SourceAmbientNX"), Shader.PropertyToID("_SourceAmbientPY"),
            Shader.PropertyToID("_SourceAmbientNY"), Shader.PropertyToID("_SourceAmbientPZ"), Shader.PropertyToID("_SourceAmbientNZ")
        };

        private readonly Dictionary<Renderer, Vector3> lastSample = new Dictionary<Renderer, Vector3>();
        private readonly Vector3[] cube = new Vector3[6];
        [System.NonSerialized] private MaterialPropertyBlock block;
        [System.NonSerialized] private Renderer[] renderers;

        private void OnEnable()
        {
            lastSample.Clear();
            renderers = null;
            applied = false;
            if (!DynamicReceivers.Contains(this)) DynamicReceivers.Add(this);
            if (!hooked)
            {
                hooked = true;
                Camera.onPreCull += RefreshDynamic;
            }
            Apply(true);
        }

        private void OnDisable()
        {
            DynamicReceivers.Remove(this);
            Restore();
        }

        private void OnValidate()
        {
            if (!isActiveAndEnabled) return;
            if (!DynamicReceivers.Contains(this)) DynamicReceivers.Add(this);
            lastSample.Clear();
            applied = false;
            Apply(true);
        }

        /// <summary>Every receiver samples again on the next frame (after the map's ambient settings changed).</summary>
        public static void RefreshAll()
        {
            for (int i = DynamicReceivers.Count - 1; i >= 0; i--)
            {
                SourceBspAmbientReceiver r = DynamicReceivers[i];
                if (r == null) { DynamicReceivers.RemoveAt(i); continue; }
                r.applied = false;
                r.lastSample.Clear();
            }
        }

        private static void RefreshDynamic(Camera camera)
        {
            for (int i = DynamicReceivers.Count - 1; i >= 0; i--)
            {
                SourceBspAmbientReceiver r = DynamicReceivers[i];
                if (r == null) { DynamicReceivers.RemoveAt(i); continue; }
                if (r.dynamic || !r.applied) r.Apply(!r.applied);
            }
        }

        /// <summary>Samples the map and sets the renderers' ambient. force: even if nothing moved.</summary>
        public void Apply(bool force)
        {
            if (renderers == null || force) renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers.Length == 0) return;
            if (block == null) block = new MaterialPropertyBlock();
            if (bakedStaticLighting)
            {
                if (applied && !force) return;
                foreach (Renderer r in renderers)
                {
                    if (!Lightable(r)) continue;
                    GetCleanBlock(r);
                    if (HasProperty(r, StaticLightingId)) block.SetFloat(StaticLightingId, 1f);
                    if (HasProperty(r, AmbientLiftId)) block.SetFloat(AmbientLiftId, 0f);
                    r.SetPropertyBlock(block);
                }
                applied = true;
                return;
            }

            if (mode == SampleMode.WholeObject)
            {
                Bounds bounds = new Bounds();
                bool any = false;
                foreach (Renderer r in renderers)
                {
                    if (!Lightable(r)) continue;
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                if (!any) return;
                Vector3 center = bounds.center;
                Vector3 previous;
                if (!force && lastSample.TryGetValue(renderers[0], out previous) && (previous - center).sqrMagnitude < 1e-4f) return;
                lastSample[renderers[0]] = center;
                if (!Sample(center)) { lastSample.Remove(renderers[0]); return; }
                foreach (Renderer r in renderers) if (Lightable(r)) SetAmbient(r);
                applied = true;
            }
            else
            {
                foreach (Renderer r in renderers)
                {
                    if (!Lightable(r)) continue;
                    Vector3 center = r.bounds.center;
                    Vector3 previous;
                    if (!force && lastSample.TryGetValue(r, out previous) && (previous - center).sqrMagnitude < 1e-4f) continue;
                    lastSample[r] = center;
                    if (Sample(center)) { SetAmbient(r); applied = true; }
                    else lastSample.Remove(r);
                }
            }
        }

        private static bool Lightable(Renderer r)
        {
            return r != null && (r is MeshRenderer || r is SkinnedMeshRenderer);
        }

        private bool Sample(Vector3 worldPosition)
        {
            SourceBspAmbientLighting source = map != null ? map : SourceBspAmbientLighting.Find(worldPosition);
            if (source == null) return false;
            return source.SampleCube(FrameFor(source), worldPosition, cube);
        }

        /// <summary>The 3D-skybox room is drawn scaled up around the map: its props sample in the room's own space.</summary>
        private Transform FrameFor(SourceBspAmbientLighting source)
        {
            Transform t = transform;
            while (t != null && t != source.transform)
            {
                if (t.parent == source.transform && t.name == "3D Skybox") return t;
                t = t.parent;
            }
            return source.transform;
        }

        private void SetAmbient(Renderer r)
        {
            // Source shaders take the cube itself and shade it exactly like Source. (Unity's per-renderer SH -
            // LightProbeUsage.CustomProvided - is not used: mixed with other block values it makes Unity log
            // "Property offset falls outside of range" on skinned meshes every frame.)
            if (!HasProperty(r, AmbientCubeId)) return;
            GetCleanBlock(r);
            block.SetFloat(AmbientCubeId, 1f);
            for (int k = 0; k < 6; k++) block.SetVector(CubeIds[k], new Vector4(cube[k].x, cube[k].y, cube[k].z, 0f));
            if (replaceAmbientFill && HasProperty(r, AmbientLiftId)) block.SetFloat(AmbientLiftId, 0f);
            r.SetPropertyBlock(block);
        }

        /// <summary>
        /// Only set values the renderer's shader declares: a block mixing the SH vectors with a float the shader
        /// does not have makes Unity log "Property offset falls outside of range" on every draw.
        /// </summary>
        private static Material MaterialWith(Renderer r, int id)
        {
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.HasProperty(id)) return m;
            return null;
        }

        private static bool HasProperty(Renderer r, int id)
        {
            foreach (Material m in r.sharedMaterials)
                if (m != null && m.HasProperty(id)) return true;
            return false;
        }

        /// <summary>
        /// The renderer's current property block (other tools' values are kept). A renderer left on custom probes
        /// without values (earlier versions used them) goes back to normal ones: Unity logs "Property offset falls
        /// outside of range" for every draw of such a renderer.
        /// </summary>
        private void GetCleanBlock(Renderer r)
        {
            if (r.lightProbeUsage == LightProbeUsage.CustomProvided) r.lightProbeUsage = LightProbeUsage.BlendProbes;
            r.GetPropertyBlock(block);
        }

        private void Restore()
        {
            if (renderers == null) return;
            foreach (Renderer r in renderers)
            {
                if (!Lightable(r)) continue;
                // Back to the scene ambient (values cannot be removed from a block, so they are switched off).
                if (block == null) block = new MaterialPropertyBlock();
                GetCleanBlock(r);
                if (HasProperty(r, StaticLightingId)) block.SetFloat(StaticLightingId, 0f);
                if (HasProperty(r, AmbientCubeId)) block.SetFloat(AmbientCubeId, 0f);
                // Read it from a material that has it (a renderer can mix Source shaders with Unlit / Refract ones).
                Material withLift = replaceAmbientFill ? MaterialWith(r, AmbientLiftId) : null;
                if (withLift != null) block.SetFloat(AmbientLiftId, withLift.GetFloat(AmbientLiftId));
                r.SetPropertyBlock(block);
            }
            lastSample.Clear();
        }
    }
}
