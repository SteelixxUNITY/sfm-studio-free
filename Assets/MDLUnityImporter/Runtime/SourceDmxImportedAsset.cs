// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Metadata attached to scene objects that came from an external Source asset.
    /// This keeps unresolved model, map, particle and sound references visible in Unity.
    /// </summary>
    public sealed class SourceDmxImportedAsset : MonoBehaviour
    {
        [SerializeField] private string sourceElementType;
        [SerializeField] private string sourceElementName;
        [SerializeField] private string sourcePath;
        [SerializeField] private string resolvedAssetPath;
        [SerializeField] private bool resolved;

        public string SourceElementType { get { return sourceElementType; } }
        public string SourceElementName { get { return sourceElementName; } }
        public string SourcePath { get { return sourcePath; } }
        public string ResolvedAssetPath { get { return resolvedAssetPath; } }
        public bool Resolved { get { return resolved; } }

        public void SetData(string elementType, string elementName, string originalPath, string assetPath, bool isResolved)
        {
            sourceElementType = elementType ?? string.Empty;
            sourceElementName = elementName ?? string.Empty;
            sourcePath = originalPath ?? string.Empty;
            resolvedAssetPath = assetPath ?? string.Empty;
            resolved = isResolved;
        }
    }
}
