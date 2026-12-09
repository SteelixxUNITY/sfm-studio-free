// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Runtime/editor helper for Source bodygroup variants created by the MDL importer.
    /// Each Source body part is represented by a group with one or more mutually-exclusive variants.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SourceBodygroupController : MonoBehaviour
    {
        [Serializable]
        public sealed class Group
        {
            public string Name;
            public GameObject[] Variants;

            public Group(string name, GameObject[] variants)
            {
                Name = name;
                Variants = variants;
            }
        }

        [SerializeField] private Group[] groups = Array.Empty<Group>();

        public int GroupCount { get { return groups == null ? 0 : groups.Length; } }

        public string GetGroupName(int groupIndex)
        {
            if (!IsValidGroup(groupIndex)) return string.Empty;
            return groups[groupIndex].Name;
        }

        public int GetVariantCount(int groupIndex)
        {
            if (!IsValidGroup(groupIndex) || groups[groupIndex].Variants == null) return 0;
            return groups[groupIndex].Variants.Length;
        }

        public int GetActiveVariant(int groupIndex)
        {
            if (!IsValidGroup(groupIndex)) return -1;
            GameObject[] variants = groups[groupIndex].Variants;
            for (int i = 0; i < variants.Length; i++)
                if (variants[i] != null && variants[i].activeSelf)
                    return i;
            return -1;
        }

        public void SetVariant(int groupIndex, int variantIndex)
        {
            if (!IsValidGroup(groupIndex)) return;
            GameObject[] variants = groups[groupIndex].Variants;
            if (variants == null || variantIndex < 0 || variantIndex >= variants.Length)
                return;

            for (int i = 0; i < variants.Length; i++)
                if (variants[i] != null)
                    variants[i].SetActive(i == variantIndex);
        }

        public void SetFirstVariants()
        {
            if (groups == null) return;
            for (int i = 0; i < groups.Length; i++)
                SetVariant(i, 0);
        }

        public void Configure(Group[] importedGroups)
        {
            groups = importedGroups ?? Array.Empty<Group>();
            SetFirstVariants();
        }

        private bool IsValidGroup(int index)
        {
            return groups != null && index >= 0 && index < groups.Length;
        }
    }
}

