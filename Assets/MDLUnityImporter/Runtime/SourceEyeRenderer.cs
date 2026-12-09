// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    [DisallowMultipleComponent]
    public sealed class SourceEyeRenderer : MonoBehaviour
    {
        [SerializeField] private SourceEyeDefinition[] definitions = new SourceEyeDefinition[0];
        [SerializeField] private int[] sourceMaterialIndices = new int[0];

        public SourceEyeDefinition[] Definitions { get { return definitions; } }
        public int[] SourceMaterialIndices { get { return sourceMaterialIndices; } }

        public void Configure(SourceEyeDefinition[] values, int[] materialIndices)
        {
            definitions = values ?? new SourceEyeDefinition[0];
            sourceMaterialIndices = materialIndices ?? new int[0];
        }
    }
}
