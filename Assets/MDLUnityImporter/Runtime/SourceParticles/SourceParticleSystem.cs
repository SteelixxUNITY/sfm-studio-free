// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Timeline;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MdlUnityImporter
{
    /// <summary>
    /// Plays a Source Engine particle system (from an imported PCF) with the original Source
    /// operators, control points, sprite sheets, and SpriteCard rendering.
    /// Works in edit mode, play mode, and under a Timeline Control Track (ITimeControl).
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Source PCF/Source Particle System")]
    public sealed class SourceParticleSystem : MonoBehaviour, ITimeControl
    {
        [Tooltip("Imported PCF data.")]
        public SourcePcfAsset asset;
        [Tooltip("Particle system definition name inside the PCF.")]
        public string definitionName;

        [Tooltip("Control point transforms by Source CP index. Element 0 empty = this transform. Empty entries fall back to CP 0.")]
        public Transform[] controlPoints = new Transform[0];

        [Tooltip("Start simulating when enabled (play mode) or when previewing in the editor.")]
        public bool playOnEnable = true;
        [Tooltip("Restart automatically once every particle has died and no emitter can emit again.")]
        public bool loop;
        [Tooltip("SFM's 'emitting' switch. Turning it off stops emitters (and plays end-cap children).")]
        public bool emitting = true;
        [Tooltip("SFM's 'simulating' switch. Turning it off freezes the effect.")]
        public bool simulating = true;
        [Min(0f)] public float timeScale = 1f;
        [Tooltip("Seconds to pre-simulate when the effect starts.")]
        [Min(0f)] public float startTime;
        [Tooltip("Random seed. 0 = new random pattern each play; any other value is fully repeatable (needed for Timeline scrubbing).")]
        public int randomSeed = 1;

        [Tooltip("Fixed simulation rate in Hz. Source steps are frame based (drag, random forces, oscillators). Match the SFM session frame rate (24 by default) for 1:1 results. 0 = use the Unity frame delta.")]
        [Min(0f)] public float simulationRate = 24f;
        [Tooltip("Smooth positions between fixed simulation steps when Unity renders faster than the simulation rate.")]
        public bool interpolate = true;

        [Tooltip("Unity meters per Source unit. 0.01 matches the MDL/DMX importers; 0.0254 is real-world inches.")]
        [Min(0.00001f)] public float unitScale = 0.01f;
        [Tooltip("Multiply the unit scale by this object's world scale.")]
        public bool scaleWithTransform = true;

        [Tooltip("Collision operators, ground placement and visibility proxies use Unity colliders on these layers.")]
        public bool worldCollision = true;
        public LayerMask collisionLayers = ~0;

        [Tooltip("Simulate in the Scene view without entering play mode.")]
        public bool previewInEditMode = true;
        [Tooltip("In the Scene view, replay one-shot effects (explosions, flashes) after they finish. Does not affect play mode or Timeline.")]
        public bool loopPreviewInEditor = true;

        [Tooltip("Keep 'Movement Lock to Control Point' from the PCF: particles travel with their control point (Source behavior). Turn off to leave particles in world space where they were emitted.")]
        public bool followControlPoints = true;
        [Tooltip("Hide the effect beyond the PCF's 'maximum draw distance' and apply its visibility distance fades. Off keeps effects visible at any distance.")]
        public bool distanceCulling;

        [NonSerialized] private SourceParticleCollection root;
        [NonSerialized] private readonly SourceParticleSpace space = new SourceParticleSpace();
        [NonSerialized] private float simulatedTime;
        [NonSerialized] private float accumulator;
        [NonSerialized] private float interpolation = 1f;
        [NonSerialized] private bool timelineControlled;
        [NonSerialized] private bool playing;
        [NonSerialized] private bool paused;
        [NonSerialized] private bool emissionStoppedByScript;
        [NonSerialized] private bool emissionStoppedBySwitch;
        [NonSerialized] private bool stopped;
        [NonSerialized] private uint activeSeed;
        [NonSerialized] private bool hasPreviousControlPoints;
        [NonSerialized] private readonly CpState[] previousCps = new CpState[SourceParticleCollection.MaxControlPoints];
        [NonSerialized] private readonly CpState[] targetCps = new CpState[SourceParticleCollection.MaxControlPoints];
        [NonSerialized] private readonly SourceRenderContext renderContext = new SourceRenderContext();
        [NonSerialized] private readonly SourceParticleMeshBuilder builder = new SourceParticleMeshBuilder();
        [NonSerialized] private readonly List<SourceParticleCollection> flatCollections = new List<SourceParticleCollection>();
        [NonSerialized] private readonly List<MeshSlot> meshes = new List<MeshSlot>();
        [NonSerialized] private MaterialPropertyBlock propertyBlock;
#if UNITY_EDITOR
        [NonSerialized] private double lastEditorTime;
        [NonSerialized] private float previewIdle;
#endif

        /// <summary>Restarts every active system that plays the given asset (after it was edited).</summary>
        public static void RestartAllUsing(SourcePcfAsset edited)
        {
            for (int i = 0; i < Active.Count; i++)
            {
                SourceParticleSystem system = Active[i];
                if (system == null || system.asset != edited) continue;
                system.root = null;
                if (system.playing) system.Restart();
            }
        }

        private static readonly List<SourceParticleSystem> Active = new List<SourceParticleSystem>();
        private static Material fallbackMaterial;
        private static Texture2D fallbackTexture;
        private static readonly int UnitScaleId = Shader.PropertyToID("_SourceUnitScale");

        private struct CpState
        {
            public bool valid;
            public Vector3 position;
            public Vector3 forward;
            public Vector3 left;
            public Vector3 up;
            public Transform owner;
        }

        private sealed class MeshSlot
        {
            public Mesh mesh;
            public int vertexCapacity;
            public int indexCapacity;
        }

        // ------------------------------------------------------------------------------------------
        // Public API
        // ------------------------------------------------------------------------------------------

        public bool IsPlaying { get { return playing && !paused && !stopped; } }
        public bool IsPaused { get { return paused; } }
        public bool IsStopped { get { return stopped || !playing; } }
        public float SimulatedTime { get { return simulatedTime; } }
        public bool IsTimelineControlled { get { return timelineControlled; } }

        public int ParticleCount { get { return root != null ? root.TotalParticleCount() : 0; } }

        /// <summary>Unsupported Source functions found in this effect (empty when everything is simulated).</summary>
        public IEnumerable<string> UnsupportedFunctions
        {
            get
            {
                EnsureCollection();
                HashSet<string> seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                List<string> result = new List<string>();
                if (root == null) return result;
                root.ForEach(c =>
                {
                    for (int i = 0; i < c.Unsupported.Count; i++)
                        if (seen.Add(c.Definition.name + ": " + c.Unsupported[i])) result.Add(c.Definition.name + ": " + c.Unsupported[i]);
                });
                return result;
            }
        }

        /// <summary>Resumes a paused effect, or starts it again from the beginning after Stop.</summary>
        public void Play()
        {
            if (root == null || !playing || stopped)
            {
                Restart();
                return;
            }
            paused = false;
        }

        public void Pause() { paused = true; }

        /// <summary>Recreates the effect from time zero (plus Start Time) with emission switched back on.</summary>
        public void Restart()
        {
            emissionStoppedByScript = false;
            emissionStoppedBySwitch = false;
            stopped = false;
            Rebuild();
            playing = true;
            paused = false;
            if (startTime > 0f) AdvanceInternal(startTime);
        }

        /// <summary>Stops emission; existing particles finish their life. When clear is true they are removed immediately.</summary>
        public void Stop(bool clear = false, bool playEndCap = true)
        {
            emissionStoppedByScript = true;
            stopped = true;
            paused = false;
            if (root != null) root.StopEmission(playEndCap, clear);
        }

        public void StartEmission()
        {
            emissionStoppedByScript = false;
            emissionStoppedBySwitch = false;
            if (root != null) root.StartEmission();
        }

        /// <summary>Deterministically simulates to an absolute time in seconds (used by Timeline).</summary>
        public void SetTime(float time)
        {
            time = Mathf.Max(0f, time) + startTime;
            if (root == null || time + 1e-4f < simulatedTime || time - simulatedTime > 30f)
            {
                Rebuild();
                hasPreviousControlPoints = false;
            }
            float delta = time - simulatedTime;
            if (delta > 0f) AdvanceInternal(delta);
            playing = true;
        }

        public void Simulate(float deltaTime)
        {
            EnsureCollection();
            AdvanceInternal(Mathf.Max(0f, deltaTime));
        }

        // ------------------------------------------------------------------------------------------
        // ITimeControl (Timeline Control Track)
        // ------------------------------------------------------------------------------------------

        void ITimeControl.SetTime(double time) { SetTime((float)time); }

        void ITimeControl.OnControlTimeStart()
        {
            timelineControlled = true;
            if (randomSeed == 0) randomSeed = 1;
            emissionStoppedByScript = false;
            emissionStoppedBySwitch = false;
            stopped = false;
            Rebuild();
        }

        void ITimeControl.OnControlTimeStop()
        {
            timelineControlled = false;
        }

        // ------------------------------------------------------------------------------------------
        // Unity lifecycle
        // ------------------------------------------------------------------------------------------

        private void OnEnable()
        {
            if (!Active.Contains(this)) Active.Add(this);
            if (Active.Count == 1) Camera.onPreCull += OnCameraPreCull;
#if UNITY_EDITOR
            EditorApplication.update -= EditorTick;
            EditorApplication.update += EditorTick;
            lastEditorTime = EditorApplication.timeSinceStartup;
#endif
            if (playOnEnable && (Application.isPlaying || previewInEditMode)) Restart();
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (Active.Count == 0) Camera.onPreCull -= OnCameraPreCull;
#if UNITY_EDITOR
            EditorApplication.update -= EditorTick;
#endif
            ReleaseMeshes();
            root = null;
            playing = false;
        }

        private void OnValidate()
        {
            if (root != null && (root.Asset != asset || root.Definition == null || !string.Equals(root.Definition.name, definitionName, StringComparison.OrdinalIgnoreCase)))
                root = null;
            unitScale = Mathf.Max(0.00001f, unitScale);
        }

        private void Update()
        {
            if (!Application.isPlaying || timelineControlled) return;
            Tick(Time.deltaTime);
        }

#if UNITY_EDITOR
        private void EditorTick()
        {
            if (this == null || Application.isPlaying) return;
            double now = EditorApplication.timeSinceStartup;
            float dt = Mathf.Clamp((float)(now - lastEditorTime), 0f, 0.1f);
            lastEditorTime = now;
            if (timelineControlled || !previewInEditMode || !isActiveAndEnabled) return;
            if (!playing && playOnEnable) Restart();
            if (!playing) return;
            Tick(dt);
            // One-shot effects (explosions, flashes) are over in under a second; replay them in the
            // Scene view like Unity's and SFM's particle previews do.
            if (loopPreviewInEditor && !loop && !stopped && !paused && root != null && root.IsFinished())
            {
                previewIdle += dt;
                if (previewIdle > 0.6f) Restart();
            }
            else previewIdle = 0f;
            SceneView.RepaintAll();
            EditorApplication.QueuePlayerLoopUpdate();
        }
#endif

        private void Tick(float deltaTime)
        {
            if (!playing || paused || !simulating) return;
            EnsureCollection();
            if (root == null) return;
            AdvanceInternal(deltaTime * timeScale);
            if (loop && root.IsFinished()) Restart();
        }

        // ------------------------------------------------------------------------------------------
        // Simulation
        // ------------------------------------------------------------------------------------------

        private void EnsureCollection()
        {
            if (root == null) Rebuild();
        }

        private void Rebuild()
        {
            root = null;
            simulatedTime = 0f;
            accumulator = 0f;
            interpolation = 1f;
            hasPreviousControlPoints = false;
            if (asset == null) return;
            int index = asset.FindDefinition(definitionName);
            if (index < 0) return;
            activeSeed = randomSeed != 0 ? (uint)randomSeed : (uint)Environment.TickCount;
            UpdateSpace();
            root = new SourceParticleCollection(asset, index, space, activeSeed * 2654435761u + (uint)index);
            CaptureControlPoints(targetCps);
            // Control points nobody drives start at CP 0 (Source would leave them at the world origin).
            CpState origin = targetCps[0];
            for (int i = 1; i < SourceParticleCollection.MaxControlPoints; i++)
                if (!IsDriven(i)) root.InitControlPoint(i, origin.position, origin.forward, origin.left, origin.up);
            ApplyControlPoints(targetCps, targetCps, 1f);
            root.ResetControlPointHistory();
            Array.Copy(targetCps, previousCps, targetCps.Length);
            hasPreviousControlPoints = true;
            emissionStoppedBySwitch = false;
            if (emissionStoppedByScript || !emitting)
            {
                root.StopEmission(false, false);
                emissionStoppedBySwitch = !emissionStoppedByScript;
            }
            flatCollections.Clear();
            root.ForEach(c => flatCollections.Add(c));
        }

        private void UpdateSpace()
        {
            float scale = unitScale;
            if (scaleWithTransform)
            {
                Vector3 lossy = transform.lossyScale;
                scale *= Mathf.Max(0.0001f, (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f);
            }
            space.unitScale = scale;
            space.ignorePositionLock = !followControlPoints;
            space.useDistanceCulling = distanceCulling;
            space.enableCollision = worldCollision;
            space.collisionMask = collisionLayers;
            Camera camera = Camera.main;
#if UNITY_EDITOR
            if (!Application.isPlaying && SceneView.lastActiveSceneView != null && SceneView.lastActiveSceneView.camera != null)
                camera = SceneView.lastActiveSceneView.camera;
#endif
            space.hasCamera = camera != null;
            if (camera != null)
            {
                space.cameraPositionUnity = camera.transform.position;
                space.cameraForwardUnity = camera.transform.forward;
            }
        }

        private void AdvanceInternal(float deltaTime)
        {
            if (root == null || deltaTime <= 0f) return;
            UpdateSpace();
            CaptureControlPoints(targetCps);
            if (!hasPreviousControlPoints)
            {
                Array.Copy(targetCps, previousCps, targetCps.Length);
                hasPreviousControlPoints = true;
            }

            bool shouldEmit = emitting && !emissionStoppedByScript;
            if (!shouldEmit && !root.EmissionStopped)
            {
                root.StopEmission(true, false);
                emissionStoppedBySwitch = true;
            }
            else if (shouldEmit && emissionStoppedBySwitch)
            {
                root.StartEmission();
                emissionStoppedBySwitch = false;
            }

            if (simulationRate > 0f)
            {
                float step = 1f / simulationRate;
                accumulator += deltaTime;
                int steps = Mathf.FloorToInt(accumulator / step + 1e-4f);
                int maxSteps = Mathf.Max(1, Mathf.CeilToInt(60f * simulationRate));
                if (steps > maxSteps)
                {
                    accumulator -= (steps - maxSteps) * step;
                    steps = maxSteps;
                }
                for (int s = 0; s < steps; s++)
                {
                    // Spread the control point motion since the last step across the substeps so effects
                    // emitted from fast-moving points leave a continuous trail.
                    ApplyControlPoints(previousCps, targetCps, (s + 1f) / steps);
                    root.Simulate(step);
                    simulatedTime += step;
                    accumulator -= step;
                }
                if (accumulator < 0f) accumulator = 0f;
                interpolation = interpolate ? Mathf.Clamp01(accumulator / step) : 1f;
                if (steps > 0) Array.Copy(targetCps, previousCps, targetCps.Length);
            }
            else
            {
                ApplyControlPoints(previousCps, targetCps, 1f);
                root.Simulate(deltaTime);
                simulatedTime += deltaTime;
                interpolation = 1f;
                Array.Copy(targetCps, previousCps, targetCps.Length);
            }
        }

        /// <summary>CP 0 is always driven (by this transform when no override is set); others only when assigned.</summary>
        private bool IsDriven(int index)
        {
            if (index == 0) return true;
            return controlPoints != null && index < controlPoints.Length && controlPoints[index] != null;
        }

        private void CaptureControlPoints(CpState[] states)
        {
            Transform cp0 = controlPoints != null && controlPoints.Length > 0 && controlPoints[0] != null ? controlPoints[0] : transform;
            CpState zero = Capture(cp0);
            for (int i = 0; i < states.Length; i++)
                states[i] = i == 0 ? zero : IsDriven(i) ? Capture(controlPoints[i]) : zero;
        }

        private CpState Capture(Transform t)
        {
            return new CpState
            {
                valid = true,
                position = space.ToSource(t.position),
                forward = SourceParticleMath.UnityToSourceDir(t.forward).normalized,
                left = SourceParticleMath.UnityToSourceDir(-t.right).normalized,
                up = SourceParticleMath.UnityToSourceDir(t.up).normalized,
                owner = t
            };
        }

        private void ApplyControlPoints(CpState[] from, CpState[] to, float t)
        {
            if (root == null) return;
            for (int i = 0; i < SourceParticleCollection.MaxControlPoints; i++)
            {
                if (!IsDriven(i)) continue;
                CpState a = from[i], b = to[i];
                Vector3 position = Vector3.LerpUnclamped(a.position, b.position, t);
                Vector3 forward = Vector3.Slerp(a.forward, b.forward, t);
                Vector3 left = Vector3.Slerp(a.left, b.left, t);
                Vector3 up = Vector3.Slerp(a.up, b.up, t);
                root.SetControlPoint(i, position, forward, left, up, b.owner);
            }
        }

        // ------------------------------------------------------------------------------------------
        // Rendering
        // ------------------------------------------------------------------------------------------

        private static void OnCameraPreCull(Camera camera)
        {
            if (camera == null || camera.cameraType == CameraType.Preview || camera.cameraType == CameraType.Reflection) return;
            for (int i = 0; i < Active.Count; i++)
            {
                SourceParticleSystem system = Active[i];
                if (system != null && system.isActiveAndEnabled) system.RenderForCamera(camera);
            }
        }

        private void RenderForCamera(Camera camera)
        {
            if (root == null) return;
            if ((camera.cullingMask & (1 << gameObject.layer)) == 0) return;
#if UNITY_EDITOR
            if (camera.scene.IsValid() && camera.scene != gameObject.scene) return;
            if (!camera.scene.IsValid() && UnityEditor.SceneManagement.EditorSceneManager.IsPreviewScene(gameObject.scene)) return;
#endif
            Transform camTransform = camera.transform;
            renderContext.camera = camera;
            renderContext.cameraPositionUnity = camTransform.position;
            renderContext.cameraForwardUnity = camTransform.forward;
            renderContext.cameraRightUnity = camTransform.right;
            renderContext.cameraUpUnity = camTransform.up;
            renderContext.cameraPositionSource = space.ToSource(camTransform.position);
            renderContext.interpolation = interpolation;
            renderContext.interpolate = interpolate && simulationRate > 0f && interpolation < 0.999f;
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();
            propertyBlock.SetFloat(UnitScaleId, space.unitScale);

            bool needsDepth = false;
            for (int index = 0; index < flatCollections.Count; index++)
            {
                SourceParticleCollection c = flatCollections[index];
                if (c.Count == 0) continue;
                if (distanceCulling)
                {
                    float distance = (c.GetControlPoint(0).position - renderContext.cameraPositionSource).magnitude;
                    if (distance > c.MaximumDrawDistance) continue;
                }

                builder.Clear();
                float strength;
                for (int r = 0; r < c.Renderers.Length; r++)
                    if (c.Renderers[r].ShouldRun(c, out strength))
                        c.Renderers[r].Render(c, builder, renderContext, strength);
                if (builder.IndexCount == 0) continue;

                MeshSlot slot = GetMesh(index);
                if (!builder.Apply(slot.mesh, ref slot.vertexCapacity, ref slot.indexCapacity)) continue;
                Material material = c.MaterialInfo != null && c.MaterialInfo.material != null ? c.MaterialInfo.material : GetFallbackMaterial();
                if (material == null) continue;
                if (material.IsKeywordEnabled("_DEPTHBLEND")) needsDepth = true;
                Graphics.DrawMesh(slot.mesh, Matrix4x4.identity, material, gameObject.layer, camera, 0, propertyBlock,
                    ShadowCastingMode.Off, false, null, LightProbeUsage.Off, null);
            }
            if (needsDepth && (camera.depthTextureMode & DepthTextureMode.Depth) == 0)
                camera.depthTextureMode |= DepthTextureMode.Depth;
        }

        private MeshSlot GetMesh(int index)
        {
            while (meshes.Count <= index) meshes.Add(new MeshSlot());
            MeshSlot slot = meshes[index];
            if (slot.mesh == null)
            {
                slot.mesh = new Mesh { name = "SourceParticles", hideFlags = HideFlags.HideAndDontSave };
                slot.mesh.MarkDynamic();
                slot.vertexCapacity = 0;
                slot.indexCapacity = 0;
            }
            return slot;
        }

        private void ReleaseMeshes()
        {
            for (int i = 0; i < meshes.Count; i++)
            {
                if (meshes[i].mesh == null) continue;
                if (Application.isPlaying) Destroy(meshes[i].mesh);
                else DestroyImmediate(meshes[i].mesh);
            }
            meshes.Clear();
        }

        public static Material GetFallbackMaterial()
        {
            if (fallbackMaterial != null) return fallbackMaterial;
            Shader shader = Shader.Find("Source/SpriteCard");
            if (shader == null) return null;
            if (fallbackTexture == null)
            {
                const int size = 64;
                fallbackTexture = new Texture2D(size, size, TextureFormat.RGBA32, true) { name = "SourceParticleSoftDot", hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
                Color32[] pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
                fallbackTexture.SetPixels32(pixels);
                fallbackTexture.Apply(true, false);
            }
            fallbackMaterial = new Material(shader) { name = "SourceParticleFallback", hideFlags = HideFlags.HideAndDontSave };
            fallbackMaterial.SetTexture("_MainTex", fallbackTexture);
            return fallbackMaterial;
        }

        private void OnDrawGizmosSelected()
        {
            if (controlPoints == null) return;
            Gizmos.color = new Color(1f, 0.75f, 0.1f, 0.9f);
            for (int i = 0; i < controlPoints.Length; i++)
            {
                Transform t = i == 0 && controlPoints[0] == null ? transform : controlPoints[i];
                if (t == null) continue;
                Gizmos.DrawWireSphere(t.position, 0.02f * Mathf.Max(0.1f, unitScale / 0.01f));
                Gizmos.DrawLine(t.position, t.position + t.forward * 0.05f);
            }
        }
    }
}
