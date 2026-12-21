// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

// Copyright (c) OpenAI. All rights reserved.
// Place this file (and the README) anywhere below your Unity project's Assets folder.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SourceVMTUnity2022
{
    public sealed class SourceVmtImporterWindow : EditorWindow
    {
        private string sourceMaterialsFolder = string.Empty;
        private string destinationFolder = "Assets/SourceImported";

        internal static void Open()
        {
            GetWindow<SourceVmtImporterWindow>("Source VMT Importer");
        }

        private void OnGUI()
        {
            using (MdlUnityImporter.SourceStudioSkin.Window(position)) DrawWindow();
        }

        private void DrawWindow()
        {
            EditorGUILayout.LabelField("Source VMT → Unity Materials", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox(
                "Imports common VMT texture and surface settings into custom Source-style ShaderLab materials. " +
                "Source VTF files must be converted to PNG/TGA first.", MessageType.Info);

            EditorGUILayout.BeginHorizontal();
            sourceMaterialsFolder = EditorGUILayout.TextField("Source materials folder", sourceMaterialsFolder);
            if (GUILayout.Button("Browse", GUILayout.Width(72)))
            {
                string selected = EditorUtility.OpenFolderPanel("Choose Source materials folder", sourceMaterialsFolder, string.Empty);
                if (!string.IsNullOrEmpty(selected)) sourceMaterialsFolder = selected;
            }
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            destinationFolder = EditorGUILayout.TextField("Unity output folder", destinationFolder);
            if (GUILayout.Button("Browse", GUILayout.Width(72))) BrowseDestination();
            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                "Custom shaders target Unity's Built-in Render Pipeline and PC VRChat. VRChat Android avatars cannot use custom shaders.",
                MessageType.Warning);

            GUILayout.Space(8);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(sourceMaterialsFolder) || !Directory.Exists(sourceMaterialsFolder)))
            {
                if (GUILayout.Button("Import VMTs", GUILayout.Height(30))) Import();
            }
        }

        private void BrowseDestination()
        {
            string selected = EditorUtility.OpenFolderPanel("Choose a folder inside this Unity project's Assets", Application.dataPath, string.Empty);
            if (string.IsNullOrEmpty(selected)) return;

            string fullAssets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullSelected = Path.GetFullPath(selected).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            if (!fullSelected.StartsWith(fullAssets, StringComparison.OrdinalIgnoreCase))
            {
                EditorUtility.DisplayDialog("Invalid destination", "Choose a folder inside this project's Assets folder.", "OK");
                return;
            }

            string relative = fullSelected.Substring(fullAssets.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            destinationFolder = string.IsNullOrEmpty(relative) ? "Assets" : "Assets/" + relative.Replace('\\', '/');
        }

        private void Import()
        {
            string sourceRoot = Path.GetFullPath(sourceMaterialsFolder);
            string destination = NormalizeAssetFolder(destinationFolder);
            if (destination == null)
            {
                EditorUtility.DisplayDialog("Invalid destination", "The output folder must be inside this Unity project's Assets folder.", "OK");
                return;
            }

            string[] vmtFiles = Directory.GetFiles(sourceRoot, "*.vmt", SearchOption.AllDirectories);
            Array.Sort(vmtFiles, StringComparer.OrdinalIgnoreCase);
            if (vmtFiles.Length == 0)
            {
                EditorUtility.DisplayDialog("No VMT files", "No .vmt files were found under the selected folder.", "OK");
                return;
            }

            Dictionary<string, string> sourceTextures = BuildTextureIndex(sourceRoot);
            List<ParsedMaterial> materials = new List<ParsedMaterial>(vmtFiles.Length);
            HashSet<string> normalTexturePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> dataTexturePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            List<string> warnings = new List<string>();

            try
            {
                for (int i = 0; i < vmtFiles.Length; i++)
                {
                    EditorUtility.DisplayProgressBar("Reading VMTs", Path.GetFileName(vmtFiles[i]), (float)i / vmtFiles.Length);
                    ParsedMaterial parsed;
                    try
                    {
                        parsed = ParsedMaterial.Read(vmtFiles[i], sourceRoot);
                    }
                    catch (Exception ex)
                    {
                        warnings.Add(Path.GetFileName(vmtFiles[i]) + ": parse failed (" + ex.Message + ")");
                        continue;
                    }

                    ResolveTexture(parsed, "basetexture", "base texture", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "bumpmap", "normal map", sourceRoot, sourceTextures, destination, warnings, true);
                    ResolveTexture(parsed, "normalmap", "normal map", sourceRoot, sourceTextures, destination, warnings, true);
                    ResolveTexture(parsed, "bumpmap2", "second normal map", sourceRoot, sourceTextures, destination, warnings, true);
                    ResolveTexture(parsed, "normalmap2", "second normal map", sourceRoot, sourceTextures, destination, warnings, true);
                    ResolveTexture(parsed, "detail", "detail texture", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "lightwarptexture", "light warp texture", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "phongwarptexture", "Phong warp texture", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "detailnormal", "detail normal map", sourceRoot, sourceTextures, destination, warnings, true);
                    ResolveTexture(parsed, "selfillummask", "self-illumination mask", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "selfillumtexture", "self-illumination texture", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "envmapmask", "environment mask", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "phongexponenttexture", "Phong exponent texture", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "emissiveblendtexture", "emissive blend texture", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "emissiveblendbasetexture", "emissive blend mask", sourceRoot, sourceTextures, destination, warnings, false);
                    ResolveTexture(parsed, "emissiveblendflowtexture", "emissive blend flow map", sourceRoot, sourceTextures, destination, warnings, false, true);
                    ResolveTexture(parsed, "blendmodulatetexture", "terrain blend modulation mask", sourceRoot, sourceTextures, destination, warnings, false, true);
                    ResolveTexture(parsed, "refracttinttexture", "refraction tint texture", sourceRoot, sourceTextures, destination, warnings, false);
                    if (!string.IsNullOrEmpty(parsed.Get("bumpmap"))) MarkNormal(parsed, "bumpmap", normalTexturePaths);
                    if (!string.IsNullOrEmpty(parsed.Get("normalmap"))) MarkNormal(parsed, "normalmap", normalTexturePaths);
                    if (!string.IsNullOrEmpty(parsed.Get("bumpmap2"))) MarkNormal(parsed, "bumpmap2", normalTexturePaths);
                    if (!string.IsNullOrEmpty(parsed.Get("normalmap2"))) MarkNormal(parsed, "normalmap2", normalTexturePaths);
                    if (!string.IsNullOrEmpty(parsed.Get("detailnormal"))) MarkNormal(parsed, "detailnormal", normalTexturePaths);
                    foreach (string dataPath in parsed.DataAssetPaths) dataTexturePaths.Add(dataPath);
                    materials.Add(parsed);
                }

                Directory.CreateDirectory(AbsoluteProjectPath(destination));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                foreach (string normalAssetPath in normalTexturePaths)
                {
                    TextureImporter importer = AssetImporter.GetAtPath(normalAssetPath) as TextureImporter;
                    if (importer != null && importer.textureType != TextureImporterType.NormalMap)
                    {
                        importer.textureType = TextureImporterType.NormalMap;
                        importer.SaveAndReimport();
                    }
                }
                foreach (string dataAssetPath in dataTexturePaths)
                {
                    TextureImporter importer = AssetImporter.GetAtPath(dataAssetPath) as TextureImporter;
                    if (importer != null && importer.sRGBTexture)
                    {
                        importer.textureType = TextureImporterType.Default;
                        importer.sRGBTexture = false;
                        importer.SaveAndReimport();
                    }
                }
                HashSet<string> atlasPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < materials.Count; i++)
                    foreach (string texturePath in materials[i].ResolvedTextures.Values)
                        if (!string.IsNullOrEmpty(texturePath)) atlasPaths.Add(texturePath);
                foreach (string atlasPath in atlasPaths)
                {
                    string sidecarAbsolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", atlasPath + ".atlas.json"));
                    if (!File.Exists(sidecarAbsolutePath)) continue;
                    TextureImporter importer = AssetImporter.GetAtPath(atlasPath) as TextureImporter;
                    if (importer != null && importer.mipmapEnabled)
                    {
                        importer.mipmapEnabled = false;
                        importer.SaveAndReimport();
                    }
                }
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                int createdOrUpdated = 0;
                for (int i = 0; i < materials.Count; i++)
                {
                    ParsedMaterial parsed = materials[i];
                    EditorUtility.DisplayProgressBar("Creating Unity materials", Path.GetFileName(parsed.VmtPath), (float)i / materials.Count);
                    try
                    {
                        Material material = CreateMaterial(parsed, destination, warnings);
                        if (material != null) createdOrUpdated++;
                    }
                    catch (Exception ex)
                    {
                        warnings.Add(Path.GetFileName(parsed.VmtPath) + ": material creation failed (" + ex.Message + ")");
                    }
                }

                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                string summary = "Imported " + createdOrUpdated + " material(s) from " + vmtFiles.Length + " VMT file(s).";
                if (warnings.Count > 0)
                {
                    summary += "\n\n" + warnings.Count + " warning(s). Details are in the Unity Console.";
                    foreach (string warning in warnings) Debug.LogWarning("[Source VMT] " + warning);
                }
                else
                {
                    summary += "\n\nNo missing textures or parse warnings were found.";
                }
                EditorUtility.DisplayDialog("Source VMT import complete", summary, "OK");
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        private static Material CreateMaterial(ParsedMaterial parsed, string destination, List<string> warnings)
        {
            string relativeVmt = RelativePath(parsed.SourceRoot, parsed.VmtPath);
            string relativeWithoutExtension = Path.ChangeExtension(relativeVmt, null).Replace('\\', '/');
            string materialPath = destination.TrimEnd('/') + "/Materials/" + relativeWithoutExtension + ".mat";
            materialPath = materialPath.Replace("//", "/");
            EnsureAssetFolder(Path.GetDirectoryName(materialPath).Replace('\\', '/'));

            if (MdlUnityImporter.SourceParticleMaterialBuilder.IsSpriteCardVmtShader(parsed.ShaderName))
            {
                // Particle sprites (SpriteCard/SplineCard) use the Source/SpriteCard particle shader from the PCF importer.
                bool refractCard = parsed.ShaderName.Equals("SpriteCardRefract", StringComparison.OrdinalIgnoreCase);
                Texture2D extra = refractCard ? (LoadTexture(parsed, "normalmap") ?? LoadTexture(parsed, "bumpmap")) : LoadTexture(parsed, "ramptexture");
                Material card = MdlUnityImporter.SourceParticleMaterialBuilder.CreateSpriteCardMaterial(parsed.VmtPath, LoadTexture(parsed, "basetexture"), extra);
                card.name = Path.GetFileNameWithoutExtension(parsed.VmtPath);
                Material existingCard = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                if (existingCard != null)
                {
                    // Keep materials that already exist (they may be hand-edited); delete the .mat to rebuild it.
                    UnityEngine.Object.DestroyImmediate(card);
                    warnings.Add(Path.GetFileName(parsed.VmtPath) + ": kept your existing material " + materialPath + " (delete it to rebuild with Source/SpriteCard).");
                    return existingCard;
                }
                AssetDatabase.CreateAsset(card, AssetDatabase.GenerateUniqueAssetPath(materialPath));
                return card;
            }

            Shader shader;
            bool refract = parsed.ShaderName.Equals("Refract", StringComparison.OrdinalIgnoreCase);
            bool isUnlit = parsed.ShaderName.Equals("UnlitGeneric", StringComparison.OrdinalIgnoreCase) ||
                           parsed.ShaderName.Equals("Sprite", StringComparison.OrdinalIgnoreCase);
            bool knownShader = isUnlit || parsed.ShaderName.Equals("VertexLitGeneric", StringComparison.OrdinalIgnoreCase) ||
                               parsed.ShaderName.Equals("LightmappedGeneric", StringComparison.OrdinalIgnoreCase) || refract;
            if (!knownShader)
                warnings.Add(Path.GetFileName(parsed.VmtPath) + ": Source shader '" + parsed.ShaderName + "' uses the generic custom lit shader as an approximation.");
            shader = Shader.Find(refract ? "Source/SourceRefract" : isUnlit ? "Source/UnlitGeneric" : "Source/SourceGeneric");

            if (shader == null)
            {
                warnings.Add(Path.GetFileName(parsed.VmtPath) + ": required Unity shader could not be found.");
                return null;
            }

            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, AssetDatabase.GenerateUniqueAssetPath(materialPath));
            }
            else
            {
                material.shader = shader;
            }
            material.name = Path.GetFileNameWithoutExtension(parsed.VmtPath);
            material.enableInstancing = true;
            SetFloatIfPresent(material, "_LightingNeutrality", 0.85f);
            SetFloatIfPresent(material, "_Mode", 0f);
            SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.One);
            SetFloatIfPresent(material, "_DstBlend", (float)BlendMode.Zero);
            SetFloatIfPresent(material, "_ZWrite", 1f);
            SetFloatIfPresent(material, "_Cull", (float)CullMode.Back);
            material.renderQueue = (int)RenderQueue.Geometry;
            material.SetOverrideTag("RenderType", "Opaque");

            Texture2D baseTexture = LoadTexture(parsed, "basetexture");
            if (baseTexture == null && MdlUnityImporter.SourceMissing.Expected(parsed.Get("basetexture"))) baseTexture = MdlUnityImporter.SourceMissing.Asset;
            SetTextureIfPresent(material, "_MainTex", baseTexture);
            if (baseTexture != null)
            {
                Vector2 textureScale = ParseTransformScale(parsed.Get("basetexturetransform"));
                Vector2 textureOffset = ParseTransformOffset(parsed.Get("basetexturetransform"));
                material.SetTextureScale("_MainTex", textureScale);
                material.SetTextureOffset("_MainTex", textureOffset);
            }
            Texture2D baseTexture2 = LoadTexture(parsed, "basetexture2");
            SetTextureIfPresent(material, "_BaseTex2", baseTexture2);
            SetFloatIfPresent(material, "_HasBaseTex2", baseTexture2 != null ? 1f : 0f);
            Texture2D blendModulate = LoadTexture(parsed, "blendmodulatetexture");
            SetTextureIfPresent(material, "_BlendModulateTex", blendModulate);
            SetFloatIfPresent(material, "_HasBlendModulateTexture", blendModulate != null ? 1f : 0f);

            Color tint = ParseColor(parsed.Get("color"), Color.white);
            float alpha = ParseFloat(parsed.Get("alpha"), 1f);
            tint.a = Mathf.Clamp01(tint.a * alpha);
            SetColorIfPresent(material, "_Color", tint);
            SetColorIfPresent(material, "_Color2", ParseColor(parsed.Get("color2"), Color.white));
            SetFloatIfPresent(material, "_BlendTintByBaseAlphaEnabled", parsed.Bool("blendtintbybasealpha") ? 1f : 0f);

            Texture2D normal = LoadTexture(parsed, "bumpmap");
            if (normal == null) normal = LoadTexture(parsed, "normalmap");
            if (normal == null) normal = LoadTexture(parsed, "bumpmap2");
            SetTextureIfPresent(material, "_BumpMap", normal);
            if (normal != null && material.HasProperty("_BumpScale"))
                material.SetFloat("_BumpScale", ParseFloat(parsed.Get("bumpscale"), 1f));

            Texture2D detail = LoadTexture(parsed, "detail");
            SetTextureIfPresent(material, "_DetailTex", detail);
            Texture2D lightWarp = LoadTexture(parsed, "lightwarptexture");
            Texture2D phongWarp = LoadTexture(parsed, "phongwarptexture");
            SetTextureIfPresent(material, "_LightWarpTexture", lightWarp);
            SetTextureIfPresent(material, "_PhongWarpTexture", phongWarp);
            SetFloatIfPresent(material, "_HasLightWarpTexture", lightWarp != null ? 1f : 0f);
            SetFloatIfPresent(material, "_HasPhongWarpTexture", phongWarp != null ? 1f : 0f);
            if (detail != null)
            {
                float detailBlend = ParseFloat(parsed.Get("detailblendfactor"), 1f);
                if (material.HasProperty("_DetailBlendFactor")) material.SetFloat("_DetailBlendFactor", detailBlend);
                float tile = ParseFloat(parsed.Get("detailscale"), 1f);
                SetFloatIfPresent(material, "_DetailScale", tile);
            }
            SetFloatIfPresent(material, "_DetailBlendMode",
                Mathf.Clamp(Mathf.RoundToInt(parsed.Float("detailblendmode", 0f)), 0, 3));
            Texture2D envMask = LoadTexture(parsed, "envmapmask");
            Texture2D selfIllumMask = LoadTexture(parsed, "selfillummask");
            if (selfIllumMask == null) selfIllumMask = LoadTexture(parsed, "selfillumtexture");
            Texture2D detailNormal = LoadTexture(parsed, "normalmap2");
            if (detailNormal == null) detailNormal = LoadTexture(parsed, "detailnormal");
            if (detailNormal == null) detailNormal = LoadTexture(parsed, "bumpmap2");
            Texture2D phongExponent = LoadTexture(parsed, "phongexponenttexture");
            Texture2D emissiveBlend = LoadTexture(parsed, "emissiveblendtexture");
            Texture2D emissiveBlendBase = LoadTexture(parsed, "emissiveblendbasetexture");
            Texture2D emissiveBlendFlow = LoadTexture(parsed, "emissiveblendflowtexture");
            SetTextureIfPresent(material, "_EnvMapMask", envMask);
            SetTextureIfPresent(material, "_SelfIllumMask", selfIllumMask);
            SetTextureIfPresent(material, "_DetailNormalMap", detailNormal);
            SetTextureIfPresent(material, "_PhongExponentTexture", phongExponent);
            SetTextureIfPresent(material, "_EmissiveBlendTex", emissiveBlend);
            SetTextureIfPresent(material, "_EmissiveBlendBaseTex", emissiveBlendBase);
            SetTextureIfPresent(material, "_EmissiveBlendFlowTex", emissiveBlendFlow);
            Texture2D refractTintTexture = LoadTexture(parsed, "refracttinttexture");
            SetTextureIfPresent(material, "_RefractTintTexture", refractTintTexture);
            SetFloatIfPresent(material, "_HasEnvMapMask", envMask != null ? 1f : 0f);
            SetFloatIfPresent(material, "_NormalMapAlphaEnvMapMaskEnabled",
                normal != null && parsed.Bool("normalmapalphaenvmapmask") ? 1f : 0f);
            SetFloatIfPresent(material, "_HasSelfIllumMask", selfIllumMask != null ? 1f : 0f);
            SetFloatIfPresent(material, "_HasDetailNormal", detailNormal != null ? 1f : 0f);
            SetFloatIfPresent(material, "_HasPhongExponentTexture", phongExponent != null ? 1f : 0f);

            Color envTint = ParseColor(parsed.Get("envmaptint"), Color.white);
            SetColorIfPresent(material, "_EnvMapTint", envTint);
            SetFloatIfPresent(material, "_EnvMapEnabled", parsed.Has("envmap") ? 1f : 0f);
            SetFloatIfPresent(material, "_EnvMapFresnel", Mathf.Clamp01(ParseFloat(parsed.Get("envmapfresnel"), 0f)));

            SetFloatIfPresent(material, "_Phong", parsed.Bool("phong") ? 1f : 0f);
            SetColorIfPresent(material, "_PhongTint", ParseColor(parsed.Get("phongtint"), Color.white));
            SetFloatIfPresent(material, "_PhongBoost", ParseFloat(parsed.Get("phongboost"), 1f));
            SetFloatIfPresent(material, "_PhongExponent", Mathf.Max(1f, ParseFloat(parsed.Get("phongexponent"), 24f)));
            SetVectorIfPresent(material, "_PhongFresnelRanges", ParseVector(parsed.Get("phongfresnelranges"), new Vector4(0.5f, 1f, 5f, 0f)));
            string phongAlbedoTint = parsed.Get("phongalbedotint");
            SetFloatIfPresent(material, "_PhongAlbedoTint",
                string.IsNullOrWhiteSpace(phongAlbedoTint) || parsed.Bool("phongalbedotint") ? 1f : 0f);
            SetFloatIfPresent(material, "_HalfLambert", parsed.Bool("halflambert") ? 1f : 0f);
            SetFloatIfPresent(material, "_PhongDisableHalfLambert", parsed.Bool("phongdisablehalflambert") ? 1f : 0f);
            SetFloatIfPresent(material, "_VertexColor", parsed.Bool("vertexcolor") ? 1f : 0f);
            SetFloatIfPresent(material, "_VertexAlpha", parsed.Bool("vertexalpha") ? 1f : 0f);
            SetFloatIfPresent(material, "_SelfIllum", parsed.Bool("selfillum") ? 1f : 0f);
            SetFloatIfPresent(material, "_SelfIllumStrength", Mathf.Max(0f, parsed.Float("selfillumstrength", 1f)));
            SetColorIfPresent(material, "_SelfIllumTint", ParseColor(parsed.Get("selfillumtint"), Color.white));
            SetFloatIfPresent(material, "_EmissiveBlendEnabled", parsed.Bool("emissiveblendenabled") && emissiveBlend != null && emissiveBlendBase != null ? 1f : 0f);
            SetFloatIfPresent(material, "_EmissiveBlendSourceFlow", emissiveBlendFlow != null ? 1f : 0f);
            SetColorIfPresent(material, "_EmissiveBlendTint", ParseColor(parsed.Get("emissiveblendtint"), Color.white));
            SetFloatIfPresent(material, "_EmissiveBlendStrength", Mathf.Clamp01(parsed.Float("emissiveblendstrength", 1f)));
            SetFloatIfPresent(material, "_EmissiveBlendFlowDistortion", Mathf.Clamp(parsed.Float("emissiveblendflowdistortion", 0.5f), 0f, 5f));
            SetFloatIfPresent(material, "_EmissiveBlendFlicker", Mathf.Clamp01(parsed.Float("emissiveblendflicker", 0f)));
            SetVectorIfPresent(material, "_EmissiveBlendScrollVector", ParseVector2(parsed.Get("emissiveblendscrollvector"), new Vector2(0.11f, 0.124f)));
            SetFloatIfPresent(material, "_RimLight", parsed.Bool("rimlight") ? 1f : 0f);
            SetFloatIfPresent(material, "_RimLightExponent", Mathf.Max(0.1f, ParseFloat(parsed.Get("rimlightexponent"), 4f)));
            SetFloatIfPresent(material, "_RimLightBoost", ParseFloat(parsed.Get("rimlightboost"), 1f));

            if (refract)
            {
                SetColorIfPresent(material, "_RefractTint", ParseColor(parsed.Get("refracttint"), Color.white));
                SetColorIfPresent(material, "_Color", ParseColor(parsed.Get("color"), Color.white));
                SetFloatIfPresent(material, "_Alpha", Mathf.Clamp01(parsed.Float("alpha", 1f)));
                SetFloatIfPresent(material, "_RefractAmount", Mathf.Max(0f, parsed.Float("refractamount", 0.05f)));
                SetFloatIfPresent(material, "_RefractDistortionScale", Mathf.Clamp(parsed.Float("refractdistortionscale", 5f), 0f, 50f));
                SetFloatIfPresent(material, "_BlurAmount", Mathf.Clamp(parsed.Float("bluramount", 0f), 0f, 2f));
                SetFloatIfPresent(material, "_FresnelReflection", Mathf.Clamp01(parsed.Float("fresnelreflection", 1f)));
            }
            SetFloatIfPresent(material, "_EnvMapContrast", Mathf.Clamp01(parsed.Float("envmapcontrast", 0f)));
            SetFloatIfPresent(material, "_EnvMapSaturation", Mathf.Clamp01(ParseColor(parsed.Get("envmapsaturation"), Color.white).r));

            ApplyTextureTransform(material, "_EmissiveBlendTex", parsed.Get("emissiveblendtexturetransform"));
            ApplyTextureTransform(material, "_BaseTex2", parsed.Get("basetexture2transform"));
            ApplyTextureTransform(material, "_BlendModulateTex", parsed.Get("blendmodulatetransform"));
            ApplyTextureTransform(material, "_EmissiveBlendBaseTex", parsed.Get("emissiveblendbasetexturetransform"));
            ApplyTextureTransform(material, "_EmissiveBlendFlowTex", parsed.Get("emissiveblendflowtexturetransform"));
            ApplyTextureTransform(material, "_BumpMap", FirstValue(parsed.Get("bumpmaptransform"), parsed.Get("bumptransform")));
            ApplyTextureTransform(material, "_DetailNormalMap", FirstValue(parsed.Get("detailnormaltransform"),
                FirstValue(parsed.Get("bumpmaptransform2"), parsed.Get("bumptransform2"))));
            ApplyTextureTransform(material, "_RefractTintTexture", parsed.Get("refracttinttexturetransform"));

            if (refract)
            {
                material.renderQueue = (int)RenderQueue.Transparent;
                material.SetOverrideTag("RenderType", "Transparent");
            }
            else ConfigureBlend(material, parsed);
            ApplyTextureScrollProxies(material, parsed);
            ApplyAnimatedTextureProxies(material, parsed);
            warnings.AddRange(parsed.Warnings);
            if (parsed.Bool("nocull")) material.SetFloat("_Cull", (float)CullMode.Off);

            EditorUtility.SetDirty(material);
            return material;
        }

        private static void ApplyTextureScrollProxies(Material material, ParsedMaterial parsed)
        {
            foreach (ParsedProxy proxy in parsed.Proxies)
            {
                if (!proxy.Name.Equals("TextureScroll", StringComparison.OrdinalIgnoreCase)) continue;
                string target = proxy.Get("texturescrollvar").Trim().TrimStart('$').ToLowerInvariant();
                string property = null;
                switch (target)
                {
                    case "basetexturetransform": property = "_BaseScrollVector"; break;
                    case "detailtexturetransform":
                    case "detailtransform": property = "_DetailScrollVector"; break;
                    case "bumptransform":
                    case "bumpmaptransform": property = "_BumpScrollVector"; break;
                    case "bumptransform2":
                    case "bumpmaptransform2": property = "_DetailNormalScrollVector"; break;
                    case "refracttinttexturetransform":
                    case "refracttinttransform": property = "_RefractTintScrollVector"; break;
                    case "emissiveblendtexturetransform": property = "_EmissiveBlendTextureScrollVector"; break;
                }
                if (string.IsNullOrEmpty(property) || !material.HasProperty(property)) continue;
                float rate = ParseFloat(proxy.Get("texturescrollrate"), 0f);
                float angle = ParseFloat(proxy.Get("texturescrollangle"), 0f) * Mathf.Deg2Rad;
                float scale = ParseFloat(proxy.Get("texturescale"), 1f);
                Vector2 velocity = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * rate * scale;
                Vector4 previous = material.GetVector(property);
                material.SetVector(property, new Vector4(previous.x + velocity.x, previous.y + velocity.y, 0f, 0f));
            }
        }

        private static void ApplyAnimatedTextureProxies(Material material, ParsedMaterial parsed)
        {
            foreach (ParsedProxy proxy in parsed.Proxies)
            {
                if (!proxy.Name.Equals("AnimatedTexture", StringComparison.OrdinalIgnoreCase)) continue;
                string target = proxy.Get("animatedtexturevar").Trim().TrimStart('$').ToLowerInvariant();
                string textureProperty = null;
                string animationProperty = null;
                switch (target)
                {
                    case "basetexture": textureProperty = "_MainTex"; animationProperty = "_BaseAnimation"; break;
                    case "normalmap":
                    case "bumpmap":
                    case "dudvmap": textureProperty = "_BumpMap"; animationProperty = "_BumpAnimation"; break;
                    case "normalmap2":
                    case "bumpmap2": textureProperty = "_DetailNormalMap"; animationProperty = "_DetailNormalAnimation"; break;
                    case "detail": textureProperty = "_DetailTex"; animationProperty = "_DetailAnimation"; break;
                    case "selfillummask":
                    case "selfillumtexture": textureProperty = "_SelfIllumMask"; animationProperty = "_SelfIllumAnimation"; break;
                    case "emissiveblendtexture": textureProperty = "_EmissiveBlendTex"; animationProperty = "_EmissiveBlendAnimation"; break;
                    case "refracttinttexture": textureProperty = "_RefractTintTexture"; animationProperty = "_RefractTintAnimation"; break;
                }
                if (string.IsNullOrEmpty(textureProperty) || !material.HasProperty(animationProperty)) continue;
                Texture texture = material.GetTexture(textureProperty);
                if (texture == null) continue;
                AtlasMetadata atlas = ReadAtlasMetadata(texture);
                if (atlas == null || atlas.frames < 2)
                {
                    parsed.Warnings.Add(Path.GetFileName(parsed.VmtPath) + ": AnimatedTexture for $" + target +
                        " needs a multi-frame VTF or a frame-atlas texture. Use SFM Studio > MATERIALS > Animated Texture Atlas for separately exported frames, then reimport the VMT.");
                    continue;
                }
                float fps = Mathf.Max(0f, ParseFloat(proxy.Get("animatedtextureframerate"), 10f));
                // A VTF whose frame count has no tidy grid is resampled over every cell (29 frames -> 30 cells);
                // scale the rate so one loop still takes as long as in SFM.
                if (atlas.sourceFrames > 1 && atlas.sourceFrames != atlas.frames)
                    fps *= atlas.frames / (float)atlas.sourceFrames;
                material.SetVector(animationProperty, new Vector4(atlas.frames, atlas.columns, atlas.rows, fps));
            }
        }

        private static AtlasMetadata ReadAtlasMetadata(Texture texture)
        {
            if (texture == null) return null;
            string texturePath = AssetDatabase.GetAssetPath(texture).Replace('\\', '/');
            string sidecarPath = texturePath + ".atlas.json";
            string absolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", sidecarPath));
            if (File.Exists(absolutePath))
            {
                AtlasMetadata sidecar = ParseAtlasMetadata(File.ReadAllText(absolutePath));
                if (sidecar != null) return sidecar;
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                TextAsset metadataAsset = subAssets[i] as TextAsset;
                if (metadataAsset == null || !string.Equals(metadataAsset.name, "SourceVtfAtlasMetadata", StringComparison.Ordinal)) continue;
                AtlasMetadata metadata = ParseAtlasMetadata(metadataAsset.text);
                if (metadata != null) return metadata;
            }
            return null;
        }

        private static AtlasMetadata ParseAtlasMetadata(string json)
        {
            try
            {
                AtlasMetadata metadata = JsonUtility.FromJson<AtlasMetadata>(json);
                if (metadata == null || metadata.frames < 2 || metadata.columns < 1 || metadata.rows < 1 ||
                    metadata.frames > metadata.columns * metadata.rows) return null;
                return metadata;
            }
            catch { return null; }
        }

        private static void ConfigureBlend(Material material, ParsedMaterial parsed)
        {
            float mode = parsed.Bool("alphatest") ? 1f : parsed.Bool("additive") ? 3f : parsed.Bool("translucent") ? 2f : 0f;
            material.SetFloat("_Mode", mode);
            material.SetFloat("_Cutoff", parsed.Float("alphatestreference", 0.5f));
            material.SetFloat("_SrcBlend", mode == 3f || mode == 2f ? (float)BlendMode.SrcAlpha : (float)BlendMode.One);
            material.SetFloat("_DstBlend", mode == 3f ? (float)BlendMode.One : mode == 2f ? (float)BlendMode.OneMinusSrcAlpha : (float)BlendMode.Zero);
            material.SetFloat("_ZWrite", mode == 0f || mode == 1f ? 1f : 0f);
            material.renderQueue = mode == 1f ? (int)RenderQueue.AlphaTest : mode >= 2f ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
            material.SetOverrideTag("RenderType", mode == 1f ? "TransparentCutout" : mode >= 2f ? "Transparent" : "Opaque");
        }

        private static void ResolveTexture(ParsedMaterial parsed, string key, string label, string sourceRoot,
            Dictionary<string, string> sourceTextures, string destination, List<string> warnings, bool normalMap, bool linearData = false)
        {
            string reference = parsed.Get(key);
            if (string.IsNullOrWhiteSpace(reference)) return;
            string normalized = NormalizeTextureReference(reference);
            string sourceFile;
            if (!sourceTextures.TryGetValue(normalized, out sourceFile))
            {
                string vtfPath = Path.Combine(sourceRoot, normalized.Replace('/', Path.DirectorySeparatorChar) + ".vtf");
                string detail = File.Exists(vtfPath) ? " (VTF found; convert it to PNG/TGA first)" : string.Empty;
                warnings.Add(Path.GetFileName(parsed.VmtPath) + ": missing " + label + " '" + reference + "'" + detail + ".");
                parsed.ResolvedTextures[key] = null;
                return;
            }

            string relative = RelativePath(sourceRoot, sourceFile).Replace('\\', '/');
            string assetPath = destination.TrimEnd('/') + "/Textures/" + relative;
            string absoluteDestination = AbsoluteProjectPath(assetPath);
            string directory = Path.GetDirectoryName(absoluteDestination);
            if (!Directory.Exists(directory)) Directory.CreateDirectory(directory);
            if (!Path.GetFullPath(sourceFile).Equals(Path.GetFullPath(absoluteDestination), StringComparison.OrdinalIgnoreCase))
                File.Copy(sourceFile, absoluteDestination, true);
            string atlasSidecarSource = sourceFile + ".atlas.json";
            string atlasSidecarDestination = absoluteDestination + ".atlas.json";
            if (File.Exists(atlasSidecarSource) &&
                !Path.GetFullPath(atlasSidecarSource).Equals(Path.GetFullPath(atlasSidecarDestination), StringComparison.OrdinalIgnoreCase))
                File.Copy(atlasSidecarSource, atlasSidecarDestination, true);
            parsed.ResolvedTextures[key] = assetPath;
            if (normalMap) parsed.NormalAssetPaths.Add(assetPath);
            if (linearData) parsed.DataAssetPaths.Add(assetPath);
        }

        private static void MarkNormal(ParsedMaterial parsed, string key, HashSet<string> normalPaths)
        {
            string assetPath;
            if (parsed.ResolvedTextures.TryGetValue(key, out assetPath) && !string.IsNullOrEmpty(assetPath))
                normalPaths.Add(assetPath);
        }

        private static Dictionary<string, string> BuildTextureIndex(string root)
        {
            string[] extensions = { ".png", ".tga", ".jpg", ".jpeg", ".psd", ".exr", ".tif", ".tiff", ".bmp" };
            HashSet<string> supported = new HashSet<string>(extensions, StringComparer.OrdinalIgnoreCase);
            Dictionary<string, string> result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                string extension = Path.GetExtension(file);
                if (!supported.Contains(extension)) continue;
                string key = NormalizeTextureReference(RelativePath(root, Path.ChangeExtension(file, null)));
                if (!result.ContainsKey(key)) result.Add(key, file);
            }
            return result;
        }

        private static Texture2D LoadTexture(ParsedMaterial parsed, string key)
        {
            string path;
            if (!parsed.ResolvedTextures.TryGetValue(key, out path) || string.IsNullOrEmpty(path)) return null;
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static void SetTextureIfPresent(Material material, string property, Texture texture)
        {
            if (material.HasProperty(property)) material.SetTexture(property, texture);
        }

        private static void SetColorIfPresent(Material material, string property, Color color)
        {
            if (material.HasProperty(property)) material.SetColor(property, color);
        }

        private static void SetFloatIfPresent(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static void SetVectorIfPresent(Material material, string property, Vector4 value)
        {
            if (material.HasProperty(property)) material.SetVector(property, value);
        }

        private static string FirstValue(string first, string second)
        {
            return string.IsNullOrEmpty(first) ? second : first;
        }

        private static void ApplyTextureTransform(Material material, string property, string transform)
        {
            if (material == null || !material.HasProperty(property) || string.IsNullOrWhiteSpace(transform)) return;
            material.SetTextureScale(property, ParseTransformScale(transform));
            material.SetTextureOffset(property, ParseTransformOffset(transform));
        }

        private static Vector2 ParseTransformScale(string transform)
        {
            if (string.IsNullOrWhiteSpace(transform)) return Vector2.one;
            Match match = Regex.Match(transform, @"scale\s+([-+0-9.eE]+)\s+([-+0-9.eE]+)", RegexOptions.IgnoreCase);
            return match.Success ? new Vector2(ParseFloat(match.Groups[1].Value, 1f), ParseFloat(match.Groups[2].Value, 1f)) : Vector2.one;
        }

        private static Vector2 ParseTransformOffset(string transform)
        {
            if (string.IsNullOrWhiteSpace(transform)) return Vector2.zero;
            Match match = Regex.Match(transform, @"translate\s+([-+0-9.eE]+)\s+([-+0-9.eE]+)", RegexOptions.IgnoreCase);
            return match.Success ? new Vector2(ParseFloat(match.Groups[1].Value, 0f), ParseFloat(match.Groups[2].Value, 0f)) : Vector2.zero;
        }

        private static Color ParseColor(string value, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            List<float> values = ParseNumbers(value);
            // "{r g b}" is 0-255 bytes; "[r g b]" is floats (HDR allowed).
            float scale = value.TrimStart().StartsWith("{") ? 1f / 255f : 1f;
            if (values.Count == 1) return new Color(values[0] * scale, values[0] * scale, values[0] * scale, 1f);
            if (values.Count < 3) return fallback;
            float alpha = values.Count > 3 ? values[3] * scale : 1f;
            return new Color(values[0] * scale, values[1] * scale, values[2] * scale, alpha);
        }

        private static Vector4 ParseVector(string value, Vector4 fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return fallback;
            List<float> values = ParseNumbers(value);
            if (values.Count < 3) return fallback;
            return new Vector4(values[0], values[1], values[2], values.Count > 3 ? values[3] : 0f);
        }

        private static Vector4 ParseVector2(string value, Vector2 fallback)
        {
            if (string.IsNullOrWhiteSpace(value)) return new Vector4(fallback.x, fallback.y, 0f, 0f);
            List<float> values = ParseNumbers(value);
            if (values.Count < 2) return new Vector4(fallback.x, fallback.y, 0f, 0f);
            return new Vector4(values[0], values[1], 0f, 0f);
        }

        private static float ParseFloat(string value, float fallback)
        {
            float parsed;
            return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out parsed) ? parsed : fallback;
        }

        private static List<float> ParseNumbers(string value)
        {
            List<float> result = new List<float>();
            MatchCollection matches = Regex.Matches(value, @"[-+]?(?:\d*\.\d+|\d+\.?\d*)(?:[eE][-+]?\d+)?");
            foreach (Match match in matches) result.Add(ParseFloat(match.Value, 0f));
            return result;
        }

        private static string NormalizeTextureReference(string value)
        {
            string path = value.Trim().Trim('"').Replace('\\', '/').TrimStart('/');
            if (string.Equals(Path.GetExtension(path), ".vtf", StringComparison.OrdinalIgnoreCase))
                path = Path.ChangeExtension(path, null).Replace('\\', '/');
            return path.TrimEnd('/').ToLowerInvariant();
        }

        private static string RelativePath(string root, string path)
        {
            string fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(path);
            if (fullPath.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase)) return fullPath.Substring(fullRoot.Length);
            return Path.GetFileName(fullPath);
        }

        private static string NormalizeAssetFolder(string assetFolder)
        {
            if (string.IsNullOrWhiteSpace(assetFolder)) return null;
            string normalized = assetFolder.Replace('\\', '/').TrimEnd('/');
            if (normalized != "Assets" && !normalized.StartsWith("Assets/", StringComparison.Ordinal)) return null;
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string fullAssets = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string fullDestination = Path.GetFullPath(Path.Combine(projectRoot, normalized.Replace('/', Path.DirectorySeparatorChar)));
            if (!fullDestination.Equals(fullAssets, StringComparison.OrdinalIgnoreCase) &&
                !fullDestination.StartsWith(fullAssets + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;
            return normalized;
        }

        private static string AbsoluteProjectPath(string assetPath)
        {
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            return Path.GetFullPath(Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar)));
        }

        private static void EnsureAssetFolder(string assetFolder)
        {
            if (!AssetDatabase.IsValidFolder(assetFolder))
            {
                string parent = Path.GetDirectoryName(assetFolder).Replace('\\', '/');
                string folderName = Path.GetFileName(assetFolder);
                if (!AssetDatabase.IsValidFolder(parent)) EnsureAssetFolder(parent);
                AssetDatabase.CreateFolder(parent, folderName);
            }
        }

        [Serializable]
        private sealed class AtlasMetadata
        {
            public int frames = 1;
            public int columns = 1;
            public int rows = 1;
            public int sourceFrames = 0;
        }

        private sealed class ParsedMaterial
        {
            public string VmtPath;
            public string SourceRoot;
            public string ShaderName;
            public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly Dictionary<string, string> ResolvedTextures = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> NormalAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly HashSet<string> DataAssetPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            public readonly List<ParsedProxy> Proxies = new List<ParsedProxy>();
            public readonly List<string> Warnings = new List<string>();

            public bool Has(string key) { return Values.ContainsKey(NormalizeKey(key)); }
            public string Get(string key) { string value; return Values.TryGetValue(NormalizeKey(key), out value) ? value : string.Empty; }
            public bool Bool(string key)
            {
                string value = Get(key);
                return value == "1" || value.Equals("true", StringComparison.OrdinalIgnoreCase) || value.Equals("yes", StringComparison.OrdinalIgnoreCase);
            }
            public float Float(string key, float fallback) { return ParseFloat(Get(key), fallback); }

            public static ParsedMaterial Read(string path, string sourceRoot)
            {
                List<string> tokens = VmtLexer.Tokenize(File.ReadAllText(path));
                if (tokens.Count < 3) throw new FormatException("VMT is empty or incomplete.");
                ParsedMaterial result = new ParsedMaterial { VmtPath = path, SourceRoot = sourceRoot, ShaderName = tokens[0] };
                int index = 1;
                if (tokens[index++] != "{") throw new FormatException("Expected '{' after shader name.");
                List<VmtEntry> entries = VmtLexer.ReadBlock(tokens, ref index);
                // Shader fallback blocks ("<shader>_hdr_dx9", "<shader>_dx9", "<shader>_dx8", ...): SFM (DX9 + HDR)
                // merges only "_hdr_dx9" (else "_dx9") over the top-level keys and never reads the others.
                string shaderPrefix = result.ShaderName.ToLowerInvariant() + "_";
                VmtEntry chosenFallback = null;
                foreach (string suffix in new[] { "hdr_dx9", "dx9" })
                {
                    if (chosenFallback != null) break;
                    foreach (VmtEntry entry in entries)
                        if (entry.Children != null && entry.Key.Equals(shaderPrefix + suffix, StringComparison.OrdinalIgnoreCase)) { chosenFallback = entry; break; }
                }
                entries = entries.FindAll(e => e.Children == null || !e.Key.StartsWith(shaderPrefix, StringComparison.OrdinalIgnoreCase));
                ReadValues(entries, result.Values, true);
                if (chosenFallback != null)
                    foreach (VmtEntry entry in chosenFallback.Children)
                        if (entry.Children == null) result.Values[NormalizeKey(entry.Key)] = entry.Value;
                ReadProxies(entries, result.Proxies);
                return result;
            }

            private static void ReadProxies(List<VmtEntry> entries, List<ParsedProxy> proxies)
            {
                for (int i = 0; i < entries.Count; i++)
                {
                    VmtEntry proxyBlock = entries[i];
                    if (proxyBlock.Children == null || !proxyBlock.Key.Equals("proxies", StringComparison.OrdinalIgnoreCase)) continue;
                    for (int j = 0; j < proxyBlock.Children.Count; j++)
                    {
                        VmtEntry proxyEntry = proxyBlock.Children[j];
                        if (proxyEntry.Children == null) continue;
                        ParsedProxy proxy = new ParsedProxy(proxyEntry.Key);
                        for (int k = 0; k < proxyEntry.Children.Count; k++)
                        {
                            VmtEntry parameter = proxyEntry.Children[k];
                            if (parameter.Children == null) proxy.Values[NormalizeKey(parameter.Key)] = parameter.Value;
                        }
                        proxies.Add(proxy);
                    }
                }
            }

            private static string NormalizeKey(string key)
            {
                return (key ?? string.Empty).Trim().TrimStart('$');
            }

            private static void ReadValues(List<VmtEntry> entries, Dictionary<string, string> values, bool root)
            {
                if (root)
                {
                    foreach (VmtEntry entry in entries)
                    {
                        if (entry.Children == null) values[NormalizeKey(entry.Key)] = entry.Value;
                    }
                    foreach (VmtEntry entry in entries)
                    {
                        if (entry.Children != null && !entry.Key.Equals("proxies", StringComparison.OrdinalIgnoreCase))
                            ReadFallbackValues(entry.Children, values);
                    }
                    return;
                }

                ReadFallbackValues(entries, values);
            }

            private static void ReadFallbackValues(List<VmtEntry> entries, Dictionary<string, string> values)
            {
                foreach (VmtEntry entry in entries)
                {
                    if (entry.Children == null)
                    {
                        string normalizedKey = NormalizeKey(entry.Key);
                        if (!values.ContainsKey(normalizedKey)) values.Add(normalizedKey, entry.Value);
                    }
                    else if (!entry.Key.Equals("proxies", StringComparison.OrdinalIgnoreCase))
                    {
                        ReadFallbackValues(entry.Children, values);
                    }
                }
            }
        }

        private sealed class ParsedProxy
        {
            public readonly string Name;
            public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            public ParsedProxy(string name) { Name = name ?? string.Empty; }
            public string Get(string key)
            {
                string value;
                return Values.TryGetValue(key, out value) ? value : string.Empty;
            }
        }

        private sealed class VmtEntry
        {
            public string Key;
            public string Value;
            public List<VmtEntry> Children;
        }

        private static class VmtLexer
        {
            public static List<string> Tokenize(string source)
            {
                List<string> tokens = new List<string>();
                int i = 0;
                while (i < source.Length)
                {
                    char c = source[i];
                    if (char.IsWhiteSpace(c)) { i++; continue; }
                    if (c == '/' && i + 1 < source.Length && source[i + 1] == '/')
                    {
                        i += 2;
                        while (i < source.Length && source[i] != '\n') i++;
                        continue;
                    }
                    if (c == '/' && i + 1 < source.Length && source[i + 1] == '*')
                    {
                        i += 2;
                        while (i + 1 < source.Length && !(source[i] == '*' && source[i + 1] == '/')) i++;
                        i = Math.Min(source.Length, i + 2);
                        continue;
                    }
                    if (c == '{' || c == '}') { tokens.Add(c.ToString()); i++; continue; }
                    if (c == '"')
                    {
                        i++;
                        StringBuilder quoted = new StringBuilder();
                        while (i < source.Length)
                        {
                            c = source[i++];
                            if (c == '"') break;
                            if (c == '\\' && i < source.Length && (source[i] == '"' || source[i] == '\\')) c = source[i++];
                            quoted.Append(c);
                        }
                        tokens.Add(quoted.ToString());
                        continue;
                    }

                    int start = i;
                    while (i < source.Length && !char.IsWhiteSpace(source[i]) && source[i] != '{' && source[i] != '}') i++;
                    tokens.Add(source.Substring(start, i - start));
                }
                return tokens;
            }

            public static List<VmtEntry> ReadBlock(List<string> tokens, ref int index)
            {
                List<VmtEntry> entries = new List<VmtEntry>();
                while (index < tokens.Count)
                {
                    if (tokens[index] == "}") { index++; return entries; }
                    string key = tokens[index++];
                    if (index >= tokens.Count) throw new FormatException("Missing value for '" + key + "'.");
                    if (tokens[index] == "{")
                    {
                        index++;
                        entries.Add(new VmtEntry { Key = key, Children = ReadBlock(tokens, ref index) });
                    }
                    else if (tokens[index] == "}")
                    {
                        throw new FormatException("Missing value for '" + key + "'.");
                    }
                    else
                    {
                        entries.Add(new VmtEntry { Key = key, Value = tokens[index++] });
                    }
                }
                throw new FormatException("Unclosed '{' block.");
            }
        }
    }
}
