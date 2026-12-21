// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using MdlUnityImporter;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

namespace SfmStudio
{
    /// <summary>Folder tree of a mod's models directory (left side of the model browser).</summary>
    internal sealed class SfmFolderTree : TreeView
    {
        private readonly List<string> folderById = new List<string>();
        private string[] folders = new string[0];
        public Action<string> FolderSelected;
        public string RootLabel = "MDL Files";

        public SfmFolderTree(TreeViewState state) : base(state) { rowHeight = 17f; }

        public void SetFolders(string[] sortedFolders)
        {
            folders = sortedFolders ?? new string[0];
            Reload();
            SetExpanded(0, true);
        }

        protected override TreeViewItem BuildRoot()
        {
            TreeViewItem root = new TreeViewItem(-1, -1, "root");
            folderById.Clear();
            Dictionary<string, TreeViewItem> map = new Dictionary<string, TreeViewItem>(StringComparer.OrdinalIgnoreCase);
            TreeViewItem all = new TreeViewItem(0, 0, RootLabel);
            folderById.Add(string.Empty);
            map[string.Empty] = all;
            root.AddChild(all);
            for (int i = 0; i < folders.Length; i++) Ensure(folders[i], map);
            SetupDepthsFromParentsAndChildren(root);
            return root;
        }

        private TreeViewItem Ensure(string folder, Dictionary<string, TreeViewItem> map)
        {
            TreeViewItem item;
            if (map.TryGetValue(folder, out item)) return item;
            int slash = folder.LastIndexOf('/');
            TreeViewItem parent = Ensure(slash < 0 ? string.Empty : folder.Substring(0, slash), map);
            item = new TreeViewItem(folderById.Count, -1, slash < 0 ? folder : folder.Substring(slash + 1));
            folderById.Add(folder);
            map[folder] = item;
            parent.AddChild(item);
            return item;
        }

        protected override bool CanMultiSelect(TreeViewItem item) { return false; }

        // the pane's own colours: a tree view otherwise fills itself with the editor theme's background
        protected override void BeforeRowsGUI()
        {
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(0f, 0f, 10000f, Mathf.Max(totalHeight, 10000f)), SourceStudioStyle.InnerPanelColor);
        }

        protected override void RowGUI(RowGUIArgs args)
        {
            if (Event.current.type == EventType.Repaint)
            {
                bool hover = args.rowRect.Contains(Event.current.mousePosition);
                EditorGUI.DrawRect(args.rowRect, args.selected ? SourceStudioStyle.ActiveTabColor : SourceStudioStyle.InnerPanelColor);
                if (hover && !args.selected) EditorGUI.DrawRect(args.rowRect, SourceStudioStyle.RowHover);
                Rect text = args.rowRect;
                text.xMin += GetContentIndent(args.item);
                (args.selected ? SourceStudioStyle.RowNameSelected : SourceStudioStyle.RowName).Draw(text, args.label, false, false, false, false);
            }
        }

