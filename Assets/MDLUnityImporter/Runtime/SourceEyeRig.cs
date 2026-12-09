// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEngine;

namespace MdlUnityImporter
{
    [Serializable]
    public sealed class SourceEyeRigEntry
    {
        public string name;
        public int boneIndex = -1;
        public Transform bone;
        public Transform target;
        public Transform followParent;
        public Vector3 restTargetLocalPosition;
        public Vector3 restForwardLocal = Vector3.forward;
        public Vector3 restUpLocal = Vector3.up;
        public Vector3 restCenterLocal;
        public int sideSign;

        [NonSerialized] internal bool hasAppliedPose;
        public bool hasRestTargetLocalPosition;
        [NonSerialized] internal Quaternion lastBaseLocalRotation = Quaternion.identity;
        [NonSerialized] internal Quaternion lastAppliedLocalRotation = Quaternion.identity;
        [NonSerialized] internal Vector2 materialAimUv;
    }

    [DefaultExecutionOrder(1000)]
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeRig : MonoBehaviour
    {
        [SerializeField] private bool enabledRig = true;
        [SerializeField] private bool useTargets = true;
        [SerializeField] private bool lookAtCamera = false;
        [SerializeField] private bool useSfmControls = false;
        [SerializeField] private bool useTargetOverrides = false;
        [SerializeField] private Transform sharedTarget;
        [SerializeField] private Transform[] targetOverrides = new Transform[0];
        [SerializeField, Range(0f, 179f)] private float maxYaw = 70f;
        [SerializeField, Range(0f, 89f)] private float maxPitch = 50f;
        [SerializeField, Min(0f)] private float followSpeed = 0f;
        [SerializeField, Range(0f, 1f)] private float targetBlend = 1f;
        [SerializeField] private SourceEyeSfmRig sfmRig;
        [SerializeField] private SourceEyeRigEntry[] eyes = new SourceEyeRigEntry[0];

        public SourceEyeRigEntry[] Eyes { get { return eyes; } }
        public bool EnabledRig { get { return enabledRig; } set { enabledRig = value; } }
        public bool UseTargets { get { return useTargets; } set { useTargets = value; } }
        public bool LookAtCamera { get { return lookAtCamera; } set { lookAtCamera = value; } }
        public bool UseSfmControls { get { return useSfmControls; } set { useSfmControls = value; } }
        public bool UseTargetOverrides { get { return useTargetOverrides; } set { useTargetOverrides = value; } }
        public Transform SharedTarget { get { return sharedTarget; } set { sharedTarget = value; } }
        public Transform[] TargetOverrides { get { return targetOverrides; } }

        public void Configure(SourceEyeRigEntry[] entries, bool cameraMode)
        {
            eyes = entries ?? new SourceEyeRigEntry[0];
            lookAtCamera = cameraMode;
            useTargets = true;
            useSfmControls = false;
            useTargetOverrides = false;
            sharedTarget = null;
            targetOverrides = new Transform[eyes.Length];
            followSpeed = 0f;
            targetBlend = 1f;
            ResetRuntimeState();
        }

        public void ConfigureTargetOverrides(Transform shared, Transform[] perEye, bool enableOverrides)
        {
            sharedTarget = shared;
            targetOverrides = perEye ?? new Transform[0];
            useTargetOverrides = enableOverrides;
        }

        public void SetSfmRig(SourceEyeSfmRig rig)
        {
            sfmRig = rig;
            useSfmControls = rig != null;
        }

        public Transform GetEffectiveTarget(int index)
        {
            if (useTargetOverrides && targetOverrides != null && index >= 0 && index < targetOverrides.Length &&
                targetOverrides[index] != null)
                return targetOverrides[index];
            if (sharedTarget != null)
                return sharedTarget;
            if (eyes != null && index >= 0 && index < eyes.Length && eyes[index] != null)
                return eyes[index].target;
            return null;
        }

        public Vector2 GetMaterialAimUv(int index)
        {
            if (!enabledRig || index < 0 || eyes == null || index >= eyes.Length)
                return Vector2.zero;
            SourceEyeRigEntry eye = eyes[index];
            return eye != null ? eye.materialAimUv : Vector2.zero;
        }

        private void OnEnable() { ResetRuntimeState(); }

        private void OnValidate()
        {
            if (eyes == null) eyes = new SourceEyeRigEntry[0];
            if (targetOverrides == null) targetOverrides = new Transform[0];
        }

        private void ResetRuntimeState()
        {
            if (eyes == null) return;
            for (int i = 0; i < eyes.Length; i++)
            {
                SourceEyeRigEntry eye = eyes[i];
                if (eye == null) continue;
                eye.hasAppliedPose = false;
                eye.lastBaseLocalRotation = Quaternion.identity;
                eye.lastAppliedLocalRotation = Quaternion.identity;
                eye.materialAimUv = Vector2.zero;
            }
        }

        private void LateUpdate()
        {
            if (!enabledRig || eyes == null) return;
            Camera cam = Application.isPlaying ? Camera.main : null;
            float dt = Application.isPlaying ? Time.unscaledDeltaTime : 1f / 60f;
            float blend = followSpeed <= 0f ? 1f : 1f - Mathf.Exp(-followSpeed * Mathf.Max(0.0001f, dt));

            for (int i = 0; i < eyes.Length; i++)
            {
                SourceEyeRigEntry eye = eyes[i];
                if (eye == null) continue;

                Transform parent = eye.bone != null && eye.bone.parent != null
                    ? eye.bone.parent
                    : (eye.followParent != null ? eye.followParent : transform);
                Quaternion currentLocal = eye.bone != null ? eye.bone.localRotation : Quaternion.identity;
                Quaternion baseLocal = currentLocal;
                bool canRotateBone = CanRotateEyeBone(eye.bone, i);
                if (canRotateBone && eye.hasAppliedPose && Quaternion.Angle(currentLocal, eye.lastAppliedLocalRotation) < 0.01f)
                    baseLocal = eye.lastBaseLocalRotation;
                else if (!canRotateBone)
                    eye.hasAppliedPose = false;

                Vector3 baseForwardParent = NormalizeOrFallback(baseLocal * NormalizeOrFallback(eye.restForwardLocal, Vector3.forward), parent.forward);
                Vector3 baseUpParent = NormalizeOrFallback(baseLocal * NormalizeOrFallback(eye.restUpLocal, Vector3.up), parent.up);
                baseUpParent = NormalizeOrFallback(Vector3.ProjectOnPlane(baseUpParent, baseForwardParent), parent.up);
                Vector3 baseRightParent = NormalizeOrFallback(Vector3.Cross(baseUpParent, baseForwardParent), parent.right);
                Vector3 eyePositionWorld = eye.bone != null
                    ? eye.bone.TransformPoint(eye.restCenterLocal)
                    : parent.TransformPoint(eye.restCenterLocal);

                Vector3 desiredTargetWorld = Vector3.zero;
                bool hasTarget = false;
                Transform overrideTarget = useTargetOverrides && targetOverrides != null && i < targetOverrides.Length
                    ? targetOverrides[i] : null;
                bool movedEyeTarget = IsEyeTargetMoved(eye);
                if (useSfmControls && sfmRig != null && overrideTarget == null && !movedEyeTarget)
                {
                    hasTarget = sfmRig.TryGetTarget(eyePositionWorld, baseForwardParent, baseUpParent, eye.sideSign, out desiredTargetWorld);
                }
                else if (useTargets)
                {
                    Transform target = overrideTarget != null ? overrideTarget : GetEffectiveTarget(i);
                    if (target != null)
                    {
                        desiredTargetWorld = target.position;
                        hasTarget = true;
                    }
                }
                if (!hasTarget && lookAtCamera && cam != null)
                {
                    desiredTargetWorld = cam.transform.position;
                    hasTarget = true;
                }
                if (!hasTarget)
                {
                    eye.materialAimUv = Vector2.zero;
                    continue;
                }

                Vector3 desiredParent = parent.InverseTransformDirection(desiredTargetWorld - eyePositionWorld);
                desiredParent = NormalizeOrFallback(desiredParent, baseForwardParent);
                Vector3 flat = Vector3.ProjectOnPlane(desiredParent, baseUpParent);
                if (flat.sqrMagnitude < 1e-8f) flat = baseForwardParent;
                flat.Normalize();

                float yaw = Mathf.Clamp(Vector3.SignedAngle(baseForwardParent, flat, baseUpParent), -maxYaw, maxYaw);
                Vector3 yawedForward = Quaternion.AngleAxis(yaw, baseUpParent) * baseForwardParent;
                Vector3 rightAxis = NormalizeOrFallback(Vector3.Cross(baseUpParent, yawedForward), baseRightParent);
                float pitch = Mathf.Clamp(Vector3.SignedAngle(yawedForward, desiredParent, rightAxis), -maxPitch, maxPitch);
                Vector3 finalForward = NormalizeOrFallback(Quaternion.AngleAxis(pitch, rightAxis) * yawedForward, yawedForward);
                eye.materialAimUv = new Vector2(
                    Mathf.Clamp(yaw / Mathf.Max(1f, maxYaw), -1f, 1f),
                    Mathf.Clamp(pitch / Mathf.Max(1f, maxPitch), -1f, 1f));

                // Source eyeball records often point at a shared head/face bone. Rotating that
                // bone for each eye moves the whole head, and two eyes sharing it overwrite one
                // another every frame. Keep gaze in the per-eye material controls in that case.
                if (!canRotateBone)
                    continue;

                Quaternion aimDeltaParent = Quaternion.FromToRotation(baseForwardParent, finalForward);
                Quaternion desiredLocalRotation = Quaternion.Slerp(baseLocal, aimDeltaParent * baseLocal, Mathf.Clamp01(targetBlend));
                if (followSpeed > 0f)
                    desiredLocalRotation = Quaternion.Slerp(baseLocal, desiredLocalRotation, blend);

                eye.lastBaseLocalRotation = baseLocal;
                eye.lastAppliedLocalRotation = desiredLocalRotation;
                eye.hasAppliedPose = true;
                eye.bone.localRotation = desiredLocalRotation;
            }
        }

        private bool CanRotateEyeBone(Transform bone, int eyeIndex)
        {
            if (bone == null || bone == transform)
                return false;

            for (int i = 0; i < eyes.Length; i++)
            {
                if (i != eyeIndex && eyes[i] != null && eyes[i].bone == bone)
                    return false;
            }

            string boneName = bone.name.ToLowerInvariant();
            bool explicitlyEyeBone = boneName.Contains("eye") || boneName.Contains("pupil");
            bool bodyBone = boneName.Contains("head") || boneName.Contains("neck") ||
                            boneName.Contains("face") || boneName.Contains("jaw") ||
                            boneName.Contains("spine") || boneName.Contains("root");
            return explicitlyEyeBone && !bodyBone;
        }

        private static bool IsEyeTargetMoved(SourceEyeRigEntry eye)
        {
            if (eye == null || eye.target == null || !eye.hasRestTargetLocalPosition)
                return false;

            SourceEyeTarget marker = eye.target.GetComponent<SourceEyeTarget>();
            if (marker != null && !marker.OverrideSfmTarget)
                return false;

            return (eye.target.localPosition - eye.restTargetLocalPosition).sqrMagnitude > 1e-8f;
        }

        private static Vector3 NormalizeOrFallback(Vector3 value, Vector3 fallback)
        {
            return value.sqrMagnitude > 1e-8f ? value.normalized : fallback.normalized;
        }
    }
}
