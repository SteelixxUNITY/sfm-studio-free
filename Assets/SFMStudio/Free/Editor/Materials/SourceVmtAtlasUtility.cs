// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SourceVMTUnity2022
{
    [Serializable]
    internal sealed class SourceVmtAtlasMetadata
    {
        public int frames = 1;
        public int columns = 1;
        public int rows = 1;
        public int sourceFrames = 0;
    }

    internal static class SourceVmtAtlasUtility
    {
        public static string SidecarPath(string textureAssetPath)
        {
            if (string.IsNullOrEmpty(textureAssetPath)) return null;
            return textureAssetPath.Replace('\\', '/') + ".atlas.json";
        }

        public static SourceVmtAtlasMetadata ReadForTexture(Texture texture)
        {
            if (texture == null) return null;
            string texturePath = AssetDatabase.GetAssetPath(texture);
            string sidecarPath = SidecarPath(texturePath);
            if (!string.IsNullOrEmpty(sidecarPath))
            {
                string absolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", sidecarPath));
                if (File.Exists(absolutePath))
                {
                    SourceVmtAtlasMetadata sidecar = ParseMetadata(File.ReadAllText(absolutePath));
                    if (sidecar != null) return sidecar;
                }
            }

            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                TextAsset metadataAsset = subAssets[i] as TextAsset;
                if (metadataAsset == null || !string.Equals(metadataAsset.name, "SourceVtfAtlasMetadata", StringComparison.Ordinal)) continue;
                SourceVmtAtlasMetadata metadata = ParseMetadata(metadataAsset.text);
                if (metadata != null) return metadata;
            }
            return null;
        }

        private static SourceVmtAtlasMetadata ParseMetadata(string json)
        {
            try
            {
                SourceVmtAtlasMetadata result = JsonUtility.FromJson<SourceVmtAtlasMetadata>(json);
                if (result == null || result.frames < 2 || result.columns < 1 || result.rows < 1 ||
                    result.frames > result.columns * result.rows) return null;
                return result;
            }
            catch { return null; }
        }
    }

    public sealed class SourceVmtAtlasBuilderWindow : EditorWindow
    {
        private string framesFolder;
        private string outputFolder = "Assets";
        private string outputName = "animated_texture_atlas.png";
        private string status = "Choose a folder containing numbered frame images.";

        internal static void Open()
        {
            OpenWindow();
        }

        public static void OpenWindow()
        {
            GetWindow<SourceVmtAtlasBuilderWindow>("Source VTF Atlas");
        }

        private void OnGUI()
        {
            using (MdlUnityImporter.SourceStudioSkin.Window(position)) DrawWindow();
        }

        private void DrawWindow()
        {
            EditorGUILayout.LabelField("Build a flipbook atlas from numbered frame images", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Choose a folder containing only the frames in sequence (for example frame_0001.png, frame_0002.png). PNG, TGA, JPG, and BMP are supported. Export GIF or VTF frames to separate images first. The builder packs them left-to-right from the bottom-left and writes layout metadata for the material inspector.", MessageType.Info);

            using (new EditorGUILayout.HorizontalScope())
            {
                EditorGUILayout.TextField("Frame Folder", framesFolder ?? string.Empty);
                if (GUILayout.Button("Browse", GUILayout.Width(72)))
                    framesFolder = EditorUtility.OpenFolderPanel("Choose exported frame images", framesFolder ?? string.Empty, string.Empty);
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                outputFolder = EditorGUILayout.TextField("Output Folder", outputFolder);
                if (GUILayout.Button("Browse", GUILayout.Width(72)))
                {
                    string selected = EditorUtility.OpenFolderPanel("Choose an output folder inside Assets", Application.dataPath, string.Empty);
                    string assetsPath = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                    if (!string.IsNullOrEmpty(selected) && (selected.Equals(assetsPath, StringComparison.OrdinalIgnoreCase) ||
                        selected.StartsWith(assetsPath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)))
                        outputFolder = "Assets" + selected.Substring(assetsPath.Length).Replace('\\', '/');
                }
            }
            outputName = EditorGUILayout.TextField("Atlas PNG Name", outputName);
            EditorGUILayout.Space();
            if (GUILayout.Button("Build Atlas", GUILayout.Height(28))) BuildAtlas();
            EditorGUILayout.HelpBox(status, MessageType.None);
        }

        private void BuildAtlas()
        {
            if (string.IsNullOrWhiteSpace(framesFolder) || !Directory.Exists(framesFolder))
            {
                status = "Choose a valid frame-image folder.";
                return;
            }

            string[] files = Directory.GetFiles(framesFolder, "*", SearchOption.TopDirectoryOnly);
            Array.Sort(files, CompareFrameFiles);
            int count = 0;
            for (int i = 0; i < files.Length; i++)
            {
                string extension = Path.GetExtension(files[i]);
                if (extension.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".tga", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                    extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase))
                    files[count++] = files[i];
            }
            if (count < 2)
            {
                status = "The selected folder needs at least two PNG, TGA, JPG, or BMP frame images.";
                return;
            }

            Array.Resize(ref files, count);
            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / columns);
            Texture2D first = LoadImage(files[0]);
            if (first == null)
            {
                status = "Could not read the first frame image.";
                return;
            }
            int frameWidth = first.width;
            int frameHeight = first.height;
            if (frameWidth * columns > 16384 || frameHeight * rows > 16384)
            {
                DestroyImmediate(first);
                status = "The atlas would exceed Unity's 16384-pixel texture limit. Use smaller frames or fewer frames.";
                return;
            }

            string assetFolder = outputFolder.Replace('\\', '/').TrimEnd('/');
            if (!assetFolder.Equals("Assets", StringComparison.OrdinalIgnoreCase) &&
                !assetFolder.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase))
            {
                DestroyImmediate(first);
                status = "Output Folder must be inside this Unity project's Assets folder.";
                return;
            }
            string assetPath = assetFolder + "/" + Path.GetFileNameWithoutExtension(outputName) + ".png";
            string absolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", assetPath));
            string absoluteFolder = Path.GetDirectoryName(absolutePath);
            if (!Directory.Exists(absoluteFolder)) Directory.CreateDirectory(absoluteFolder);

            Texture2D atlas = new Texture2D(frameWidth * columns, frameHeight * rows, TextureFormat.RGBA32, false, false);
            bool valid = CopyFrame(first, atlas, 0, frameWidth, frameHeight, columns);
            DestroyImmediate(first);
            for (int i = 1; valid && i < count; i++)
            {
                Texture2D frame = LoadImage(files[i]);
                if (frame == null || frame.width != frameWidth || frame.height != frameHeight)
                {
                    if (frame != null) DestroyImmediate(frame);
                    valid = false;
                    status = "All frame images must be readable and have the same dimensions.";
                    break;
                }
                valid = CopyFrame(frame, atlas, i, frameWidth, frameHeight, columns);
                DestroyImmediate(frame);
            }

            if (valid)
            {
                File.WriteAllBytes(absolutePath, atlas.EncodeToPNG());
                SourceVmtAtlasMetadata metadata = new SourceVmtAtlasMetadata { frames = count, columns = columns, rows = rows };
                File.WriteAllText(SourceVmtAtlasUtility.SidecarPath(assetPath), JsonUtility.ToJson(metadata, true));
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                TextureImporter importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                if (importer != null && importer.mipmapEnabled)
                {
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                }
                status = "Built " + count + " frames in a " + columns + " x " + rows + " atlas: " + assetPath;
            }
            DestroyImmediate(atlas);
        }

        private static bool CopyFrame(Texture2D frame, Texture2D atlas, int frameIndex, int frameWidth, int frameHeight, int columns)
        {
            try
            {
                int column = frameIndex % columns;
                int row = frameIndex / columns;
                atlas.SetPixels(column * frameWidth, row * frameHeight, frameWidth, frameHeight, frame.GetPixels());
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static Texture2D LoadImage(string path)
        {
            try
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGBA32, false, false);
                if (texture.LoadImage(File.ReadAllBytes(path))) return texture;
                DestroyImmediate(texture);
            }
            catch { }
            return null;
        }

        private static int CompareFrameFiles(string leftPath, string rightPath)
        {
            string leftName = Path.GetFileNameWithoutExtension(leftPath);
            string rightName = Path.GetFileNameWithoutExtension(rightPath);
            int leftEnd = leftName.Length - 1;
            int rightEnd = rightName.Length - 1;
            while (leftEnd >= 0 && char.IsDigit(leftName[leftEnd])) leftEnd--;
            while (rightEnd >= 0 && char.IsDigit(rightName[rightEnd])) rightEnd--;
            string leftPrefix = leftName.Substring(0, leftEnd + 1);
            string rightPrefix = rightName.Substring(0, rightEnd + 1);
            int prefixCompare = StringComparer.OrdinalIgnoreCase.Compare(leftPrefix, rightPrefix);
            if (prefixCompare != 0) return prefixCompare;
            int leftNumber, rightNumber;
            bool leftHasNumber = int.TryParse(leftName.Substring(leftEnd + 1), out leftNumber);
            bool rightHasNumber = int.TryParse(rightName.Substring(rightEnd + 1), out rightNumber);
            if (leftHasNumber && rightHasNumber) return leftNumber.CompareTo(rightNumber);
            return StringComparer.OrdinalIgnoreCase.Compare(leftName, rightName);
        }
    }
}
