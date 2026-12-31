// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace MdlUnityImporter
{
    internal static class SourceAssetImportMenu
    {
        [MenuItem("Assets/Create/Source Material", false, 210)]
        private static void CreateSourceMaterial()
        {
            Shader shader = Shader.Find("Source/SourceGeneric");
            if (shader == null)
            {
                EditorUtility.DisplayDialog("Source Material", "The custom Source/SourceGeneric shader could not be found. Check the Unity Console for shader compile errors.", "OK");
                return;
            }
            Material material = new Material(shader) { name = "New Source Material" };
            ProjectWindowUtil.CreateAsset(material, "New Source Material.mat");
        }

        [MenuItem("Assets/Import VTF...", false, 26)]
        private static void ImportVtf() { ImportFile("vtf"); }

        [MenuItem("Assets/Import VMT...", false, 27)]
        private static void ImportVmt() { ImportFile("vmt"); }

        [MenuItem("Assets/Source Resource Folders...", false, 29)]
        private static void ConfigureResourceFolders()
        {
            SourceResourceFoldersWindow window = EditorWindow.GetWindow<SourceResourceFoldersWindow>(true, "Source Resource Folders", true);
            window.minSize = new Vector2(480f, 220f);
            window.Show();
        }

        [MenuItem("Assets/Import VTF...", true)]
        private static bool ValidateImportVtf() { return !EditorApplication.isPlayingOrWillChangePlaymode; }

        [MenuItem("Assets/Import VMT...", true)]
        private static bool ValidateImportVmt() { return !EditorApplication.isPlayingOrWillChangePlaymode; }

        private static void ImportFile(string extension)
        {
            string selectedFolder = GetSelectedAssetFolder();
            string title = extension.Equals("vmt", StringComparison.OrdinalIgnoreCase) ? "Import Source material" : "Convert Source texture to PNG";
            string sourcePath = EditorUtility.OpenFilePanel(title, Application.dataPath, extension);
            if (string.IsNullOrEmpty(sourcePath)) return;

            try
            {
                if (!string.Equals(Path.GetExtension(sourcePath), "." + extension, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Choose a ." + extension + " file.");

                string absolutePath = Path.GetFullPath(sourcePath);
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                if (extension == "vtf")
                {
                    string destinationAssetPath = selectedFolder.TrimEnd('/', '\\') + "/" + Sanitize(Path.GetFileNameWithoutExtension(absolutePath)) + ".png";
                    string destination = Path.Combine(projectRoot, destinationAssetPath.Replace('/', Path.DirectorySeparatorChar));
                    // The VTF flag alone is unreliable (colour textures often carry it); require the name to agree.
                    bool isNormalMap = SourceMaterialImportUtility.ConvertVtfToPng(absolutePath, destination) &&
                        SourceVtfImporter.LooksLikeNormalMapName(absolutePath);
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                    SourceMaterialImportUtility.ConfigurePng(destinationAssetPath, isNormalMap ? SourceTextureUsage.Normal : SourceTextureUsage.Color);
                    AssetDatabase.ImportAsset(destinationAssetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    UnityEngine.Object texture = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(destinationAssetPath);
                    if (texture != null) { Selection.activeObject = texture; EditorGUIUtility.PingObject(texture); }
                    EditorUtility.DisplayDialog("Source texture import", "Converted the VTF to " + destinationAssetPath + ".", "OK");
                    return;
                }

                string projectPrefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
                string assetPath;
                string sourceMaterialsRoot;
                string destinationMaterialsAssetPath;
                if (absolutePath.StartsWith(projectPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    assetPath = absolutePath.Substring(projectPrefix.Length).Replace('\\', '/');
                    sourceMaterialsRoot = SourceMaterialImportUtility.FindMaterialsDirectory(absolutePath);
                    string textureDestination = !string.IsNullOrEmpty(sourceMaterialsRoot) ? sourceMaterialsRoot : Path.GetDirectoryName(absolutePath);
                    destinationMaterialsAssetPath = ToAssetPath(textureDestination, projectRoot);
                }
                else
                {
                    sourceMaterialsRoot = SourceMaterialImportUtility.FindMaterialsDirectory(absolutePath);
                    if (string.IsNullOrEmpty(sourceMaterialsRoot)) sourceMaterialsRoot = Path.GetDirectoryName(absolutePath);
                    string relativeSourcePath = SourceMaterialImportUtility.GetRelativePath(sourceMaterialsRoot, absolutePath);
                    destinationMaterialsAssetPath = selectedFolder.TrimEnd('/', '\\') + "/materials";
                    assetPath = destinationMaterialsAssetPath + "/" + relativeSourcePath.Replace('\\', '/');
                    SourceMaterialImportUtility.CopyIntoProject(absolutePath, projectRoot, assetPath);
                }

                Dictionary<string, SourceTextureUsage> generatedPngs;
                List<string> pngPaths = SourceMaterialImportUtility.ImportVmtTextures(absolutePath, sourceMaterialsRoot, destinationMaterialsAssetPath, out generatedPngs);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                SourceMaterialImportUtility.ImportGeneratedPngs(generatedPngs);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                string editableMaterialPath = SourceMaterialImportUtility.EnsureEditableMaterialAsset(assetPath);
                string selectedPath = string.IsNullOrEmpty(editableMaterialPath) ? assetPath : editableMaterialPath;
                UnityEngine.Object imported = AssetDatabase.LoadAssetAtPath<UnityEngine.Object>(selectedPath);
                if (imported != null) { Selection.activeObject = imported; EditorGUIUtility.PingObject(imported); }

                string result = "Imported " + assetPath + ".";
                if (!string.IsNullOrEmpty(editableMaterialPath)) result += " Created editable Unity material " + editableMaterialPath + ".";
                if (pngPaths.Count > 0) result += " Converted " + pngPaths.Count + " referenced VTF texture(s) to PNG.";
                EditorUtility.DisplayDialog("Source asset import", result, "OK");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                EditorUtility.DisplayDialog("Source asset import", "Could not import the Source asset.\n\n" + exception.Message, "OK");
            }
        }

        private static string ToAssetPath(string absolutePath, string projectRoot)
        {
            string prefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(absolutePath);
            if (!fullPath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The selected VMT's materials folder is outside the Unity project.");
            return fullPath.Substring(prefix.Length).Replace('\\', '/');
        }

        private static string Sanitize(string value)
        {
            foreach (char character in Path.GetInvalidFileNameChars()) value = value.Replace(character, '_');
            return string.IsNullOrWhiteSpace(value) ? "SourceTexture" : value;
        }

        private static string GetSelectedAssetFolder()
        {
            string selected = AssetDatabase.GetAssetPath(Selection.activeObject);
            if (string.IsNullOrEmpty(selected)) return "Assets";
            if (AssetDatabase.IsValidFolder(selected)) return selected;
            string parent = Path.GetDirectoryName(selected);
            return !string.IsNullOrEmpty(parent) && AssetDatabase.IsValidFolder(parent) ? parent.Replace('\\', '/') : "Assets";
        }
    }

    internal enum SourceTextureUsage { Color, Normal, Data, Cubemap }

    internal static class SourceMaterialImportUtility
    {
        private static readonly string[] TextureKeys =
        {
            "$basetexture", "$basetexture2", "$bumpmap", "$bumpmap2", "$normalmap", "$normalmap2",
            "$detail", "$detail2", "$detailnormal",
            "$envmapmask", "$envmap", "$selfillummask", "$selfillumtexture",
            "$iris", "$iristex", "$iristexture", "$corneatexture", "$cornea", "$ambientoccltexture", "$ambientocclusiontexture",
            "$lightwarptexture", "$phongexponenttexture", "$phongwarptexture",
            "$phongalbedotinttexture", "$blendmodulatetexture", "$dudvmap",
            "$tintmasktexture", "$refracttinttexture", "$emissiveblendtexture", "$emissiveblendbasetexture",
            "$emissiveblendflowtexture", "$rimmask", "$spectexture", "$wrinkle",
            "$basetexture3", "$basetexture4", "$texture2"
        };

        /// <summary>
        /// The project-relative asset path with every folder / file name in the case it really has on disk, or
        /// null when it does not exist. Windows' File.Exists ignores case but Unity's AssetDatabase does not: a VMT
        /// naming "models/props_c17/x" when the folder is "Models" loads null (a white material) unless the path
        /// handed to LoadAssetAtPath has the on-disk case.
        /// </summary>
        public static string OnDiskAssetPath(string assetPath)
        {
            if (string.IsNullOrEmpty(assetPath)) return null;
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string[] parts = assetPath.Replace('\\', '/').Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
            string current = projectRoot;
            for (int i = 0; i < parts.Length; i++)
            {
                string match = null;
                try
                {
                    foreach (string entry in Directory.EnumerateFileSystemEntries(current))
                    {
                        string name = Path.GetFileName(entry);
                        if (string.Equals(name, parts[i], StringComparison.Ordinal)) { match = name; break; }
                        if (match == null && string.Equals(name, parts[i], StringComparison.OrdinalIgnoreCase)) match = name;
                    }
                }
                catch { return null; }
                if (match == null) return null;
                parts[i] = match;
                current = Path.Combine(current, match);
            }
            return string.Join("/", parts);
        }

        public static bool ConvertVtfToPng(string sourceVtfPath, string destinationPngPath)
        {
            return ConvertVtfToPng(sourceVtfPath, destinationPngPath, null);
        }

        /// <summary>
        /// Converts a VTF to PNG. When <paramref name="alphaMaskPngPath"/> is given and the alpha channel of
        /// the VTF carries data, that alpha is also saved as a greyscale PNG. Unity normal maps lose their
        /// alpha, and Source keeps the phong / envmap mask there, so SFM-accurate shading reads this file.
        /// </summary>
        public static bool ConvertVtfToPng(string sourceVtfPath, string destinationPngPath, string alphaMaskPngPath)
        {
            SourceVtfAtlasImage image = SourceVtfImage.ReadAtlas(File.ReadAllBytes(sourceVtfPath));
            if (!string.IsNullOrEmpty(alphaMaskPngPath))
                WriteAlphaMaskPng(image, alphaMaskPngPath);
            Texture2D texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false, true);
            try
            {
                texture.SetPixels32(image.Pixels);
                texture.Apply(false, false);
                byte[] png = texture.EncodeToPNG();
                if (png == null || png.Length == 0) throw new InvalidDataException("Unity could not encode the decoded VTF as PNG.");
                string directory = Path.GetDirectoryName(destinationPngPath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllBytes(destinationPngPath, png);
                string metadataPath = destinationPngPath + ".atlas.json";
                int columns = image.Columns;
                int rows = image.Rows;
                int frames = image.Frames;
                if (frames <= 1 && TryInferSpriteSheetGrid(image.Pixels, image.Width, image.Height, out columns, out rows))
                    frames = columns * rows;
                if (frames > 1)
                {
                    int sourceFrames = image.SourceFrames > 1 ? image.SourceFrames : frames;
                    string metadata = "{\"frames\":" + frames + ",\"columns\":" + columns + ",\"rows\":" + rows +
                        ",\"sourceFrames\":" + sourceFrames + "}";
                    File.WriteAllText(metadataPath, metadata);
                }
                else if (File.Exists(metadataPath))
                {
                    File.Delete(metadataPath);
                }
                return image.IsNormalMap;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        private static void WriteAlphaMaskPng(SourceVtfAtlasImage image, string alphaMaskPngPath)
        {
            if (image == null || image.Pixels == null || image.Frames > 1) return;
            Color32[] source = image.Pixels;
            byte minimum = 255;
            for (int i = 0; i < source.Length; i++)
                if (source[i].a < minimum) minimum = source[i].a;
            if (minimum >= 250) return; // alpha is solid white: no mask stored

            Color32[] mask = new Color32[source.Length];
            for (int i = 0; i < source.Length; i++)
            {
                byte value = source[i].a;
                mask[i] = new Color32(value, value, value, 255);
            }
            Texture2D texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, false, true);
            try
            {
                texture.SetPixels32(mask);
                texture.Apply(false, false);
                byte[] png = texture.EncodeToPNG();
                if (png == null || png.Length == 0) return;
                string directory = Path.GetDirectoryName(alphaMaskPngPath);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                File.WriteAllBytes(alphaMaskPngPath, png);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        public static bool TryInferSpriteSheetGrid(string texturePath, out int columns, out int rows)
        {
            columns = rows = 1;
            try
            {
                Texture2D readable = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
                try
                {
                    if (!ImageConversion.LoadImage(readable, File.ReadAllBytes(texturePath), true)) return false;
                    return TryInferSpriteSheetGrid(readable.GetPixels32(), readable.width, readable.height, out columns, out rows);
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(readable);
                }
            }
            catch
            {
                columns = rows = 1;
                return false;
            }
        }

        public static bool TryInferSpriteSheetGrid(Color32[] pixels, int width, int height, out int columns, out int rows)
        {
            columns = rows = 1;
            if (pixels == null || width < 512 || height < 256 || (long)width * height > 16777216 || pixels.Length != width * height)
                return false;

            int[] divisions = { 8, 4, 2, 1 };
            for (int ci = 0; ci < divisions.Length; ci++)
            {
                int testColumns = divisions[ci];
                for (int ri = 0; ri < divisions.Length; ri++)
                {
                    int testRows = divisions[ri];
                    if (testColumns * testRows < 8 || width % testColumns != 0 || height % testRows != 0)
                        continue;
                    int cellWidth = width / testColumns;
                    int cellHeight = height / testRows;
                    if (cellWidth < 48 || cellHeight < 48 || cellWidth > cellHeight * 1.35f || cellHeight > cellWidth * 1.35f)
                        continue;
                    // Arc and lightning sheets often leave alternate frames mostly transparent.
                    // Keep a modest occupancy floor while the boundary test rejects ordinary glow sprites.
                    if (GetOccupiedTileFraction(pixels, width, height, testColumns, testRows) < 0.45f)
                        continue;
                    if (GetAtlasBoundaryAlphaFraction(pixels, width, height, testColumns, testRows) > 0.08f)
                        continue;

                    columns = testColumns;
                    rows = testRows;
                    return true;
                }
            }
            return false;
        }

        private static float GetOccupiedTileFraction(Color32[] pixels, int width, int height, int columns, int rows)
        {
            const int sampleStep = 4;
            int cellWidth = width / columns;
            int cellHeight = height / rows;
            int occupied = 0;
            for (int tileY = 0; tileY < rows; tileY++)
            {
                for (int tileX = 0; tileX < columns; tileX++)
                {
                    int visible = 0;
                    int samples = 0;
                    for (int y = tileY * cellHeight; y < (tileY + 1) * cellHeight; y += sampleStep)
                    {
                        int rowOffset = y * width;
                        for (int x = tileX * cellWidth; x < (tileX + 1) * cellWidth; x += sampleStep)
                        {
                            samples++;
                            if (pixels[rowOffset + x].a > 24) visible++;
                        }
                    }
                    if (samples > 0 && visible >= Mathf.Max(2, Mathf.CeilToInt(samples * 0.001f))) occupied++;
                }
            }
            return occupied / (float)(columns * rows);
        }

        private static float GetAtlasBoundaryAlphaFraction(Color32[] pixels, int width, int height, int columns, int rows)
        {
            int cellWidth = width / columns;
            int cellHeight = height / rows;
            int thickness = Mathf.Clamp(Mathf.Min(cellWidth, cellHeight) / 64, 1, 4);
            long visible = 0;
            long samples = 0;
            for (int boundary = 1; boundary < columns; boundary++)
            {
                int centerX = boundary * cellWidth;
                for (int y = 0; y < height; y += 4)
                    for (int dx = -thickness; dx <= thickness; dx++)
                    {
                        int x = centerX + dx;
                        if (x < 0 || x >= width) continue;
                        samples++;
                        if (pixels[y * width + x].a > 24) visible++;
                    }
            }
            for (int boundary = 1; boundary < rows; boundary++)
            {
                int centerY = boundary * cellHeight;
                for (int x = 0; x < width; x += 4)
                    for (int dy = -thickness; dy <= thickness; dy++)
                    {
                        int y = centerY + dy;
                        if (y < 0 || y >= height) continue;
                        samples++;
                        if (pixels[y * width + x].a > 24) visible++;
                    }
            }
            return samples > 0 ? visible / (float)samples : 1f;
        }

        public static string ImportModelMaterials(string sourceMdlPath, SourceMaterialReferences references, string destinationModelFolder)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string destinationMaterials = destinationModelFolder.TrimEnd('/') + "/materials";
            string destinationAbsolute = Path.Combine(projectRoot, destinationMaterials.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(destinationAbsolute);
            List<string> materialRoots = CollectMaterialsRoots(sourceMdlPath);
            HashSet<string> importedVmtPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, SourceTextureUsage> pngUsages = new Dictionary<string, SourceTextureUsage>(StringComparer.OrdinalIgnoreCase);
            List<string> missingMaterials = new List<string>();

            for (int i = 0; i < references.MaterialNames.Count; i++)
            {
                string materialName = NormalizeRelative(references.MaterialNames[i], ".vmt");
                if (string.IsNullOrEmpty(materialName)) continue;
                string sourceVmt = ResolveMdlMaterial(materialRoots, materialName, references.TextureDirectories);
                if (string.IsNullOrEmpty(sourceVmt))
                {
                    Debug.LogWarning("Source MDL material not found: " + references.MaterialNames[i] + ". Add its game/content folder under Assets > Source Resource Folders...");
                    missingMaterials.Add(references.MaterialNames[i]);
                    continue;
                }

                string sourceRoot = FindMaterialsDirectory(sourceVmt);
                if (string.IsNullOrEmpty(sourceRoot)) sourceRoot = Path.GetDirectoryName(sourceVmt);
                string relativeVmt = GetRelativePath(sourceRoot, sourceVmt);
                string destinationVmt = destinationMaterials + "/" + relativeVmt.Replace('\\', '/');
                CopyIntoProject(sourceVmt, projectRoot, destinationVmt);
                importedVmtPaths.Add(destinationVmt);

                try
                {
                    AddVmtTree(sourceVmt, sourceRoot, materialRoots, destinationMaterials, projectRoot,
                        pngUsages, importedVmtPaths, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Could not read texture references in " + sourceVmt + ": " + exception.Message);
                }
            }

            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            List<string> pngPaths = new List<string>(pngUsages.Keys);
            for (int i = 0; i < pngPaths.Count; i++)
            {
                AssetDatabase.ImportAsset(pngPaths[i], ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                ConfigurePng(pngPaths[i], pngUsages[pngPaths[i]]);
            }
            foreach (string vmtPath in importedVmtPaths)
            {
                AssetDatabase.ImportAsset(vmtPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                EnsureEditableMaterialAsset(vmtPath);
            }
            AssetDatabase.SaveAssets();
            string summary = "Copied " + importedVmtPaths.Count + " VMT material(s), created editable Unity materials, and converted " + pngPaths.Count + " VTF texture(s) to PNG.";
            if (missingMaterials.Count > 0) summary += " Missing VMTs: " + string.Join(", ", missingMaterials.ToArray()) + ". Add the Source game/content folder in Assets > Source Resource Folders...";
            return summary;
        }

        public static List<string> ImportVmtTextures(string sourceVmtPath, string sourceMaterialsRoot, string destinationMaterialsAssetPath,
            out Dictionary<string, SourceTextureUsage> usages)
        {
            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            usages = new Dictionary<string, SourceTextureUsage>(StringComparer.OrdinalIgnoreCase);
            HashSet<string> ignoredVmtPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AddVmtTree(sourceVmtPath, sourceMaterialsRoot, CollectMaterialsRoots(sourceVmtPath), destinationMaterialsAssetPath,
                projectRoot, usages, ignoredVmtPaths, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
            List<string> imported = new List<string>();
            foreach (KeyValuePair<string, SourceTextureUsage> item in usages)
                imported.Add(item.Key);
            return imported;
        }

        public static void ImportGeneratedPngs(Dictionary<string, SourceTextureUsage> pngPaths)
        {
            foreach (KeyValuePair<string, SourceTextureUsage> item in pngPaths)
            {
                AssetDatabase.ImportAsset(item.Key, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                ConfigurePng(item.Key, item.Value);
            }
        }

        /// <summary>Imports a Source material referenced by a PCF through the existing VMT/VTF pipeline.</summary>
        public static string ImportPcfReferencedMaterial(string materialName, string destinationMaterialsAssetPath)
        {
            string normalized = NormalizeRelative(materialName, ".vmt");
            if (string.IsNullOrEmpty(normalized)) return null;

            List<string> materialRoots = CollectMaterialsRoots(Application.dataPath);
            string sourceVmt = ResolveMdlMaterial(materialRoots, normalized, new List<string>());
            if (string.IsNullOrEmpty(sourceVmt)) return null;

            string sourceMaterialsRoot = FindMaterialsDirectory(sourceVmt);
            if (string.IsNullOrEmpty(sourceMaterialsRoot)) sourceMaterialsRoot = Path.GetDirectoryName(sourceVmt);

            Dictionary<string, SourceTextureUsage> generatedPngs;
            ImportVmtTextures(sourceVmt, sourceMaterialsRoot, destinationMaterialsAssetPath, out generatedPngs);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            ImportGeneratedPngs(generatedPngs);

            string relativeVmt = GetRelativePath(sourceMaterialsRoot, sourceVmt).Replace('\\', '/');
            string destinationVmtAssetPath = destinationMaterialsAssetPath.TrimEnd('/') + "/" + relativeVmt;
            AssetDatabase.ImportAsset(destinationVmtAssetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            string editableMaterialPath = EnsureEditableMaterialAsset(destinationVmtAssetPath);
            return string.IsNullOrEmpty(editableMaterialPath) ? destinationVmtAssetPath : editableMaterialPath;
        }

        /// <summary>Finds the source .vmt for a PCF material name, searching near the PCF and in the configured resource folders.</summary>
        internal static string ResolveSourceVmt(string materialName, string referencePath)
        {
            string normalized = NormalizeRelative(materialName, ".vmt");
            if (string.IsNullOrEmpty(normalized)) return null;
            List<string> roots = new List<string>();
            if (!string.IsNullOrEmpty(referencePath))
                foreach (string root in CollectMaterialsRoots(referencePath)) AddUnique(roots, root);
            foreach (string root in CollectMaterialsRoots(Application.dataPath)) AddUnique(roots, root);
            return ResolveMdlMaterial(roots, normalized, new List<string>());
        }

        /// <summary>Finds the .vtf that a VMT texture parameter refers to.</summary>
        internal static string ResolveSourceVtf(string vmtPath, string textureName, string referencePath)
        {
            string relative = NormalizeRelative(textureName, ".vtf");
            if (string.IsNullOrEmpty(relative) || string.IsNullOrEmpty(vmtPath)) return null;
            List<string> roots = CollectMaterialsRoots(vmtPath);
            if (!string.IsNullOrEmpty(referencePath))
                foreach (string root in CollectMaterialsRoots(referencePath)) AddUnique(roots, root);
            string materialRoot = FindMaterialsDirectory(vmtPath);
            return ResolveTextureFile(vmtPath, materialRoot, roots, relative);
        }

        /// <summary>Resolves a VMT "include" (patch material) relative to the including VMT.</summary>
        internal static string ResolveIncludedVmt(string vmtPath, string include)
        {
            if (string.IsNullOrWhiteSpace(include) || string.IsNullOrEmpty(vmtPath)) return null;
            return ResolveIncludedSourceVmt(vmtPath, include, CollectMaterialsRoots(vmtPath));
        }

        /// <summary>Creates a regular .mat next to an imported VMT so its settings can be edited and saved in Unity.</summary>
        // Settings that exist only in the Unity shaders (no VMT parameter sets them). A rebuild from the
        // VMTs keeps whatever the user chose for these instead of resetting them.
        private static readonly string[] UnityOnlyColorProperties = { "_CoreGlowColor" };
        private static readonly string[] UnityOnlyFloatProperties = { "_CoreGlowFalloff", "_CoreGlowTextureMask" };

        public static string EnsureEditableMaterialAsset(string vmtAssetPath)
        {
            if (string.IsNullOrEmpty(vmtAssetPath)) return null;
            string normalizedVmtPath = vmtAssetPath.Replace('\\', '/');
            string materialAssetPath = Path.ChangeExtension(normalizedVmtPath, ".mat").Replace('\\', '/');
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(materialAssetPath);
            if (existing != null)
            {
                Material importedMaterial = AssetDatabase.LoadAssetAtPath<Material>(normalizedVmtPath);
                bool sameGeneratedSourceShader = importedMaterial != null && importedMaterial.shader != null &&
                    existing.shader != null && string.Equals(importedMaterial.shader.name, existing.shader.name, StringComparison.Ordinal) &&
                    IsGeneratedSourceShader(existing.shader.name);
                bool changingGeneratedSourceShader = importedMaterial != null && importedMaterial.shader != null &&
                    existing.shader != null && IsGeneratedSourceShader(existing.shader.name) &&
                    IsGeneratedSourceShader(importedMaterial.shader.name);
                // Never overwrite a Source material that already exists: it may hold hand-made edits.
                // Only placeholder materials (Standard, Diffuse, ...) are replaced by the VMT import,
                // unless the user explicitly asks to rebuild materials from their VMTs.
                bool allowSourceResync = SourceSfmImportOptions.ForceMaterialResync &&
                    (sameGeneratedSourceShader || changingGeneratedSourceShader);
                // A material nobody edited since SFM Studio made it is refreshed whenever the VMT import
                // improves (after an update), so old imports pick up fixes without deleting anything.
                bool untouched = importedMaterial != null && importedMaterial.shader != null &&
                    IsUneditedGeneratedMaterial(existing, importedMaterial);
                if (importedMaterial != null && importedMaterial.shader != null &&
                    (ShouldUpgradeMaterial(existing) || allowSourceResync || untouched ||
                     (SourceSfmImportOptions.ForceMaterialResync && SourceStandardMaterials.IsConverted(existing))))
                {
                    Dictionary<string, Color> keptColors = new Dictionary<string, Color>();
                    Dictionary<string, float> keptFloats = new Dictionary<string, float>();
                    for (int k = 0; k < UnityOnlyColorProperties.Length; k++)
                        if (existing.HasProperty(UnityOnlyColorProperties[k])) keptColors[UnityOnlyColorProperties[k]] = existing.GetColor(UnityOnlyColorProperties[k]);
                    for (int k = 0; k < UnityOnlyFloatProperties.Length; k++)
                        if (existing.HasProperty(UnityOnlyFloatProperties[k])) keptFloats[UnityOnlyFloatProperties[k]] = existing.GetFloat(UnityOnlyFloatProperties[k]);
                    EditorUtility.CopySerialized(importedMaterial, existing);
                    foreach (KeyValuePair<string, Color> kept in keptColors)
                        if (existing.HasProperty(kept.Key)) existing.SetColor(kept.Key, kept.Value);
                    foreach (KeyValuePair<string, float> kept in keptFloats)
                        if (existing.HasProperty(kept.Key)) existing.SetFloat(kept.Key, kept.Value);
                    existing.name = Path.GetFileNameWithoutExtension(normalizedVmtPath);
                    StampGenerated(existing);
                    EditorUtility.SetDirty(existing);
                }
                else FillMissingTextures(existing, importedMaterial);
                return materialAssetPath;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string materialFilePath = Path.Combine(projectRoot, materialAssetPath.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(materialFilePath))
            {
                AssetDatabase.ImportAsset(materialAssetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                existing = AssetDatabase.LoadAssetAtPath<Material>(materialAssetPath);
                if (existing != null) return materialAssetPath;
                Debug.LogWarning("Could not create an editable Source material because another asset already uses " + materialAssetPath + ".");
                return null;
            }

            Material imported = AssetDatabase.LoadAssetAtPath<Material>(normalizedVmtPath);
            if (imported == null)
            {
                Debug.LogWarning("Could not create an editable Unity material for " + normalizedVmtPath + ": its VMT importer did not produce a material.");
                return null;
            }

            Material editable = new Material(imported) { name = Path.GetFileNameWithoutExtension(normalizedVmtPath) };
            StampGenerated(editable);
            AssetDatabase.CreateAsset(editable, materialAssetPath);
            SourceStandardMaterials.OnMaterialCreated(materialAssetPath);
            return materialAssetPath;
        }

        private const string GeneratedTag = "SfmStudioGenerated";

        /// <summary>
        /// Marks an editable material with a fingerprint of what SFM Studio generated. If the fingerprint still
        /// matches later, nobody edited it, and a re-import / update may safely refresh it.
        /// </summary>
        internal static void StampGenerated(Material material)
        {
            if (material == null) return;
            material.SetOverrideTag(GeneratedTag, "");
            material.SetOverrideTag(GeneratedTag, Fingerprint(material));
        }

        /// <summary>
        /// True when an existing editable material can be replaced without losing anything the user did:
        /// it still matches its generated fingerprint, or (older imports, made before fingerprints) it is a
        /// blank fallback - no textures but a reflection cube - while the VMT now imports with a different shader.
        /// </summary>
        internal static bool IsUneditedGeneratedMaterial(Material existing, Material imported)
        {
            if (existing == null || existing.shader == null) return false;
            string stamp = existing.GetTag(GeneratedTag, false, "");
            if (!string.IsNullOrEmpty(stamp))
            {
                existing.SetOverrideTag(GeneratedTag, "");
                // Unity adds or drops the keyword of a [Toggle] property on its own when a material is saved and loaded;
                // that is not an edit, so the fingerprint may match with or without it.
                List<string> without = new List<string>(existing.shaderKeywords);
                without.Remove(ToggleKeyword);
                List<string> with = new List<string>(without) { ToggleKeyword };
                bool same = string.Equals(stamp, Fingerprint(existing, without.ToArray()), StringComparison.Ordinal) ||
                            string.Equals(stamp, Fingerprint(existing, with.ToArray()), StringComparison.Ordinal);
                HashSet<string> newer;
                if (!NewerProperties.TryGetValue(existing.shader.name, out newer) || !AtDefaults(existing, newer)) newer = null;
                // (Textures that SFM Studio itself filled in later are not edits either: see FillMissingTextures.)
                for (int pass = 1; pass < 4 && !same; pass++)
                {
                    HashSet<string> skip = (pass & 1) != 0 ? newer : null;
                    same = string.Equals(stamp, Fingerprint(existing, without.ToArray(), skip, (pass & 2) != 0), StringComparison.Ordinal) ||
                           string.Equals(stamp, Fingerprint(existing, with.ToArray(), skip, (pass & 2) != 0), StringComparison.Ordinal);
                }
                existing.SetOverrideTag(GeneratedTag, stamp);
                return same;
            }
            if (imported == null || imported.shader == null || imported.shader == existing.shader) return false;
            if (!IsGeneratedSourceShader(existing.shader.name)) return false;
            // (A map's cubemap patch still fills the reflection cube: that one is generated too, not an edit.)
            foreach (string property in existing.GetTexturePropertyNames())
            {
                Texture texture = existing.GetTexture(property);
                if (!SourceMissing.IsMissing(texture) && texture.dimension != UnityEngine.Rendering.TextureDimension.Cube) return false;
            }
            return true;
        }

        private const string ToggleKeyword = "_EMISSIVEBLENDSOURCEFLOW_ON";

        private static readonly string[] MotionProperties =
            { "_MasksFollowBase", "_ProxyOn", "_ProxyPeriod", "_ProxySpeed", "_ProxyTex", "_ProxyUseA", "_ProxyUseB", "_ProxyUseC" };

        /// <summary>
        /// Settings the shaders got after materials were already being stamped. An older stamp does not know them, so they
        /// must not make an untouched material look edited - or updates would never reach it. Add new shader properties here.
        /// </summary>
        private static readonly Dictionary<string, HashSet<string>> NewerProperties = new Dictionary<string, HashSet<string>>
        {
            { "Source/SourceGeneric", new HashSet<string>(MotionProperties) { "_SelfIllumFresnel" } },
            { "Source/SourceRefract", new HashSet<string>(MotionProperties) },
            { "Source/UnlitGeneric", new HashSet<string>(MotionProperties) { "_BaseScrollVector", "_DecalBlend", "_DetailAnimation", "_DetailBlendFactor",
                "_DetailBlendMode", "_DetailScale", "_DetailScrollVector", "_DetailTex", "_DetailTexIsLinear", "_DetailTexRotation", "_EnvCube", "_EnvMapEnabled",
                "_EnvMapTint", "_HasEnvCube", "_HasTexture2", "_SourceSelfIllum", "_SourceTextureRotation", "_Texture2", "_Texture2Animation",
                "_Texture2Rotation", "_Texture2ScrollVector", "_ZTest" } }
        };

        private static bool AtDefaults(Material material, HashSet<string> names)
        {
            Shader shader = material.shader;
            foreach (string name in names)
            {
                int index = shader.FindPropertyIndex(name);
                if (index < 0) continue;
                switch (shader.GetPropertyType(index))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Texture: if (material.GetTexture(name) != null) return false; break;
                    case UnityEngine.Rendering.ShaderPropertyType.Color:
                    case UnityEngine.Rendering.ShaderPropertyType.Vector: if ((material.GetVector(name) - shader.GetPropertyDefaultVectorValue(index)).sqrMagnitude > 1e-6f) return false; break;
                    default: if (Mathf.Abs(material.GetFloat(name) - shader.GetPropertyDefaultFloatValue(index)) > 1e-4f) return false; break;
                }
            }
            return true;
        }

        private static string Fingerprint(Material material)
        {
            return Fingerprint(material, material.shaderKeywords);
        }

        private static string Fingerprint(Material material, string[] keywords, HashSet<string> skip = null, bool ignoreFilled = false)
        {
            System.Text.StringBuilder text = new System.Text.StringBuilder();
            text.Append(material.shader != null ? material.shader.name : "").Append('|').Append(material.renderQueue).Append('|');
            Array.Sort(keywords, StringComparer.Ordinal);
            text.Append(string.Join(",", keywords)).Append('|');
            Shader shader = material.shader;
            int count = shader != null ? shader.GetPropertyCount() : 0;
            for (int i = 0; i < count; i++)
            {
                string name = shader.GetPropertyName(i);
                if (skip != null && skip.Contains(name)) continue;
                text.Append(name).Append('=');
                switch (shader.GetPropertyType(i))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Color:
                        Color c = material.GetColor(name);
                        text.Append(Round(c.r)).Append(',').Append(Round(c.g)).Append(',').Append(Round(c.b)).Append(',').Append(Round(c.a));
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Vector:
                        Vector4 v = material.GetVector(name);
                        text.Append(Round(v.x)).Append(',').Append(Round(v.y)).Append(',').Append(Round(v.z)).Append(',').Append(Round(v.w));
                        break;
                    case UnityEngine.Rendering.ShaderPropertyType.Texture:
                        Texture t = material.GetTexture(name);
                        // a texture whose "_Has..." switch is off was filled in after the stamp was made
                        if (ignoreFilled && material.HasProperty("_Has" + name.Substring(1)) && material.GetFloat("_Has" + name.Substring(1)) < 0.5f) t = null;
                        // ...and one that was a raw VTF then has been swapped for its converted copy (IsConvertedCopy)
                        if (ignoreFilled && t != null)
                        {
                            string converted = AssetDatabase.GetAssetPath(t);
                            Texture raw = converted.EndsWith(".png", StringComparison.OrdinalIgnoreCase)
                                ? AssetDatabase.LoadAssetAtPath<Texture>(Path.ChangeExtension(converted, ".vtf")) : null;
                            if (raw != null) t = raw;
                        }
                        string guid; long local;
                        text.Append(t != null && AssetDatabase.TryGetGUIDAndLocalFileIdentifier(t, out guid, out local) ? guid + ":" + local : (t != null ? t.name : ""));
                        Vector2 o = material.GetTextureOffset(name), sc = material.GetTextureScale(name);
                        text.Append('@').Append(Round(o.x)).Append(',').Append(Round(o.y)).Append(',').Append(Round(sc.x)).Append(',').Append(Round(sc.y));
                        break;
                    default:
                        text.Append(Round(material.GetFloat(name)));
                        break;
                }
                text.Append(';');
            }
            using (System.Security.Cryptography.SHA1 sha = System.Security.Cryptography.SHA1.Create())
            {
                byte[] hash = sha.ComputeHash(System.Text.Encoding.UTF8.GetBytes(text.ToString()));
                return BitConverter.ToString(hash, 0, 10).Replace("-", "");
            }
        }

        private static string Round(float value)
        {
            return value.ToString("0.####", System.Globalization.CultureInfo.InvariantCulture);
        }

        /// <summary>Creates a standalone editable .mat from an imported MDL material without replacing existing edits.</summary>
        /// <summary>
        /// Repairs an editable material whose textures did not resolve when it was made (it showed white): only
        /// EMPTY texture slots are filled from the VMT import, so hand-made edits are never overwritten.
        /// </summary>
        /// <summary>The raw VTF of a normal map / mask that now also exists as a properly converted texture next to it.</summary>
        private static bool IsConvertedCopy(Texture current, Texture converted)
        {
            string from = AssetDatabase.GetAssetPath(current), to = AssetDatabase.GetAssetPath(converted);
            return from.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase) && !to.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase) &&
                   string.Equals(Path.ChangeExtension(from, null), Path.ChangeExtension(to, null), StringComparison.OrdinalIgnoreCase);
        }

        private static void FillMissingTextures(Material existing, Material imported)
        {
            if (existing == null || imported == null || existing.shader != imported.shader) return;
            bool changed = false;
            foreach (string property in imported.GetTexturePropertyNames())
            {
                if (!existing.HasProperty(property)) continue;
                Texture texture = imported.GetTexture(property);
                if (texture == null || texture == existing.GetTexture(property)) continue;
                if (!SourceMissing.IsMissing(existing.GetTexture(property)) && !IsConvertedCopy(existing.GetTexture(property), texture)) continue;
                existing.SetTexture(property, texture);
                string flag = "_Has" + property.Substring(1); // _PhongMaskTex -> _HasPhongMaskTex
                if (existing.HasProperty(flag) && imported.HasProperty(flag)) existing.SetFloat(flag, Mathf.Max(1f, imported.GetFloat(flag)));
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(existing);
        }

        public static string EnsureEditableMaterialAsset(Material sourceMaterial, string materialAssetPath)
        {
            if (sourceMaterial == null || string.IsNullOrEmpty(materialAssetPath))
                return null;

            string normalizedPath = materialAssetPath.Replace('\\', '/');
            if (!normalizedPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                !normalizedPath.EndsWith(".mat", StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("Could not create an editable Source material at an invalid Unity asset path: " + normalizedPath);
                return null;
            }

            Material existing = AssetDatabase.LoadAssetAtPath<Material>(normalizedPath);
            if (existing != null)
                return normalizedPath;

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string absolutePath = Path.GetFullPath(Path.Combine(projectRoot, normalizedPath.Replace('/', Path.DirectorySeparatorChar)));
            string projectPrefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!absolutePath.StartsWith(projectPrefix, StringComparison.OrdinalIgnoreCase))
            {
                Debug.LogWarning("Could not create an editable Source material outside the Unity project: " + normalizedPath);
                return null;
            }

            EnsureAssetFolderExists(Path.GetDirectoryName(normalizedPath).Replace('\\', '/'));
            if (File.Exists(absolutePath))
            {
                AssetDatabase.ImportAsset(normalizedPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                existing = AssetDatabase.LoadAssetAtPath<Material>(normalizedPath);
                if (existing != null)
                    return normalizedPath;
                Debug.LogWarning("Could not create an editable Source material because another asset already uses " + normalizedPath + ".");
                return null;
            }

            Material editable = new Material(sourceMaterial)
            {
                name = Path.GetFileNameWithoutExtension(normalizedPath)
            };
            AssetDatabase.CreateAsset(editable, normalizedPath);
            SourceStandardMaterials.OnMaterialCreated(normalizedPath);
            return normalizedPath;
        }

        private static void EnsureAssetFolderExists(string assetDirectory)
        {
            if (string.IsNullOrEmpty(assetDirectory) || !assetDirectory.StartsWith("Assets", StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The editable material folder must be inside Assets.");

            string current = "Assets";
            string[] folders = assetDirectory.Split('/');
            for (int i = 1; i < folders.Length; i++)
            {
                if (string.IsNullOrEmpty(folders[i]))
                    continue;
                string next = current + "/" + folders[i];
                if (!AssetDatabase.IsValidFolder(next))
                    AssetDatabase.CreateFolder(current, folders[i]);
                current = next;
            }
        }

        internal static bool ShouldUpgradeMaterial(Material material)
        {
            if (material == null || material.shader == null) return true;
            if (SourceStandardMaterials.IsConverted(material)) return false; // made Standard on purpose
            if (SourceMissing.IsMarked(material)) return true;   // made while its VMT was missing
            string shaderName = material.shader.name;
            return string.Equals(shaderName, "Standard", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(shaderName, "Universal Render Pipeline/Lit", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(shaderName, "HDRP/Lit", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(shaderName, "Diffuse", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(shaderName, "Legacy Shaders/Diffuse", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(shaderName, "Sprites/Default", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(shaderName, "Source/Source Material", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool IsGeneratedSourceShader(string shaderName)
        {
            return string.Equals(shaderName, "Source/SourceGeneric", StringComparison.Ordinal) ||
                   string.Equals(shaderName, "Source/SourceRefract", StringComparison.Ordinal) ||
                   string.Equals(shaderName, "Source/Water", StringComparison.Ordinal) ||
                   string.Equals(shaderName, "Source/UnlitGeneric", StringComparison.Ordinal) ||
                   string.Equals(shaderName, "Source/Skybox6Sided", StringComparison.Ordinal) ||
                   string.Equals(shaderName, "Source/EyeRefract", StringComparison.Ordinal);
        }

        public static void ConfigurePng(string assetPath, SourceTextureUsage usage)
        {
            TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) return;
            if (usage == SourceTextureUsage.Cubemap)
            {
                bool isExr = assetPath.EndsWith(".exr", StringComparison.OrdinalIgnoreCase);
                if (importer.textureShape == TextureImporterShape.TextureCube &&
                    importer.generateCubemap == TextureImporterGenerateCubemap.AutoCubemap &&
                    importer.mipmapEnabled && importer.sRGBTexture == !isExr) return;
                importer.textureType = TextureImporterType.Default;
                importer.textureShape = TextureImporterShape.TextureCube;
                importer.generateCubemap = TextureImporterGenerateCubemap.AutoCubemap;
                importer.sRGBTexture = !isExr;
                importer.mipmapEnabled = true;
                importer.filterMode = FilterMode.Trilinear;
                importer.wrapMode = TextureWrapMode.Clamp;
                if (isExr) importer.textureCompression = TextureImporterCompression.CompressedHQ;
                importer.SaveAndReimport();
                return;
            }
            if (ApplyTextureSettings(importer, assetPath, usage)) importer.SaveAndReimport();
        }

        /// <summary>Sets a converted texture up as normal map / data / colour. Returns false when it already was.</summary>
        internal static bool ApplyTextureSettings(TextureImporter importer, string assetPath, SourceTextureUsage usage)
        {
            TextureImporterType textureType = usage == SourceTextureUsage.Normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            bool srgb = usage == SourceTextureUsage.Color;
            const int terrainAnisotropicLevel = 8;
            string absoluteSidecar = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath.Replace('\\', '/') + ".atlas.json"));
            bool animatedAtlas = File.Exists(absoluteSidecar);
            bool mipmapsEnabled = !animatedAtlas;
            if (importer.textureType == textureType && importer.sRGBTexture == srgb && importer.mipmapEnabled == mipmapsEnabled &&
                importer.filterMode == FilterMode.Trilinear && importer.anisoLevel == terrainAnisotropicLevel) return false;
            importer.textureType = textureType;
            importer.sRGBTexture = srgb;
            importer.mipmapEnabled = mipmapsEnabled;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = terrainAnisotropicLevel;
            return true;
        }

        private static readonly string[] TextureExtensions = { ".vtf", ".vmt", ".tga", ".psd", ".png", ".jpg", ".bmp" };

        /// <summary>
        /// Source ignores the file ending written behind a texture name: "tv/snow.vmt" and "tv/snow.vtf" both mean the
        /// texture tv/snow. Only real endings are cut, so names with dots in them stay whole.
        /// </summary>
        internal static string StripTextureExtension(string name)
        {
            if (!string.IsNullOrEmpty(name))
                foreach (string extension in TextureExtensions)
                    if (name.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) return name.Substring(0, name.Length - extension.Length);
            return name;
        }

        public static string FindMaterialsDirectory(string filePath)
        {
            DirectoryInfo directory = new DirectoryInfo(Path.GetDirectoryName(filePath));
            while (directory != null)
            {
                if (string.Equals(directory.Name, "materials", StringComparison.OrdinalIgnoreCase)) return directory.FullName;
                directory = directory.Parent;
            }
            return null;
        }

        public static string GetRelativePath(string root, string fullPath)
        {
            string prefix = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string absolute = Path.GetFullPath(fullPath);
            if (!absolute.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                if (string.Equals(Path.GetFullPath(root), absolute, StringComparison.OrdinalIgnoreCase)) return Path.GetFileName(absolute);
                throw new InvalidDataException("The Source file is outside its materials directory.");
            }
            return absolute.Substring(prefix.Length);
        }

        public static void CopyIntoProject(string source, string projectRoot, string assetPath)
        {
            string destination = Path.GetFullPath(Path.Combine(projectRoot, assetPath.Replace('/', Path.DirectorySeparatorChar)));
            string rootPrefix = projectRoot.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            if (!destination.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The import destination must stay inside the Unity project.");
            string fullSource = Path.GetFullPath(source);
            if (string.Equals(fullSource, destination, StringComparison.OrdinalIgnoreCase)) return;
            Directory.CreateDirectory(Path.GetDirectoryName(destination));
            File.Copy(fullSource, destination, true);
        }

        private static void AddVmtTree(string sourceVmtPath, string sourceRoot, List<string> materialRoots,
            string destinationMaterialsAssetPath, string projectRoot,
            Dictionary<string, SourceTextureUsage> imported,
            HashSet<string> importedVmtPaths,
            HashSet<string> visited)
        {
            string fullSourceVmt = Path.GetFullPath(sourceVmtPath);
            string visitKey = fullSourceVmt.ToLowerInvariant();
            if (!visited.Add(visitKey))
                return;

            SourceVmtData material = SourceVmtData.Parse(File.ReadAllText(fullSourceVmt));

            string actualRoot = FindMaterialsDirectory(fullSourceVmt);
            if (string.IsNullOrEmpty(actualRoot))
                actualRoot = sourceRoot;
            if (string.IsNullOrEmpty(actualRoot))
                actualRoot = Path.GetDirectoryName(fullSourceVmt);

            string relativeVmt = GetRelativePath(actualRoot, fullSourceVmt).Replace('\\', '/');
            string destinationVmt = destinationMaterialsAssetPath.TrimEnd('/') + "/" + relativeVmt;
            CopyIntoProject(fullSourceVmt, projectRoot, destinationVmt);
            importedVmtPaths.Add(destinationVmt);

            foreach (KeyValuePair<string, string> pair in material.AllValues)
            {
                string key = pair.Key;
                string value = pair.Value;
                if (!LooksLikeTextureParameter(key, value))
                    continue;

                string relative = NormalizeRelative(value, ".vtf");
                if (string.IsNullOrEmpty(relative))
                    continue;

                if (string.Equals(key, "$envmap", StringComparison.OrdinalIgnoreCase))
                {
                    ImportEnvmapCube(fullSourceVmt, actualRoot, materialRoots, value, destinationMaterialsAssetPath,
                        projectRoot, imported);
                    continue;
                }

                string sourceVtf = ResolveTextureFile(fullSourceVmt, actualRoot, materialRoots, relative);
                if (string.IsNullOrEmpty(sourceVtf))
                    continue;

                string destinationAsset = destinationMaterialsAssetPath.TrimEnd('/') + "/" + relative + ".png";
                SourceTextureUsage usage = GuessTextureUsage(key);
                // Source reads a mod2x ($detailblendmode 0) detail texture without sRGB conversion, so
                // 50% grey stays neutral; every other detail mode reads it as sRGB colour.
                if (string.Equals(key, "$detail", StringComparison.OrdinalIgnoreCase) &&
                    Mathf.RoundToInt(ParseLooseFloat(material.Get("$detailblendmode"), 0f)) == 0)
                    usage = SourceTextureUsage.Data;

                try
                {
                    // Source stores the phong / envmap mask in the alpha channel of the normal map.
                    string maskAsset = null;
                    if (usage == SourceTextureUsage.Normal && SourceSfmImportOptions.AccurateShading &&
                        (IsOn(material.Get("$phong")) || IsOn(material.Get("$normalmapalphaenvmapmask"))))
                        maskAsset = destinationMaterialsAssetPath.TrimEnd('/') + "/" + relative + "_phongmask.png";
                    string maskAbsolute = maskAsset == null ? null
                        : Path.Combine(projectRoot, maskAsset.Replace('/', Path.DirectorySeparatorChar));

                    // The VMT parameter decides what a texture is. The VTF "normal map" flag is only a
                    // mip-generation hint and is often set on ordinary colour textures, which Source
                    // still draws as colour; trusting it turned base textures into normal maps.
                    ConvertVtfToPng(sourceVtf,
                        Path.Combine(projectRoot, destinationAsset.Replace('/', Path.DirectorySeparatorChar)), maskAbsolute);
                    if (maskAbsolute != null && File.Exists(maskAbsolute))
                        imported[maskAsset] = SourceTextureUsage.Data;

                    SourceTextureUsage previous;
                    if (!imported.TryGetValue(destinationAsset, out previous) ||
                        usage == SourceTextureUsage.Normal || usage == SourceTextureUsage.Data)
                        imported[destinationAsset] = usage;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Could not convert " + sourceVtf + " referenced by " + fullSourceVmt + ": " + exception.Message);
                }
            }

            string include = material.Get("$include");
            if (string.IsNullOrEmpty(include))
                include = material.Get("include");
            if (!string.IsNullOrEmpty(include))
            {
                string parent = ResolveIncludedSourceVmt(fullSourceVmt, include, materialRoots);
                if (!string.IsNullOrEmpty(parent))
                {
                    string parentRoot = FindMaterialsDirectory(parent);
                    if (string.IsNullOrEmpty(parentRoot)) parentRoot = actualRoot;
                    AddVmtTree(parent, parentRoot, materialRoots, destinationMaterialsAssetPath, projectRoot,
                        imported, importedVmtPaths, visited);
                }
                else
                    Debug.LogWarning("Source VMT include not found: " + include + " (from " + fullSourceVmt + ")");
            }
        }

        /// <summary>
        /// Converts a VMT's named $envmap cubemap VTF into a six-face strip (+X -X +Y -Y +Z -Z, in Source
        /// world space) that Unity imports as a Cubemap: EXR for HDR cubemaps, PNG otherwise.
        /// </summary>
        internal static void ImportEnvmapCube(string fullSourceVmt, string actualRoot, List<string> materialRoots, string value,
            string destinationMaterialsAssetPath, string projectRoot, Dictionary<string, SourceTextureUsage> imported)
        {
            string cubeName = SourceVmtImporter.SourceEnvCubeName(value);
            if (string.IsNullOrEmpty(cubeName)) return;
            string relative = NormalizeRelative(value, ".vtf");
            string writtenExr = destinationMaterialsAssetPath.TrimEnd('/') + "/" + cubeName + "_cube.exr";
            string writtenPng = destinationMaterialsAssetPath.TrimEnd('/') + "/" + cubeName + "_cube.png";
            if (imported.ContainsKey(writtenExr) || imported.ContainsKey(writtenPng)) return; // already converted this import
            // SFM renders in HDR, so like Source try "name.hdr.vtf" first, then the name as written,
            // then "name.vtf". (env_cubemap resolves to editor/cubemap, found in platform/.)
            List<string> candidates = new List<string>();
            candidates.Add(cubeName + ".hdr");
            if (!candidates.Contains(relative)) candidates.Add(relative);
            if (!candidates.Contains(cubeName)) candidates.Add(cubeName);
            string sourceVtf = null;
            for (int c = 0; c < candidates.Count && string.IsNullOrEmpty(sourceVtf); c++)
                sourceVtf = ResolveTextureFile(fullSourceVmt, actualRoot, materialRoots, candidates[c]);
            if (string.IsNullOrEmpty(sourceVtf))
            {
                Debug.LogWarning("Source envmap cubemap not found: " + value + " (from " + fullSourceVmt + "). The scene reflection probe is used instead.");
                return;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(sourceVtf);
                SourceVtfImage[] faces = SourceVtfImage.ReadCubeFaces(bytes);
                if (faces == null) return;
                int size = faces[0].Width;
                for (int i = 0; i < 6; i++)
                    if (faces[i].Width != size || faces[i].Height != size) return;

                bool hdr = faces[0].HdrPixels != null;
                string destinationAsset = destinationMaterialsAssetPath.TrimEnd('/') + "/" + cubeName + "_cube" + (hdr ? ".exr" : ".png");
                string destinationAbsolute = Path.Combine(projectRoot, destinationAsset.Replace('/', Path.DirectorySeparatorChar));
                Texture2D strip = new Texture2D(size * 6, size, hdr ? TextureFormat.RGBAHalf : TextureFormat.RGBA32, false, true);
                try
                {
                    for (int i = 0; i < 6; i++)
                    {
                        if (hdr) strip.SetPixels(i * size, 0, size, size, faces[i].HdrPixels);
                        else
                        {
                            Color32[] pixels = faces[i].Pixels;
                            Color[] converted = new Color[pixels.Length];
                            for (int p = 0; p < pixels.Length; p++) converted[p] = pixels[p];
                            strip.SetPixels(i * size, 0, size, size, converted);
                        }
                    }
                    strip.Apply(false, false);
                    byte[] encoded = hdr ? strip.EncodeToEXR(Texture2D.EXRFlags.OutputAsFloat) : strip.EncodeToPNG();
                    string directory = Path.GetDirectoryName(destinationAbsolute);
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    File.WriteAllBytes(destinationAbsolute, encoded);
                    imported[destinationAsset] = SourceTextureUsage.Cubemap;
                    // An earlier import may have written the other format; the texture lookup would
                    // prefer a stale .png over the new .exr, so remove it.
                    string staleAsset = destinationMaterialsAssetPath.TrimEnd('/') + "/" + cubeName + "_cube" + (hdr ? ".png" : ".exr");
                    if (File.Exists(Path.Combine(projectRoot, staleAsset.Replace('/', Path.DirectorySeparatorChar))))
                    {
                        AssetDatabase.DeleteAsset(staleAsset);
                        imported.Remove(staleAsset);
                    }
                }
                finally
                {
                    UnityEngine.Object.DestroyImmediate(strip);
                }
            }
            catch (Exception exception)
            {
                Debug.LogWarning("Could not convert envmap cubemap " + sourceVtf + ": " + exception.Message);
            }
        }

        private static float ParseLooseFloat(string text, float fallback)
        {
            float result;
            return !string.IsNullOrWhiteSpace(text) && float.TryParse(text.Trim().Trim('"'),
                System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out result)
                ? result : fallback;
        }

        private static bool IsOn(string value)
        {
            return value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase);
        }

        internal static bool LooksLikeTextureParameter(string key, string value)
        {
            if (string.IsNullOrWhiteSpace(key) || string.IsNullOrWhiteSpace(value))
                return false;
            if (string.Equals(key, "$include", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(key, "include", StringComparison.OrdinalIgnoreCase))
                return false;
            if (value.StartsWith("$", StringComparison.Ordinal))
                return false;

            string k = key.ToLowerInvariant();
            string v = value.ToLowerInvariant();

            if (v.EndsWith(".vtf", StringComparison.Ordinal))
                return true;

            string[] words =
            {
                "texture", "tex", "map", "mask", "iris", "cornea", "lightwarp",
                "envmap", "normal", "bump", "detail", "emissive", "phongwarp",
                "spectexture", "rimmask", "wrinkle"
            };
            for (int i = 0; i < words.Length; i++)
                if (k.Contains(words[i]))
                    return true;

            return false;
        }

        internal static SourceTextureUsage GuessTextureUsage(string key)
        {
            string k = (key ?? "").ToLowerInvariant();
            if (k.Contains("bump") || k.Contains("normal"))
                return SourceTextureUsage.Normal;

            // Source's emissive scroll blend samples the flow map as vector data (linear),
            // while the emissive and base-mask textures are sampled in sRGB.
            if (k.Contains("emissiveblendflowtexture"))
                return SourceTextureUsage.Data;

            if (k.Contains("ao") || k.Contains("ambient") || k.Contains("occl") ||
                k.Contains("mask") || k.Contains("cornea") || k.Contains("phong") ||
                k.Contains("dudv") || k.Contains("wrinkle") || k.Contains("blendmod") ||
                k.Contains("lightwarp"))
                return SourceTextureUsage.Data;

            return SourceTextureUsage.Color;
        }

        private static string ResolveIncludedSourceVmt(string sourceVmtPath, string include, List<string> materialRoots)
        {
            string normalized = include.Trim().Trim('"').Replace('\\', '/');
            while (normalized.StartsWith("/", StringComparison.Ordinal))
                normalized = normalized.Substring(1);
            if (normalized.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(0, normalized.Length - 4);
            // vbsp writes cubemap patches as "include" "materials/foo/bar.vmt": game-root relative, while
            // every root searched here already is a materials folder.
            if (normalized.StartsWith("materials/", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring("materials/".Length);

            List<string> roots = new List<string>();
            string currentRoot = FindMaterialsDirectory(sourceVmtPath);
            AddUnique(roots, currentRoot);
            AddUnique(roots, Path.GetDirectoryName(sourceVmtPath));
            for (int i = 0; i < materialRoots.Count; i++)
                AddUnique(roots, materialRoots[i]);

            for (int i = 0; i < roots.Count; i++)
            {
                string found = ResolveRelativeFile(roots[i], normalized + ".vmt");
                if (!string.IsNullOrEmpty(found))
                    return found;
            }

            return null;
        }

        private static List<string> CollectMaterialsRoots(string sourcePath)
        {
            List<string> roots = new List<string>();
            string underMaterials = FindMaterialsDirectory(sourcePath);
            AddUnique(roots, underMaterials);

            DirectoryInfo current = new DirectoryInfo(Path.GetDirectoryName(sourcePath));
            for (int depth = 0; current != null && depth < 8; depth++, current = current.Parent)
            {
                if (string.Equals(current.Name, "materials", StringComparison.OrdinalIgnoreCase))
                    AddUnique(roots, current.FullName);
                else
                {
                    string child = Path.Combine(current.FullName, "materials");
                    if (Directory.Exists(child)) AddUnique(roots, child);
                }
            }

            List<string> configured = SourceResourceFolders.GetFolders();
            for (int i = 0; i < configured.Count; i++)
            {
                string root = ResolveConfiguredMaterialsRoot(configured[i]);
                AddUnique(roots, root);
                bool hasDirectMaterials = string.Equals(Path.GetFileName(Path.GetFullPath(configured[i]).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "materials", StringComparison.OrdinalIgnoreCase) ||
                    Directory.Exists(Path.Combine(configured[i], "materials"));
                if (!hasDirectMaterials) AddNestedMaterialsRoots(configured[i], roots);
            }
            foreach (string root in GetSourceGameMaterialRoots(sourcePath)) AddUnique(roots, root);
            AddUnique(roots, Path.Combine(Application.dataPath, "materials"));
            AddUnique(roots, Path.Combine(Application.dataPath, "Materials"));
            return roots;
        }

        private static readonly Dictionary<string, List<string>> gameMaterialRootCache = new Dictionary<string, List<string>>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// When a file lives inside a Source game install (e.g. SFM's game/usermod), returns the materials folders of
        /// every mod that game searches, in gameinfo.txt SearchPaths order (tf, hl2, workshop, ...), followed by any
        /// other mod folders next to it (CS2, Black Mesa, ...). This is how SFM itself finds particle materials.
        /// </summary>
        private static List<string> GetSourceGameMaterialRoots(string sourcePath)
        {
            List<string> result = new List<string>();
            if (string.IsNullOrEmpty(sourcePath)) return result;
            string modDir = null;
            try
            {
                DirectoryInfo current = File.Exists(sourcePath) ? new FileInfo(sourcePath).Directory : new DirectoryInfo(sourcePath);
                for (int depth = 0; current != null && depth < 10; depth++, current = current.Parent)
                {
                    if (File.Exists(Path.Combine(current.FullName, "gameinfo.txt"))) { modDir = current.FullName; break; }
                }
            }
            catch { return result; }
            if (modDir == null) return result;

            List<string> cached;
            if (gameMaterialRootCache.TryGetValue(modDir, out cached)) return cached;

            string gameRoot = Path.GetDirectoryName(modDir);
            List<string> mods = new List<string> { modDir };
            try
            {
                foreach (string rawLine in File.ReadAllLines(Path.Combine(modDir, "gameinfo.txt")))
                {
                    string line = rawLine.Trim();
                    int comment = line.IndexOf("//", StringComparison.Ordinal);
                    if (comment >= 0) line = line.Substring(0, comment).Trim();
                    string[] parts = line.Split(new[] { '"' }, StringSplitOptions.RemoveEmptyEntries)
                        .Select(p => p.Trim()).Where(p => p.Length > 0).ToArray();
                    if (parts.Length < 2 || parts[0].IndexOf("game", StringComparison.OrdinalIgnoreCase) < 0) continue;
                    string value = parts[1];
                    string baseDir = gameRoot;
                    if (value.StartsWith("|gameinfo_path|", StringComparison.OrdinalIgnoreCase)) { baseDir = modDir; value = value.Substring("|gameinfo_path|".Length); }
                    else if (value.StartsWith("|all_source_engine_paths|", StringComparison.OrdinalIgnoreCase)) value = value.Substring("|all_source_engine_paths|".Length);
                    if (value.EndsWith(".vpk", StringComparison.OrdinalIgnoreCase)) continue;
                    try { mods.Add(Path.GetFullPath(Path.Combine(baseDir, value.Length == 0 ? "." : value))); } catch { }
                }
            }
            catch { }
            try
            {
                List<string> others = Directory.GetDirectories(gameRoot).ToList();
                others.Sort(StringComparer.OrdinalIgnoreCase);
                mods.AddRange(others);
            }
            catch { }

            foreach (string mod in mods)
            {
                string materials = Path.Combine(mod, "materials");
                if (Directory.Exists(materials)) AddUnique(result, materials);
            }
            gameMaterialRootCache[modDir] = result;
            return result;
        }

        private static string ResolveConfiguredMaterialsRoot(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return null;
            string full = Path.GetFullPath(folder);
            if (string.Equals(Path.GetFileName(full.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)), "materials", StringComparison.OrdinalIgnoreCase))
                return full;
            string child = Path.Combine(full, "materials");
            return Directory.Exists(child) ? child : full;
        }

        private static void AddNestedMaterialsRoots(string folder, List<string> roots)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return;
            Queue<DirectoryInfo> pending = new Queue<DirectoryInfo>();
            pending.Enqueue(new DirectoryInfo(folder));
            while (pending.Count > 0)
            {
                DirectoryInfo current = pending.Dequeue();
                if (string.Equals(current.Name, "materials", StringComparison.OrdinalIgnoreCase))
                {
                    AddUnique(roots, current.FullName);
                    continue;
                }
                if (current.FullName.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length -
                    folder.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Length >= 5)
                    continue;
                try
                {
                    DirectoryInfo[] children = current.GetDirectories();
                    for (int i = 0; i < children.Length; i++) pending.Enqueue(children[i]);
                }
                catch { }
            }
        }

        private static void AddUnique(List<string> list, string path)
        {
            if (string.IsNullOrWhiteSpace(path) || !Directory.Exists(path)) return;
            string full = Path.GetFullPath(path);
            for (int i = 0; i < list.Count; i++)
                if (string.Equals(Path.GetFullPath(list[i]), full, StringComparison.OrdinalIgnoreCase)) return;
            list.Add(full);
        }

        private static string ResolveMdlMaterial(List<string> roots, string materialName, List<string> textureDirectories)
        {
            // Source's order: each $cdmaterials folder of the model in turn ("" = the materials root),
            // and for each folder every search path. So "metal" in a model whose folders are
            // "models/x/" then "" is models/x/metal.vmt whenever that exists anywhere, and only
            // otherwise the root metal.vmt. Extra guesses come after the real Source lookups.
            List<string> relativeCandidates = new List<string>();
            for (int i = 0; i < textureDirectories.Count; i++)
            {
                string directory = (textureDirectories[i] ?? string.Empty).Trim().Trim('"').Replace('\\', '/').Trim('/');
                AddRelativeCandidate(relativeCandidates, directory.Length == 0 ? materialName : directory + "/" + materialName);
            }
            AddRelativeCandidate(relativeCandidates, materialName);
            for (int i = 0; i < textureDirectories.Count; i++)
            {
                string directory = (textureDirectories[i] ?? string.Empty).Trim().Trim('"').Replace('\\', '/').Trim('/');
                if (directory.Length > 0)
                    AddRelativeCandidate(relativeCandidates, directory + "/" + Path.GetFileName(materialName));
            }
            for (int candidateIndex = 0; candidateIndex < relativeCandidates.Count; candidateIndex++)
            for (int rootIndex = 0; rootIndex < roots.Count; rootIndex++)
            {
                string resolved = ResolveRelativeFile(roots[rootIndex], relativeCandidates[candidateIndex] + ".vmt");
                if (!string.IsNullOrEmpty(resolved)) return resolved;
            }
            return null;
        }

        private static void AddRelativeCandidate(List<string> candidates, string value)
        {
            string normalized = NormalizeRelative(value, ".vmt");
            if (!string.IsNullOrEmpty(normalized) && !candidates.Contains(normalized)) candidates.Add(normalized);
        }

        private static string ResolveTextureFile(string vmtPath, string materialRoot, List<string> roots, string relativeTexture)
        {
            string vmtDirectory = Path.GetDirectoryName(vmtPath);
            string adjacent = Path.Combine(vmtDirectory, relativeTexture.Replace('/', Path.DirectorySeparatorChar) + ".vtf");
            string adjacentResolved = ResolveCaseInsensitivePath(adjacent);
            if (!string.IsNullOrEmpty(adjacentResolved)) return adjacentResolved;
            if (!string.IsNullOrEmpty(materialRoot))
            {
                string found = ResolveRelativeFile(materialRoot, relativeTexture + ".vtf");
                if (!string.IsNullOrEmpty(found)) return found;
            }
            for (int i = 0; i < roots.Count; i++)
            {
                string found = ResolveRelativeFile(roots[i], relativeTexture + ".vtf");
                if (!string.IsNullOrEmpty(found)) return found;
            }
            return null;
        }

        private static string ResolveRelativeFile(string root, string relative)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(relative)) return null;
            string normalized = relative.Replace('\\', '/').TrimStart('/');
            string[] parts = normalized.Split('/');
            string current = Path.GetFullPath(root);
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i] == "" || parts[i] == "." || parts[i] == ".." || parts[i].IndexOf(':') >= 0) return null;
                string candidate = Path.Combine(current, parts[i]);
                if (File.Exists(candidate) || Directory.Exists(candidate))
                {
                    current = candidate;
                    continue;
                }
                if (!Directory.Exists(current)) return null;
                string[] entries;
                try { entries = Directory.GetFileSystemEntries(current); }
                catch { return null; }
                string match = null;
                for (int j = 0; j < entries.Length; j++)
                    if (string.Equals(Path.GetFileName(entries[j]), parts[i], StringComparison.OrdinalIgnoreCase)) { match = entries[j]; break; }
                if (match == null) return null;
                current = match;
            }
            return File.Exists(current) ? current : null;
        }

        private static string ResolveCaseInsensitivePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string full = Path.GetFullPath(path);
            if (File.Exists(full)) return full;

            string root = Path.GetPathRoot(full);
            if (string.IsNullOrEmpty(root)) return null;
            string remainder = full.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string current = root;
            string[] parts = remainder.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < parts.Length; i++)
            {
                if (!Directory.Exists(current)) return null;
                string exact = Path.Combine(current, parts[i]);
                if (File.Exists(exact) || Directory.Exists(exact))
                {
                    current = exact;
                    continue;
                }

                string[] entries;
                try { entries = Directory.GetFileSystemEntries(current); }
                catch { return null; }

                string match = null;
                for (int j = 0; j < entries.Length; j++)
                {
                    if (string.Equals(Path.GetFileName(entries[j]), parts[i], StringComparison.OrdinalIgnoreCase))
                    {
                        match = entries[j];
                        break;
                    }
                }
                if (match == null) return null;
                current = match;
            }

            return File.Exists(current) ? current : null;
        }

        private static string NormalizeRelative(string value, string extension)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string relative = value.Trim().Trim('"').Replace('\\', '/').TrimStart('/');
            if (extension == ".vtf") relative = StripTextureExtension(relative);
            else if (relative.EndsWith(extension, StringComparison.OrdinalIgnoreCase)) relative = relative.Substring(0, relative.Length - extension.Length);
            string[] parts = relative.Split('/');
            for (int i = 0; i < parts.Length; i++)
                if (parts[i] == ".." || parts[i] == "." || parts[i].IndexOf(':') >= 0) return null;
            return string.IsNullOrWhiteSpace(relative) ? null : relative;
        }
    }

    /// <summary>Options for how newly imported Source materials are set up (Tools > SFM > SFM Studio > Settings).</summary>
    internal static class SourceSfmImportOptions
    {
        private const string AccurateShadingKey = "SfmStudio.AccurateShading";
        private const string FogDepthKey = "SfmStudio.UnlitFogDepth";

        /// <summary>New SourceGeneric materials use the VertexLitGeneric lighting rules SFM uses.</summary>
        public static bool AccurateShading
        {
            get { return EditorPrefs.GetBool(AccurateShadingKey, true); }
            set { EditorPrefs.SetBool(AccurateShadingKey, value); }
        }

        /// <summary>New solid UnlitGeneric materials write depth so SFM Fog and SFM AO can see them.</summary>
        public static bool UnlitFogDepth
        {
            get { return EditorPrefs.GetBool(FogDepthKey, true); }
            set { EditorPrefs.SetBool(FogDepthKey, value); }
        }

        private const string SfmCubemapKey = "SfmStudio.SfmCubemapForEnvCubemap";

        /// <summary>
        /// "$envmap env_cubemap" reflects SFM's model-view cubemap (editor/cubemap.hdr) like SFM does,
        /// instead of Unity's reflection probe (which is black in scenes with a black sky).
        /// </summary>
        public static bool SfmCubemapForEnvCubemap
        {
            get { return EditorPrefs.GetBool(SfmCubemapKey, true); }
            set { EditorPrefs.SetBool(SfmCubemapKey, value); }
        }

        private const string StandardMaterialsKey = "SfmStudio.StandardMaterials";

        /// <summary>Newly imported models get Unity Standard materials instead of the Source shaders.</summary>
        public static bool StandardMaterials
        {
            get { return EditorPrefs.GetBool(StandardMaterialsKey, false); }
            set { EditorPrefs.SetBool(StandardMaterialsKey, value); }
        }

        /// <summary>Set only while the user explicitly asks to rebuild materials from their VMTs.</summary>
        public static bool ForceMaterialResync;
    }

    internal static class SourceResourceFolders
    {
        private const string PreferenceKey = "MdlUnityImporter.SourceResourceFolders";

        public static List<string> GetFolders()
        {
            List<string> result = new List<string>();
            string serialized = EditorPrefs.GetString(PreferenceKey, string.Empty);
            string[] lines = serialized.Split(new[] { '\n' }, StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < lines.Length; i++)
            {
                string path = lines[i].Trim().Trim('"');
                if (Directory.Exists(path)) result.Add(path);
            }
            return result;
        }

        public static void Save(List<string> folders)
        {
            EditorPrefs.SetString(PreferenceKey, string.Join("\n", folders.ToArray()));
        }
    }

    internal sealed class SourceResourceFoldersWindow : EditorWindow
    {
        private readonly List<string> folders = new List<string>();
        private Vector2 scroll;

        private void OnEnable()
        {
            folders.Clear();
            folders.AddRange(SourceResourceFolders.GetFolders());
        }

        private void OnGUI()
        {
            using (MdlUnityImporter.SourceStudioSkin.Window(position)) DrawWindow();
        }

        private void DrawWindow()
        {
            EditorGUILayout.HelpBox("Add Source game or extracted content folders. The importer searches each folder's materials tree for MDL-referenced VMTs and their VTF textures.", MessageType.Info);
            scroll = EditorGUILayout.BeginScrollView(scroll);
            for (int i = 0; i < folders.Count; i++)
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.SelectableLabel(folders[i], GUILayout.Height(EditorGUIUtility.singleLineHeight));
                if (GUILayout.Button("Remove", GUILayout.Width(68)))
                {
                    folders.RemoveAt(i--);
                    SourceResourceFolders.Save(folders);
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Add Folder..."))
            {
                string initial = folders.Count > 0 ? folders[folders.Count - 1] : string.Empty;
                string selected = EditorUtility.OpenFolderPanel("Add Source resource folder", initial, string.Empty);
                if (!string.IsNullOrEmpty(selected))
                {
                    bool exists = false;
                    for (int i = 0; i < folders.Count; i++)
                        if (string.Equals(Path.GetFullPath(folders[i]), Path.GetFullPath(selected), StringComparison.OrdinalIgnoreCase)) exists = true;
                    if (!exists) folders.Add(selected);
                    SourceResourceFolders.Save(folders);
                }
            }
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Done", GUILayout.Width(80))) Close();
            EditorGUILayout.EndHorizontal();
        }
    }

    [InitializeOnLoad]
    internal static class SourceVmtMaterialMigration
    {
        private static readonly string MigrationKey = "MdlUnityImporter.SourceVmtCustomShaderMigration.v2." + Application.dataPath;

        static SourceVmtMaterialMigration()
        {
            EditorApplication.delayCall += UpgradeExistingMaterials;
        }

        private static void UpgradeExistingMaterials()
        {
            if (EditorPrefs.GetBool(MigrationKey, false) || EditorApplication.isPlayingOrWillChangePlaymode)
                return;

            try
            {
                AssetDatabase.ImportAsset("Assets/SourceVMTUnity2022/Shaders/SourceGeneric.shader", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/SourceVMTUnity2022/Shaders/SourceRefract.shader", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/SourceVMTUnity2022/Shaders/SourceUnlit.shader", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                AssetDatabase.ImportAsset("Assets/SourceVMTUnity2022/Shaders/SourceSkybox6Sided.shader", ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);

                Shader genericShader = Shader.Find("Source/SourceGeneric");
                Shader refractShader = Shader.Find("Source/SourceRefract");
                Shader unlitShader = Shader.Find("Source/UnlitGeneric");
                if (genericShader == null || refractShader == null || unlitShader == null ||
                    !genericShader.isSupported || !refractShader.isSupported || !unlitShader.isSupported)
                {
                    Debug.LogWarning("Source material migration is waiting for the custom Source shaders to compile.");
                    return;
                }

                string[] assetPaths = AssetDatabase.GetAllAssetPaths();
                int upgraded = 0;
                for (int i = 0; i < assetPaths.Length; i++)
                {
                    string vmtPath = assetPaths[i].Replace('\\', '/');
                    if (!vmtPath.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                        !vmtPath.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                        continue;

                    string materialPath = Path.ChangeExtension(vmtPath, ".mat").Replace('\\', '/');
                    Material existing = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
                    bool shouldUpgradeLegacyMaterial = SourceMaterialImportUtility.ShouldUpgradeMaterial(existing);
                    bool hasGeneratedSourceMaterial = existing != null && existing.shader != null &&
                        SourceMaterialImportUtility.IsGeneratedSourceShader(existing.shader.name);
                    if (!shouldUpgradeLegacyMaterial && !hasGeneratedSourceMaterial)
                        continue;

                    AssetDatabase.ImportAsset(vmtPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                    Material importedMaterial = AssetDatabase.LoadAssetAtPath<Material>(vmtPath);
                    bool hasGeneratedSourceVmt = importedMaterial != null && importedMaterial.shader != null &&
                        SourceMaterialImportUtility.IsGeneratedSourceShader(importedMaterial.shader.name);
                    if (!shouldUpgradeLegacyMaterial && !hasGeneratedSourceVmt)
                        continue;
                    if (!string.IsNullOrEmpty(SourceMaterialImportUtility.EnsureEditableMaterialAsset(vmtPath)))
                        upgraded++;
                }

                AssetDatabase.SaveAssets();
                EditorPrefs.SetBool(MigrationKey, true);
                if (upgraded > 0)
                    Debug.Log("Upgraded " + upgraded + " existing Source VMT material(s) to the custom Source shaders.");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
            }
        }
    }
}
