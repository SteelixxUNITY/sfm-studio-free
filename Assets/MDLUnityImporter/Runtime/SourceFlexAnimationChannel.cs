// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Animation-only channel for one existing SourceFlexControls UI control.
    /// This class intentionally has a unique name so it cannot conflict with older
    /// SourceFlexControlChannel files from previous importer revisions.
    /// </summary>
    [ExecuteAlways]
    public sealed class SourceFlexAnimationChannel : MonoBehaviour
    {
        [SerializeField] private int sourceControlIndex = -1;
        [SerializeField] private string sourceControlName = "Control";
        [SerializeField, Range(0f, 1f)] private float leftValue;
        [SerializeField, Range(0f, 1f)] private float rightValue;
        [SerializeField, Range(0f, 1f)] private float nWayValue;

        public int SourceControlIndex { get { return sourceControlIndex; } }
        public string SourceControlName { get { return sourceControlName; } }
        public float LeftValue { get { return leftValue; } set { leftValue = Mathf.Clamp01(value); } }
        public float RightValue { get { return rightValue; } set { rightValue = Mathf.Clamp01(value); } }
        public float NWayValue { get { return nWayValue; } set { nWayValue = Mathf.Clamp01(value); } }

        public void Configure(int controlIndex, string controlName, float left, float right, float nway)
        {
            sourceControlIndex = controlIndex;
            sourceControlName = string.IsNullOrEmpty(controlName) ? "Control_" + controlIndex : controlName;
            leftValue = Mathf.Clamp01(left);
            rightValue = Mathf.Clamp01(right);
            nWayValue = Mathf.Clamp01(nway);
        }
    }
}
