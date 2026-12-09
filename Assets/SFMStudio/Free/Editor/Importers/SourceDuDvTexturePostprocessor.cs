// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEditor;

namespace MdlUnityImporter
{
    /// <summary>
    /// Source DuDv maps (UV88 "*_dudv" textures) hold small signed offsets biased around 0.5. Read as
    /// sRGB colour, 0.5 becomes ~0.21 and the whole surface is pushed sideways; block compression
    /// quantises the +-0.13 range into visible steps. Whatever path created the PNG, keep it linear,
    /// uncompressed vector data.
    /// </summary>
    internal sealed class SourceDuDvTexturePostprocessor : AssetPostprocessor
    {
        internal static bool IsSourceDuDvTexture(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return false;
            string path = assetPath.Replace('\\', '/');
            string name = System.IO.Path.GetFileNameWithoutExtension(path);
            return path.IndexOf("/materials/", StringComparison.OrdinalIgnoreCase) >= 0 &&
                   name.IndexOf("dudv", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private void OnPreprocessTexture()
        {
            if (!IsSourceDuDvTexture(assetPath)) return;
            TextureImporter importer = assetImporter as TextureImporter;
            if (importer == null) return;
            if (importer.textureType == TextureImporterType.NormalMap) importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = false;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
        }
    }
}
