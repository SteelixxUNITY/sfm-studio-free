// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

#if UNITY_EDITOR
using System;
using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Keeps Source/SourceGeneric's hidden ShaderLab render-state properties in
/// sync with its visible _Mode value. This is required because ShaderLab
/// Blend/ZWrite/Queue states cannot be selected dynamically by shader code.
/// The shader's lighting and texture calculations are not changed.
/// </summary>
internal static class SourceGenericBlendModeUtility
{
    private const string ShaderName = "Source/SourceGeneric";

    // UnityEngine.Rendering.Blend values, written as ints to avoid adding
    // another namespace dependency to material import callbacks.
    private const float BlendZero = 0f;
    private const float BlendOne = 1f;
    private const float BlendSrcAlpha = 5f;
    private const float BlendOneMinusSrcAlpha = 10f;

    private const int QueueGeometry = 2000;
    private const int QueueAlphaTest = 2450;
    private const int QueueTransparent = 3000;

    public static bool Apply(Material material)
    {
        if (material == null || material.shader == null || material.shader.name != ShaderName)
            return false;

        int mode = material.HasProperty("_Mode")
            ? Mathf.Clamp(Mathf.RoundToInt(material.GetFloat("_Mode")), 0, 3)
            : 0;

        float srcBlend;
        float dstBlend;
        float zWrite;
        int renderQueue;
        string renderType;

        switch (mode)
        {
            case 1: // Alpha test / cutout
                srcBlend = BlendOne;
                dstBlend = BlendZero;
                zWrite = 1f;
                renderQueue = QueueAlphaTest;
                renderType = "TransparentCutout";
                break;

            case 2: // Standard transparency
                srcBlend = BlendSrcAlpha;
                dstBlend = BlendOneMinusSrcAlpha;
                zWrite = 0f;
                renderQueue = QueueTransparent;
                renderType = "Transparent";
                break;

            case 3: // Additive light/glow materials
                srcBlend = BlendSrcAlpha;
                dstBlend = BlendOne;
                zWrite = 0f;
                renderQueue = QueueTransparent;
                renderType = "Transparent";
                break;

            default: // Opaque
                srcBlend = BlendOne;
                dstBlend = BlendZero;
                zWrite = 1f;
                renderQueue = QueueGeometry;
                renderType = "Opaque";
                break;
        }

        // SFM-imported translucent/additive materials use premultiplied blending (_SFMPremultiplied):
        // the shader scales the lit colour by alpha itself, so the blend must not do it again.
        bool premultiplied = mode > 1 && material.HasProperty("_SFMPremultiplied") &&
            material.GetFloat("_SFMPremultiplied") > 0.5f;
        if (mode == 2 && premultiplied) srcBlend = BlendOne;
        if (mode == 3 && premultiplied) { srcBlend = BlendOne; dstBlend = BlendOne; }
        bool changed = false;
        if (mode < 2)
            changed |= SetFloatIfDifferent(material, "_SFMPremultiplied", 0f);
        changed |= SetFloatIfDifferent(material, "_SrcBlend", srcBlend);
        changed |= SetFloatIfDifferent(material, "_DstBlend", dstBlend);
        changed |= SetFloatIfDifferent(material, "_ZWrite", zWrite);

        if (material.renderQueue != renderQueue)
        {
            material.renderQueue = renderQueue;
            changed = true;
        }

        if (!string.Equals(material.GetTag("RenderType", false, string.Empty), renderType,
            StringComparison.Ordinal))
        {
            material.SetOverrideTag("RenderType", renderType);
            changed = true;
        }

        return changed;
    }

    private static bool SetFloatIfDifferent(Material material, string property, float value)
    {
        if (!material.HasProperty(property) || Mathf.Approximately(material.GetFloat(property), value))
            return false;

        material.SetFloat(property, value);
        return true;
    }

    public static bool IsMaterialAssetPath(string path)
    {
        return !string.IsNullOrEmpty(path) &&
               string.Equals(Path.GetExtension(path), ".mat", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Automatically fixes SourceGeneric materials after Unity imports them.</summary>
internal sealed class SourceGenericMaterialPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(
        string[] importedAssets,
        string[] deletedAssets,
        string[] movedAssets,
        string[] movedFromAssetPaths)
    {
        if (importedAssets == null)
            return;

        foreach (string path in importedAssets)
        {
            if (!SourceGenericBlendModeUtility.IsMaterialAssetPath(path))
                continue;

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (SourceGenericBlendModeUtility.Apply(material))
                EditorUtility.SetDirty(material);
        }
    }
}

/// <summary>Also corrects materials when the user saves them in the Inspector.</summary>
internal sealed class SourceGenericMaterialSaveProcessor : AssetModificationProcessor
{
    private static string[] OnWillSaveAssets(string[] paths)
    {
        if (paths == null)
            return paths;

        foreach (string path in paths)
        {
            if (!SourceGenericBlendModeUtility.IsMaterialAssetPath(path))
                continue;

            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (SourceGenericBlendModeUtility.Apply(material))
                EditorUtility.SetDirty(material);
        }

        return paths;
    }
}

/// <summary>One-time repair command for materials that were already imported.</summary>
internal static class SourceGenericBlendModeMenu
{
    internal static void FixExistingMaterials()
    {
        string[] materialGuids = AssetDatabase.FindAssets("t:Material", new[] { "Assets" });
        int fixedCount = 0;

        foreach (string guid in materialGuids)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!SourceGenericBlendModeUtility.Apply(material))
                continue;

            EditorUtility.SetDirty(material);
            fixedCount++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("SourceGeneric light rendering repair complete. Updated " +
                  fixedCount + " material(s).");
    }
}
#endif
