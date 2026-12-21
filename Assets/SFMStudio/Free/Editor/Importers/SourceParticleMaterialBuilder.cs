// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace MdlUnityImporter
{
    internal sealed class SourcePcfImportResult
    {
        public string assetPath;
        public string reportPath;
        public readonly Dictionary<string, string> prefabs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        public readonly List<string> warnings = new List<string>();
        public readonly List<string> missingMaterials = new List<string>();
        public int totalFunctions;
        public int supportedFunctions;
    }

    /// <summary>
    /// Converts Source particle VMTs into Source/SpriteCard (or Source/SpriteCardRefract) materials,
    /// converts their VTFs to PNG with the VTF's own sampling flags, and reads the sprite sheet.
    /// </summary>
    internal sealed class SourceParticleMaterialBuilder
    {
        private readonly string pcfPath;
        private readonly string materialFolder;
        private readonly string textureFolder;
        private readonly SourcePcfImportResult result;
        private readonly Dictionary<string, TextureInfo> textures = new Dictionary<string, TextureInfo>(StringComparer.OrdinalIgnoreCase);
        private Texture2D softDot;
        // Preview mode: nothing is saved, every generated object goes in this list (hidden, caller destroys them).
        private readonly List<UnityEngine.Object> transientObjects;
        private bool Transient { get { return transientObjects != null; } }
        /// <summary>Preview mode: textures already read on a worker thread (see <see cref="SourceParticleImage"/>), by VTF path.</summary>
        public Dictionary<string, SourceParticleImage> Images;

        private sealed class TextureInfo
        {
            public Texture2D texture;
            public SourceSheet sheet;
            public int width;
            public int height;
        }

        public SourceParticleMaterialBuilder(string pcfPath, string materialFolder, SourcePcfImportResult result)
        {
            this.pcfPath = pcfPath;
            this.materialFolder = materialFolder;
            textureFolder = materialFolder + "/Textures";
            this.result = result;
        }

        /// <summary>Preview builder: materials and textures stay in memory and are added to <paramref name="created"/>.</summary>
        public SourceParticleMaterialBuilder(string pcfPath, string materialFolder, SourcePcfImportResult result, List<UnityEngine.Object> created)
            : this(pcfPath, materialFolder, result)
        {
            transientObjects = created;
        }

        public SourcePcfMaterial Build(string materialName)
        {
            SourcePcfMaterial info = new SourcePcfMaterial { sourceName = materialName };
            string vmtPath = null;
            try { vmtPath = SourceMaterialImportUtility.ResolveSourceVmt(materialName, pcfPath); }
            catch (Exception exception) { result.warnings.Add("Material lookup failed for " + materialName + ": " + exception.Message); }

            if (string.IsNullOrEmpty(vmtPath))
            {
                if (!string.Equals(NormalizeName(materialName), "vgui/white", StringComparison.OrdinalIgnoreCase))
                {
                    result.missingMaterials.Add(materialName);
                    result.warnings.Add("Material not found: " + materialName + " (add the game/addon folder in Assets > Source Resource Folders...).");
                }
                info.missing = true;
                info.material = CreatePlaceholder(materialName);
                return info;
            }

            SourceVmtData vmt;
            try { vmt = ReadVmtWithIncludes(vmtPath); }
            catch (Exception exception)
            {
                result.warnings.Add("Could not read " + vmtPath + ": " + exception.Message);
                info.missing = true;
                info.material = CreatePlaceholder(materialName);
                return info;
            }

            string shaderName = (vmt.Shader ?? string.Empty).ToLowerInvariant();
            bool refract = shaderName == "refract" || shaderName == "spritecardrefract";
            info.refract = refract;
            Material material = new Material(Shader.Find(refract ? "Source/SpriteCardRefract" : "Source/SpriteCard"));
            material.name = Path.GetFileNameWithoutExtension(vmtPath);

            TextureInfo baseTexture = LoadTexture(vmtPath, vmt.Get("$basetexture"), false);
            if (refract)
            {
                TextureInfo normal = LoadTexture(vmtPath, FirstNonEmpty(vmt.Get("$normalmap"), vmt.Get("$bumpmap"), vmt.Get("$dudvmap")), true);
                if (normal != null) material.SetTexture("_NormalMap", normal.texture);
                material.SetFloat("_RefractAmount", ParseFloat(vmt.Get("$refractamount"), 0.1f));
                material.SetColor("_RefractTint", ParseColor(vmt.Get("$refracttint"), Color.white));
                TextureInfo sheetSource = baseTexture != null && baseTexture.sheet != null ? baseTexture : normal;
                if (sheetSource != null)
                {
                    info.sheet = sheetSource.sheet ?? new SourceSheet();
                    info.textureWidth = sheetSource.width;
                    info.textureHeight = sheetSource.height;
                }
                material.renderQueue = 3001;
            }
            else
            {
                ConfigureSpriteCard(material, vmt, vmtPath, baseTexture, info);
            }

            info.blendFrames = string.IsNullOrWhiteSpace(vmt.Get("$blendframes")) || IsEnabled(vmt.Get("$blendframes"));
            material.SetFloat("_BlendFrames", info.blendFrames ? 1f : 0f);
            info.dualSequence = IsEnabled(vmt.Get("$dualsequence"));
            info.zoomAnimateSeq2 = ParseFloat(vmt.Get("$zoomanimateseq2"), 1f);
            info.alphaTrailFade = ParseFloat(vmt.Get("$alphatrailfade"), 1f);
            info.radiusTrailFade = ParseFloat(vmt.Get("$radiustrailfade"), 1f);
            info.ignoreZ = IsEnabled(vmt.Get("$ignorez"));
            material.SetFloat("_ZTest", info.ignoreZ ? (float)UnityEngine.Rendering.CompareFunction.Always : (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            if (info.sheet == null) info.sheet = new SourceSheet();

            info.material = SaveMaterial(material, vmtPath, materialName);
            return info;
        }

        /// <summary>Adds the VTF files <see cref="Build"/> will read for this material, so they can be decoded in the background first.</summary>
        public void CollectTextures(string materialName, HashSet<string> vtfPaths)
        {
            try
            {
                string vmtPath = SourceMaterialImportUtility.ResolveSourceVmt(materialName, pcfPath);
                if (string.IsNullOrEmpty(vmtPath)) return;
                SourceVmtData vmt = ReadVmtWithIncludes(vmtPath);
                string shaderName = (vmt.Shader ?? string.Empty).ToLowerInvariant();
                bool refract = shaderName == "refract" || shaderName == "spritecardrefract";
                foreach (string texture in new[] { vmt.Get("$basetexture"), refract ? FirstNonEmpty(vmt.Get("$normalmap"), vmt.Get("$bumpmap"), vmt.Get("$dudvmap")) : vmt.Get("$ramptexture") })
                {
                    if (string.IsNullOrWhiteSpace(texture)) continue;
                    string vtf = SourceMaterialImportUtility.ResolveSourceVtf(vmtPath, texture, pcfPath);
                    if (!string.IsNullOrEmpty(vtf)) vtfPaths.Add(vtf);
                }
            }
            catch (Exception) { }   // Build reports what is wrong with the material
        }

        private void ConfigureSpriteCard(Material material, SourceVmtData vmt, string vmtPath, TextureInfo baseTexture, SourcePcfMaterial info)
        {
            if (baseTexture != null)
            {
                material.SetTexture("_MainTex", baseTexture.texture);
                info.sheet = baseTexture.sheet ?? new SourceSheet();
                info.textureWidth = baseTexture.width;
                info.textureHeight = baseTexture.height;
            }
            else
            {
                bool expected = SourceMissing.Expected(vmt.Get("$basetexture"));
                material.SetTexture("_MainTex", expected ? Checkerboard() : GetSoftDot());
                if (expected)
                    result.warnings.Add("Texture not found: " + vmt.Get("$basetexture") + " (from " + Path.GetFileName(vmtPath) + ").");
            }

            TextureInfo ramp = LoadTexture(vmtPath, vmt.Get("$ramptexture"), false);
            if (ramp != null)
            {
                material.SetTexture("_RampTexture", ramp.texture);
                material.SetFloat("_UseRamp", 1f);
            }

            int mode = ApplySpriteCardSettings(material, vmt);
            info.additive = mode == 1 || mode == 2;
        }

        /// <summary>True for VMT shaders that are particle sprites in Source (drawn with Source/SpriteCard in Unity).</summary>
        public static bool IsSpriteCardVmtShader(string shader)
        {
            string s = (shader ?? string.Empty).Trim().ToLowerInvariant();
            return s == "spritecard" || s == "splinecard" || s == "spritecardrefract" || s == "particlesphere";
        }

        /// <summary>
        /// Builds a Source/SpriteCard (or SpriteCardRefract) material straight from a .vmt file. Used by the VMT importers
        /// so particle VMTs get the same shader and settings as PCF imports. Textures are supplied by the caller.
        /// </summary>
        public static Material CreateSpriteCardMaterial(string vmtPath, Texture2D baseTexture, Texture2D rampOrNormal)
        {
            SourceVmtData vmt = ReadVmtWithIncludes(vmtPath);
            return CreateSpriteCardMaterial(vmt, baseTexture, rampOrNormal);
        }

        public static Material CreateSpriteCardMaterial(SourceVmtData vmt, Texture2D baseTexture, Texture2D rampOrNormal)
        {
            string shaderName = (vmt.Shader ?? string.Empty).ToLowerInvariant();
            bool refract = shaderName == "refract" || shaderName == "spritecardrefract";
            Material material = new Material(Shader.Find(refract ? "Source/SpriteCardRefract" : "Source/SpriteCard"));
            if (baseTexture != null) material.SetTexture("_MainTex", baseTexture);
            if (refract)
            {
                if (rampOrNormal != null) material.SetTexture("_NormalMap", rampOrNormal);
                material.SetFloat("_RefractAmount", ParseFloat(vmt.Get("$refractamount"), 0.1f));
                material.SetColor("_RefractTint", ParseColor(vmt.Get("$refracttint"), Color.white));
                material.renderQueue = 3001;
            }
            else
            {
                if (rampOrNormal != null)
                {
                    material.SetTexture("_RampTexture", rampOrNormal);
                    material.SetFloat("_UseRamp", 1f);
                }
                ApplySpriteCardSettings(material, vmt);
            }
            material.SetFloat("_BlendFrames", string.IsNullOrWhiteSpace(vmt.Get("$blendframes")) || IsEnabled(vmt.Get("$blendframes")) ? 1f : 0f);
            material.SetFloat("_ZTest", IsEnabled(vmt.Get("$ignorez")) ? (float)UnityEngine.Rendering.CompareFunction.Always : (float)UnityEngine.Rendering.CompareFunction.LessEqual);
            return material;
        }

        /// <summary>Applies every non-texture SpriteCard VMT parameter and the blend mode. Returns the blend mode index.</summary>
        public static int ApplySpriteCardSettings(Material material, SourceVmtData vmt)
        {
            Color tint = ParseColor(vmt.Get("$color"), Color.white);
            tint.a = Mathf.Clamp01(ParseFloat(vmt.Get("$alpha"), 1f));
            material.SetColor("_Color", tint);
            material.SetFloat("_OverbrightFactor", ParseFloat(vmt.Get("$overbrightfactor"), 1f));
            float addSelf = ParseFloat(vmt.Get("$addself"), 0f);
            float addBase2 = ParseFloat(vmt.Get("$addbasetexture2"), 0f);
            material.SetFloat("_AddSelf", addSelf);
            if (material.HasProperty("_AddSelfAccurate")) material.SetFloat("_AddSelfAccurate", 1f); // new materials only
            material.SetFloat("_AddBaseTexture2", addBase2);
            material.SetFloat("_ExtractGreenAlpha", IsEnabled(vmt.Get("$extractgreenalpha")) ? 1f : 0f);
            material.SetFloat("_MaxLumFrameBlend1", IsEnabled(vmt.Get("$maxlumframeblend1")) ? 1f : 0f);
            material.SetFloat("_MaxLumFrameBlend2", IsEnabled(vmt.Get("$maxlumframeblend2")) ? 1f : 0f);
            material.SetFloat("_SequenceBlendMode", Mathf.Clamp(Mathf.RoundToInt(ParseFloat(vmt.Get("$sequence_blend_mode"), 0f)), 0, 2));
            SetKeyword(material, "_DUALSEQUENCE", "_DualSequence", IsEnabled(vmt.Get("$dualsequence")));
            SetKeyword(material, "_DEPTHBLEND", "_DepthBlend", IsEnabled(vmt.Get("$depthblend")));
            material.SetFloat("_DepthBlendScale", ParseFloat(vmt.Get("$depthblendscale"), 50f));
            material.SetFloat("_InverseDepthBlend", IsEnabled(vmt.Get("$inversedepthblend")) ? 1f : 0f);
            material.SetFloat("_MinSize", ParseFloat(vmt.Get("$minsize"), 0f));
            material.SetFloat("_MaxSize", ParseFloat(vmt.Get("$maxsize"), 20f));
            material.SetFloat("_StartFadeSize", ParseFloat(vmt.Get("$startfadesize"), 10f));
            material.SetFloat("_EndFadeSize", ParseFloat(vmt.Get("$endfadesize"), 20f));
            material.SetFloat("_MaxDistance", ParseFloat(vmt.Get("$maxdistance"), 100000f));
            material.SetFloat("_FarFadeInterval", ParseFloat(vmt.Get("$farfadeinterval"), 400f));
            material.SetFloat("_NoFog", IsEnabled(vmt.Get("$nofog")) ? 1f : 0f);
            material.SetFloat("_Mod2x", IsEnabled(vmt.Get("$mod2x")) ? 1f : 0f);

            // SpriteCard blend selection (spritecard.cpp SHADOW_STATE).
            int mode;
            if (IsEnabled(vmt.Get("$mod2x"))) mode = 4;
            else if (IsEnabled(vmt.Get("$opaque"))) mode = 5;
            else if (IsEnabled(vmt.Get("$addoverblend"))) mode = 2;
            else if (IsEnabled(vmt.Get("$additive"))) mode = 1;
            else if (addSelf > 0f || addBase2 > 0f) mode = 3;
            else mode = 0;
            SourceSpriteCardBlend.Apply(material, mode);
            return mode;
        }

        private static void SetKeyword(Material material, string keyword, string property, bool enabled)
        {
            material.SetFloat(property, enabled ? 1f : 0f);
            if (enabled) material.EnableKeyword(keyword);
            else material.DisableKeyword(keyword);
        }

        public static SourceVmtData ReadVmtWithIncludes(string vmtPath)
        {
            SourceVmtData data = SourceVmtData.Parse(File.ReadAllText(vmtPath));
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { Path.GetFullPath(vmtPath) };
            string current = vmtPath;
            for (int depth = 0; depth < 8; depth++)
            {
                string include = data.Get("$include");
                if (string.IsNullOrWhiteSpace(include)) break;
                string parentPath = SourceMaterialImportUtility.ResolveIncludedVmt(current, include);
                if (string.IsNullOrEmpty(parentPath) || !visited.Add(Path.GetFullPath(parentPath))) break;
                SourceVmtData parent = SourceVmtData.Parse(File.ReadAllText(parentPath));
                parent.MergeFrom(data);
                data = parent;
                current = parentPath;
            }
            return data;
        }

        private TextureInfo LoadTexture(string vmtPath, string textureName, bool normalMap)
        {
            if (string.IsNullOrWhiteSpace(textureName)) return null;
            string vtfPath = SourceMaterialImportUtility.ResolveSourceVtf(vmtPath, textureName, pcfPath);
            if (string.IsNullOrEmpty(vtfPath)) return null;
            TextureInfo cached;
            if (textures.TryGetValue(vtfPath, out cached)) return cached;

            TextureInfo info = new TextureInfo();
            try
            {
                SourceParticleImage ready;
                if (Transient && Images != null && Images.TryGetValue(vtfPath, out ready) && ready != null)
                {
                    info.sheet = ready.Sheet;
                    info.width = ready.SourceWidth;
                    info.height = ready.SourceHeight;
                    info.texture = ready.CreateTexture(Path.GetFileNameWithoutExtension(vtfPath), normalMap);
                    transientObjects.Add(info.texture);
                    textures[vtfPath] = info;
                    return info;
                }
                byte[] bytes = File.ReadAllBytes(vtfPath);
                SourceVtfHeader header;
                SourceVtfSheetReader.TryReadHeader(bytes, out header);
                info.sheet = SourceVtfSheetReader.ReadSheet(bytes);
                SourceVtfImage image = SourceVtfImage.Read(bytes);
                info.width = image.Width;
                info.height = image.Height;

                if (Transient)
                {
                    bool linear = normalMap; // the VTF normal flag is unreliable; the material decides
                    Texture2D texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, (header.flags & SourceVtfHeader.FlagNoMip) == 0, linear)
                    {
                        name = Path.GetFileNameWithoutExtension(vtfPath),
                        hideFlags = HideFlags.HideAndDontSave,
                        wrapModeU = (header.flags & SourceVtfHeader.FlagClampS) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                        wrapModeV = (header.flags & SourceVtfHeader.FlagClampT) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                        filterMode = (header.flags & SourceVtfHeader.FlagPointSample) != 0 ? FilterMode.Point : FilterMode.Trilinear
                    };
                    texture.SetPixels32(image.Pixels);
                    texture.Apply(true, true);
                    transientObjects.Add(texture);
                    info.texture = texture;
                    textures[vtfPath] = info;
                    return info;
                }

                string relative = NormalizeName(textureName);
                string assetPath = textureFolder + "/" + SanitizePath(relative) + ".png";
                SourceParticleFiles.EnsureAssetFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                Texture2D temp = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false, true);
                try
                {
                    temp.SetPixels32(image.Pixels);
                    temp.Apply(false, false);
                    File.WriteAllBytes(Path.Combine(projectRoot, assetPath), temp.EncodeToPNG());
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(temp);
                }
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
                ConfigureTextureImporter(assetPath, header, normalMap, Mathf.Max(image.Width, image.Height));
                info.texture = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            }
            catch (Exception exception)
            {
                result.warnings.Add("Could not convert " + vtfPath + ": " + exception.Message);
                info = null;
            }
            textures[vtfPath] = info;
            return info;
        }

        /// <summary>Applies the VTF's own flags: clamp S/T, point sampling, no mips. Alpha is kept unaltered.</summary>
        private static void ConfigureTextureImporter(string assetPath, SourceVtfHeader header, bool normalMap, int size)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            // Normal maps stay plain linear textures: Source refract maps keep a distortion mask in alpha,
            // which Unity's Normal Map texture type would throw away.
            importer.textureType = TextureImporterType.Default;
            importer.sRGBTexture = !normalMap;
            importer.alphaSource = TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.mipmapEnabled = (header.flags & SourceVtfHeader.FlagNoMip) == 0;
            importer.wrapModeU = (header.flags & SourceVtfHeader.FlagClampS) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.wrapModeV = (header.flags & SourceVtfHeader.FlagClampT) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            importer.filterMode = (header.flags & SourceVtfHeader.FlagPointSample) != 0 ? FilterMode.Point : FilterMode.Trilinear;
            importer.anisoLevel = (header.flags & SourceVtfHeader.FlagAnisotropic) != 0 ? 8 : 1;
            importer.maxTextureSize = Mathf.Clamp(Mathf.NextPowerOfTwo(Mathf.Max(32, size)), 32, 8192);
            importer.textureCompression = TextureImporterCompression.CompressedHQ;
            importer.SaveAndReimport();
        }

        private Material SaveMaterial(Material material, string vmtPath, string materialName)
        {
            if (Transient)
            {
                material.hideFlags = HideFlags.HideAndDontSave;
                transientObjects.Add(material);
                return material;
            }
            string relative = NormalizeName(materialName);
            string assetPath = materialFolder + "/" + SanitizePath(relative) + ".mat";
            SourceParticleFiles.EnsureAssetFolder(Path.GetDirectoryName(assetPath).Replace('\\', '/'));
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(assetPath);
            if (existing != null)
            {
                // Never overwrite a material that is already in the project: it may have been hand-edited.
                // Delete the .mat to have the importer rebuild it from the VMT.
                UnityEngine.Object.DestroyImmediate(material);
                return existing;
            }
            AssetDatabase.CreateAsset(material, assetPath);
            return material;
        }

        private Material CreatePlaceholder(string materialName)
        {
            Shader shader = Shader.Find("Source/SpriteCard");
            if (shader == null) return null;
            Material material = new Material(shader) { name = "Missing_" + Path.GetFileNameWithoutExtension(NormalizeName(materialName)) };
            if (string.Equals(NormalizeName(materialName), "vgui/white", StringComparison.OrdinalIgnoreCase))
            {
                // Source's default particle material is a plain white quad.
                SourceSpriteCardBlend.Apply(material, 0);
                return SaveMaterial(material, null, "_missing/vgui_white");
            }
            // like SFM: every particle shows as a pink and black square
            material.SetTexture("_MainTex", Checkerboard());
            SourceSpriteCardBlend.Apply(material, 0);
            return SaveMaterial(material, null, "_missing/" + NormalizeName(materialName));
        }

        private Texture2D Checkerboard() { return Transient ? SourceMissing.Texture : SourceMissing.Asset != null ? SourceMissing.Asset : GetSoftDot(); }

        private Texture2D GetSoftDot()
        {
            if (softDot != null) return softDot;
            if (Transient)
            {
                softDot = MakeSoftDot();
                softDot.hideFlags = HideFlags.HideAndDontSave;
                softDot.wrapMode = TextureWrapMode.Clamp;
                transientObjects.Add(softDot);
                return softDot;
            }
            string assetPath = textureFolder + "/_SourceParticleSoftDot.png";
            SourceParticleFiles.EnsureAssetFolder(textureFolder);
            softDot = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            if (softDot != null) return softDot;
            Texture2D texture = MakeSoftDot();
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            File.WriteAllBytes(Path.Combine(projectRoot, assetPath), texture.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer != null)
            {
                importer.wrapMode = TextureWrapMode.Clamp;
                importer.alphaIsTransparency = false;
                importer.SaveAndReimport();
            }
            softDot = AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
            return softDot;
        }

        private static Texture2D MakeSoftDot()
        {
            const int size = 64;
            Texture2D texture = new Texture2D(size, size, TextureFormat.RGBA32, false, true);
            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                float a = Mathf.Clamp01(1f - Mathf.Sqrt(dx * dx + dy * dy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private static string NormalizeName(string value)
        {
            string normalized = (value ?? string.Empty).Trim().Trim('"').Replace('\\', '/').TrimStart('/');
            while (normalized.StartsWith("materials/", StringComparison.OrdinalIgnoreCase)) normalized = normalized.Substring("materials/".Length);
            if (normalized.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase) || normalized.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(0, normalized.Length - 4);
            return normalized;
        }

        private static string SanitizePath(string relative)
        {
            string[] parts = relative.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < parts.Length; i++)
            {
                parts[i] = SourceParticleFiles.Sanitize(parts[i]);
                if (parts[i] == "..") parts[i] = "_";
            }
            return parts.Length == 0 ? "unnamed" : string.Join("/", parts);
        }

        private static string FirstNonEmpty(params string[] values)
        {
            foreach (string value in values) if (!string.IsNullOrWhiteSpace(value)) return value;
            return null;
        }

        private static bool IsEnabled(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return false;
            value = value.Trim().Trim('"');
            float number;
            if (float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) return number != 0f;
            return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }

        private static float ParseFloat(string value, float fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            float number;
            return float.TryParse(value.Trim().Trim('"'), NumberStyles.Float, CultureInfo.InvariantCulture, out number) ? number : fallback;
        }

        /// <summary>Parses "[r g b]" (0-1) or "{r g b}" (0-255) VMT colors.</summary>
        private static Color ParseColor(string value, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            string text = value.Trim();
            bool bytes = text.StartsWith("{", StringComparison.Ordinal);
            string[] parts = text.Trim('[', ']', '{', '}', '"').Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return fallback;
            float[] c = new float[3];
            for (int i = 0; i < 3; i++)
            {
                if (!float.TryParse(parts[i], NumberStyles.Float, CultureInfo.InvariantCulture, out c[i])) return fallback;
                if (bytes) c[i] /= 255f;
            }
            return new Color(c[0], c[1], c[2], 1f);
        }
    }

    /// <summary>Source/SpriteCard blend modes (matches the shader's _BlendMode enum).</summary>
    internal static class SourceSpriteCardBlend
    {
        public static readonly string[] Names = { "Translucent", "Additive ($additive)", "Add Over Blend ($addoverblend)", "Premultiplied ($addself)", "Mod2x ($mod2x)", "Opaque ($opaque)" };

        public static void Apply(Material material, int mode)
        {
            UnityEngine.Rendering.BlendMode src, dst;
            bool zwrite = false;
            switch (mode)
            {
                case 1: src = UnityEngine.Rendering.BlendMode.SrcAlpha; dst = UnityEngine.Rendering.BlendMode.One; break;
                case 2: src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; break;
                case 3: src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; break;
                case 4: src = UnityEngine.Rendering.BlendMode.DstColor; dst = UnityEngine.Rendering.BlendMode.SrcColor; break;
                case 5: src = UnityEngine.Rendering.BlendMode.One; dst = UnityEngine.Rendering.BlendMode.Zero; zwrite = true; break;
                default: src = UnityEngine.Rendering.BlendMode.SrcAlpha; dst = UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha; mode = 0; break;
            }
            material.SetFloat("_BlendMode", mode);
            material.SetFloat("_SrcBlend", (float)src);
            material.SetFloat("_DstBlend", (float)dst);
            material.SetFloat("_ZWrite", zwrite ? 1f : 0f);
            material.SetFloat("_Mod2x", mode == 4 ? 1f : 0f);
            material.renderQueue = mode == 5 ? (int)UnityEngine.Rendering.RenderQueue.AlphaTest : (int)UnityEngine.Rendering.RenderQueue.Transparent;
            material.SetOverrideTag("RenderType", mode == 5 ? "TransparentCutout" : "Transparent");
        }
    }

    internal struct SourceVtfHeader
    {
        public const int FlagPointSample = 0x1;
        public const int FlagTrilinear = 0x2;
        public const int FlagClampS = 0x4;
        public const int FlagClampT = 0x8;
        public const int FlagAnisotropic = 0x10;
        public const int FlagNormal = 0x80;
        public const int FlagNoMip = 0x100;

        public int major;
        public int minor;
        public int width;
        public int height;
        public int flags;
        public int frames;
    }

    /// <summary>A particle texture read and shrunk on a worker thread, ready to become a preview texture on the main thread.</summary>
    internal sealed class SourceParticleImage
    {
        public int SourceWidth, SourceHeight, Width, Height;
        public Color32[] Pixels;
        public SourceSheet Sheet;
        public SourceVtfHeader Header;

        /// <summary>Safe to call from any thread. Returns null when the file can't be read.</summary>
        public static SourceParticleImage Read(string vtfPath, int maxSize)
        {
            try
            {
                byte[] bytes = File.ReadAllBytes(vtfPath);
                SourceParticleImage result = new SourceParticleImage();
                SourceVtfSheetReader.TryReadHeader(bytes, out result.Header);
                result.Sheet = SourceVtfSheetReader.ReadSheet(bytes);
                SourceVtfImage image = SourceVtfImage.Read(bytes);
                result.SourceWidth = result.Width = image.Width;
                result.SourceHeight = result.Height = image.Height;
                result.Pixels = image.Pixels;
                int step = 1;
                while (Mathf.Max(image.Width, image.Height) / step > maxSize) step *= 2;
                if (step > 1 && image.Width >= step && image.Height >= step) result.Shrink(step);
                return result;
            }
            catch (Exception) { return null; }
        }

        private void Shrink(int step)
        {
            int width = Width / step, height = Height / step, count = step * step;
            Color32[] small = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int sy = 0; sy < step; sy++)
                    {
                        int row = (y * step + sy) * Width + x * step;
                        for (int sx = 0; sx < step; sx++)
                        {
                            Color32 c = Pixels[row + sx];
                            r += c.r; g += c.g; b += c.b; a += c.a;
                        }
                    }
                    small[y * width + x] = new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), (byte)(a / count));
                }
            Pixels = small;
            Width = width;
            Height = height;
        }

        public Texture2D CreateTexture(string name, bool linear)
        {
            Texture2D texture = new Texture2D(Width, Height, TextureFormat.RGBA32, (Header.flags & SourceVtfHeader.FlagNoMip) == 0, linear)
            {
                name = name,
                hideFlags = HideFlags.HideAndDontSave,
                wrapModeU = (Header.flags & SourceVtfHeader.FlagClampS) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                wrapModeV = (Header.flags & SourceVtfHeader.FlagClampT) != 0 ? TextureWrapMode.Clamp : TextureWrapMode.Repeat,
                filterMode = (Header.flags & SourceVtfHeader.FlagPointSample) != 0 ? FilterMode.Point : FilterMode.Trilinear
            };
            texture.SetPixels32(Pixels);
            texture.Apply(true, true);
            return texture;
        }
    }

    /// <summary>Reads the VTF header flags and the sprite sheet resource (tag 0x10 0 0, CSheet format).</summary>
    internal static class SourceVtfSheetReader
    {
        public static bool TryReadHeader(byte[] bytes, out SourceVtfHeader header)
        {
            header = new SourceVtfHeader();
            if (bytes == null || bytes.Length < 64 || bytes[0] != 'V' || bytes[1] != 'T' || bytes[2] != 'F' || bytes[3] != 0) return false;
            header.major = BitConverter.ToInt32(bytes, 4);
            header.minor = BitConverter.ToInt32(bytes, 8);
            header.width = BitConverter.ToUInt16(bytes, 16);
            header.height = BitConverter.ToUInt16(bytes, 18);
            header.flags = BitConverter.ToInt32(bytes, 20);
            header.frames = BitConverter.ToUInt16(bytes, 24);
            return true;
        }

        public static SourceSheet ReadSheet(byte[] bytes)
        {
            SourceVtfHeader header;
            if (!TryReadHeader(bytes, out header) || header.major != 7 || header.minor < 3 || bytes.Length < 80) return null;
            int resourceCount = BitConverter.ToInt32(bytes, 68);
            if (resourceCount <= 0 || resourceCount > 32 || 80 + resourceCount * 8 > bytes.Length) return null;
            for (int r = 0; r < resourceCount; r++)
            {
                int entry = 80 + r * 8;
                if (bytes[entry] != 0x10 || bytes[entry + 1] != 0 || bytes[entry + 2] != 0) continue;
                if ((bytes[entry + 3] & 0x2) != 0) return null; // No data chunk.
                int offset = BitConverter.ToInt32(bytes, entry + 4);
                if (offset < 0 || offset + 4 > bytes.Length) return null;
                int size = BitConverter.ToInt32(bytes, offset);
                if (size <= 8 || offset + 4 + size > bytes.Length) return null;
                return Parse(bytes, offset + 4, size);
            }
            return null;
        }

        private static SourceSheet Parse(byte[] bytes, int start, int size)
        {
            int p = start;
            int end = start + size;
            int version = BitConverter.ToInt32(bytes, p); p += 4;
            int sequenceCount = BitConverter.ToInt32(bytes, p); p += 4;
            int coordsPerFrame = version != 0 ? 4 : 1;
            if (sequenceCount <= 0 || sequenceCount > 4096) return null;
            List<SourceSheetSequence> sequences = new List<SourceSheetSequence>();
            for (int s = 0; s < sequenceCount; s++)
            {
                if (p + 16 > end) break;
                int number = BitConverter.ToInt32(bytes, p); p += 4;
                bool clamp = BitConverter.ToInt32(bytes, p) != 0; p += 4;
                int frameCount = BitConverter.ToInt32(bytes, p); p += 4;
                float total = BitConverter.ToSingle(bytes, p); p += 4;
                if (frameCount < 0 || frameCount > 65536) return null;
                SourceSheetFrame[] frames = new SourceSheetFrame[frameCount];
                for (int f = 0; f < frameCount; f++)
                {
                    if (p + 4 + coordsPerFrame * 16 > end) return null;
                    float duration = BitConverter.ToSingle(bytes, p); p += 4;
                    float left = BitConverter.ToSingle(bytes, p);
                    float top = BitConverter.ToSingle(bytes, p + 4);
                    float right = BitConverter.ToSingle(bytes, p + 8);
                    float bottom = BitConverter.ToSingle(bytes, p + 12);
                    p += coordsPerFrame * 16;
                    // Sheet coordinates have v = 0 at the top; the converted PNG uses Unity's bottom-left origin.
                    frames[f] = new SourceSheetFrame { duration = duration, rect = new Vector4(left, 1f - bottom, right, 1f - top) };
                }
                sequences.Add(new SourceSheetSequence { number = number, clamp = clamp, totalTime = total, frames = frames });
            }
            return sequences.Count > 0 ? new SourceSheet { sequences = sequences.OrderBy(q => q.number).ToArray() } : null;
        }
    }

    /// <summary>Folder and file-name helpers shared by the particle importers and the VMT importer.</summary>
    internal static class SourceParticleFiles
    {
        internal static void EnsureAssetFolder(string assetPath)
        {
            string normalized = assetPath.Replace('\\', '/').TrimEnd('/');
            if (!normalized.StartsWith("Assets", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("PCF output must be written under the Unity Assets folder.");
            string current = "Assets";
            string[] segments = normalized.Split('/');
            for (int i = 1; i < segments.Length; i++)
            {
                if (string.IsNullOrEmpty(segments[i])) continue;
                string next = current + "/" + segments[i];
                if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, segments[i]);
                current = next;
            }
        }

        internal static string Sanitize(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return "SourceParticle";
            foreach (char invalid in Path.GetInvalidFileNameChars()) value = value.Replace(invalid, '_');
            value = value.Replace('/', '_').Replace('\\', '_').Trim().TrimEnd('.');
            return string.IsNullOrEmpty(value) ? "SourceParticle" : value;
        }
    }
}
