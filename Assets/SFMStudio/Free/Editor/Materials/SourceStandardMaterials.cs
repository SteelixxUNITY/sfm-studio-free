// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>
    /// Turns imported Source materials into plain Unity Standard materials, in place (models keep their references),
    /// and back again. Phong / $envmap become smoothness and metallic, $selfillum becomes emission; masks that Standard
    /// cannot read directly are baked into PNGs next to the material. Eyes, refraction, water, sprites and additive
    /// glows have no Standard equivalent and are left alone.
    /// </summary>
    internal static class SourceStandardMaterials
    {
        private const string ConvertedTag = "SfmStudioStandard";
        private const string BackupPrefix = "SfmStudioSourceMaterial:";
        private const int MaxBakeSize = 2048;

        /// <summary>True for a material this tool made Standard. The importers leave those alone.</summary>
        internal static bool IsConverted(Material material)
        {
            return material != null && material.GetTag(ConvertedTag, false, "") == "1";
        }

        internal static bool CanConvert(Material material)
        {
            if (material == null || material.shader == null) return false;
            string shader = material.shader.name;
            if (shader != "Source/SourceGeneric" && shader != "Source/UnlitGeneric") return false;
            return material.GetFloat("_Mode") < 2.5f; // additive: Standard has no such mode
        }

        // ------------------------------------------------------------------ what is selected

        /// <summary>Every material of the selected materials, folders, models (project) and objects (scene).</summary>
        internal static List<Material> CollectSelected()
        {
            HashSet<Material> found = new HashSet<Material>();
            foreach (UnityEngine.Object selected in Selection.objects)
            {
                Material material = selected as Material;
                if (material != null) { found.Add(material); continue; }
                GameObject gameObject = selected as GameObject;
                if (gameObject != null)
                {
                    foreach (Renderer renderer in gameObject.GetComponentsInChildren<Renderer>(true))
                        foreach (Material m in renderer.sharedMaterials)
                            if (m != null) found.Add(m);
                    continue;
                }
                string path = AssetDatabase.GetAssetPath(selected);
                if (!AssetDatabase.IsValidFolder(path)) continue;
                foreach (string guid in AssetDatabase.FindAssets("t:Material", new[] { path }))
                {
                    string materialPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (!materialPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) continue;
                    Material m = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                    if (m != null) found.Add(m);
                }
            }
            return new List<Material>(found);
        }

        internal static string ConvertSelected() { return Convert(CollectSelected()); }
        internal static string RestoreSelected() { return Restore(CollectSelected()); }

        // ------------------------------------------------------------------ new imports

        private static readonly HashSet<string> pending = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>A new editable material was made: when "Unity Standard" is on, convert it once the import is done.</summary>
        internal static void OnMaterialCreated(string materialPath)
        {
            if (!SourceSfmImportOptions.StandardMaterials || !BelongsToModel(materialPath)) return;
            if (pending.Count == 0) EditorApplication.delayCall += ConvertPending;
            pending.Add(materialPath);
        }

        private static void ConvertPending()
        {
            List<Material> materials = new List<Material>();
            foreach (string path in pending)
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (material != null) materials.Add(material);
            }
            pending.Clear();
            if (materials.Count > 0) Debug.Log("SFM Studio: " + Convert(materials));
        }

        // Maps light their materials with baked Source lighting and particles need their own shaders.
        private static bool BelongsToModel(string materialPath)
        {
            string path = materialPath.Replace('\\', '/');
            if (path.IndexOf("/SourceBSPMaps/", StringComparison.OrdinalIgnoreCase) >= 0 ||
                path.IndexOf("_PCF/", StringComparison.OrdinalIgnoreCase) >= 0) return false;
            string root = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            for (string folder = Path.GetDirectoryName(path); !string.IsNullOrEmpty(folder) && folder != "Assets"; folder = Path.GetDirectoryName(folder))
            {
                string absolute = Path.Combine(root, folder);
                if (Directory.Exists(absolute) && Directory.GetFiles(absolute, "*.mdl").Length > 0) return true;
            }
            return false;
        }

        // ------------------------------------------------------------------ convert

        internal static string Convert(List<Material> materials)
        {
            Shader standard = Shader.Find("Standard");
            if (standard == null) return "Unity's Standard shader was not found.";
            int done = 0, already = 0, special = 0, locked = 0, twoSided = 0;
            try
            {
                for (int i = 0; i < materials.Count; i++)
                {
                    Material material = materials[i];
                    if (material.shader != null && material.shader.name == "Standard") { already++; continue; }
                    if (!CanConvert(material)) { special++; continue; }
                    string path = AssetDatabase.GetAssetPath(material);
                    if (!path.EndsWith(".mat", StringComparison.OrdinalIgnoreCase)) { locked++; continue; }
                    EditorUtility.DisplayProgressBar("Unity Standard materials", material.name, (float)i / materials.Count);
                    if (material.GetFloat("_Cull") < 1.5f) twoSided++;
                    ConvertOne(material, path, standard);
                    done++;
                }
            }
            finally { EditorUtility.ClearProgressBar(); }
            AssetDatabase.SaveAssets();

            string message = "Made " + done + " material(s) Unity Standard.";
            if (already > 0) message += " " + already + " already Standard.";
            if (special > 0) message += " Left " + special + " as they were (eyes, glass, water, glows and other shaders Standard can't do).";
            if (locked > 0) message += " " + locked + " can't be edited (reimport the model to get editable .mat files).";
            if (twoSided > 0) message += " " + twoSided + " were two-sided; Standard only draws the front.";
            return message;
        }

        private static void ConvertOne(Material material, string path, Shader standard)
        {
            string backup = EditorJsonUtility.ToJson(material);
            bool unlit = material.shader.name == "Source/UnlitGeneric";
            // Read everything from a copy: Standard shares property names (_Mode, _MainTex...) with other meanings.
            Material source = new Material(material);
            try
            {
                Texture baseTexture = source.GetTexture("_MainTex");
                Color tint = Linear(source, "_Color", !unlit); // SourceGeneric's _Color is [HDR]: already linear
                float alpha = source.GetColor("_Color").a;
                if (!unlit)
                {
                    if (F(source, "_BlendTintByBaseAlphaEnabled") > 0.5f) tint = Color.white; // only tints masked areas
                    else tint *= Linear(source, "_Color2", false);
                }

                int mode = Mathf.RoundToInt(source.GetFloat("_Mode"));
                Vector2 scale = source.GetTextureScale("_MainTex"), offset = source.GetTextureOffset("_MainTex");

                // Start from a clean Standard material so nothing of the Source one leaks into it.
                Material target = new Material(standard) { name = material.name };
                target.SetOverrideTag(ConvertedTag, "1");
                target.enableInstancing = material.enableInstancing;
                target.SetTexture("_MainTex", baseTexture);
                target.SetTextureScale("_MainTex", scale);
                target.SetTextureOffset("_MainTex", offset);
                target.SetFloat("_Cutoff", source.GetFloat("_Cutoff"));
                target.SetFloat("_Glossiness", 0f);
                target.SetFloat("_Metallic", 0f);

                if (unlit)
                {
                    // Unlit = the texture shown at full brightness: all emission, no lit colour.
                    target.SetColor("_Color", new Color(0f, 0f, 0f, alpha));
                    target.SetFloat("_SpecularHighlights", 0f);
                    target.SetFloat("_GlossyReflections", 0f);
                    target.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
                    target.EnableKeyword("_GLOSSYREFLECTIONS_OFF");
                    SetEmission(target, F(source, "_BaseTextureWhite") > 0.5f ? null : baseTexture, tint);
                }
                else
                {
                    Color albedo = ToProperty(tint);
                    target.SetColor("_Color", new Color(Mathf.Clamp01(albedo.r), Mathf.Clamp01(albedo.g), Mathf.Clamp01(albedo.b), alpha));
                    Texture bump = source.GetTexture("_BumpMap");
                    if (bump != null)
                    {
                        target.SetTexture("_BumpMap", bump);
                        target.SetFloat("_BumpScale", source.GetFloat("_BumpScale"));
                        target.EnableKeyword("_NORMALMAP");
                    }
                    ApplyDetail(source, target);
                    ApplyGloss(source, target, baseTexture, path);
                    ApplyGlow(source, target, baseTexture, tint, path);
                }
                ApplyMode(target, mode);

                Undo.RegisterCompleteObjectUndo(material, "Unity Standard material");
                EditorUtility.CopySerialized(target, material);
                UnityEngine.Object.DestroyImmediate(target);
            }
            finally { UnityEngine.Object.DestroyImmediate(source); }

            EditorUtility.SetDirty(material);
            AssetDatabase.SaveAssetIfDirty(material); // before the importer is touched, or it re-reads the old file
            SetBackup(path, BackupPrefix + backup);
        }

        private static void ApplyMode(Material target, int mode)
        {
            // Same values as Unity's own Standard inspector sets for Opaque / Cutout / Fade.
            bool fade = mode == 2, cutout = mode == 1;
            target.SetFloat("_Mode", mode);
            target.SetOverrideTag("RenderType", fade ? "Transparent" : cutout ? "TransparentCutout" : "");
            target.SetFloat("_SrcBlend", (float)(fade ? BlendMode.SrcAlpha : BlendMode.One));
            target.SetFloat("_DstBlend", (float)(fade ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            target.SetFloat("_ZWrite", fade ? 0f : 1f);
            if (cutout) target.EnableKeyword("_ALPHATEST_ON");
            if (fade) target.EnableKeyword("_ALPHABLEND_ON");
            target.renderQueue = fade ? (int)RenderQueue.Transparent : cutout ? (int)RenderQueue.AlphaTest : -1;
        }

        private static void ApplyDetail(Material source, Material target)
        {
            // Standard's detail map is Source's detail mode 0 (mod2x); the other modes have no equivalent.
            Texture detail = source.GetTexture("_DetailTex");
            bool color = detail != null && Mathf.RoundToInt(F(source, "_DetailBlendMode")) == 0 && F(source, "_DetailBlendFactor") >= 0.5f;
            Texture normal = F(source, "_HasDetailNormal") > 0.5f ? source.GetTexture("_DetailNormalMap") : null;
            if (!color && normal == null) return;
            if (color) target.SetTexture("_DetailAlbedoMap", detail);
            if (normal != null)
            {
                target.SetTexture("_DetailNormalMap", normal);
                target.SetFloat("_DetailNormalMapScale", F(source, "_DetailNormalScale"));
                target.EnableKeyword("_NORMALMAP");
            }
            target.SetTextureScale("_DetailAlbedoMap", source.GetTextureScale("_MainTex") * Mathf.Max(0.01f, F(source, "_DetailScale")));
            target.EnableKeyword("_DETAIL_MULX2");
        }

        /// <summary>Blinn-Phong exponent -> Unity smoothness (perceptual roughness = (2 / (n + 2)) ^ 1/4).</summary>
        private static float Smoothness(float exponent)
        {
            return 1f - Mathf.Pow(2f / (Mathf.Max(1f, exponent) + 2f), 0.25f);
        }

        private static void ApplyGloss(Material source, Material target, Texture baseTexture, string path)
        {
            bool phong = F(source, "_Phong") > 0.5f, env = F(source, "_EnvMapEnabled") > 0.5f;
            if (!phong && !env) return;

            Color envTint = source.GetColor("_EnvMapTint");
            float envLevel = env ? Mathf.Clamp01(envTint.maxColorComponent) : 0f;
            float phongLevel = phong ? Smoothness(F(source, "_PhongExponent")) * Mathf.Clamp01(F(source, "_PhongBoost")) : 0f;

            bool invert = F(source, "_InvertPhongMask") > 0.5f;
            Texture bumpMask = F(source, "_HasPhongMaskTex") > 0.5f ? source.GetTexture("_PhongMaskTex") : null;
            bool baseAlphaPhong = F(source, "_BaseMapAlphaPhongMask") > 0.5f;
            Texture exponent = phong && F(source, "_PhongExponentFromTexture") > 0.5f ? source.GetTexture("_PhongExponentTexture") : null;
            // Same mask choice as SourceGeneric.shader: the skin path reads the phong mask or base alpha for reflections too.
            bool skin = env && F(source, "_SFMShading") > 0.5f && F(source, "_SourceSkinPath") > 0.5f;
            bool envNormalAlpha = env && F(source, "_NormalMapAlphaEnvMapMaskEnabled") > 0.5f;
            Texture envMask = env && !skin && F(source, "_HasEnvMapMask") > 0.5f ? source.GetTexture("_EnvMapMask") : null;
            bool envFromBase = skin ? !envNormalAlpha || baseAlphaPhong : env && F(source, "_BaseAlphaEnvMapMask") > 0.5f;
            bool envFromBump = !envFromBase && envNormalAlpha && bumpMask != null;
            bool needBase = baseTexture != null && (envFromBase || (phong && baseAlphaPhong));

            if ((!phong || bumpMask == null) && exponent == null && envMask == null && !envFromBump && !needBase)
            {
                target.SetFloat("_Glossiness", Mathf.Max(phongLevel, 0.8f * envLevel));
                target.SetFloat("_Metallic", 0.5f * envLevel);
                return;
            }

            int width, height;
            BakeSize(out width, out height, needBase ? baseTexture : null, bumpMask, exponent, envMask);
            Color32[] basePixels = needBase ? Read(baseTexture, width, height, false) : null;
            Color32[] bumpPixels = bumpMask != null ? Read(bumpMask, width, height, true) : null;
            Color32[] exponentPixels = exponent != null ? Read(exponent, width, height, true) : null;
            Color32[] envPixels = envMask != null ? Read(envMask, width, height, true) : null;
            float[] smoothByRed = new float[256];
            for (int i = 0; i < 256; i++) smoothByRed[i] = Smoothness(1f + 149f * i / 255f);

            Color32[] result = new Color32[width * height];
            for (int i = 0; i < result.Length; i++)
            {
                float bumpAlpha = bumpPixels != null ? bumpPixels[i].r / 255f : 1f;
                float baseAlpha = basePixels != null ? basePixels[i].a / 255f : 1f;
                float gloss = exponentPixels != null ? smoothByRed[exponentPixels[i].r] : phongLevel;
                float mask = baseAlphaPhong ? baseAlpha : bumpAlpha;
                if (invert) mask = 1f - mask;
                float reflect = envPixels != null ? envPixels[i].r / 255f : envFromBump ? bumpAlpha : envFromBase ? baseAlpha : 1f;
                if (skin && invert) reflect = 1f - reflect;
                float shine = envLevel * reflect;
                float smooth = Mathf.Max(phong ? gloss * mask : 0f, 0.8f * shine);
                byte metallic = (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(0.5f * shine));
                result[i] = new Color32(metallic, metallic, metallic, (byte)Mathf.RoundToInt(255f * Mathf.Clamp01(smooth)));
            }
            target.SetTexture("_MetallicGlossMap", Save(result, width, height, path, "_MetallicSmoothness", false, baseTexture));
            target.SetFloat("_GlossMapScale", 1f);
            target.EnableKeyword("_METALLICGLOSSMAP");
        }

        private static void ApplyGlow(Material source, Material target, Texture baseTexture, Color tint, string path)
        {
            if (F(source, "_SelfIllum") > 0.5f && baseTexture != null)
            {
                Vector4 raw = source.GetVector("_SelfIllumTintRaw");
                Color glow = raw.w > 0.5f ? new Color(Mathf.Max(0f, raw.x), Mathf.Max(0f, raw.y), Mathf.Max(0f, raw.z)) : source.GetColor("_SelfIllumTint");
                glow *= tint * F(source, "_SelfIllumStrength");
                Texture mask = F(source, "_HasSelfIllumMask") > 0.5f ? source.GetTexture("_SelfIllumMask") : null;

                // Source glows as base colour x mask; Standard reads one emission texture, so multiply them here.
                int width, height;
                BakeSize(out width, out height, baseTexture, mask);
                Color32[] basePixels = Read(baseTexture, width, height, false);
                Color32[] maskPixels = mask != null ? Read(mask, width, height, true) : null;
                bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
                float[] decode = new float[256];
                for (int i = 0; i < 256; i++) decode[i] = linear ? Mathf.GammaToLinearSpace(i / 255f) : i / 255f;
                byte[] encode = new byte[4096];
                for (int i = 0; i < 4096; i++) encode[i] = (byte)Mathf.RoundToInt(255f * (linear ? Mathf.LinearToGammaSpace(i / 4095f) : i / 4095f));
                Color32[] result = new Color32[width * height];
                for (int i = 0; i < result.Length; i++)
                {
                    Color32 b = basePixels[i];
                    Color32 m = maskPixels != null ? maskPixels[i] : new Color32(b.a, b.a, b.a, 255);
                    result[i] = new Color32(encode[(int)(decode[b.r] * m.r / 255f * 4095f)], encode[(int)(decode[b.g] * m.g / 255f * 4095f)],
                        encode[(int)(decode[b.b] * m.b / 255f * 4095f)], 255);
                }
                SetEmission(target, Save(result, width, height, path, "_Emission", true, baseTexture), glow);
            }
            else if (F(source, "_EmissiveBlendEnabled") > 0.5f && source.GetTexture("_EmissiveBlendTex") != null)
            {
                // Scrolling energy: Standard can't scroll it, so keep where it glows and its average colour.
                Color32[] small = Read(source.GetTexture("_EmissiveBlendTex"), 16, 16, true);
                Color average = Color.black;
                foreach (Color32 c in small) average += (Color)c / small.Length;
                SetEmission(target, source.GetTexture("_EmissiveBlendBaseTex"),
                    average * source.GetColor("_EmissiveBlendTint") * F(source, "_EmissiveBlendStrength"));
            }
        }

        private static void SetEmission(Material target, Texture map, Color linearColor)
        {
            Color color = ToProperty(linearColor);
            color.a = 1f;
            target.SetTexture("_EmissionMap", map);
            target.SetColor("_EmissionColor", color);
            target.EnableKeyword("_EMISSION");
            target.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive;
        }

        // ------------------------------------------------------------------ helpers

        private static float F(Material material, string property)
        {
            return material.HasProperty(property) ? material.GetFloat(property) : 0f;
        }

        // Unity converts ordinary colour properties from sRGB when the project is Linear, but not [HDR] ones.
        private static Color Linear(Material material, string property, bool hdr)
        {
            Color color = material.GetColor(property);
            return hdr || QualitySettings.activeColorSpace != ColorSpace.Linear ? color : color.linear;
        }

        private static Color ToProperty(Color linear)
        {
            return QualitySettings.activeColorSpace == ColorSpace.Linear ? linear.gamma : linear;
        }

        private static void BakeSize(out int width, out int height, params Texture[] textures)
        {
            width = height = 4;
            foreach (Texture texture in textures)
                if (texture != null) { width = Mathf.Max(width, texture.width); height = Mathf.Max(height, texture.height); }
            width = Mathf.Min(width, MaxBakeSize);
            height = Mathf.Min(height, MaxBakeSize);
        }

        /// <summary>Pixels of any texture (readable or not). data = the values shaders see; otherwise sRGB colour bytes.</summary>
        private static Color32[] Read(Texture texture, int width, int height, bool data)
        {
            RenderTexture target = RenderTexture.GetTemporary(width, height, 0, RenderTextureFormat.ARGB32,
                data ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB);
            RenderTexture previous = RenderTexture.active;
            Texture2D copy = new Texture2D(width, height, TextureFormat.RGBA32, false, data);
            try
            {
                Graphics.Blit(texture, target);
                RenderTexture.active = target;
                copy.ReadPixels(new Rect(0, 0, width, height), 0, 0);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active = previous;
                RenderTexture.ReleaseTemporary(target);
                UnityEngine.Object.DestroyImmediate(copy);
            }
        }

        private static Texture2D Save(Color32[] pixels, int width, int height, string materialPath, string suffix, bool color, Texture like)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false, !color);
            texture.SetPixels32(pixels);
            byte[] png = texture.EncodeToPNG();
            UnityEngine.Object.DestroyImmediate(texture);

            string path = materialPath.Substring(0, materialPath.Length - 4) + suffix + ".png";
            File.WriteAllBytes(Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), path), png);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            TextureImporter importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer != null)
            {
                importer.textureType = TextureImporterType.Default;
                importer.sRGBTexture = color;
                importer.mipmapEnabled = true;
                importer.streamingMipmaps = true; // VRChat asks for it
                importer.wrapMode = like != null ? like.wrapMode : TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        // ------------------------------------------------------------------ back to Source

        internal static string Restore(List<Material> materials)
        {
            int done = 0, lost = 0;
            foreach (Material material in materials)
            {
                if (!IsConverted(material)) continue;
                string path = AssetDatabase.GetAssetPath(material);
                AssetImporter importer = AssetImporter.GetAtPath(path);
                string data = importer != null ? importer.userData : null;
                Undo.RegisterCompleteObjectUndo(material, "Source material");
                if (!string.IsNullOrEmpty(data) && data.StartsWith(BackupPrefix, StringComparison.Ordinal))
                    EditorJsonUtility.FromJsonOverwrite(data.Substring(BackupPrefix.Length), material);
                else
                {
                    Material vmt = AssetDatabase.LoadAssetAtPath<Material>(Path.ChangeExtension(path, ".vmt"));
                    if (vmt == null) { lost++; continue; }
                    string name = material.name;
                    EditorUtility.CopySerialized(vmt, material);
                    material.name = name;
                }
                EditorUtility.SetDirty(material);
                AssetDatabase.SaveAssetIfDirty(material);
                // The backup stays, so an Undo back to Standard can still be restored later.
                done++;
            }
            return "Put " + done + " material(s) back to their Source look." +
                (lost > 0 ? " " + lost + " had no saved Source version; use Rebuild From SFM for those." : string.Empty);
        }

        private static void SetBackup(string path, string data)
        {
            AssetImporter importer = AssetImporter.GetAtPath(path);
            if (importer == null) return;
            importer.userData = data;
            EditorUtility.SetDirty(importer);
            AssetDatabase.WriteImportSettingsIfDirty(path);
        }
    }
}
