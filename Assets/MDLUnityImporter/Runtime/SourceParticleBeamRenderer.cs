// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MdlUnityImporter
{
    /// <summary>Control-point line approximation for Source render_beams and render_rope.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(LineRenderer))]
    [AddComponentMenu("Source PCF/Beam Renderer")]
    public sealed class SourceParticleBeamRenderer : MonoBehaviour
    {
        [SerializeField] private SourceParticleControlPointRig controlPointRig;
        [SerializeField] private ParticleSystem sourceParticleSystem;
        [SerializeField] private int startControlPoint;
        [SerializeField] private int endControlPoint = 1;
        [SerializeField, Min(0.001f)] private float startWidth = 0.01f;
        [SerializeField, Min(0.001f)] private float endWidth = 0.01f;
        private LineRenderer line;

        public void Initialize(ParticleSystem system, SourceParticleControlPointRig rig, Material material, int startPoint, int endPoint,
            float firstWidth, float lastWidth)
        {
            sourceParticleSystem = system;
            controlPointRig = rig;
            startControlPoint = Mathf.Clamp(startPoint, 0, 63);
            endControlPoint = Mathf.Clamp(endPoint, 0, 63);
            startWidth = Mathf.Max(0.001f, firstWidth);
            endWidth = Mathf.Max(0.001f, lastWidth);
            ConfigureLine(material);
        }

        private void Awake() { BindReferences(); ConfigureLine(null); }
        private void OnEnable()
        {
            BindReferences();
            ConfigureLine(null);
#if UNITY_EDITOR
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
#endif
        }
        private void OnDisable()
        {
#if UNITY_EDITOR
            EditorApplication.update -= OnEditorUpdate;
#endif
        }
        private void OnValidate() { BindReferences(); ConfigureLine(null); }

        private void BindReferences()
        {
            if (sourceParticleSystem == null) sourceParticleSystem = GetComponent<ParticleSystem>();
            if (controlPointRig == null) controlPointRig = GetComponentInParent<SourceParticleControlPointRig>();
        }

        private void ConfigureLine(Material material)
        {
            if (line == null) line = GetComponent<LineRenderer>();
            if (line == null) return;
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.alignment = LineAlignment.View;
            line.textureMode = LineTextureMode.Stretch;
            line.numCapVertices = 2;
            line.numCornerVertices = 2;
            line.startWidth = startWidth;
            line.endWidth = endWidth;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            if (material != null) line.sharedMaterial = material;
        }

        private void LateUpdate()
        {
            BindReferences();
            if (line == null) ConfigureLine(null);
            if (line == null || controlPointRig == null) return;
            line.enabled = !Application.isPlaying || sourceParticleSystem == null || sourceParticleSystem.IsAlive(true);
            if (!line.enabled) return;
            line.startWidth = startWidth;
            line.endWidth = endWidth;
            line.SetPosition(0, controlPointRig.GetControlPointPosition(startControlPoint));
            line.SetPosition(1, controlPointRig.GetControlPointPosition(endControlPoint));
        }

#if UNITY_EDITOR
        private void OnEditorUpdate()
        {
            if (this == null || !isActiveAndEnabled || Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            LateUpdate();
        }
#endif
    }
}
