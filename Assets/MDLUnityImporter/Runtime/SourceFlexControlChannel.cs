// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// One animation-friendly Source face control. These floats are deliberately serialized on
    /// a normal MonoBehaviour so Unity's Animation window can key them directly.
    /// </summary>
    [ExecuteAlways]
    public sealed class SourceFlexControlChannel : MonoBehaviour
    {
        [SerializeField, Range(0f, 1f)] private float leftValue;
        [SerializeField, Range(0f, 1f)] private float rightValue;
        [SerializeField, Range(0f, 1f)] private float nWayValue;

        public float LeftValue { get { return leftValue; } set { leftValue = Mathf.Clamp01(value); } }
        public float RightValue { get { return rightValue; } set { rightValue = Mathf.Clamp01(value); } }
        public float NWayValue { get { return nWayValue; } set { nWayValue = Mathf.Clamp01(value); } }

        internal void Configure(float left, float right, float nway)
        {
            leftValue = Mathf.Clamp01(left);
            rightValue = Mathf.Clamp01(right);
            nWayValue = Mathf.Clamp01(nway);
        }
    }
}
