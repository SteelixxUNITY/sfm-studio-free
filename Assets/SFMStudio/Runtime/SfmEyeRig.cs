// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace SfmStudio
{
    /// <summary>
    /// Drives materials that use the "SFM/Eye Refract" shader the way Source Filmmaker drives eyes:
    /// every eyeball is a sphere with a fixed centre (the anchor) and the iris is projected onto it
    /// from the direction of the view target. Move the View Target GameObject and the eyes follow.
    /// Nothing is rotated or deformed, so it works with any animation, flex or pose.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1200)]
    [AddComponentMenu("SFM/SFM Eye Rig")]
    public sealed class SfmEyeRig : MonoBehaviour
    {
        [Serializable]
        public sealed class Eye
        {
            public string name = "eye";
            [Tooltip("Centre of the eyeball. Its +Z axis is the eye's rest look direction and +Y is up. Normally a child of the head bone.")]
            public Transform anchor;
            [Tooltip("Eyeball radius in the anchor's local units (metres when nothing is scaled).")]
            public float radius = 0.0125f;
            [Tooltip("Width covered by the cornea texture, in the anchor's local units. Smaller = bigger iris.")]
            public float irisWidth = 0.016f;
            [Tooltip("Turns this eye sideways by a fixed angle (studiomdl eyeball 'angle'). Positive looks toward the character's right.")]
            [Range(-15f, 15f)] public float yawOffset;
            [Tooltip("Tilts this eye up (+) or down (-) by a fixed angle.")]
            [Range(-15f, 15f)] public float pitchOffset;
            public Renderer[] renderers = new Renderer[0];
            public int[] materialSlots = new int[0];
        }

        [Tooltip("The GameObject the eyes look at (SFM's viewTarget). Move or animate it.")]
        public Transform viewTarget;
        [Tooltip("Ignore the view target and look at whichever camera is rendering.")]
        public bool lookAtCamera;
        [Tooltip("How far the eyes may turn away from straight ahead before they stop.")]
        [Range(0f, 90f)] public float maxAngle = 45f;
        [Tooltip("0 = no eye movement, 1 = fully follow the target.")]
        [Range(0f, 1f)] public float followWeight = 1f;
        [Tooltip("Drive the pupil size from this component instead of each material's Dilation value.")]
        public bool overrideDilation;
        [Range(0f, 1f)] public float dilation = 0.5f;
        public Eye[] eyes = new Eye[0];

        private static readonly int EyeRiggedId = Shader.PropertyToID("_EyeRigged");
        private static readonly int EyeOriginId = Shader.PropertyToID("_EyeOrigin");
        private static readonly int IrisUId = Shader.PropertyToID("_IrisU");
        private static readonly int IrisVId = Shader.PropertyToID("_IrisV");
        private static readonly int EyeOrigin2Id = Shader.PropertyToID("_EyeOrigin2");
        private static readonly int IrisU2Id = Shader.PropertyToID("_IrisU2");
        private static readonly int IrisV2Id = Shader.PropertyToID("_IrisV2");
        private static readonly int DilationId = Shader.PropertyToID("_Dilation");

        private MaterialPropertyBlock block;
        private readonly List<long> writtenSlots = new List<long>(8);

        private void OnEnable()
        {
            Camera.onPreCull -= HandleCameraPreCull;
            Camera.onPreCull += HandleCameraPreCull;
            Apply(null);
        }

        private void OnDisable()
        {
            Camera.onPreCull -= HandleCameraPreCull;
            Clear();
        }

        private void OnValidate() { if (isActiveAndEnabled) Apply(null); }
        private void OnDidApplyAnimationProperties() { Apply(null); }
        private void LateUpdate() { Apply(null); }

        private void HandleCameraPreCull(Camera renderingCamera)
        {
            // Runs right before every camera draws, so the eyes are correct in the Scene view, in
            // Timeline scrubbing and in recordings even when no Update has run this frame.
            if (this == null || !isActiveAndEnabled) return;
            Apply(renderingCamera);
        }

        /// <summary>Recomputes the iris projection for every eye and sends it to the eye materials.</summary>
        public void Apply(Camera renderingCamera)
        {
            if (eyes == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            writtenSlots.Clear();

            Vector3 targetPosition = Vector3.zero;
            bool hasTarget = false;
            if (lookAtCamera)
            {
                Camera cameraToUse = renderingCamera != null ? renderingCamera : Camera.main;
                if (cameraToUse != null) { targetPosition = cameraToUse.transform.position; hasTarget = true; }
            }
            else if (viewTarget != null)
            {
                targetPosition = viewTarget.position;
                hasTarget = true;
            }

            for (int i = 0; i < eyes.Length; i++)
            {
                Eye eye = eyes[i];
                if (eye == null || eye.anchor == null || eye.renderers == null) continue;

                Vector4 origin, irisU, irisV;
                ComputeProjection(eye, hasTarget, targetPosition, out origin, out irisU, out irisV);

                for (int r = 0; r < eye.renderers.Length; r++)
                {
                    Renderer eyeRenderer = eye.renderers[r];
                    if (eyeRenderer == null) continue;
                    int slot = eye.materialSlots != null && r < eye.materialSlots.Length ? eye.materialSlots[r] : 0;
                    if (slot < 0 || slot >= eyeRenderer.sharedMaterials.Length) continue;

                    long key = ((long)eyeRenderer.GetInstanceID() << 8) ^ (uint)slot;
                    bool second = writtenSlots.Contains(key);

                    eyeRenderer.GetPropertyBlock(block, slot);
                    if (second)
                    {
                        // two eyeballs share this material: the shader picks the nearer one per pixel
                        block.SetVector(EyeOrigin2Id, origin);
                        block.SetVector(IrisU2Id, irisU);
                        block.SetVector(IrisV2Id, irisV);
                        block.SetFloat(EyeRiggedId, 2f);
                    }
                    else
                    {
                        block.SetVector(EyeOriginId, origin);
                        block.SetVector(IrisUId, irisU);
                        block.SetVector(IrisVId, irisV);
                        block.SetFloat(EyeRiggedId, 1f);
                        writtenSlots.Add(key);
                    }
                    if (overrideDilation) block.SetFloat(DilationId, dilation);
                    eyeRenderer.SetPropertyBlock(block, slot);
                }
            }
        }

        /// <summary>World-space look direction of one eye after clamping, for gizmos and tools.</summary>
        public Vector3 GetLookDirection(Eye eye)
        {
            if (eye == null || eye.anchor == null) return Vector3.forward;
            bool hasTarget = !lookAtCamera && viewTarget != null;
            return ResolveForward(eye, hasTarget, hasTarget ? viewTarget.position : Vector3.zero);
        }

        private Vector3 ResolveForward(Eye eye, bool hasTarget, Vector3 targetPosition)
        {
            Transform anchor = eye.anchor;
            Vector3 restForward = anchor.forward;
            Vector3 forward = restForward;
            if (hasTarget)
            {
                Vector3 toTarget = targetPosition - anchor.position;
                if (toTarget.sqrMagnitude > 1e-10f)
                {
                    Vector3 wanted = toTarget.normalized;
                    wanted = Vector3.RotateTowards(restForward, wanted, maxAngle * Mathf.Deg2Rad, 0f);
                    forward = Vector3.Slerp(restForward, wanted, followWeight);
                }
            }
            if (Mathf.Abs(eye.yawOffset) > 0.001f || Mathf.Abs(eye.pitchOffset) > 0.001f)
            {
                Vector3 right = Vector3.Cross(anchor.up, forward);
                if (right.sqrMagnitude < 1e-8f) right = anchor.right;
                right.Normalize();
                forward = Quaternion.AngleAxis(eye.yawOffset, anchor.up) * Quaternion.AngleAxis(-eye.pitchOffset, right) * forward;
            }
            return forward.normalized;
        }

        private void ComputeProjection(Eye eye, bool hasTarget, Vector3 targetPosition,
            out Vector4 origin, out Vector4 irisU, out Vector4 irisV)
        {
            Transform anchor = eye.anchor;
            Vector3 center = anchor.position;
            Vector3 forward = ResolveForward(eye, hasTarget, targetPosition);

            // keep the eye upright (no roll), exactly like studiorender's eyeball setup
            Vector3 right = Vector3.Cross(anchor.up, forward);
            if (right.sqrMagnitude < 1e-8f) right = anchor.right;
            right.Normalize();
            Vector3 up = Vector3.Cross(forward, right).normalized;

            Vector3 lossy = anchor.lossyScale;
            float scale = (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f;
            if (scale < 1e-6f) scale = 1f;
            float perUnit = 1f / Mathf.Max(eye.irisWidth * scale, 1e-6f);

            // U runs toward the viewer's right (the eye's left), V runs up. 0.5 is the pupil.
            Vector3 uAxis = -right * perUnit;
            Vector3 vAxis = up * perUnit;
            origin = new Vector4(center.x, center.y, center.z, Mathf.Max(eye.radius * scale, 1e-6f));
            irisU = new Vector4(uAxis.x, uAxis.y, uAxis.z, 0.5f - Vector3.Dot(center, uAxis));
            irisV = new Vector4(vAxis.x, vAxis.y, vAxis.z, 0.5f - Vector3.Dot(center, vAxis));
        }

        private void Clear()
        {
            if (eyes == null) return;
            if (block == null) block = new MaterialPropertyBlock();
            for (int i = 0; i < eyes.Length; i++)
            {
                Eye eye = eyes[i];
                if (eye == null || eye.renderers == null) continue;
                for (int r = 0; r < eye.renderers.Length; r++)
                {
                    Renderer eyeRenderer = eye.renderers[r];
                    if (eyeRenderer == null) continue;
                    int slot = eye.materialSlots != null && r < eye.materialSlots.Length ? eye.materialSlots[r] : 0;
                    if (slot < 0 || slot >= eyeRenderer.sharedMaterials.Length) continue;
                    eyeRenderer.SetPropertyBlock(null, slot);
                }
            }
        }

        private void OnDrawGizmos()
        {
            if (viewTarget == null || lookAtCamera) return;
            Gizmos.color = new Color(1f, 0.68f, 0.22f, 0.9f);
            Gizmos.DrawWireSphere(viewTarget.position, 0.012f);
        }

        private void OnDrawGizmosSelected()
        {
            if (eyes == null) return;
            for (int i = 0; i < eyes.Length; i++)
            {
                Eye eye = eyes[i];
                if (eye == null || eye.anchor == null) continue;
                Vector3 lossy = eye.anchor.lossyScale;
                float scale = (Mathf.Abs(lossy.x) + Mathf.Abs(lossy.y) + Mathf.Abs(lossy.z)) / 3f;
                Vector3 center = eye.anchor.position;
                Gizmos.color = new Color(1f, 0.68f, 0.22f, 0.8f);
                Gizmos.DrawWireSphere(center, eye.radius * scale);
                Gizmos.color = new Color(0.3f, 0.85f, 1f, 0.9f);
                Vector3 look = GetLookDirection(eye);
                Gizmos.DrawLine(center, center + look * eye.radius * scale * 4f);
                if (viewTarget != null && !lookAtCamera)
                {
                    Gizmos.color = new Color(1f, 1f, 1f, 0.25f);
                    Gizmos.DrawLine(center, viewTarget.position);
                }
            }
        }
    }
}
