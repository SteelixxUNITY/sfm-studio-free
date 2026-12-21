// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using MdlUnityImporter;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SfmStudio
{
    /// <summary>
    /// Small textured pictures of models straight from the SFM folder, for the browser's grid view.
    /// A picture is made the first time its model scrolls into view (the file parsing and texture
    /// decoding run on background threads) and is then saved under Library/SfmStudio/thumbs, so the
    /// next time it appears instantly. Nothing is imported into the project.
    /// </summary>
    internal sealed class SfmModelThumbnails
    {
        private const int Size = 160;
        private const int MaxLoaded = 900;
        private const int MaxMaterials = 6;
        private const int TextureSize = 256;
        private const int Slots = 3;

        private sealed class SmallImage
        {
            public int Width, Height, Columns, Rows;
            public Color32[] Pixels;
        }

        private sealed class Job
        {
            public string Path;
            public string CacheFile;
            public Task<SourceModel> Read;
            public Task<SmallImage[]> Decode;
            public SourceModel Model;
            public List<Vector3> Positions, Normals;
            public List<Vector2> Uvs;
            public List<List<int>> Triangles;
            public bool[] Cutout, Missing;
        }

        private readonly Dictionary<string, Texture2D> loaded = new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);
        private readonly LinkedList<string> loadOrder = new LinkedList<string>();
        private readonly HashSet<string> failed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, double> requested = new Dictionary<string, double>(StringComparer.OrdinalIgnoreCase);
        private readonly Job[] jobs = new Job[Slots];
        private PreviewRenderUtility utility;
        private string cacheFolder;

        public int Waiting { get { return requested.Count; } }

        /// <summary>Picture for a model, or null while it is still being made (it is queued by asking).</summary>
        public Texture2D Get(string mdlPath)
        {
            Texture2D texture;
            if (loaded.TryGetValue(mdlPath, out texture) && texture != null) return texture;
            if (!failed.Contains(mdlPath)) requested[mdlPath] = EditorApplication.timeSinceStartup;
            return null;
        }

        public bool HasFailed(string mdlPath) { return failed.Contains(mdlPath); }

        public void Dispose()
        {
            foreach (Texture2D texture in loaded.Values) if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            loaded.Clear();
            loadOrder.Clear();
            requested.Clear();
            for (int i = 0; i < jobs.Length; i++) jobs[i] = null;
            if (utility != null) { utility.Cleanup(); utility = null; }
        }

        /// <summary>Deletes every saved picture so they are made again.</summary>
        public void ClearCache()
        {
            Dispose();
            failed.Clear();
            try { if (Directory.Exists(CacheFolder)) Directory.Delete(CacheFolder, true); } catch { }
        }

        private string CacheFolder
        {
            get
            {
                if (cacheFolder == null)
                    cacheFolder = Path.Combine(Path.GetFullPath(Path.Combine(Application.dataPath, "..")), "Library/SfmStudio/thumbs");
                return cacheFolder;
            }
        }

        /// <summary>Call from EditorApplication.update. Returns true when a new picture is ready to draw.</summary>
        public bool Tick()
        {
            bool changed = false;
            double now = EditorApplication.timeSinceStartup;

            // forget models that scrolled out of view before their turn came
            if (requested.Count > 0)
            {
                List<string> stale = null;
                foreach (KeyValuePair<string, double> pair in requested)
                    if (now - pair.Value > 0.75) (stale ?? (stale = new List<string>())).Add(pair.Key);
                if (stale != null) foreach (string path in stale) requested.Remove(path);
            }

            for (int slot = 0; slot < jobs.Length; slot++)
            {
                if (jobs[slot] != null)
                {
                    try
                    {
                        if (Advance(jobs[slot])) { materialIndices.Remove(jobs[slot]); jobs[slot] = null; changed = true; }
                    }
                    catch (Exception)
                    {
                        failed.Add(jobs[slot].Path);
                        materialIndices.Remove(jobs[slot]);
                        jobs[slot] = null;
                        changed = true;
                    }
                }

                // pictures already saved on disk load instantly; only real work takes a slot
                int instantLoads = 0;
                while (jobs[slot] == null && requested.Count > 0 && instantLoads < 8)
                {
                    string next = null;
                    double newest = double.MinValue;
                    foreach (KeyValuePair<string, double> pair in requested)
                        if (pair.Value > newest && !IsRunning(pair.Key)) { newest = pair.Value; next = pair.Key; }
                    if (next == null) break;
                    requested.Remove(next);

                    string cacheFile = CacheFileFor(next);
                    if (cacheFile == null) { failed.Add(next); changed = true; continue; }
                    if (File.Exists(cacheFile) && LoadCached(next, cacheFile)) { changed = true; instantLoads++; continue; }
                    jobs[slot] = Start(next, cacheFile);
                    if (jobs[slot] == null) { failed.Add(next); changed = true; }
                }
            }
            return changed;
        }

        private bool IsRunning(string path)
        {
            for (int i = 0; i < jobs.Length; i++)
                if (jobs[i] != null && string.Equals(jobs[i].Path, path, StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        private string CacheFileFor(string mdlPath)
        {
            try
            {
                FileInfo info = new FileInfo(mdlPath);
                if (!info.Exists) return null;
                string key = mdlPath.ToLowerInvariant() + "|" + info.Length + "|" + info.LastWriteTimeUtc.Ticks + "|v2";
                using (MD5 md5 = MD5.Create())
                {
                    byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes(key));
                    StringBuilder name = new StringBuilder(32);
                    for (int i = 0; i < hash.Length; i++) name.Append(hash[i].ToString("x2"));
                    return Path.Combine(CacheFolder, name + ".png");
                }
            }
            catch { return null; }
        }

        private bool LoadCached(string mdlPath, string cacheFile)
        {
            try
            {
                Texture2D texture = new Texture2D(2, 2, TextureFormat.RGB24, false) { hideFlags = HideFlags.HideAndDontSave };
                if (!texture.LoadImage(File.ReadAllBytes(cacheFile), true)) { UnityEngine.Object.DestroyImmediate(texture); return false; }
                Store(mdlPath, texture);
                return true;
            }
            catch { return false; }
        }

        private void Store(string mdlPath, Texture2D texture)
        {
            Texture2D old;
            if (loaded.TryGetValue(mdlPath, out old) && old != null && old != texture) UnityEngine.Object.DestroyImmediate(old);
            loaded[mdlPath] = texture;
            loadOrder.AddLast(mdlPath);
            while (loadOrder.Count > MaxLoaded)
            {
                string oldest = loadOrder.First.Value;
                loadOrder.RemoveFirst();
                Texture2D evicted;
                if (loaded.TryGetValue(oldest, out evicted) && oldest != mdlPath)
                {
                    if (evicted != null) UnityEngine.Object.DestroyImmediate(evicted);
                    loaded.Remove(oldest);
                }
            }
        }

        // ------------------------------------------------------------------ making one picture

        private static Job Start(string mdlPath, string cacheFile)
        {
            string directory = Path.GetDirectoryName(mdlPath);
            string stem = Path.GetFileNameWithoutExtension(mdlPath);
            string vvd = Path.Combine(directory, stem + ".vvd");
            string vtx = SfmModelImport.FindVtx(mdlPath);
            if (!File.Exists(vvd) || vtx == null) return null;
            string ani = Path.Combine(directory, stem + ".ani");
            string aniPath = File.Exists(ani) ? ani : null;
            return new Job
            {
                Path = mdlPath,
                CacheFile = cacheFile,
                Read = Task.Run(() => SourceModel.Read(mdlPath, vvd, vtx, aniPath))
            };
        }

        /// <summary>Moves a job one step forward. Returns true when it is finished (picture stored or failed).</summary>
        private bool Advance(Job job)
        {
            if (job.Decode == null)
            {
                if (!job.Read.IsCompleted) return false;
                if (job.Read.Status != TaskStatus.RanToCompletion || job.Read.Result == null) { failed.Add(job.Path); return true; }
                job.Model = job.Read.Result;
                if (!BuildGeometry(job)) { failed.Add(job.Path); return true; }

                // texture files are looked up here (needs editor settings), decoded on a worker thread
                string[] textureFiles = new string[job.Triangles.Count];
                job.Cutout = new bool[job.Triangles.Count];
                job.Missing = new bool[job.Triangles.Count];
                List<int> order = new List<int>();
                for (int i = 0; i < job.Triangles.Count; i++) order.Add(i);
                order.Sort((a, b) => job.Triangles[b].Count.CompareTo(job.Triangles[a].Count));
                for (int i = 0; i < order.Count && i < MaxMaterials; i++)
                {
                    int submesh = order[i];
                    try { textureFiles[submesh] = ResolveBaseTexture(job, submesh); } catch { textureFiles[submesh] = null; }
                }
                job.Decode = Task.Run(() => DecodeAll(textureFiles));
                return false;
            }

            if (!job.Decode.IsCompleted) return false;
            SmallImage[] images = job.Decode.Status == TaskStatus.RanToCompletion ? job.Decode.Result : null;
            Render(job, images);
            return true;
        }

        private bool BuildGeometry(Job job)
        {
            const float scale = 0.01f;
            SourceModel model = job.Model;
            job.Positions = new List<Vector3>();
            job.Normals = new List<Vector3>();
            job.Uvs = new List<Vector2>();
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
                            int groupBase = job.Positions.Count;
                            bool valid = true;
                            for (int v = 0; v < group.Vertices.Count; v++)
                            {
                                int index = mdlModel.VertexOffset + mdlMesh.VertexIndexStart + group.Vertices[v].OriginalMeshVertexIndex;
                                if (index < 0 || index >= model.Vertices.Length) { valid = false; break; }
                                SourceVertex vertex = model.Vertices[index];
                                job.Positions.Add(new Vector3(-vertex.Position.y, vertex.Position.z, vertex.Position.x) * scale);
                                job.Normals.Add(new Vector3(-vertex.Normal.y, vertex.Normal.z, vertex.Normal.x));
                                job.Uvs.Add(new Vector2(vertex.Uv.x, 1f - vertex.Uv.y));
                            }
                            if (!valid)
                            {
                                int extra = job.Positions.Count - groupBase;
                                job.Positions.RemoveRange(groupBase, extra);
                                job.Normals.RemoveRange(groupBase, job.Normals.Count - groupBase);
                                job.Uvs.RemoveRange(groupBase, job.Uvs.Count - groupBase);
                                continue;
                            }
                            for (int i = 0; i + 2 < group.Indices.Count; i += 3)
                            {
                                int a = group.Indices[i], second = group.Indices[i + 1], c = group.Indices[i + 2];
                                if (a >= group.Vertices.Count || second >= group.Vertices.Count || c >= group.Vertices.Count) continue;
                                list.Add(groupBase + a); list.Add(groupBase + second); list.Add(groupBase + c);
                            }
                        }
                    }
                    break; // first variant of each bodygroup
                }
            }
            if (job.Positions.Count == 0) return false;

            job.Triangles = new List<List<int>>();
            materialIndices[job] = new List<int>();
            foreach (KeyValuePair<int, List<int>> pair in triangles)
            {
                if (pair.Value.Count == 0) continue;
                job.Triangles.Add(pair.Value);
                materialIndices[job].Add(pair.Key);
            }
            return job.Triangles.Count > 0;
        }

        // which MDL material each submesh of a running job uses
        private readonly Dictionary<Job, List<int>> materialIndices = new Dictionary<Job, List<int>>();

        private string ResolveBaseTexture(Job job, int submesh)
        {
            SourceModel model = job.Model;
            int materialIndex = materialIndices[job][submesh];
            if (materialIndex < 0 || materialIndex >= model.MaterialNames.Count) return null;
            string materialName = model.MaterialNames[materialIndex];

            string vmt = SourceMaterialImportUtility.ResolveSourceVmt(materialName, job.Path);
            for (int i = 0; string.IsNullOrEmpty(vmt) && i < model.TextureDirectories.Count; i++)
                vmt = SourceMaterialImportUtility.ResolveSourceVmt(model.TextureDirectories[i].TrimEnd('/', '\\') + "/" + materialName, job.Path);
            if (string.IsNullOrEmpty(vmt)) { job.Missing[submesh] = true; return null; }

            string texture = null;
            string current = vmt;
            for (int depth = 0; depth < 4 && !string.IsNullOrEmpty(current); depth++)
            {
                SourceVmtData data = SourceVmtData.Parse(File.ReadAllText(current));
                if (string.IsNullOrEmpty(texture)) texture = data.Get("$basetexture");
                if (string.IsNullOrEmpty(texture)) texture = data.Get("$iris");
                job.Cutout[submesh] |= data.Get("$alphatest") == "1" || data.Get("$translucent") == "1";
                if (!string.IsNullOrEmpty(texture)) break;
                string include = data.Get("$include");
                if (string.IsNullOrEmpty(include)) include = data.Get("include");
                current = string.IsNullOrEmpty(include) ? null : SourceMaterialImportUtility.ResolveIncludedVmt(current, include);
            }
            if (string.IsNullOrEmpty(texture)) return null;
            string vtf = SourceMaterialImportUtility.ResolveSourceVtf(vmt, texture, job.Path);
            job.Missing[submesh] = string.IsNullOrEmpty(vtf) && SourceMissing.Expected(texture);
            return vtf;
        }

        /// <summary>Worker thread: decode each VTF and shrink it, a thumbnail never needs more than 256 pixels.</summary>
        private static SmallImage[] DecodeAll(string[] files)
        {
            SmallImage[] result = new SmallImage[files.Length];
            for (int i = 0; i < files.Length; i++)
            {
                if (string.IsNullOrEmpty(files[i])) continue;
                try
                {
                    if (new FileInfo(files[i]).Length > 48L * 1024 * 1024) continue;
                    SourceVtfAtlasImage image = SourceVtfImage.ReadAtlas(File.ReadAllBytes(files[i]));
                    if (image == null || image.Pixels == null || image.Width <= 0 || image.Height <= 0) continue;
                    int step = Mathf.Max(1, Mathf.CeilToInt(Mathf.Max(image.Width, image.Height) / (float)TextureSize));
                    int width = Mathf.Max(1, image.Width / step);
                    int height = Mathf.Max(1, image.Height / step);
                    Color32[] pixels = new Color32[width * height];
                    for (int y = 0; y < height; y++)
                    {
                        int sourceRow = Mathf.Min(image.Height - 1, y * step) * image.Width;
                        for (int x = 0; x < width; x++)
                            pixels[y * width + x] = image.Pixels[sourceRow + Mathf.Min(image.Width - 1, x * step)];
                    }
                    result[i] = new SmallImage { Width = width, Height = height, Pixels = pixels, Columns = image.Columns, Rows = image.Rows };
                }
                catch { }
            }
            return result;
        }

        private void Render(Job job, SmallImage[] images)
        {
            materialIndices.Remove(job);
            Mesh mesh = null;
            List<Material> materials = new List<Material>();
            List<Texture2D> textures = new List<Texture2D>();
            try
            {
                mesh = new Mesh { hideFlags = HideFlags.HideAndDontSave, indexFormat = IndexFormat.UInt32 };
                mesh.SetVertices(job.Positions);
                mesh.SetNormals(job.Normals);
                mesh.SetUVs(0, job.Uvs);
                mesh.subMeshCount = job.Triangles.Count;
                Shader shader = Shader.Find("Standard");
                for (int i = 0; i < job.Triangles.Count; i++)
                {
                    mesh.SetTriangles(job.Triangles[i], i, false);
                    Material material = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                    material.SetFloat("_Glossiness", 0.12f);
                    material.color = new Color(0.6f, 0.6f, 0.6f, 1f);
                    SmallImage image = images != null && i < images.Length ? images[i] : null;
                    if (image != null)
                    {
                        Texture2D texture = new Texture2D(image.Width, image.Height, TextureFormat.RGBA32, true) { hideFlags = HideFlags.HideAndDontSave };
                        texture.SetPixels32(image.Pixels);
                        texture.Apply(true, true);
                        textures.Add(texture);
                        material.mainTexture = texture;
                        material.color = Color.white;
                        if (image.Columns > 1 || image.Rows > 1)
                            material.mainTextureScale = new Vector2(1f / Mathf.Max(1, image.Columns), 1f / Mathf.Max(1, image.Rows));
                        if (job.Cutout != null && i < job.Cutout.Length && job.Cutout[i])
                        {
                            material.SetFloat("_Mode", 1f);
                            material.SetFloat("_Cutoff", 0.4f);
                            material.EnableKeyword("_ALPHATEST_ON");
                            material.renderQueue = (int)RenderQueue.AlphaTest;
                        }
                    }
                    else if (job.Missing != null && i < job.Missing.Length && job.Missing[i])
                    {
                        material.mainTexture = SourceMissing.Texture;
                        material.color = Color.white;
                    }
                    materials.Add(material);
                }
                mesh.RecalculateBounds();

                if (utility == null)
                {
                    utility = new PreviewRenderUtility();
                    utility.camera.fieldOfView = 28f;
                    utility.camera.clearFlags = CameraClearFlags.SolidColor;
                    utility.camera.backgroundColor = new Color(0.2f, 0.2f, 0.2f, 1f);
                    utility.lights[0].intensity = 1.3f;
                    utility.lights[0].transform.rotation = Quaternion.Euler(35f, 150f, 0f);
                    utility.lights[1].intensity = 0.6f;
                    utility.lights[1].transform.rotation = Quaternion.Euler(-20f, -40f, 0f);
                    utility.ambientColor = new Color(0.34f, 0.34f, 0.36f, 1f);
                }

                Bounds bounds = mesh.bounds;
                float radius = Mathf.Max(bounds.extents.magnitude, 0.01f);
                float distance = radius / Mathf.Sin(utility.camera.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.02f;
                Quaternion rotation = Quaternion.Euler(14f, 150f, 0f);
                utility.BeginStaticPreview(new Rect(0f, 0f, Size, Size));
                utility.camera.transform.position = bounds.center + rotation * new Vector3(0f, 0f, -distance);
                utility.camera.transform.rotation = rotation;
                utility.camera.nearClipPlane = Mathf.Max(0.005f, distance - radius * 2f);
                utility.camera.farClipPlane = distance + radius * 4f;
                for (int i = 0; i < materials.Count; i++) utility.DrawMesh(mesh, Matrix4x4.identity, materials[i], i);
                utility.camera.Render();
                Texture2D picture = utility.EndStaticPreview();
                if (picture == null) { failed.Add(job.Path); return; }
                picture.hideFlags = HideFlags.HideAndDontSave;
                Store(job.Path, picture);

                try
                {
                    Directory.CreateDirectory(CacheFolder);
                    File.WriteAllBytes(job.CacheFile, picture.EncodeToPNG());
                }
                catch { }
            }
            catch (Exception)
            {
                failed.Add(job.Path);
            }
            finally
            {
                if (mesh != null) UnityEngine.Object.DestroyImmediate(mesh);
                foreach (Material material in materials) if (material != null) UnityEngine.Object.DestroyImmediate(material);
                foreach (Texture2D texture in textures) if (texture != null) UnityEngine.Object.DestroyImmediate(texture);
            }
        }
    }
}
