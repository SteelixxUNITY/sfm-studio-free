// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEngine;

namespace MdlUnityImporter
{
    public enum SourceEyeSfmControlAxis
    {
        Horizontal,
        Vertical
    }

    /// <summary>
    /// A Unity approximation of Source/SFM's classic eye controls. The hierarchy is intentionally
    /// made from ordinary Empty GameObjects so the controls can be keyed in the Animation window,
    /// parented, or manipulated directly in the Scene view.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeSfmRig : MonoBehaviour
    {
        [SerializeField] private bool enabledRig = true;
        [SerializeField] private bool useViewTarget = true;
        [SerializeField] private bool useCameraFallback = true;
        [SerializeField] private Transform viewTarget;
        [SerializeField] private SourceEyeSfmSlider rightLeftControl;
        [SerializeField] private SourceEyeSfmSlider upDownControl;
        [SerializeField] private SourceEyeSfmSlider localViewTargetFactorControl;
        [SerializeField] private SourceEyeSfmSlider convergenceControl;
        [SerializeField] private SourceEyeRig eyeRig;

        public bool EnabledRig { get { return enabledRig; } set { enabledRig = value; } }
        public bool UseViewTarget { get { return useViewTarget; } set { useViewTarget = value; } }
        public Transform ViewTarget { get { return viewTarget; } set { viewTarget = value; } }
        public float EyesRightLeft { get { return rightLeftControl != null ? rightLeftControl.Value : 0f; } }
        public float EyesUpDown { get { return upDownControl != null ? upDownControl.Value : 0f; } }
        public float LocalViewTargetFactor { get { return localViewTargetFactorControl != null ? Mathf.Clamp01(localViewTargetFactorControl.Value) : 1f; } }
        public float EyesConvergence { get { return convergenceControl != null ? convergenceControl.Value : 0f; } }

        public void Configure(SourceEyeRig rig, Transform target, SourceEyeSfmSlider horizontal,
            SourceEyeSfmSlider vertical, SourceEyeSfmSlider factor, SourceEyeSfmSlider convergence)
        {
            eyeRig = rig;
            viewTarget = target;
            rightLeftControl = horizontal;
            upDownControl = vertical;
            localViewTargetFactorControl = factor;
            convergenceControl = convergence;
            enabledRig = true;
            useViewTarget = true;
            useCameraFallback = true;
        }

        public bool TryGetTarget(Vector3 eyePositionWorld, Vector3 forwardWorld, Vector3 upWorld,
            int sideSign, out Vector3 targetWorld)
        {
            targetWorld = default(Vector3);
            Camera cam = Application.isPlaying ? Camera.main : null;
            bool hasCamera = useCameraFallback && cam != null;
            bool hasTarget = useViewTarget && viewTarget != null;
            if (!hasCamera && !hasTarget)
                return false;

            Vector3 cameraTarget = hasCamera ? cam.transform.position : eyePositionWorld + forwardWorld * 10f;
            Vector3 requestedTarget = hasTarget ? viewTarget.position : cameraTarget;
            float factor = hasTarget ? LocalViewTargetFactor : 0f;
            targetWorld = Vector3.Lerp(cameraTarget, requestedTarget, factor);

            Vector3 baseForward = NormalizeOrFallback(forwardWorld, transform.forward);
            Vector3 baseUp = NormalizeOrFallback(upWorld, transform.up);
            baseUp = NormalizeOrFallback(Vector3.ProjectOnPlane(baseUp, baseForward), transform.up);
            Vector3 right = NormalizeOrFallback(Vector3.Cross(baseUp, baseForward), transform.right);

            float yaw = Mathf.Clamp(EyesRightLeft, -90f, 90f);
            float pitch = Mathf.Clamp(EyesUpDown, -90f, 90f);
            Vector3 adjustedForward = Quaternion.AngleAxis(yaw, baseUp) * baseForward;
            adjustedForward = Quaternion.AngleAxis(-pitch, right) * adjustedForward;

            float convergence = Mathf.Clamp(EyesConvergence, -45f, 45f);
            if (Mathf.Abs(convergence) > 0.0001f && sideSign != 0)
                adjustedForward = Quaternion.AngleAxis(-sideSign * convergence, baseUp) * adjustedForward;

            adjustedForward = NormalizeOrFallback(adjustedForward, baseForward);
            float distance = Mathf.Max(0.25f, Vector3.Dot(targetWorld - eyePositionWorld, baseForward));
            Vector3 controlPoint = eyePositionWorld + adjustedForward * distance;

            // Keep the actual viewTarget dominant while the classic sliders add local angular
            // offsets. This is much closer to the feel of Source/SFM than replacing the target.
            targetWorld = Vector3.Lerp(targetWorld, controlPoint, 0.72f);
            return true;
        }

        private static Vector3 NormalizeOrFallback(Vector3 value, Vector3 fallback)
        {
            return value.sqrMagnitude > 1e-8f ? value.normalized : fallback.normalized;
        }

        private void OnDrawGizmos()
        {
            if (viewTarget == null)
                return;
            Gizmos.DrawLine(transform.position, viewTarget.position);
            Gizmos.DrawWireSphere(viewTarget.position, 0.025f);
        }
    }
}
