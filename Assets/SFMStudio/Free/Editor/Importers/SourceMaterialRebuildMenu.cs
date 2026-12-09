// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Rebuilds an imported model's materials from its original SFM VMTs and textures, so a model
    /// imported with an older importer picks up the current SFM-matching material conversion.
    /// </summary>
    internal static class SourceMaterialRebuildMenu
    {
        private const string SourceRecordName = "sfm_source.txt";

        internal static void Rebuild()
        {
            string modelFolder = FindModelFolder(Selection.activeObject);
            if (string.IsNullOrEmpty(modelFolder))
            {
                EditorUtility.DisplayDialog("Rebuild Materials", "Select an imported SFM model (its MDL, its folder, or the model in the scene).", "OK");
                return;
            }

            string sourceMdl = ReadSourceMdl(modelFolder);
            if (string.IsNullOrEmpty(sourceMdl) || !File.Exists(sourceMdl))
            {
                EditorUtility.DisplayDialog("Rebuild Materials",
                    "The original SFM model was not found:\n" + (sourceMdl ?? "(no " + SourceRecordName + ")") +
                    "\n\nThe SFM game folder must still be where the model was imported from.", "OK");
                return;
            }

            if (!EditorUtility.DisplayDialog("Rebuild Materials",
                "Rebuild every material of\n" + modelFolder + "\nfrom its SFM VMT files?\n\n" +
                "Hand edits made to these materials in Unity are replaced (Core Glow settings are kept).",
                "Rebuild", "Cancel"))
                return;

            string summary;
            SourceSfmImportOptions.ForceMaterialResync = true;
            try
            {
                EditorUtility.DisplayProgressBar("Rebuild Materials", "Re-reading SFM materials and textures...", 0.5f);
                SourceVmtImporter.InvalidateTextureAssetCache();
                SourceMaterialReferences references = SourceMaterialReferences.Read(sourceMdl);
                summary = SourceMaterialImportUtility.ImportModelMaterials(sourceMdl, references, modelFolder);
                // Reimport the model so each part is bound to the material Source would pick
                // (the lookup order may now resolve to a different VMT than the first import did).
                EditorUtility.DisplayProgressBar("Rebuild Materials", "Reimporting the model...", 0.9f);
                foreach (string guid in AssetDatabase.FindAssets(string.Empty, new[] { modelFolder }))
                {
                    string assetPath = AssetDatabase.GUIDToAssetPath(guid);
                    if (assetPath.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase) &&
                        string.Equals(Path.GetDirectoryName(assetPath).Replace('\\', '/'), modelFolder, StringComparison.OrdinalIgnoreCase))
                        AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                }
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                summary = "Failed: " + exception.Message;
            }
            finally
            {
                SourceSfmImportOptions.ForceMaterialResync = false;
                EditorUtility.ClearProgressBar();
            }
            Debug.Log("Rebuild Materials From SFM (" + modelFolder + "): " + summary);
            EditorUtility.DisplayDialog("Rebuild Materials", summary, "OK");
        }

        internal static bool RebuildValidate()
        {
            return !string.IsNullOrEmpty(FindModelFolder(Selection.activeObject));
        }

        private static string ReadSourceMdl(string modelFolder)
        {
            string record = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")),
                (modelFolder + "/" + SourceRecordName).Replace('/', Path.DirectorySeparatorChar));
            if (!File.Exists(record)) return null;
            foreach (string line in File.ReadAllLines(record))
            {
                string trimmed = line.Trim().Trim('"');
                if (trimmed.EndsWith(".mdl", StringComparison.OrdinalIgnoreCase)) return trimmed;
            }
            return null;
        }

        /// <summary>The asset folder holding the selected model's sfm_source.txt, or null.</summary>
        private static string FindModelFolder(UnityEngine.Object selected)
        {
            if (selected == null) return null;
            string path = AssetDatabase.GetAssetPath(selected);
            if (string.IsNullOrEmpty(path))
            {
                GameObject gameObject = selected as GameObject;
                if (gameObject == null) return null;
                GameObject root = PrefabUtility.GetOutermostPrefabInstanceRoot(gameObject) ?? gameObject;
                UnityEngine.Object source = PrefabUtility.GetCorrespondingObjectFromOriginalSource(root);
                path = source != null ? AssetDatabase.GetAssetPath(source) : null;
                if (string.IsNullOrEmpty(path)) return null;
            }

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string folder = AssetDatabase.IsValidFolder(path) ? path : Path.GetDirectoryName(path);
            for (int guard = 0; guard < 12 && !string.IsNullOrEmpty(folder); guard++)
            {
                folder = folder.Replace('\\', '/');
                if (!folder.StartsWith("Assets", StringComparison.OrdinalIgnoreCase)) return null;
                string record = Path.Combine(projectRoot, (folder + "/" + SourceRecordName).Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(record)) return folder;
                if (folder.Equals("Assets", StringComparison.OrdinalIgnoreCase)) return null;
                folder = Path.GetDirectoryName(folder);
            }
            return null;
        }
    }
}
