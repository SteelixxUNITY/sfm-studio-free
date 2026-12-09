// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeTarget : MonoBehaviour
    {
        [SerializeField] private int eyeIndex = -1;
        [SerializeField] private bool overrideSfmTarget = true;

        public int EyeIndex { get { return eyeIndex; } }
        public bool OverrideSfmTarget { get { return overrideSfmTarget; } set { overrideSfmTarget = value; } }
        public void Configure(int index) { eyeIndex = index; }

        private void OnDrawGizmos()
        {
            float size = 0.025f;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);
            Gizmos.DrawWireSphere(Vector3.zero, size);
            Gizmos.DrawLine(Vector3.zero, Vector3.forward * (size * 4f));
            Gizmos.DrawLine(Vector3.zero, Vector3.up * (size * 2f));
            Gizmos.DrawLine(Vector3.zero, Vector3.right * (size * 2f));
            Gizmos.matrix = Matrix4x4.identity;
            Gizmos.DrawLine(transform.position, transform.position + transform.forward * (size * 5f));
        }
    }
}
