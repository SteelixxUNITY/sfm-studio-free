// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using MdlUnityImporter;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SfmStudio
{
    /// <summary>Finds the Source Filmmaker install and its mod folders (usermod, workshop, tf, hl2, ...).</summary>
    internal static class SfmInstall
    {
        private const string GameDirKey = "SfmStudio.GameDir";
        private const string Suffix = "steamapps/common/SourceFilmmaker/game";

        public static string GameDir
        {
            get { return EditorPrefs.GetString(GameDirKey, string.Empty); }
            set { EditorPrefs.SetString(GameDirKey, value ?? string.Empty); }
        }

        public static bool IsValid(string directory)
        {
            if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory)) return false;
            return Directory.Exists(Path.Combine(directory, "usermod")) || File.Exists(Path.Combine(directory, "sfm.exe")) ||
                   Directory.Exists(Path.Combine(directory, "tf_movies"));
        }

        /// <summary>Looks through every drive's Steam libraries for SourceFilmmaker/game.</summary>
        public static string AutoDetect()
        {
            List<string> libraries = new List<string>();
            string[] prefixes = { "SteamLibrary", "Program Files (x86)/Steam", "Program Files/Steam", "Steam", "Games/Steam", "Games/SteamLibrary", "Games" };
            try
            {
                foreach (DriveInfo drive in DriveInfo.GetDrives())
                {
                    if (!drive.IsReady || drive.DriveType != DriveType.Fixed) continue;
                    foreach (string prefix in prefixes)
                    {
                        string library = Path.Combine(drive.RootDirectory.FullName, prefix);
                        if (!Directory.Exists(library)) continue;
                        libraries.Add(library);
                        string vdf = Path.Combine(library, "steamapps/libraryfolders.vdf");
                        if (!File.Exists(vdf)) continue;
                        foreach (string rawLine in File.ReadAllLines(vdf))
                        {
                            // lines look like:   "path"   "E:\\SteamLibrary"
                            string[] parts = rawLine.Trim().Split(new[] { '"' }, StringSplitOptions.RemoveEmptyEntries);
                            if (parts.Length >= 3 && parts[0] == "path")
                                libraries.Add(parts[parts.Length - 1].Replace("\\\\", "\\"));
                        }
                    }
                }
            }
            catch { }

            foreach (string library in libraries)
            {
                string candidate = Path.Combine(library, Suffix);
                if (IsValid(candidate)) return Path.GetFullPath(candidate);
            }
            return null;
        }

        public static List<string> GetMods(string gameDir, string contentFolder = "models")
        {
            List<string> result = new List<string>();
            if (!IsValid(gameDir)) return result;
            string[] preferred = { "usermod", "workshop", "tf_movies", "tf", "hl2" };
            foreach (string name in preferred)
                if (Directory.Exists(Path.Combine(gameDir, name, contentFolder))) result.Add(name);
            try
            {
                List<string> others = new List<string>();
                foreach (string directory in Directory.GetDirectories(gameDir))
                {
                    string name = Path.GetFileName(directory);
                    if (result.Contains(name) || !Directory.Exists(Path.Combine(directory, contentFolder))) continue;
                    others.Add(name);
                }
                others.Sort(StringComparer.OrdinalIgnoreCase);
                result.AddRange(others);
            }
            catch { }
            return result;
        }
    }

    /// <summary>List of every .mdl in one mod's content folder (models/*.mdl, particles/*.pcf). Scanned in the background and cached in Library.</summary>
    internal sealed class SfmModelIndex
    {
        public readonly string Mod;
        public readonly string ModelsRoot;
        private readonly string contentFolder;
        private readonly string pattern;
        public string[] Paths = new string[0];   // relative to ModelsRoot, forward slashes
        public volatile bool Scanning;
        public volatile int Found;
        public volatile bool Ready;
        private Task task;

        public SfmModelIndex(string gameDir, string mod, string contentFolder = "models", string pattern = "*.mdl")
        {
            Mod = mod;
            this.contentFolder = contentFolder;
            this.pattern = pattern;
            ModelsRoot = Path.Combine(gameDir, mod, contentFolder).Replace('\\', '/');
        }

        private string CachePath
        {
            get
            {
                string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
                return Path.Combine(projectRoot, "Library/SfmStudio/" + contentFolder.ToLowerInvariant() + "_" + Mod.ToLowerInvariant() + ".txt");
            }
        }

        public void Load(bool rescan)
        {
            if (Scanning) return;
            Scanning = true;
            Ready = false;
            Found = 0;
            string cache = CachePath;
            string root = ModelsRoot;
            task = Task.Run(() =>
            {
                try
                {
                    string[] result = null;
                    if (!rescan && File.Exists(cache))
                    {
                        string[] lines = File.ReadAllLines(cache);
                        if (lines.Length > 0 && string.Equals(lines[0], root, StringComparison.OrdinalIgnoreCase))
                        {
                            result = new string[lines.Length - 1];
                            Array.Copy(lines, 1, result, 0, result.Length);
                        }
                    }
                    if (result == null)
                    {
                        result = Scan(root);
                        Directory.CreateDirectory(Path.GetDirectoryName(cache));
                        string[] lines = new string[result.Length + 1];
                        lines[0] = root;
                        Array.Copy(result, 0, lines, 1, result.Length);
                        File.WriteAllLines(cache, lines);
                    }
                    Paths = result;
                    Found = result.Length;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("SFM Studio: could not list files in " + root + ": " + exception.Message);
                    Paths = new string[0];
                }
                finally
                {
                    Ready = true;
                    Scanning = false;
                }
            });
        }

        private string[] Scan(string root)
        {
            List<string> found = new List<string>();
            if (!Directory.Exists(root)) return found.ToArray();
            int prefix = Path.GetFullPath(root).TrimEnd('\\', '/').Length + 1;
            Stack<string> pending = new Stack<string>();
            pending.Push(Path.GetFullPath(root));
            while (pending.Count > 0)
            {
                string directory = pending.Pop();
                try
                {
                    foreach (string file in Directory.GetFiles(directory, pattern))
                    {
                        found.Add(file.Substring(prefix).Replace('\\', '/'));
                        Found = found.Count;
                    }
                    foreach (string child in Directory.GetDirectories(directory)) pending.Push(child);
                }
                catch { }
            }
            found.Sort(StringComparer.OrdinalIgnoreCase);
            return found.ToArray();
        }
    }

    /// <summary>Copies a model out of SFM into the project and runs the MDL / VMT / VTF importers on it.</summary>
    internal static class SfmModelImport
    {
        /// <summary>Runs on a model just added to the scene (the eye tools, SfmStudio.Eyes, set this up to rig SFM eyes).</summary>
        internal static System.Action<GameObject> AfterAddToScene;

        private const string DestinationKey = "SfmStudio.ImportFolder";
        private const string SourceNote = "sfm_source.txt";
        private static readonly string[] VtxSuffixes = { ".dx90.vtx", ".dx80.vtx", ".dx11.vtx", ".sw.vtx", ".vtx" };

        public static string DestinationRoot
        {
            get { return EditorPrefs.GetString(DestinationKey, "Assets/SFM"); }
            set { EditorPrefs.SetString(DestinationKey, string.IsNullOrEmpty(value) ? "Assets/SFM" : value.Replace('\\', '/').TrimEnd('/')); }
        }

        private static string ProjectRoot { get { return Path.GetFullPath(Path.Combine(Application.dataPath, "..")); } }

        public static string FindVtx(string mdlPath)
        {
            string directory = Path.GetDirectoryName(mdlPath);
            string stem = Path.GetFileNameWithoutExtension(mdlPath);
            foreach (string suffix in VtxSuffixes)
            {
                string path = Path.Combine(directory, stem + suffix);
                if (File.Exists(path)) return path;
            }
            return null;
        }

        /// <summary>Asset path of this model if it is already in the project, otherwise null.</summary>
        public static string FindExisting(string mdlPath)
        {
            string stem = Path.GetFileNameWithoutExtension(mdlPath);
            string fileName = Path.GetFileName(mdlPath);
            long length;
            try { length = new FileInfo(mdlPath).Length; } catch { return null; }

            // folders made by this window remember where they came from
            string baseFolder = DestinationRoot + "/" + Sanitize(stem) + "_SourceModel";
            for (int suffix = 1; suffix < 20; suffix++)
            {
                string folder = suffix == 1 ? baseFolder : baseFolder + "_" + suffix;
                string absolute = Path.Combine(ProjectRoot, folder);
                if (!Directory.Exists(absolute)) break;
                string note = Path.Combine(absolute, SourceNote);
                string candidate = Path.Combine(absolute, fileName);
                if (!File.Exists(candidate)) continue;
                if (File.Exists(note))
                {
                    if (string.Equals(File.ReadAllText(note).Trim(), Path.GetFullPath(mdlPath), StringComparison.OrdinalIgnoreCase))
                        return folder + "/" + fileName;
                }
                else if (new FileInfo(candidate).Length == length) return folder + "/" + fileName;
            }

            // models imported earlier with Assets > Import MDL...
            foreach (string guid in AssetDatabase.FindAssets(stem))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith("/" + fileName, StringComparison.OrdinalIgnoreCase)) continue;
                try { if (new FileInfo(Path.Combine(ProjectRoot, path)).Length == length) return path; } catch { }
            }
            return null;
        }

        /// <summary>Imports the model (or reuses the copy already in the project) and returns its asset.</summary>
        public static GameObject Import(string mdlPath, out string message)
        {
            return Import(mdlPath, false, out message);
        }

        /// <summary>
        /// Imports the model (or reuses the copy already in the project) and returns its asset.
        /// poseInIdle: pose the skeleton in its idle sequence instead of the rest (A/T) pose.
        /// </summary>
        public static GameObject Import(string mdlPath, bool poseInIdle, out string message)
        {
            message = string.Empty;
            string existing = FindExisting(mdlPath);
            if (!string.IsNullOrEmpty(existing))
            {
                GameObject already = AssetDatabase.LoadAssetAtPath<GameObject>(existing);
                if (already != null)
                {
                    if (SetPoseInIdle(existing, poseInIdle))
                    {
                        // only the model is re-imported; materials and textures are separate assets and stay as they are
                        EditorUtility.DisplayProgressBar("SFM Studio", "Re-posing " + Path.GetFileNameWithoutExtension(mdlPath) + "...", 0.5f);
                        try { AssetDatabase.ImportAsset(existing, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate); }
                        finally { EditorUtility.ClearProgressBar(); }
                        message = "Already in the project at " + existing + " - re-imported " + (poseInIdle ? "in its idle pose" : "in its rest pose") + "; your materials are untouched.";
                        return AssetDatabase.LoadAssetAtPath<GameObject>(existing);
                    }
                    message = "Already in the project at " + existing + " - nothing was re-imported, so your materials are untouched.";
                    return already;
                }
            }

            string directory = Path.GetDirectoryName(mdlPath);
            string stem = Path.GetFileNameWithoutExtension(mdlPath);
            string vvd = Path.Combine(directory, stem + ".vvd");
            string vtx = FindVtx(mdlPath);
            if (!File.Exists(vvd) || vtx == null)
            {
                message = "The matching .vvd and .vtx files are not next to " + Path.GetFileName(mdlPath) + ".";
                return null;
            }

            string baseFolder = DestinationRoot + "/" + Sanitize(stem) + "_SourceModel";
            string folder = baseFolder;
            int suffix = 2;
            while (Directory.Exists(Path.Combine(ProjectRoot, folder))) folder = baseFolder + "_" + suffix++;
            string absoluteFolder = Path.Combine(ProjectRoot, folder);

            try
            {
                EditorUtility.DisplayProgressBar("SFM Studio", "Copying " + stem + "...", 0.1f);
                Directory.CreateDirectory(absoluteFolder);
                File.Copy(mdlPath, Path.Combine(absoluteFolder, Path.GetFileName(mdlPath)));
                File.Copy(vvd, Path.Combine(absoluteFolder, Path.GetFileName(vvd)));
                File.Copy(vtx, Path.Combine(absoluteFolder, Path.GetFileName(vtx)));
                foreach (string extension in new[] { ".ani", ".phy" })
                {
                    string extra = Path.Combine(directory, stem + extension);
                    if (File.Exists(extra)) File.Copy(extra, Path.Combine(absoluteFolder, Path.GetFileName(extra)));
                }
                File.WriteAllText(Path.Combine(absoluteFolder, SourceNote), Path.GetFullPath(mdlPath));

                string assetPath = folder + "/" + Path.GetFileName(mdlPath);
                EditorUtility.DisplayProgressBar("SFM Studio", "Importing " + stem + " (model)...", 0.35f);
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

                EditorUtility.DisplayProgressBar("SFM Studio", "Importing " + stem + " (materials and textures)...", 0.6f);
                SourceMaterialReferences references = SourceMaterialReferences.Read(mdlPath);
                string summary = SourceMaterialImportUtility.ImportModelMaterials(mdlPath, references, folder);

                EditorUtility.DisplayProgressBar("SFM Studio", "Finishing " + stem + "...", 0.9f);
                SetPoseInIdle(assetPath, poseInIdle);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                GameObject imported = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                message = imported != null
                    ? "Imported " + stem + " to " + folder + ". " + summary
                    : "Unity could not build a model from these files. See the Console for the import error.";
                return imported;
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                message = "Import failed: " + exception.Message;
                return null;
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        /// <summary>Sets the MDL importer's idle-pose option. Returns true if it changed (the model then needs a re-import).</summary>
        private static bool SetPoseInIdle(string assetPath, bool poseInIdle)
        {
            AssetImporter importer = AssetImporter.GetAtPath(assetPath);
            if (importer == null) return false;
            SerializedObject settings = new SerializedObject(importer);
            SerializedProperty pose = settings.FindProperty("poseFromFirstSequence");
            if (pose == null || pose.boolValue == poseInIdle) return false;
            pose.boolValue = poseInIdle;
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(importer);
            AssetDatabase.WriteImportSettingsIfDirty(assetPath); // the caller re-imports once
            return true;
        }

        /// <summary>Places an imported model in the open scene in front of the Scene view camera's pivot.</summary>
        public static GameObject AddToScene(GameObject asset, bool setupEyes)
        {
            if (asset == null) return null;
            GameObject instance = PrefabUtility.InstantiatePrefab(asset) as GameObject;
            if (instance == null) instance = UnityEngine.Object.Instantiate(asset);
            Undo.RegisterCreatedObjectUndo(instance, "Add SFM model");
            SceneView view = SceneView.lastActiveSceneView;
            if (view != null) instance.transform.position = new Vector3(view.pivot.x, 0f, view.pivot.z);
            Selection.activeGameObject = instance;

            if (setupEyes && AfterAddToScene != null)
            {
                // wait for the importer's own follow-up pass (editable materials) before swapping eye materials
                EditorApplication.delayCall += () => EditorApplication.delayCall += () =>
                {
                    if (instance != null && AfterAddToScene != null) AfterAddToScene(instance);
                };
            }
            return instance;
        }

        private static string Sanitize(string value)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) value = value.Replace(c, '_');
            value = value.Trim().TrimEnd('.');
            return string.IsNullOrEmpty(value) ? "SourceModel" : value;
        }
    }

    /// <summary>
    /// Live preview of a model straight from the SFM folder (nothing is imported): the real mesh with its
    /// base textures decoded from the VTFs, drawn in an orbit view like SFM's model picker.
    /// </summary>
    internal sealed class SfmModelPreview
    {
        private PreviewRenderUtility utility;
        private Mesh mesh;
        private Material[] materials = new Material[0];
        private readonly List<Texture2D> textures = new List<Texture2D>();
        private readonly Queue<int> pendingMaterials = new Queue<int>();
        private Task<SourceVtfAtlasImage> decodeTask;
        private int decodeIndex = -1;
        private SourceModel model;
        private string mdlPath;
        private int generation;
        private Vector2 orbit = new Vector2(150f, 12f);
        private float zoom = 1f;

        public string Error { get; private set; }
        public string Info { get; private set; }
        public string[] MaterialNames = new string[0];
        public bool HasMesh { get { return mesh != null; } }
        public bool LoadingTextures { get { return pendingMaterials.Count > 0 || decodeTask != null; } }

        public void Clear()
        {
            generation++;
            if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
            mesh = null;
            foreach (Material material in materials) if (material != null) UnityEngine.Object.DestroyImmediate(material);
            materials = new Material[0];
            foreach (Texture2D texture in textures) if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            textures.Clear();
            pendingMaterials.Clear();
            decodeTask = null;
            decodeIndex = -1;
            model = null;
            Error = null;
            Info = null;
            MaterialNames = new string[0];
        }

        public void Dispose()
        {
            Clear();
            if (utility != null) { utility.Cleanup(); utility = null; }
        }

        public void Load(string path)
        {
            Clear();
            mdlPath = path;
            try
            {
                string directory = Path.GetDirectoryName(path);
                string stem = Path.GetFileNameWithoutExtension(path);
                string vvd = Path.Combine(directory, stem + ".vvd");
                string vtx = SfmModelImport.FindVtx(path);
                if (!File.Exists(vvd) || vtx == null) { Error = "The .vvd / .vtx files are missing next to this model."; return; }
                string ani = Path.Combine(directory, stem + ".ani");
                model = SourceModel.Read(path, vvd, vtx, File.Exists(ani) ? ani : null);
                BuildMesh();
                MaterialNames = model.MaterialNames.ToArray();
                if (mesh == null) { Error = "This model has no drawable mesh."; return; }
                Info = mesh.vertexCount.ToString("N0") + " verts   " + (mesh.triangles.Length / 3).ToString("N0") + " tris   " +
                       model.Bones.Count + " bones   " + model.MaterialNames.Count + " materials" +
                       (model.FlexDescriptors.Count > 0 ? "   " + model.FlexDescriptors.Count + " flexes" : string.Empty) +
                       (model.EyeDefinitions.Count > 0 ? "   " + model.EyeDefinitions.Count + " eyes" : string.Empty);
            }
            catch (Exception exception)
            {
                Error = exception.Message;
            }
        }

        private void BuildMesh()
        {
            const float scale = 0.01f;
            List<Vector3> positions = new List<Vector3>();
            List<Vector3> normals = new List<Vector3>();
            List<Vector2> uvs = new List<Vector2>();
            SortedDictionary<int, List<int>> triangles = new SortedDictionary<int, List<int>>();

            int bodyParts = Mathf.Min(model.BodyParts.Count, model.VtxBodyParts.Count);
            for (int b = 0; b < bodyParts; b++)
            {
                SourceBodyPart bodyPart = model.BodyParts[b];
                SourceVtxBodyPart vtxBodyPart = model.VtxBodyParts[b];
                int models = Mathf.Min(bodyPart.Models.Count, vtxBodyPart.Models.Count);
                for (int m = 0; m < models; m++)
                {
                    SourceMdlModel mdlModel = bodyPart.Models[m];
                    List<SourceVtxMesh> lod = vtxBodyPart.Models[m].Lod0Meshes;
                    if (mdlModel.VertexCount <= 0 || lod.Count == 0) continue;
                    int meshes = Mathf.Min(mdlModel.Meshes.Count, lod.Count);
                    for (int meshIndex = 0; meshIndex < meshes; meshIndex++)
                    {
                        SourceMdlMesh mdlMesh = mdlModel.Meshes[meshIndex];
                        List<int> list;
                        if (!triangles.TryGetValue(mdlMesh.MaterialIndex, out list))
                            triangles[mdlMesh.MaterialIndex] = list = new List<int>();
                        foreach (SourceStripGroup group in lod[meshIndex].StripGroups)
                        {
                            int groupBase = positions.Count;
                            bool valid = true;
                            for (int v = 0; v < group.Vertices.Count; v++)
                            {
                                int index = mdlModel.VertexOffset + mdlMesh.VertexIndexStart + group.Vertices[v].OriginalMeshVertexIndex;
                                if (index < 0 || index >= model.Vertices.Length) { valid = false; break; }
                                SourceVertex vertex = model.Vertices[index];
                                positions.Add(new Vector3(-vertex.Position.y, vertex.Position.z, vertex.Position.x) * scale);
                                normals.Add(new Vector3(-vertex.Normal.y, vertex.Normal.z, vertex.Normal.x));
                                uvs.Add(new Vector2(vertex.Uv.x, 1f - vertex.Uv.y));
                            }
                            if (!valid) { positions.RemoveRange(groupBase, positions.Count - groupBase); normals.RemoveRange(groupBase, normals.Count - groupBase); uvs.RemoveRange(groupBase, uvs.Count - groupBase); continue; }
                            for (int i = 0; i + 2 < group.Indices.Count; i += 3)
                            {
                                int a = group.Indices[i], bIndex = group.Indices[i + 1], c = group.Indices[i + 2];
                                if (a >= group.Vertices.Count || bIndex >= group.Vertices.Count || c >= group.Vertices.Count) continue;
                                list.Add(groupBase + a); list.Add(groupBase + bIndex); list.Add(groupBase + c);
                            }
                        }
                    }
                    break; // first variant of each bodygroup, like the model's default look
                }
            }
            if (positions.Count == 0) return;

            mesh = new Mesh { name = "SFM Preview", hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(positions);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, uvs);
            mesh.subMeshCount = triangles.Count;
            materials = new Material[triangles.Count];
            Shader shader = Shader.Find("Standard");
            int submesh = 0;
            foreach (KeyValuePair<int, List<int>> pair in triangles)
            {
                mesh.SetTriangles(pair.Value, submesh, false);
                Material material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave, name = "preview_" + pair.Key };
                material.SetFloat("_Glossiness", 0.15f);
                material.color = new Color(0.62f, 0.62f, 0.62f, 1f);
                materials[submesh] = material;
                if (pair.Key >= 0 && pair.Key < model.MaterialNames.Count) pendingMaterials.Enqueue(submesh * 4096 + pair.Key);
                submesh++;
            }
            mesh.RecalculateBounds();
        }

        /// <summary>Call from EditorApplication.update: decodes one texture at a time. Returns true when the view changed.</summary>
        public bool Tick()
        {
            if (model == null) return false;
            if (decodeTask != null)
            {
                if (!decodeTask.IsCompleted) return false;
                Task<SourceVtfAtlasImage> finished = decodeTask;
                int submesh = decodeIndex;
                decodeTask = null;
                decodeIndex = -1;
                if (finished.Status == TaskStatus.RanToCompletion && finished.Result != null && submesh >= 0 && submesh < materials.Length)
                {
                    SourceVtfAtlasImage image = finished.Result;
                    try
                    {
                        Texture2D texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
                        texture.SetPixels32(image.Pixels);
                        texture.Apply(true, true);
                        textures.Add(texture);
                        materials[submesh].mainTexture = texture;
                        materials[submesh].color = Color.white;
                        if (image.Columns > 1 || image.Rows > 1)
                            materials[submesh].mainTextureScale = new Vector2(1f / Mathf.Max(1, image.Columns), 1f / Mathf.Max(1, image.Rows));
                    }
                    catch { }
                }
                return true;
            }
            if (pendingMaterials.Count == 0) return false;

            int packed = pendingMaterials.Dequeue();
            int targetSubmesh = packed / 4096;
            int materialIndex = packed % 4096;
            try
            {
                string vtf = ResolveBaseTexture(model.MaterialNames[materialIndex], targetSubmesh);
                if (missingTexture)
                {
                    materials[targetSubmesh].mainTexture = SourceMissing.Texture;
                    materials[targetSubmesh].color = Color.white;
                    return true;
                }
                if (!string.IsNullOrEmpty(vtf))
                {
                    decodeIndex = targetSubmesh;
                    decodeTask = Task.Run(() => SourceVtfImage.ReadAtlas(File.ReadAllBytes(vtf)));
                }
            }
            catch { }
            return false;
        }

        private bool missingTexture;   // the last ResolveBaseTexture should have found a texture and didn't

        private string ResolveBaseTexture(string materialName, int submesh)
        {
            missingTexture = false;
            string vmt = SourceMaterialImportUtility.ResolveSourceVmt(materialName, mdlPath);
            for (int i = 0; string.IsNullOrEmpty(vmt) && i < model.TextureDirectories.Count; i++)
                vmt = SourceMaterialImportUtility.ResolveSourceVmt(model.TextureDirectories[i].TrimEnd('/', '\\') + "/" + materialName, mdlPath);
            if (string.IsNullOrEmpty(vmt)) { missingTexture = true; return null; }

            string texture = null;
            bool cutout = false;
            string current = vmt;
            for (int depth = 0; depth < 4 && !string.IsNullOrEmpty(current); depth++)
            {
                SourceVmtData data = SourceVmtData.Parse(File.ReadAllText(current));
                if (string.IsNullOrEmpty(texture)) texture = data.Get("$basetexture");
                if (string.IsNullOrEmpty(texture)) texture = data.Get("$iris");
                cutout |= data.Get("$alphatest") == "1" || data.Get("$translucent") == "1";
                if (!string.IsNullOrEmpty(texture)) break;
                string include = data.Get("$include");
                if (string.IsNullOrEmpty(include)) include = data.Get("include");
                current = string.IsNullOrEmpty(include) ? null : SourceMaterialImportUtility.ResolveIncludedVmt(current, include);
            }
            if (string.IsNullOrEmpty(texture)) return null;

            if (cutout && submesh < materials.Length)
            {
                Material material = materials[submesh];
                material.SetFloat("_Mode", 1f);
                material.SetFloat("_Cutoff", 0.4f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)RenderQueue.AlphaTest;
            }
            string found = SourceMaterialImportUtility.ResolveSourceVtf(vmt, texture, mdlPath);
            missingTexture = string.IsNullOrEmpty(found) && SourceMissing.Expected(texture);
            return found;
        }

        public void Draw(Rect rect)
        {
            if (Event.current.type == EventType.Repaint && (rect.width < 8f || rect.height < 8f)) return;
            HandleInput(rect);
            if (Event.current.type != EventType.Repaint) return;

            if (utility == null)
            {
                utility = new PreviewRenderUtility();
                utility.camera.fieldOfView = 28f;
                utility.camera.nearClipPlane = 0.01f;
                utility.camera.farClipPlane = 2000f;
                utility.camera.clearFlags = CameraClearFlags.SolidColor;
                utility.camera.backgroundColor = new Color(0.27f, 0.27f, 0.27f, 1f);
                utility.lights[0].intensity = 1.25f;
                utility.lights[0].transform.rotation = Quaternion.Euler(35f, 150f, 0f);
                utility.lights[1].intensity = 0.55f;
                utility.lights[1].transform.rotation = Quaternion.Euler(-20f, -40f, 0f);
                utility.ambientColor = new Color(0.32f, 0.32f, 0.34f, 1f);
            }

            utility.BeginPreview(rect, GUIStyle.none);
            if (mesh != null)
            {
                Bounds bounds = mesh.bounds;
                float radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
                float distance = radius / Mathf.Sin(utility.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.05f * zoom;
                Quaternion rotation = Quaternion.Euler(orbit.y, orbit.x, 0f);
                utility.camera.transform.position = bounds.center + rotation * new Vector3(0f, 0f, -distance);
                utility.camera.transform.rotation = rotation;
                utility.camera.nearClipPlane = Mathf.Max(0.005f, distance - radius * 2f);
                utility.camera.farClipPlane = distance + radius * 4f;
                for (int i = 0; i < materials.Length && i < mesh.subMeshCount; i++)
                    utility.DrawMesh(mesh, Matrix4x4.identity, materials[i], i);
            }
            utility.camera.Render();
            Texture result = utility.EndPreview();
            GUI.DrawTexture(rect, result, ScaleMode.StretchToFill, false);
        }

        private void HandleInput(Rect rect)
        {
            Event current = Event.current;
            if (!rect.Contains(current.mousePosition)) return;
            if (current.type == EventType.MouseDrag)
            {
                orbit.x += current.delta.x * 0.6f;
                orbit.y = Mathf.Clamp(orbit.y + current.delta.y * 0.6f, -89f, 89f);
                current.Use();
            }
            else if (current.type == EventType.ScrollWheel)
            {
                zoom = Mathf.Clamp(zoom * (1f + current.delta.y * 0.04f), 0.15f, 4f);
                current.Use();
            }
        }
    }
}