        protected override void SelectionChanged(IList<int> selectedIds)
        {
            if (selectedIds.Count == 0 || FolderSelected == null) return;
            int id = selectedIds[0];
            if (id >= 0 && id < folderById.Count) FolderSelected(folderById[id]);
        }
    }

    /// <summary>
    /// Tools > SFM > SFM Studio. One home for everything Source Filmmaker related in this project:
    /// a model browser wired to the SFM install, plus the material, eye, scene FX and animation tools.
    /// </summary>
    internal sealed partial class SfmStudioWindow : EditorWindow
    {
        private struct Entry
        {
            public int Mod;
            public string Path;
        }

        private static readonly string[] TabNames = { "MODELS", "PARTICLES", "MATERIALS", "EYES", "SCENE FX", "ANIMATION", "VRCHAT", "MAPS", "SETTINGS" };
        private const string AddToSceneKey = "SfmStudio.AddToScene";
        private const string AutoEyesKey = "SfmStudio.AutoEyes";
        private const string IdlePoseKey = "SfmStudio.PoseInIdle";

        [SerializeField] private TreeViewState treeState;
        [SerializeField] private string modFilter = "usermod";
        [SerializeField] private string folderFilter = string.Empty;
        [SerializeField] private string searchText = string.Empty;
        [SerializeField] private bool includeSubfolders = true;
        [SerializeField] private string selectedFullPath;
        [SerializeField] private bool gridView = true;
        [SerializeField] private float thumbnailSize = 112f;

        private readonly Dictionary<string, SfmModelIndex> indices = new Dictionary<string, SfmModelIndex>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> existingCache = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private List<string> mods = new List<string>();
        private readonly List<Entry> visible = new List<Entry>();
        private SfmFolderTree tree;
        private SearchField searchField;
        private SfmModelPreview preview;
        private SfmModelThumbnails thumbnails;
        private int gridColumns = 1;
        private GUIStyle cellNameStyle, cellSelectedStyle;
        private Vector2 listScroll, pageScroll;
        private int selectedRow = -1;
        private bool viewDirty = true;
        private bool treeDirty = true;
        private bool wasScanning;
        private bool scanningForGui;
        private string pendingPreviewPath;
        private double pendingPreviewTime;
        internal string statusMessage = string.Empty;
        private GUIStyle rowStyle, rowSelectedStyle, pathStyle;
        private readonly List<SfmStudioPage> pages = new List<SfmStudioPage>();
        private int activeTab;

        private Rect infoRect;
        [MenuItem("Tools/SFM/SFM Studio", false, 0)]
        public static void Open()
        {
            SfmStudioWindow window = GetWindow<SfmStudioWindow>(false, "SFM Studio", true);
            window.minSize = new Vector2(780f, 540f);
            window.Show();
        }

        private void OnEnable()
        {
            titleContent = SourceStudioStyle.WindowTitle("SFM Studio");
            if (treeState == null) treeState = new TreeViewState();
            tree = new SfmFolderTree(treeState);
            tree.FolderSelected = folder => { folderFilter = folder; viewDirty = true; Repaint(); };
            searchField = new SearchField();
            preview = new SfmModelPreview();
            thumbnails = new SfmModelThumbnails();
            EnsurePages();
            EditorApplication.update += Tick;

            if (!SfmInstall.IsValid(SfmInstall.GameDir))
            {
                string detected = SfmInstall.AutoDetect();
                if (detected != null) SfmInstall.GameDir = detected;
            }
            RefreshMods(false);
            RefreshSelectionState();
        }

        private void OnDisable()
        {
            EditorApplication.update -= Tick;
            if (preview != null) preview.Dispose();
            preview = null;
            if (thumbnails != null) thumbnails.Dispose();
            thumbnails = null;
            foreach (SfmStudioPage page in pages) page.Disable();
            pages.Clear();
        }

        private void RefreshMods(bool rescan)
        {
            mods = SfmInstall.GetMods(SfmInstall.GameDir);
            if (rescan) indices.Clear();
            if (mods.Count > 0 && modFilter != "(all mods)" && !mods.Contains(modFilter)) modFilter = mods[0];
            EnsureIndices(rescan);
            viewDirty = treeDirty = true;
        }

        private IEnumerable<string> ActiveMods()
        {
            if (modFilter == "(all mods)") return mods;
            return mods.Contains(modFilter) ? new[] { modFilter } : new string[0];
        }

        private void EnsureIndices(bool rescan)
        {
            foreach (string mod in ActiveMods())
            {
                SfmModelIndex index;
                if (!indices.TryGetValue(mod, out index))
                {
                    index = new SfmModelIndex(SfmInstall.GameDir, mod);
                    indices[mod] = index;
                    index.Load(rescan);
                }
                else if (rescan && !index.Scanning) index.Load(true);
            }
        }

        private bool AnyScanning()
        {
            foreach (string mod in ActiveMods())
            {
                SfmModelIndex index;
                if (indices.TryGetValue(mod, out index) && index.Scanning) return true;
            }
            return false;
        }

        private void Tick()
        {
            bool scanning = AnyScanning();
            if (scanning || wasScanning)
            {
                if (!scanning) viewDirty = treeDirty = true;
                Repaint();
            }
            wasScanning = scanning;

            if (pendingPreviewPath != null && EditorApplication.timeSinceStartup >= pendingPreviewTime)
            {
                string path = pendingPreviewPath;
                pendingPreviewPath = null;
                if (preview != null) preview.Load(path);
                Repaint();
            }
            if (preview != null && preview.Tick()) Repaint();
            if (thumbnails != null && activeTab == 0 && gridView && thumbnails.Tick()) Repaint();
            EnsurePages();
            foreach (SfmStudioPage page in pages)
                if (page.Tick(page.Tab == TabNames[activeTab])) Repaint();
        }

        // ------------------------------------------------------------------ GUI

        private void OnGUI()
        {
            using (MdlUnityImporter.SourceStudioSkin.Window(position)) DrawWindow();
        }

        private void DrawWindow()
        {
            wantsMouseMove = true;
            if (Event.current.type == EventType.MouseMove) Repaint();
            SourceStudioStyle.Ensure();
            EnsureStyles();
            string gameDir = SfmInstall.GameDir;
            SourceStudioStyle.DrawHeader("SOURCE FILMMAKER  >  UNITY", null, "SFM Studio", "models, maps, particles, materials, eyes, scene FX and VRChat",
                SfmInstall.IsValid(gameDir) ? "SFM CONNECTED" : "NO SFM FOUND",
                SfmInstall.IsValid(gameDir) ? gameDir : "Source Filmmaker was not found. Set its 'game' folder on the SETTINGS tab.");
            int tab = SourceStudioStyle.DrawTabs("SfmStudioWindow", TabNames);
            if (activeTab != tab) { activeTab = tab; RefreshSelectionState(); }

            // Free: MODELS, MATERIALS, SETTINGS, plus the pages that say IsFree (EYES, VRCHAT). The rest are Pro pages.
            SfmStudioPage proPage = IsFreeTab(tab) ? null : FindPage(TabNames[tab]);
            if (!IsFreeTab(tab) && (proPage == null || (!proPage.IsFree && !SfmStudioLicensing.SfmLicense.IsPro)))
            {
                DrawProLocked(TabNames[tab]);
                SourceStudioStyle.DrawFooter("Pro feature", "SFM STUDIO");
                return;
            }

            if (tab == 0)
            {
                DrawModelsTab();
            }
            else if (proPage != null && proPage.OwnScroll)
            {
                proPage.OnGUI();
            }
            else
            {
                pageScroll = EditorGUILayout.BeginScrollView(pageScroll);
                GUILayout.Space(2f);
                if (proPage != null) proPage.OnGUI();
                else if (tab == 2) DrawMaterialsTab();
                else DrawSettingsTab();
                EditorGUILayout.EndScrollView();
            }
            SourceStudioStyle.DrawFooter(statusMessage, "SFM STUDIO");
        }

        /// <summary>Creates the pages the Pro package registered (once each), so they show up in their tabs.</summary>
        private void EnsurePages()
        {
            if (pages.Count == SfmStudioPages.Count) return;
            foreach (SfmStudioPage page in pages) page.Disable();
            pages.Clear();
            foreach (SfmStudioPage page in SfmStudioPages.Create())
            {
                page.Window = this;
                page.Enable();
                pages.Add(page);
            }
        }

        private SfmStudioPage FindPage(string tab)
        {
            EnsurePages();
            foreach (SfmStudioPage page in pages) if (page.Tab == tab) return page;
            return null;
        }

        private static bool IsFreeTab(int tab) { return tab == 0 || tab == 2 || tab == TabNames.Length - 1; }

        /// <summary>Shown in place of a Pro tab on the Free version.</summary>
        private void DrawProLocked(string tabName)
        {
            GUILayout.FlexibleSpace();
            using (new EditorGUILayout.HorizontalScope())
            {
                GUILayout.FlexibleSpace();
                using (new EditorGUILayout.VerticalScope(GUILayout.Width(380f)))
                {
                    if (tabName == "VRCHAT" && !SfmStudioUpdate.SfmStudioUpdater.HasVrchatSdk)
                    {
                        // the free VRChat avatar converter (and Pro's VRChat tools) only load with the VRChat SDK
                        GUILayout.Label("VRCHAT needs the VRChat SDK", SourceStudioStyle.EmptyTitle);
                        GUILayout.Space(4f);
                        GUILayout.Label(SfmStudioUpdate.SfmStudioUpdater.NeedsVrchatSdkMessage, SourceStudioStyle.EmptyHint);
                    }
                    else if (SfmStudioLicensing.SfmLicense.IsPro)
                    {
                        // key is active, but no Pro tabs are loaded: Pro is missing, still installing, or failed to load
                        SfmStudioUpdate.ProState ps = SfmStudioUpdate.SfmStudioUpdater.Pro;
                        bool busy = ps == SfmStudioUpdate.ProState.Checking || ps == SfmStudioUpdate.ProState.Downloading || ps == SfmStudioUpdate.ProState.Installing;
                        string installed = SfmStudioUpdate.SfmStudioUpdater.InstalledProVersion;
                        EnsurePages();
                        bool proLoaded = pages.Exists(p => !p.IsFree);   // the free EYES / VRCHAT pages load without Pro
                        bool needsSdk = proLoaded && !SfmStudioUpdate.SfmStudioUpdater.HasVrchatSdk;   // Pro is fine, just no VRChat SDK for this tab
                        bool brokenInstall = !busy && !needsSdk && installed != null && installed != "dev";
                        GUILayout.Label(busy ? "Installing SFM Studio Pro..." : needsSdk ? tabName + " needs the VRChat SDK" : brokenInstall ? "SFM Studio Pro didn't load" : "Get SFM Studio Pro", SourceStudioStyle.EmptyTitle);
                        GUILayout.Space(4f);
                        GUILayout.Label(busy ? (SfmStudioUpdate.SfmStudioUpdater.ProMessage ?? "Downloading...")
                            : needsSdk ? SfmStudioUpdate.SfmStudioUpdater.NeedsVrchatSdkMessage
                            : brokenInstall ? "Pro v" + installed + " is in the project, but Unity couldn't load it. The Console shows why (look for 'SfmStudio.Editor'). Reinstalling usually fixes it."
                            : SfmStudioUpdate.SfmStudioUpdater.ProMessage ?? "Your key is active. Download Pro to unlock " + tabName + " and every other tool.", SourceStudioStyle.EmptyHint);
                        GUILayout.Space(12f);
                        if (!needsSdk)
                        using (new EditorGUILayout.HorizontalScope())
                        {
                            GUILayout.FlexibleSpace();
                            using (new EditorGUI.DisabledScope(busy))
                                if (GUILayout.Button(busy ? "Working..." : brokenInstall ? "Reinstall Pro" : "Download Pro", SourceStudioStyle.Primary, GUILayout.Width(160f), GUILayout.Height(30f)))
                                {
                                    if (brokenInstall) SfmStudioUpdate.SfmStudioUpdater.InstallPro();
                                    else SfmStudioUpdate.SfmStudioUpdater.CheckPro(true);
                                }
                            GUILayout.FlexibleSpace();
                        }
                    }
                    else
                    {
                    GUILayout.Label(tabName + " is a Pro feature", SourceStudioStyle.EmptyTitle);
                    GUILayout.Space(4f);
                    GUILayout.Label("The Free version imports MDL models, VTF textures and VMT materials with the Source shaders, sets up SFM eyes "
                        + "and converts avatars for VRChat. A Pro key (" + SfmStudioLicensing.SfmLicense.Price
                        + ", one PC) unlocks particles, scene FX, animation, maps, PCF effects on avatars and Quest builds.", SourceStudioStyle.EmptyHint);
                    GUILayout.Space(12f);
                    using (new EditorGUILayout.HorizontalScope())
                    {
                        GUILayout.FlexibleSpace();
                        if (GUILayout.Button("Buy Pro Key", SourceStudioStyle.Primary, GUILayout.Width(140f), GUILayout.Height(30f)))
                            Application.OpenURL(SfmStudioLicensing.SfmLicense.BuyUrl);
                        GUILayout.Space(8f);
                        if (GUILayout.Button("Enter Key", SourceStudioStyle.Button, GUILayout.Width(140f), GUILayout.Height(30f)))
                            SfmStudioLicensing.SfmLicense.GatePro(tabName);
                        GUILayout.FlexibleSpace();
                    }
                    }
                }
                GUILayout.FlexibleSpace();
            }
            GUILayout.FlexibleSpace();
        }

        private void EnsureStyles()
        {
            // every style is checked: Unity keeps some of these alive across a script reload and not others
            if (rowStyle != null && rowSelectedStyle != null && pathStyle != null && cellNameStyle != null && cellSelectedStyle != null) return;
            rowStyle = new GUIStyle(EditorStyles.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(6, 4, 0, 0), richText = false };
            rowSelectedStyle = new GUIStyle(rowStyle) { normal = { textColor = Color.white } };
            pathStyle = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, normal = { textColor = SourceStudioStyle.MutedText } };
            cellNameStyle = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, alignment = TextAnchor.UpperCenter, clipping = TextClipping.Clip, normal = { textColor = new Color(0.86f, 0.86f, 0.86f, 1f) } };
            cellSelectedStyle = new GUIStyle(cellNameStyle) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
        }

        // ------------------------------------------------------------------ MODELS

        private void DrawModelsTab()
        {
            if (!SfmInstall.IsValid(SfmInstall.GameDir))
            {
                DrawConnectSection();
                return;
            }

            // sample once per GUI pass so Layout and Repaint always draw the same controls
            if (Event.current.type == EventType.Layout) scanningForGui = AnyScanning();
            if (viewDirty && !scanningForGui) RebuildView();

            // ---- top bar
            EditorGUILayout.BeginHorizontal(SourceStudioStyle.Toolbar);
            GUILayout.Label("Mod", SourceStudioStyle.ToolLabel, GUILayout.Width(30));
            List<string> options = new List<string>(mods);
            options.Add("(all mods)");
            int current = Mathf.Max(0, options.IndexOf(modFilter));
            int next = EditorGUILayout.Popup(current, options.ToArray(), GUILayout.Width(170));
            if (next != current || (options.Count > 0 && options[next] != modFilter))
            {
                modFilter = options[next];
                folderFilter = string.Empty;
                EnsureIndices(false);
                viewDirty = treeDirty = true;
            }
            GUILayout.Space(4);
            if (GUILayout.Button(new GUIContent("Rescan", "Index this mod's models again"), SourceStudioStyle.Segment, GUILayout.Width(64)))
            {
                existingCache.Clear();
                EnsureIndices(true);
                viewDirty = treeDirty = true;
            }
            GUILayout.Space(8);
            bool subfolders = GUILayout.Toggle(includeSubfolders, new GUIContent(includeSubfolders ? "Subfolders: On" : "Subfolders: Off", "Also list models in folders below the selected one"),
                includeSubfolders ? SourceStudioStyle.ActiveSegment : SourceStudioStyle.Segment, GUILayout.Width(112));
            if (subfolders != includeSubfolders) { includeSubfolders = subfolders; viewDirty = true; }
            GUILayout.Space(10);
            GUILayout.Label("Search", SourceStudioStyle.ToolLabel, GUILayout.Width(48));
            Rect searchRect = GUILayoutUtility.GetRect(100, 2000, 20, 20);
            searchRect.y += 2f;
            string search = searchField.OnGUI(searchRect, searchText);
            if (search != searchText) { searchText = search; viewDirty = true; }
            EditorGUILayout.EndHorizontal();

            if (scanningForGui)
            {
                int found = 0;
                foreach (string mod in ActiveMods()) { SfmModelIndex index; if (indices.TryGetValue(mod, out index)) found += index.Found; }
                EditorGUILayout.HelpBox("Indexing models in the SFM folder... " + found.ToString("N0") + " found so far. This only happens the first time (or on Rescan).", MessageType.Info);
                return;
            }

            // ---- three panes: folders | list | preview
            Rect area = GUILayoutUtility.GetRect(100, 4000, 200, 4000);
            float treeWidth = Mathf.Clamp(area.width * 0.22f, 150f, 260f);
            float previewWidth = Mathf.Clamp(area.width * 0.36f, 240f, 520f);
            Rect treeRect = new Rect(area.x, area.y, treeWidth, area.height);
            Rect listRect = new Rect(treeRect.xMax + 4, area.y, area.width - treeWidth - previewWidth - 8, area.height);
            Rect previewRect = new Rect(listRect.xMax + 4, area.y, previewWidth, area.height);

            DrawFolderPane(treeRect, "FOLDERS", modFilter);
            SourceStudioStyle.Pane(listRect);
            DrawList(listRect);
            DrawPreviewPane(previewRect);
        }

        private void DrawFolderPane(Rect rect, string title, string detail)
        {
            const float headerHeight = 22f;
            SourceStudioStyle.Pane(rect);
            SourceStudioStyle.PaneHeader(new Rect(rect.x, rect.y, rect.width, headerHeight), title, detail);
            if (treeDirty) RebuildTree();
            tree.OnGUI(new Rect(rect.x + 1, rect.y + headerHeight, rect.width - 2, rect.height - headerHeight - 1));
        }

        internal void DrawConnectSection()
        {
            SourceStudioStyle.BeginSection("CONNECT SOURCE FILMMAKER", "Point SFM Studio at SourceFilmmaker/game to browse your models and particles here");
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Auto Detect", SourceStudioStyle.ActiveButton)) DetectGameDir();
            if (GUILayout.Button("Browse For 'game' Folder...", SourceStudioStyle.Button)) BrowseGameDir();
            EditorGUILayout.EndHorizontal();
            SourceStudioStyle.EndSection();
        }

        private void RebuildTree()
        {
            treeDirty = false;
            HashSet<string> folders = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string mod in ActiveMods())
            {
                SfmModelIndex index;
                if (!indices.TryGetValue(mod, out index)) continue;
                string[] paths = index.Paths;
                for (int i = 0; i < paths.Length; i++)
                {
                    int slash = paths[i].LastIndexOf('/');
                    if (slash > 0) folders.Add(paths[i].Substring(0, slash));
                }
            }
            string[] sorted = folders.ToArray();
            Array.Sort(sorted, StringComparer.OrdinalIgnoreCase);
            tree.SetFolders(sorted);
        }

        private void RebuildView()
        {
            viewDirty = false;
            visible.Clear();
            string[] tokens = (searchText ?? string.Empty).Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string prefix = string.IsNullOrEmpty(folderFilter) ? null : folderFilter + "/";
            for (int m = 0; m < mods.Count; m++)
            {
                if (modFilter != "(all mods)" && mods[m] != modFilter) continue;
                SfmModelIndex index;
                if (!indices.TryGetValue(mods[m], out index)) continue;
                string[] paths = index.Paths;
                for (int i = 0; i < paths.Length; i++)
                {
                    string path = paths[i];
                    if (prefix != null)
                    {
                        if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                        if (!includeSubfolders && path.IndexOf('/', prefix.Length) >= 0) continue;
                    }
                    else if (!includeSubfolders && path.IndexOf('/') >= 0) continue;

                    bool match = true;
                    for (int t = 0; t < tokens.Length && match; t++)
                        match = path.IndexOf(tokens[t], StringComparison.OrdinalIgnoreCase) >= 0;
                    if (match) visible.Add(new Entry { Mod = m, Path = path });
                }
            }
            selectedRow = -1;
            if (!string.IsNullOrEmpty(selectedFullPath))
                for (int i = 0; i < visible.Count; i++)
                    if (string.Equals(FullPath(visible[i]), selectedFullPath, StringComparison.OrdinalIgnoreCase)) { selectedRow = i; break; }
        }

        private string FullPath(Entry entry)
        {
            return Path.Combine(SfmInstall.GameDir, mods[entry.Mod], "models", entry.Path).Replace('\\', '/');
        }

        private void DrawList(Rect rect)
        {
            const float rowHeight = 20f;
            const float headerHeight = 22f;
            Rect header = new Rect(rect.x, rect.y, rect.width, headerHeight);
            SourceStudioStyle.PaneHeader(header, "MODELS", visible.Count.ToString("N0") + (string.IsNullOrEmpty(folderFilter) ? " files" : " in " + folderFilter));
            // view switch: pictures (default) or the plain file list
            Rect gridButton = new Rect(header.xMax - 64, header.y + 3, 60, 16);
            Rect listButton = new Rect(gridButton.x - 40, header.y + 3, 40, 16);
            if (GUI.Button(listButton, "List", gridView ? SourceStudioStyle.MiniSegment : SourceStudioStyle.MiniActiveSegment)) gridView = false;
            if (GUI.Button(gridButton, "Pictures", gridView ? SourceStudioStyle.MiniActiveSegment : SourceStudioStyle.MiniSegment)) gridView = true;

            Rect body = new Rect(rect.x + 1, rect.y + headerHeight, rect.width - 2, rect.height - headerHeight - 1);
            if (gridView)
            {
                Rect sliderRect = new Rect(listButton.x - 96, header.y + 3, 88, 16);
                if (sliderRect.x > header.x + 190)
                    thumbnailSize = SourceStudioStyle.Slider(sliderRect, thumbnailSize, 64f, 220f);
                DrawGrid(body);
                return;
            }

            Rect content = new Rect(0, 0, body.width - 16, visible.Count * rowHeight);
            HandleListKeys(body, rowHeight);
            listScroll = GUI.BeginScrollView(body, listScroll, content);
            int first = Mathf.Max(0, Mathf.FloorToInt(listScroll.y / rowHeight));
            int last = Mathf.Min(visible.Count - 1, first + Mathf.CeilToInt(body.height / rowHeight) + 1);
            for (int i = first; i <= last; i++)
            {
                Entry entry = visible[i];
                Rect row = new Rect(0, i * rowHeight, content.width, rowHeight);
                bool selected = i == selectedRow;
                SourceStudioStyle.FileRow(row, i, selected, modFilter == "(all mods)" ? mods[entry.Mod] : null, entry.Path, IsInProject(entry));

                Event current = Event.current;
                if (current.type == EventType.MouseDown && current.button == 0 && row.Contains(current.mousePosition))
                {
                    Select(i);
                    if (current.clickCount == 2) ImportSelected();
                    current.Use();
                    GUI.FocusControl(null);
                }
            }
            GUI.EndScrollView();
        }

        /// <summary>Picture view: every model in the list is drawn as a thumbnail, so nothing has to be clicked to see it.</summary>
        private void DrawGrid(Rect body)
        {
            const float gap = 8f;
            const float labelHeight = 30f;
            float cell = Mathf.Clamp(thumbnailSize, 64f, 220f);
            float usable = body.width - 16f;
            gridColumns = Mathf.Max(1, Mathf.FloorToInt((usable + gap) / (cell + gap)));
            float cellWidth = (usable - gap * (gridColumns + 1)) / gridColumns;
            float cellHeight = cellWidth + labelHeight;
            float rowHeight = cellHeight + gap;
            int rows = Mathf.CeilToInt(visible.Count / (float)gridColumns);
            Rect content = new Rect(0, 0, usable, rows * rowHeight + gap);

            HandleGridKeys(body, rowHeight);
            listScroll = GUI.BeginScrollView(body, listScroll, content);
            int firstRow = Mathf.Max(0, Mathf.FloorToInt(listScroll.y / rowHeight));
            int lastRow = Mathf.Min(rows - 1, firstRow + Mathf.CeilToInt(body.height / rowHeight) + 1);
            Event current = Event.current;
            for (int row = firstRow; row <= lastRow; row++)
            {
                for (int column = 0; column < gridColumns; column++)
                {
                    int index = row * gridColumns + column;
                    if (index >= visible.Count) break;
                    Entry entry = visible[index];
                    string full = FullPath(entry);
                    Rect cellRect = new Rect(gap + column * (cellWidth + gap), gap + row * rowHeight, cellWidth, cellHeight);
                    Rect picture = new Rect(cellRect.x, cellRect.y, cellWidth, cellWidth);
                    bool selected = index == selectedRow;

                    if (current.type == EventType.Repaint)
                    {
                        bool hover = cellRect.Contains(current.mousePosition);
                        SourceStudioStyle.Cell.Draw(cellRect, false, false, selected, hover);
                        Rect inner = new Rect(picture.x + 4, picture.y + 4, picture.width - 8, picture.height - 6);
                        SourceStudioStyle.ViewportBack(inner);
                        Texture2D thumbnail = thumbnails != null ? thumbnails.Get(full) : null;
                        if (thumbnail != null) GUI.DrawTexture(new Rect(inner.x + 1, inner.y + 1, inner.width - 2, inner.height - 2), thumbnail, ScaleMode.ScaleToFit, true);
                        else GUI.Label(inner, thumbnails != null && thumbnails.HasFailed(full) ? "no preview" : "...", SourceStudioStyle.Corner);
                        if (IsInProject(entry))
                            SourceStudioStyle.Badge(new Rect(inner.x + 4, inner.y + 4, 0, 12), "IMPORTED", new Color(0.55f, 0.78f, 0.45f, 1f));
                    }

                    string fileName = Path.GetFileNameWithoutExtension(entry.Path);
                    GUI.Label(new Rect(cellRect.x + 3, picture.yMax + 1, cellWidth - 6, labelHeight - 2),
                        new GUIContent(fileName, mods[entry.Mod] + " / " + entry.Path), selected ? cellSelectedStyle : cellNameStyle);

                    if (current.type == EventType.MouseDown && current.button == 0 && cellRect.Contains(current.mousePosition))
                    {
                        Select(index);
                        if (current.clickCount == 2) ImportSelected();
                        current.Use();
                        GUI.FocusControl(null);
                    }
                }
            }
            GUI.EndScrollView();
        }

        private void HandleGridKeys(Rect body, float rowHeight)
        {
            Event current = Event.current;
            if (current.type != EventType.KeyDown || visible.Count == 0 || EditorGUIUtility.editingTextField) return;
            int target;
            if (current.keyCode == KeyCode.RightArrow) target = Mathf.Min(visible.Count - 1, selectedRow + 1);
            else if (current.keyCode == KeyCode.LeftArrow) target = Mathf.Max(0, selectedRow - 1);
            else if (current.keyCode == KeyCode.DownArrow) target = Mathf.Min(visible.Count - 1, selectedRow + gridColumns);
            else if (current.keyCode == KeyCode.UpArrow) target = Mathf.Max(0, selectedRow - gridColumns);
            else if (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter) { ImportSelected(); current.Use(); return; }
            else return;
            Select(target);
            float top = (target / Mathf.Max(1, gridColumns)) * rowHeight;
            if (top < listScroll.y) listScroll.y = top;
            else if (top + rowHeight > listScroll.y + body.height) listScroll.y = top + rowHeight - body.height;
            current.Use();
        }

        private void HandleListKeys(Rect body, float rowHeight)
        {
            Event current = Event.current;
            if (current.type != EventType.KeyDown || visible.Count == 0 || EditorGUIUtility.editingTextField) return;
            int target = selectedRow;
            if (current.keyCode == KeyCode.DownArrow) target = Mathf.Min(visible.Count - 1, selectedRow + 1);
            else if (current.keyCode == KeyCode.UpArrow) target = Mathf.Max(0, selectedRow - 1);
            else if (current.keyCode == KeyCode.Return || current.keyCode == KeyCode.KeypadEnter) { ImportSelected(); current.Use(); return; }
            else return;
            Select(target);
            float top = target * rowHeight;
            if (top < listScroll.y) listScroll.y = top;
            else if (top + rowHeight > listScroll.y + body.height) listScroll.y = top + rowHeight - body.height;
            current.Use();
        }

        private bool IsInProject(Entry entry)
        {
            string full = FullPath(entry);
            string cached;
            if (!existingCache.TryGetValue(full, out cached))
            {
                cached = SfmModelImport.FindExisting(full) ?? string.Empty;
                existingCache[full] = cached;
            }
            return cached.Length > 0;
        }

        private void Select(int row)
        {
            if (row < 0 || row >= visible.Count) return;
            selectedRow = row;
            selectedFullPath = FullPath(visible[row]);
            // small delay so holding an arrow key does not load every model on the way
            pendingPreviewPath = selectedFullPath;
            pendingPreviewTime = EditorApplication.timeSinceStartup + 0.12;
            Repaint();
        }

        private void DrawPreviewPane(Rect rect)
        {
            const float infoHeight = 150f, headerHeight = 22f;
            bool hasSelection = !string.IsNullOrEmpty(selectedFullPath) && selectedRow >= 0;
            Rect header = new Rect(rect.x, rect.y, rect.width, headerHeight);
            Rect view = new Rect(rect.x, header.yMax, rect.width, Mathf.Max(60f, rect.height - infoHeight - headerHeight - 4));
            SourceStudioStyle.ViewportBack(view);
            SourceStudioStyle.PaneHeader(header, "PREVIEW", hasSelection ? Path.GetFileNameWithoutExtension(selectedFullPath) : null);
            if (hasSelection && preview != null && preview.HasMesh) preview.Draw(view);
            else if (!hasSelection)
                SourceStudioStyle.EmptyState(view, "No model selected", "Click a model to see it here.\nDrag to orbit, scroll to zoom. Double-click or press Enter to bring it into Unity.");
            else
            {
                bool failed = preview != null && !string.IsNullOrEmpty(preview.Error);
                SourceStudioStyle.EmptyState(view, failed ? "Can't preview this model" : "Loading preview...", failed ? preview.Error : null);
            }
            if (preview != null && preview.HasMesh && preview.LoadingTextures)
                GUI.Label(new Rect(view.x + 6, view.yMax - 18, view.width, 16), "loading textures...", SourceStudioStyle.Subtitle);

            Rect info = new Rect(rect.x, view.yMax + 4, rect.width, infoHeight);
            if (Event.current.type == EventType.Repaint)
            {
                SourceStudioStyle.Card.Draw(info, false, false, false, false);
            }
            // the area rect only exists after layout (it is 1x1 in the Layout pass), so lay out with the last real one
            if (Event.current.type != EventType.Layout) infoRect = info;
            else if (infoRect.width > 1f) info = infoRect;
            GUILayout.BeginArea(new Rect(info.x + 10, info.y + 6, info.width - 18, info.height - 10));
            if (hasSelection)
            {
                GUILayout.Label(Path.GetFileName(selectedFullPath), SourceStudioStyle.Title);
                GUILayout.Label(selectedFullPath, pathStyle);
                if (preview != null && !string.IsNullOrEmpty(preview.Info)) GUILayout.Label(preview.Info, SourceStudioStyle.Caption);
                GUILayout.FlexibleSpace();

                EditorGUILayout.BeginHorizontal();
                bool addToScene = GUILayout.Toggle(EditorPrefs.GetBool(AddToSceneKey, true), " Add to scene");
                bool autoEyes = GUILayout.Toggle(EditorPrefs.GetBool(AutoEyesKey, true), " Set up SFM eyes");
                bool idlePose = GUILayout.Toggle(EditorPrefs.GetBool(IdlePoseKey, false),
                    new GUIContent(" Idle pose", "On: the model comes in posed in its idle sequence (like the SFM model viewer).\nOff: it comes in in its rest pose (A/T-pose).\nChanging this on a model that is already imported re-imports just the model; materials stay."));
                EditorPrefs.SetBool(AddToSceneKey, addToScene);
                EditorPrefs.SetBool(AutoEyesKey, autoEyes);
                EditorPrefs.SetBool(IdlePoseKey, idlePose);
                EditorGUILayout.EndHorizontal();

                EditorGUILayout.BeginHorizontal();
                string existing;
                existingCache.TryGetValue(selectedFullPath, out existing);
                bool inProject = !string.IsNullOrEmpty(existing);
                if (GUILayout.Button(inProject ? (addToScene ? "Add To Scene" : "Select In Project") : "Open  (Import To Unity)", SourceStudioStyle.ActiveButton))
                    ImportSelected();
                if (GUILayout.Button("Show In Explorer", SourceStudioStyle.Button, GUILayout.Width(120)))
                    EditorUtility.RevealInFinder(selectedFullPath);
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                GUILayout.Label("Model Info", SourceStudioStyle.CardTitle);
                GUILayout.Label("Pick a model from the list. Its file, size and import buttons appear here.", SourceStudioStyle.Caption);
            }
            GUILayout.EndArea();
        }

        private void ImportSelected()
        {
            if (string.IsNullOrEmpty(selectedFullPath) || !File.Exists(selectedFullPath)) return;
            string path = selectedFullPath;
            bool addToScene = EditorPrefs.GetBool(AddToSceneKey, true);
            bool autoEyes = EditorPrefs.GetBool(AutoEyesKey, true);
            bool idlePose = EditorPrefs.GetBool(IdlePoseKey, false);
            // run after this GUI pass: importing refreshes the asset database
            EditorApplication.delayCall += () =>
            {
                string message;
                GameObject asset = SfmModelImport.Import(path, idlePose, out message);
                statusMessage = message;
                existingCache.Remove(path);
                if (asset != null)
                {
                    if (addToScene) SfmModelImport.AddToScene(asset, autoEyes);
                    else { Selection.activeObject = asset; EditorGUIUtility.PingObject(asset); }
                }
                else EditorUtility.DisplayDialog("SFM Studio", message, "OK");
                Debug.Log("SFM Studio: " + message);
                Repaint();
            };
        }

        // ------------------------------------------------------------------ layout helpers (tool tabs)

        /// <summary>One button in an action grid: label, hover tip, what it does, and whether it is the main action.</summary>
        internal struct Act
        {
            public string Label, Tip;
            public Action Do;
            public bool Primary, Enabled;
        }

        internal static Act A(string label, string tip, Action action, bool primary = false, bool enabled = true)
        {
            return new Act { Label = label, Tip = tip, Do = action, Primary = primary, Enabled = enabled };
        }

        private float columnWidth = 600f;

        /// <summary>Two side-by-side columns when the window is wide, stacked otherwise.</summary>
        internal void Columns(Action left, Action right)
        {
            float total = position.width - 26f;
            if (total >= 860f)
            {
                float width = Mathf.Floor((total - 6f) * 0.5f);
                columnWidth = width;
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.BeginVertical(GUILayout.Width(width));
                left();
                EditorGUILayout.EndVertical();
                GUILayout.Space(6f);
                EditorGUILayout.BeginVertical(GUILayout.Width(width));
                right();
                EditorGUILayout.EndVertical();
                EditorGUILayout.EndHorizontal();
            }
            else
            {
                columnWidth = total;
                left();
                right();
            }
        }

        /// <summary>Buttons in an even grid that wraps to the column width, so labels never get squashed.</summary>
        internal void Actions(params Act[] acts)
        {
            float inner = columnWidth - 29f;
            int perRow = Mathf.Clamp(Mathf.FloorToInt((inner + 3f) / 180f), 1, Mathf.Max(1, acts.Length));
            float cell = Mathf.Floor((inner - (perRow - 1) * 3f) / perRow);
            for (int start = 0; start < acts.Length; start += perRow)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = start; i < Mathf.Min(acts.Length, start + perRow); i++)
                {
                    Act act = acts[i];
                    using (new EditorGUI.DisabledScope(!act.Enabled))
                    {
                        if (GUILayout.Button(new GUIContent(act.Label, act.Tip), act.Primary ? SourceStudioStyle.ActiveButton : SourceStudioStyle.Button, GUILayout.Width(cell)))
                            Defer(act.Label, act.Do);
                    }
                }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
        }

        /// <summary>Runs a tool after this GUI pass (tools open windows, dialogs and refresh assets), reporting failures in the status bar.</summary>
        internal void Defer(string label, Action action)
        {
            EditorApplication.delayCall += () =>
            {
                try { action(); }
                catch (Exception e)
                {
                    Debug.LogException(e);
                    statusMessage = label + " failed: " + e.Message;
                }
                RefreshSelectionState();
                Repaint();
            };
        }

        internal static void Hint(string text)
        {
            GUILayout.Label(text, SourceStudioStyle.Caption);
        }

        // selection checks that touch the disk are cached per selection, not run every repaint
        private bool canRebuildMaterials;
        private int standardConvertible, standardConverted;

        private void OnSelectionChange()
        {
            RefreshSelectionState();
            Repaint();
        }

        private void RefreshSelectionState()
        {
            try { canRebuildMaterials = SourceMaterialRebuildMenu.RebuildValidate(); }
            catch (Exception) { canRebuildMaterials = false; }
            standardConvertible = standardConverted = 0;
            if (activeTab != 2) return; // a selected folder can hold many materials; only the MATERIALS tab needs them
            foreach (Material material in SourceStandardMaterials.CollectSelected())
            {
                if (SourceStandardMaterials.CanConvert(material)) standardConvertible++;
                else if (SourceStandardMaterials.IsConverted(material)) standardConverted++;
            }
        }

        // ------------------------------------------------------------------ MATERIALS

        private void DrawMaterialsTab()
        {
            Columns(() =>
            {
                int generic = CountSelectedMaterials("Source/SourceGeneric");
                int unlit = CountSelectedMaterials("Source/UnlitGeneric");
                SourceStudioStyle.BeginSection("SELECTED MATERIALS", "Changes only the materials selected in the Project window. Undo works.");
                SourceStudioStyle.DrawStats(generic + " SourceGeneric", unlit + " UnlitGeneric");
                EditorGUILayout.Space(4);
                Actions(
                    A("Accurate Shading ON", "Masked phong, exponent maps and rim masks, like SFM", () => SetOnSelected("Source/SourceGeneric", "_SFMShading", 1f), true, generic > 0),
                    A("Accurate Shading OFF", "Back to the simpler Unity-style shading", () => SetOnSelected("Source/SourceGeneric", "_SFMShading", 0f), false, generic > 0),
                    A("Unlit: Show In Fog / AO", "Solid unlit materials write depth so SFM Fog and AO see them", () => SetOnSelected("Source/UnlitGeneric", "_SFMDepthWrite", 1f), false, unlit > 0),
                    A("Unlit: Hide From Fog / AO", "Unlit material is ignored by SFM Fog and AO", () => SetOnSelected("Source/UnlitGeneric", "_SFMDepthWrite", 0f), false, unlit > 0));
                if (generic + unlit == 0) Hint("Select one or more Source materials in the Project window to use these.");
                else Hint("Newly imported models already get Accurate Shading. Older materials keep their look until you switch them here.");
                SourceStudioStyle.EndSection();

                SourceStudioStyle.BeginSection("UNITY STANDARD", "Swap Source materials for Unity's own Standard shader, and back");
                SourceStudioStyle.DrawStats(standardConvertible + " can be Standard", standardConverted + " made Standard");
                EditorGUILayout.Space(4);
                Actions(
                    A("Make Standard", "Selected materials, folders or models: textures, normals, shine, glow and transparency carry over", () => statusMessage = SourceStandardMaterials.ConvertSelected(), true, standardConvertible > 0),
                    A("Back To Source", "Puts materials made Standard here back to how they were", () => statusMessage = SourceStandardMaterials.RestoreSelected(), false, standardConverted > 0));
                SourceSfmImportOptions.StandardMaterials = EditorGUILayout.ToggleLeft("New models come in with Standard materials", SourceSfmImportOptions.StandardMaterials);
                Hint("Select a model, a folder or materials. Eyes, glass, water and additive glows stay Source: Standard can't draw them.");
                SourceStudioStyle.EndSection();
            }, () =>
            {
                SourceStudioStyle.BeginSection("IMPORT & REBUILD", "Bring Source materials and textures into the project");
                Actions(
                    A("Import VMT Materials...", "Convert .vmt / .vtf files into Unity materials", global::SourceVMTUnity2022.SourceVmtImporterWindow.Open, true),
                    A("Animated Texture Atlas", "Pack numbered frames into one flipbook texture", global::SourceVMTUnity2022.SourceVmtAtlasBuilderWindow.OpenWindow),
                    A("Source Resource Folders...", "Where Source textures and materials are looked up", () => Run("Assets/Source Resource Folders...")),
                    A("Rebuild From SFM", "Rebuild the selected imported model's materials from the SFM install", SourceMaterialRebuildMenu.Rebuild, false, canRebuildMaterials));
                if (!canRebuildMaterials) Hint("Rebuild From SFM: select an imported model (in the scene or the Project window).");
                SourceStudioStyle.EndSection();

                SourceStudioStyle.BeginSection("REPAIR", "Fix blend modes on imported SourceGeneric materials");
                Actions(
                    A("Diagnose", "List problem materials in the Console", SourceGenericBlendModeFixV2.DiagnoseMaterials),
                    A("Selected -> Additive", "Make the selected materials additive light (glows, flares)", SourceGenericBlendModeFixV2.SetSelectedMaterialsToAdditive),
                    A("Repair ALL Materials", "Rewrites blend settings on every imported Source material, including edited ones", () =>
                    {
                        if (EditorUtility.DisplayDialog("SFM Studio", "This changes blend settings on every imported Source material, including ones you edited. Continue?", "Repair all", "Cancel"))
                            SourceGenericBlendModeFixV2.RepairAllMaterials();
                    }));
                SourceStudioStyle.EndSection();
            });
        }

        private static int CountSelectedMaterials(string shaderName)
        {
            int count = 0;
            foreach (UnityEngine.Object selected in Selection.objects)
            {
                Material material = selected as Material;
                if (material != null && material.shader != null && material.shader.name == shaderName) count++;
            }
            return count;
        }

        private void SetOnSelected(string shaderName, string property, float value)
        {
            int count = 0;
            foreach (UnityEngine.Object selected in Selection.objects)
            {
                Material material = selected as Material;
                if (material == null || material.shader == null || material.shader.name != shaderName || !material.HasProperty(property)) continue;
                Undo.RecordObject(material, "SFM Studio material change");
                material.SetFloat(property, value);
                EditorUtility.SetDirty(material);
                count++;
            }
            statusMessage = "Set " + property + " = " + value + " on " + count + " selected material(s).";
        }

        // ------------------------------------------------------------------ SETTINGS

        private void DrawSettingsTab()
        {
            columnWidth = position.width - 26f;
            bool linked = SfmInstall.IsValid(SfmInstall.GameDir);
            SourceStudioStyle.BeginSection("SOURCE FILMMAKER LINK", "The SourceFilmmaker/game folder that holds usermod, workshop, tf, hl2 ...", linked ? 1 : 0);
            EditorGUILayout.SelectableLabel(string.IsNullOrEmpty(SfmInstall.GameDir) ? "(not set)" : SfmInstall.GameDir, EditorStyles.textField, GUILayout.Height(20));
            EditorGUILayout.Space(2);
            Actions(
                A("Auto Detect", "Look for SFM in your Steam libraries", DetectGameDir, !linked),
                A("Browse...", "Pick the SourceFilmmaker/game folder", BrowseGameDir),
                A("Rescan Models", "Index every model again", () => { existingCache.Clear(); RefreshMods(true); }));
            foreach (SfmStudioPage page in pages) page.DrawLinkSettings();
            if (mods.Count > 0) Hint("Mods with models: " + string.Join(", ", mods.ToArray()));
            SourceStudioStyle.EndSection();

            SourceStudioStyle.BeginSection("IMPORT", "How models opened from the browser come into Unity");
            EditorGUILayout.BeginHorizontal();
            string destination = EditorGUILayout.TextField("Import into folder", SfmModelImport.DestinationRoot);
            if (destination != SfmModelImport.DestinationRoot && destination.StartsWith("Assets")) SfmModelImport.DestinationRoot = destination;
            if (GUILayout.Button("...", GUILayout.Width(28)))
            {
                string picked = EditorUtility.OpenFolderPanel("Import SFM models into", Application.dataPath, string.Empty);
                string dataPath = Application.dataPath.Replace('\\', '/');
                if (!string.IsNullOrEmpty(picked) && picked.Replace('\\', '/').StartsWith(dataPath, StringComparison.OrdinalIgnoreCase))
                    SfmModelImport.DestinationRoot = "Assets" + picked.Replace('\\', '/').Substring(dataPath.Length);
            }
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.Space(4);
            GUILayout.Label("After import", SourceStudioStyle.Section);
            EditorPrefs.SetBool(AddToSceneKey, EditorGUILayout.ToggleLeft("Add the model to the open scene", EditorPrefs.GetBool(AddToSceneKey, true)));
            EditorPrefs.SetBool(IdlePoseKey, EditorGUILayout.ToggleLeft("Import models in their idle pose (off: rest / A-T pose)", EditorPrefs.GetBool(IdlePoseKey, false)));
            if (SfmModelImport.AfterAddToScene != null) EditorPrefs.SetBool(AutoEyesKey, EditorGUILayout.ToggleLeft("Set up SFM eyes when the model has eyeballs", EditorPrefs.GetBool(AutoEyesKey, true)));
            EditorGUILayout.Space(4);
            GUILayout.Label("New materials", SourceStudioStyle.Section);
            SourceSfmImportOptions.AccurateShading = EditorGUILayout.ToggleLeft("SFM Accurate Shading (masked phong, exponent maps, rim masks)", SourceSfmImportOptions.AccurateShading);
            SourceSfmImportOptions.StandardMaterials = EditorGUILayout.ToggleLeft("Use Unity's Standard shader for new models (instead of the Source look)", SourceSfmImportOptions.StandardMaterials);
            SourceSfmImportOptions.UnlitFogDepth = EditorGUILayout.ToggleLeft("Solid unlit materials are visible to SFM Fog and SFM AO", SourceSfmImportOptions.UnlitFogDepth);
            SourceSfmImportOptions.SfmCubemapForEnvCubemap = EditorGUILayout.ToggleLeft("\"$envmap env_cubemap\" reflects SFM's own cubemap (off = Unity reflection probe)", SourceSfmImportOptions.SfmCubemapForEnvCubemap);
            EditorGUILayout.Space(4);
            Hint("A model already in the project is never imported twice, and existing Source materials are never overwritten.");
            foreach (SfmStudioPage page in pages) page.DrawImportSettings();
            SourceStudioStyle.EndSection();

            DrawUpdatesSection();
        }

        private void DrawUpdatesSection()
        {
            SfmStudioUpdate.UpdateState state = SfmStudioUpdate.SfmStudioUpdater.State;
            int lamp = state == SfmStudioUpdate.UpdateState.UpToDate || state == SfmStudioUpdate.UpdateState.Updated ? 1
                     : state == SfmStudioUpdate.UpdateState.Outdated || state == SfmStudioUpdate.UpdateState.Error ? 0 : -1;
            SourceStudioStyle.BeginSection("UPDATES", "SFM Studio checks GitHub for a newer version each time Unity starts", lamp);
            string installed = SfmStudioUpdate.SfmStudioUpdater.InstalledVersion;
            string latest = SfmStudioUpdate.SfmStudioUpdater.LatestVersion;
            GUILayout.Label("Installed: " + (installed == null ? "installer only" : installed == "dev" ? "source project (git)" : "v" + installed) +
                            (string.IsNullOrEmpty(latest) ? string.Empty : "      Newest on GitHub: v" + latest), SourceStudioStyle.Caption);
            EditorGUILayout.Space(2);
            Actions(
                A("Check for Updates", "Ask GitHub for the newest SFM Studio and show the update window", () => SfmStudioUpdate.SfmStudioUpdater.Check(true), true),
                A("Open GitHub", "Open the SFM Studio repo and its releases", () => Application.OpenURL(SfmStudioUpdate.SfmStudioUpdater.RepoUrl + "/releases")));
            SfmStudioUpdate.SfmStudioUpdater.AutoUpdate = EditorGUILayout.ToggleLeft("Install updates automatically", SfmStudioUpdate.SfmStudioUpdater.AutoUpdate);
            SfmStudioUpdate.SfmStudioUpdater.PopupWhenCurrent = EditorGUILayout.ToggleLeft("Show the pop-up when SFM Studio is already up to date", SfmStudioUpdate.SfmStudioUpdater.PopupWhenCurrent);
            EditorGUILayout.Space(4);
            GUILayout.Label("Pro", SourceStudioStyle.Section);
            string pro = SfmStudioUpdate.SfmStudioUpdater.InstalledProVersion;
            GUILayout.Label(!SfmStudioLicensing.SfmLicense.IsPro ? "Free version. A Pro key unlocks every tool." :
                            pro == null ? "Key active - Pro not installed yet." : pro == "dev" ? "Pro: source project (git)" : "Pro: v" + pro, SourceStudioStyle.Caption);
            if (!string.IsNullOrEmpty(SfmStudioUpdate.SfmStudioUpdater.ProMessage)) Hint(SfmStudioUpdate.SfmStudioUpdater.ProMessage);
            Actions(SfmStudioLicensing.SfmLicense.IsPro
                ? A(pro == null ? "Download Pro" : "Check Pro Updates", "Get the newest SFM Studio Pro for your key", () => SfmStudioUpdate.SfmStudioUpdater.CheckPro(true), pro == null)
                : A("Buy Pro Key", "Opens the SFM Studio Pro page on Ko-fi", () => Application.OpenURL(SfmStudioLicensing.SfmLicense.BuyUrl), true),
                A("Enter / Manage Key", "Activate a Pro key, or sign out to move it to another PC", SfmStudioLicensing.SfmLicenseWindow.Open));
            Hint("Updating replaces SFM Studio's own scripts, shaders and files and removes the ones a new version dropped. Anything in a Generated folder (converted avatars, baked effects, eye materials), your scenes and your models are never touched.");
            SourceStudioStyle.EndSection();
        }

        private void DetectGameDir()
        {
            string detected = SfmInstall.AutoDetect();
            if (detected == null)
            {
                EditorUtility.DisplayDialog("SFM Studio", "Source Filmmaker was not found in your Steam libraries. Use Browse and pick the SourceFilmmaker/game folder.", "OK");
                return;
            }
            SfmInstall.GameDir = detected;
            RefreshMods(false);
            foreach (SfmStudioPage page in pages) page.OnGameDirChanged();
        }

        private void BrowseGameDir()
        {
            string picked = EditorUtility.OpenFolderPanel("Pick the SourceFilmmaker/game folder", SfmInstall.GameDir, string.Empty);
            if (string.IsNullOrEmpty(picked)) return;
            if (!SfmInstall.IsValid(picked) && SfmInstall.IsValid(Path.Combine(picked, "game"))) picked = Path.Combine(picked, "game");
            if (!SfmInstall.IsValid(picked))
            {
                EditorUtility.DisplayDialog("SFM Studio", "That folder does not look like SourceFilmmaker/game (it should contain 'usermod').", "OK");
                return;
            }
            SfmInstall.GameDir = Path.GetFullPath(picked);
            RefreshMods(false);
            foreach (SfmStudioPage page in pages) page.OnGameDirChanged();
        }

        internal void Run(string menuPath)
        {
            if (!EditorApplication.ExecuteMenuItem(menuPath))
                statusMessage = "'" + menuPath + "' is not available right now (it may need a selection).";
        }
    }
}
