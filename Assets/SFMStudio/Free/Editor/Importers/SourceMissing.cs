// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEditor;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// SFM's pink and black checkerboard, shown wherever a material or texture could not be found.
    /// The importers treat it as an empty slot, so it is replaced as soon as the real texture turns up.
    /// </summary>
    internal static class SourceMissing
    {
        public const string Guid = "5f0c8e2ab7d14c6f9e3a1b2c4d5e6f70";
        private const string Tag = "SfmStudioMissing";
        private const int Size = 64, Cell = 8;
        private static Texture2D asset, copy;

        /// <summary>The checkerboard as a project asset, safe to save in a material. Null only while SFM Studio itself is still being imported.</summary>
        public static Texture2D Asset
        {
            get
            {
                if (asset == null) asset = AssetDatabase.LoadAssetAtPath<Texture2D>(AssetDatabase.GUIDToAssetPath(Guid));
                return asset;
            }
        }

        /// <summary>For previews, which save nothing: the asset, or the same picture in memory.</summary>
        public static Texture2D Texture
        {
            get
            {
                if (Asset != null) return asset;
                if (copy != null) return copy;
                copy = new Texture2D(Size, Size, TextureFormat.RGB24, true) { name = "SfmMissingTexture", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Point };
                copy.SetPixels32(Pixels());
                copy.Apply(true, true);
                return copy;
            }
        }

        public const int PixelSize = Size;

        public static Color32[] Pixels()
        {
            Color32[] pixels = new Color32[Size * Size];
            for (int i = 0; i < pixels.Length; i++)
                pixels[i] = (i % Size / Cell + i / Size / Cell) % 2 == 1 ? new Color32(255, 0, 255, 255) : new Color32(0, 0, 0, 255);
            return pixels;
        }

        /// <summary>True for an empty slot and for the checkerboard.</summary>
        public static bool IsMissing(Texture texture)
        {
            if (texture == null || texture == asset || texture == copy) return true;
            return texture.name == "SfmMissingTexture" && texture == Asset;
        }

        /// <summary>True when a VMT names a real texture file (not nothing, and not one the engine makes while running).</summary>
        public static bool Expected(string textureName)
        {
            if (string.IsNullOrWhiteSpace(textureName)) return false;
            string name = textureName.Trim().Trim('"').Replace('\\', '/');
            name = name.Substring(name.LastIndexOf('/') + 1);
            return name.Length > 0 && !name.StartsWith("_rt", StringComparison.OrdinalIgnoreCase) && !name.StartsWith("env_cubemap", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Marks a material made without any VMT, so finding the VMT later replaces all of it.</summary>
        public static void Mark(Material material)
        {
            if (Asset == null || !material.HasProperty("_MainTex")) return;
            material.SetTexture("_MainTex", Asset);
            material.SetOverrideTag(Tag, "1");
        }

        /// <summary>A material nobody has given a texture since it was made for a missing VMT.</summary>
        public static bool IsMarked(Material material)
        {
            return material != null && material.GetTag(Tag, false, string.Empty) == "1" && material.HasProperty("_MainTex") && IsMissing(material.GetTexture("_MainTex"));
        }
    }
}
