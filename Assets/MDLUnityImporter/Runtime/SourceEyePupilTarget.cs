// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// A simple Empty that can drive both an eye target and the iris/pupil material.
    /// Create or assign one per eye. The starting local position is treated as neutral.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyePupilTarget : MonoBehaviour
    {
        [SerializeField] private int eyeIndex = -1;
        [SerializeField] private Vector3 restLocalPosition;
        [SerializeField] private Quaternion restLocalRotation = Quaternion.identity;
        [SerializeField] private bool captureRestOnEnable = true;

        public int EyeIndex { get { return eyeIndex; } }
        public Vector3 RestLocalPosition { get { return restLocalPosition; } }

        public void Configure(int index)
        {
            eyeIndex = index;
            CaptureRest();
        }

        public void CaptureRest()
        {
            restLocalPosition = transform.localPosition;
            restLocalRotation = transform.localRotation;
        }

        public Vector2 GetOffset(float multiplier)
        {
            Vector3 delta = transform.localPosition - restLocalPosition;
            Vector3 right = restLocalRotation * Vector3.right;
            Vector3 up = restLocalRotation * Vector3.up;
            return new Vector2(Vector3.Dot(delta, right), Vector3.Dot(delta, up)) * multiplier;
        }

        private void OnEnable()
        {
            if (captureRestOnEnable && !Application.isPlaying)
                CaptureRest();
        }

        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireSphere(Vector3.zero, 0.018f);
            Gizmos.DrawLine(Vector3.zero, Vector3.right * 0.06f);
            Gizmos.DrawLine(Vector3.zero, Vector3.up * 0.06f);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * 0.08f);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
