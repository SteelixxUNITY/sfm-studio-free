// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEngine;

namespace MdlUnityImporter
{
    [Serializable]
    public sealed class SourceEyeDefinition
    {
        public int EyeIndex;
        public string Name;
        public int BoneIndex;
        public Vector3 Org;
        public float Radius;
        public Vector3 Up;
        public Vector3 Forward;
        public int MaterialIndex = -1;
        public int IrisMaterialIndex = -1;
        public int GlintMaterialIndex = -1;
        public float IrisScale = 1f;
        /// <summary>Width the iris texture spans, in Source units (1 / iris_scale + zoffset); 0 if unknown.</summary>
        public float IrisWidth;
    }

}
