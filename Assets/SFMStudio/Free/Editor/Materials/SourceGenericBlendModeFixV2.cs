// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Repairs Source/SourceGeneric material render states. The shader's surface
/// and lighting calculations are deliberately left untouched.
///
/// Important: Source $additive sprites commonly use RGB contribution rather
/// than a meaningful texture alpha. They must use Blend One One, not
/// SrcAlpha One, or an absent/white alpha channel can reveal the whole quad.
/// </summary>
internal static class SourceGenericBlendModeFixV2
{
    private const string ShaderName = "Source/SourceGeneric";
    private const int QueueGeometry = 2000;
    private const int QueueAlphaTest = 2450;
    private const int QueueTransparent = 3000;

    internal static bool Apply(Material material)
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
            case 1: // Alpha-test / cutout
                srcBlend = (float)BlendMode.One;
                dstBlend = (float)BlendMode.Zero;
                zWrite = 1f;
                renderQueue = QueueAlphaTest;
                renderType = "TransparentCutout";
                break;

            case 2: // Conventional alpha transparency
                srcBlend = (float)BlendMode.SrcAlpha;
                dstBlend = (float)BlendMode.OneMinusSrcAlpha;
                zWrite = 0f;
                renderQueue = QueueTransparent;
                renderType = "Transparent";
                break;

            case 3: // Source additive glow/light sprites (FIX: ignore texture alpha)
                srcBlend = (float)BlendMode.One;
                dstBlend = (float)BlendMode.One;
                zWrite = 0f;
                renderQueue = QueueTransparent;
                renderType = "Transparent";
                break;

            default: // Opaque
                srcBlend = (float)BlendMode.One;
                dstBlend = (float)BlendMode.Zero;
                zWrite = 1f;
                renderQueue = QueueGeometry;
                renderType = "Opaque";
                break;
        }

        // SFM-imported translucent/additive materials use premultiplied blending (_SFMPremultiplied):
        // the shader scales the lit colour by alpha itself, so the blend must not do it again.
        bool premultiplied = mode > 1 && material.HasProperty("_SFMPremultiplied") &&
            material.GetFloat("_SFMPremultiplied") > 0.5f;
        if (mode == 2 && premultiplied) srcBlend = (float)BlendMode.One;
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

    internal static List<Material> GetMaterialsAtPath(string path)
    {
        var matchingMaterials = new List<Material>();
        if (string.IsNullOrEmpty(path))
            return matchingMaterials;

        UnityEngine.Object[] assets;
        try { assets = AssetDatabase.LoadAllAssetsAtPath(path); }
        catch { return matchingMaterials; }

        if (assets == null)
            return matchingMaterials;

        foreach (UnityEngine.Object asset in assets)
        {
            Material material = asset as Material;
            if (material != null && material.shader != null && material.shader.name == ShaderName)
                matchingMaterials.Add(material);
        }
        return matchingMaterials;
    }

    internal static int RepairPath(string path)
    {
        int changedCount = 0;
        foreach (Material material in GetMaterialsAtPath(path))
        {
            if (!Apply(material))
                continue;

            EditorUtility.SetDirty(material);
            changedCount++;
        }
        return changedCount;
    }

    internal static void RepairAllMaterials()
    {
        string[] paths = AssetDatabase.GetAllAssetPaths();
        int changedCount = 0;
        int inspectedCount = 0;

        foreach (string path in paths)
        {
            if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                continue;

            foreach (Material material in GetMaterialsAtPath(path))
            {
                inspectedCount++;
                if (!Apply(material))
                    continue;

                EditorUtility.SetDirty(material);
                changedCount++;
            }
        }

        AssetDatabase.SaveAssets();
        Debug.Log("SourceGeneric V2 repair finished. Inspected " + inspectedCount +
                  " material(s), updated " + changedCount +
                  ". Additive mode now uses Blend One One.");
    }

    internal static void SetSelectedMaterialsToAdditive()
    {
        Material[] selected = Selection.objects.OfType<Material>()
            .Where(m => m != null && m.shader != null && m.shader.name == ShaderName)
            .Distinct().ToArray();

        if (selected.Length == 0)
        {
            Debug.LogWarning("Select one or more Source/SourceGeneric material assets in the Project window first.");
            return;
        }

        int changedCount = 0;
        foreach (Material material in selected)
        {
            Undo.RecordObject(material, "Set SourceGeneric Additive Light Mode");
            if (material.HasProperty("_Mode"))
                material.SetFloat("_Mode", 3f);
            Apply(material);
            EditorUtility.SetDirty(material);
            changedCount++;
        }

        AssetDatabase.SaveAssets();
        Debug.Log("Set " + changedCount + " selected SourceGeneric material(s) to additive light mode (One / One).");
    }

    internal static void DiagnoseMaterials()
    {
        string[] paths = AssetDatabase.GetAllAssetPaths();
        int found = 0;
        foreach (string path in paths)
        {
            if (!path.StartsWith("Assets/", StringComparison.Ordinal))
                continue;

            foreach (Material material in GetMaterialsAtPath(path))
            {
                found++;
                int mode = material.HasProperty("_Mode")
                    ? Mathf.RoundToInt(material.GetFloat("_Mode")) : -1;
                string texName = material.HasProperty("_MainTex")
                    ? (material.GetTexture("_MainTex") != null ? material.GetTexture("_MainTex").name : "<none>")
                    : "<no _MainTex>";
                string texturePath = material.HasProperty("_MainTex") && material.GetTexture("_MainTex") != null
                    ? AssetDatabase.GetAssetPath(material.GetTexture("_MainTex")) : string.Empty;
                string alphaInfo = "unknown";
                TextureImporter textureImporter = AssetImporter.GetAtPath(texturePath) as TextureImporter;
                if (textureImporter != null)
                    alphaInfo = textureImporter.DoesSourceTextureHaveAlpha() ? "source has alpha" : "source has NO alpha";

                Debug.Log("[SourceGeneric V2] " + AssetDatabase.GetAssetPath(material) +
                    " | material=" + material.name +
                    " | mode=" + mode +
                    " | SrcBlend=" + (material.HasProperty("_SrcBlend") ? material.GetFloat("_SrcBlend").ToString() : "n/a") +
                    " | DstBlend=" + (material.HasProperty("_DstBlend") ? material.GetFloat("_DstBlend").ToString() : "n/a") +
                    " | ZWrite=" + (material.HasProperty("_ZWrite") ? material.GetFloat("_ZWrite").ToString() : "n/a") +
                    " | MainTex=" + texName +
                    " | texture=" + texturePath +
                    " | alpha=" + alphaInfo, material);
            }
        }

        Debug.Log("SourceGeneric V2 diagnostics finished. Found " + found + " matching material(s).");
    }
}

/// <summary>Repairs both standalone .mat files and model-embedded materials on import.</summary>
internal sealed class SourceGenericV2AssetPostprocessor : AssetPostprocessor
{
    private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
        string[] movedAssets, string[] movedFromAssetPaths)
    {
        if (importedAssets == null || importedAssets.Length == 0)
            return;

        int changedCount = 0;
        foreach (string path in importedAssets)
            changedCount += SourceGenericBlendModeFixV2.RepairPath(path);

        if (changedCount > 0)
            Debug.Log("SourceGeneric V2: repaired " + changedCount + " imported material(s).");
    }
}
#endif
