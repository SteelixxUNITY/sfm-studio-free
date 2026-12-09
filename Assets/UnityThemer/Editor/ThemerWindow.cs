using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace UnityThemer
{
    public class ThemerWindow : EditorWindow
    {
        public static void Open()
        {
            var w = GetWindow<ThemerWindow>();
            w.titleContent = new GUIContent("Unity Themer", EditorGUIUtility.IconContent("d_SceneViewFx").image);
            w.minSize = new Vector2(380, 420);
            w.Show();
        }

        Vector2 m_Scroll;
        UnityTheme m_Edit;
        double m_ApplyDue = -1;
        double m_LastHistoryPush;
        readonly List<string> m_History = new List<string>();
        List<UnityTheme> m_BuiltIn;
        List<UnityTheme> m_User;

        Color m_GenAccent = new Color(0.65f, 0.36f, 1f);
        float m_GenTint = 1f, m_GenBright = 1f;
        string m_SaveName = "My Theme";

        static readonly Dictionary<string, bool> s_Fold = new Dictionary<string, bool>
        {
            { "Presets", true }, { "Generate", true }, { "Core", true }, { "Headers", true }, { "Controls", false }, { "Text", false }, { "Rows", false }, { "Files", false },
        };

        // cached styles / textures for the window's own look
        GUIStyle m_Title, m_Sub, m_Pill, m_CardName, m_SectionTitle, m_BigBtn, m_Hint;
        readonly Dictionary<string, Texture2D> m_Tex = new Dictionary<string, Texture2D>();

        void OnEnable()
        {
            m_Edit = ThemeEngine.Theme.Clone();
            m_BuiltIn = UnityTheme.BuiltInPresets();
            m_User = LoadUserPresets();
            m_GenAccent = m_Edit.accent;
            ThemeEngine.Changed += OnEngineChanged;
            wantsMouseMove = true;
        }

        void OnDisable()
        {
            ThemeEngine.Changed -= OnEngineChanged;
            foreach (var t in m_Tex.Values) if (t) DestroyImmediate(t);
            m_Tex.Clear();
        }

        void OnEngineChanged() => Repaint();

        void Update()
        {
            if (m_ApplyDue > 0 && EditorApplication.timeSinceStartup >= m_ApplyDue)
            {
                m_ApplyDue = -1;
                ThemeEngine.SetTheme(m_Edit.Clone());
            }
        }

        // ============================================================ helpers

        void PushHistory(bool force = false)
        {
            double now = EditorApplication.timeSinceStartup;
            if (!force && now - m_LastHistoryPush < 1.0) return; // coalesce slider drags
            m_LastHistoryPush = now;
            m_History.Add(JsonUtility.ToJson(ThemeEngine.Theme));
            if (m_History.Count > 40) m_History.RemoveAt(0);
        }

        void UseTheme(UnityTheme t)
        {
            PushHistory(true);
            m_Edit = t.Clone();
            m_GenAccent = m_Edit.accent;
            if (!ThemeEngine.Enabled) { ThemeEngine.SetTheme(m_Edit.Clone(), false); ThemeEngine.Enable(); }
            else ThemeEngine.SetTheme(m_Edit.Clone());
        }

        void QueueApply()
        {
            PushHistory();
            m_ApplyDue = EditorApplication.timeSinceStartup + 0.12;
        }

        Texture2D Grad(Color top, Color bottom, int h = 32)
        {
            string key = "v" + ColorUtility.ToHtmlStringRGBA(top) + ColorUtility.ToHtmlStringRGBA(bottom) + h;
            if (m_Tex.TryGetValue(key, out var tex) && tex) return tex;
            tex = new Texture2D(1, h, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < h; y++) tex.SetPixel(0, y, Color.Lerp(bottom, top, y / (float)(h - 1)));
            tex.Apply();
            m_Tex[key] = tex;
            return tex;
        }

        Texture2D HGrad(Color left, Color right)
        {
            string key = "h" + ColorUtility.ToHtmlStringRGBA(left) + ColorUtility.ToHtmlStringRGBA(right);
            if (m_Tex.TryGetValue(key, out var tex) && tex) return tex;
            tex = new Texture2D(64, 1, TextureFormat.RGBA32, false) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
            for (int x = 0; x < 64; x++) tex.SetPixel(x, 0, Color.Lerp(left, right, x / 63f));
            tex.Apply();
            m_Tex[key] = tex;
            return tex;
        }

        void InitStyles()
        {
            if (m_Title != null) return;
            m_Title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 20, normal = { textColor = Color.white } };
            m_Sub = new GUIStyle(EditorStyles.label) { fontSize = 11, normal = { textColor = new Color(1, 1, 1, 0.75f) } };
            m_Pill = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = Color.white } };
            m_CardName = new GUIStyle(EditorStyles.boldLabel) { fontSize = 11, alignment = TextAnchor.LowerLeft, clipping = TextClipping.Clip, normal = { textColor = Color.white } };
            m_SectionTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, alignment = TextAnchor.MiddleLeft, normal = { textColor = Color.white } };
            m_BigBtn = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter, fontSize = 12, normal = { textColor = Color.white } };
            m_Hint = new GUIStyle(EditorStyles.wordWrappedMiniLabel) { alignment = TextAnchor.MiddleCenter };
        }

        bool FancyButton(Rect r, string label, Color a, Color b)
        {
            bool hover = r.Contains(Event.current.mousePosition);
            if (Event.current.type == EventType.Repaint)
            {
                var top = hover ? ThemeEngine.Lighten(a, 0.15f) : a;
                var bot = hover ? ThemeEngine.Lighten(b, 0.15f) : b;
                GUI.DrawTexture(r, Grad(top, bot), ScaleMode.StretchToFill, true, 0, Color.white, 0, 6);
                m_BigBtn.Draw(r, label, false, false, false, false);
            }
            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        bool Section(string key, string title)
        {
            GUILayout.Space(6);
            var r = GUILayoutUtility.GetRect(10, 24, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint)
            {
                var a = m_Edit.accent;
                GUI.DrawTexture(r, HGrad(Color.Lerp(a, Color.black, 0.45f), new Color(a.r, a.g, a.b, 0f)), ScaleMode.StretchToFill, true, 0, Color.white, 0, 4);
                EditorGUI.DrawRect(new Rect(r.x, r.y, 3, r.height), a);
            }
            s_Fold.TryGetValue(key, out bool open);
            var lr = new Rect(r.x + 10, r.y, r.width - 10, r.height);
            GUI.Label(lr, (open ? "▾  " : "▸  ") + title, m_SectionTitle);
            if (Event.current.type == EventType.MouseDown && r.Contains(Event.current.mousePosition))
            {
                s_Fold[key] = !open;
                Event.current.Use();
            }
            if (open) GUILayout.Space(4);
            return s_Fold[key];
        }

        // ============================================================ GUI

        void OnGUI()
        {
            InitStyles();
            if (Event.current.type == EventType.MouseMove) Repaint();

            DrawBanner();

            m_Scroll = EditorGUILayout.BeginScrollView(m_Scroll);
            GUILayout.BeginVertical(new GUIStyle { padding = new RectOffset(10, 10, 6, 10) });

            DrawMainButtons();
            DrawPresets();
            DrawGenerator();

            EditorGUI.BeginChangeCheck();
            DrawEditors();
            if (EditorGUI.EndChangeCheck()) QueueApply();

            DrawFiles();

            GUILayout.Space(10);
            GUILayout.Label("Ctrl + Alt + Shift + R (or Tools > Unity Themer > Reset To Unity Default) restores the stock look at any time.\nWith the theme off, restarting Unity is always 100% stock.", m_Hint);

            GUILayout.EndVertical();
            EditorGUILayout.EndScrollView();
        }

        void DrawBanner()
        {
            var r = GUILayoutUtility.GetRect(10, 64, GUILayout.ExpandWidth(true));
            var t = m_Edit;
            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(r, HGrad(Color.Lerp(t.accent, t.background, 0.35f), t.background), ScaleMode.StretchToFill);
                GUI.DrawTexture(new Rect(r.x, r.yMax - 22, r.width, 22), Grad(new Color(0, 0, 0, 0), new Color(0, 0, 0, 0.35f)), ScaleMode.StretchToFill);
                EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2, r.width, 2), t.accent);
            }
            GUI.Label(new Rect(r.x + 14, r.y + 8, r.width, 28), "UNITY THEMER", m_Title);
            GUI.Label(new Rect(r.x + 15, r.y + 36, r.width, 18), ThemeEngine.Enabled ? "Theme: " + ThemeEngine.Theme.name : "Theme is off (stock Unity look)", m_Sub);

            var pill = new Rect(r.xMax - 84, r.y + 14, 70, 20);
            if (Event.current.type == EventType.Repaint)
            {
                var pc = ThemeEngine.Enabled ? new Color(0.2f, 0.75f, 0.4f) : new Color(0.45f, 0.45f, 0.45f);
                GUI.DrawTexture(pill, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, pc, 0, 10);
            }
            GUI.Label(pill, ThemeEngine.Enabled ? "● ACTIVE" : "○ OFF", m_Pill);
        }

        void DrawMainButtons()
        {
            var r = GUILayoutUtility.GetRect(10, 34, GUILayout.ExpandWidth(true));
            float half = (r.width - 6) / 2f;
            var left = new Rect(r.x, r.y, half, r.height);
            var right = new Rect(r.x + half + 6, r.y, half, r.height);
            var a = m_Edit.accent;

            if (!ThemeEngine.Enabled)
            {
                if (FancyButton(left, "✦  Turn Theme On", ThemeEngine.Lighten(a, 0.1f), Color.Lerp(a, Color.black, 0.35f)))
                {
                    PushHistory(true);
                    ThemeEngine.SetTheme(m_Edit.Clone(), false);
                    ThemeEngine.Enable();
                }
            }
            else if (FancyButton(left, "↶  Undo Last Change" + (m_History.Count > 0 ? "  (" + m_History.Count + ")" : ""),
                         new Color(0.32f, 0.34f, 0.4f), new Color(0.2f, 0.21f, 0.25f)))
            {
                if (m_History.Count > 0)
                {
                    var prev = JsonUtility.FromJson<UnityTheme>(m_History[m_History.Count - 1]);
                    m_History.RemoveAt(m_History.Count - 1);
                    m_Edit = prev.Clone();
                    m_GenAccent = m_Edit.accent;
                    ThemeEngine.SetTheme(prev);
                }
            }

            if (FancyButton(right, "⟲  Reset To Unity Default", new Color(0.85f, 0.3f, 0.3f), new Color(0.5f, 0.14f, 0.16f)))
            {
                PushHistory(true);
                ThemeEngine.ResetToDefault();
            }
        }

        void DrawPresets()
        {
            if (!Section("Presets", "Presets")) return;
            var all = new List<(UnityTheme theme, bool user)>();
            foreach (var p in m_BuiltIn) all.Add((p, false));
            foreach (var p in m_User) all.Add((p, true));

            float width = EditorGUIUtility.currentViewWidth - 34;
            int cols = Mathf.Max(2, Mathf.FloorToInt(width / 118f));
            float cw = (width - (cols - 1) * 6) / cols;
            const float ch = 58;

            for (int i = 0; i < all.Count; i += cols)
            {
                var row = GUILayoutUtility.GetRect(10, ch, GUILayout.ExpandWidth(true));
                for (int c = 0; c < cols && i + c < all.Count; c++)
                {
                    var (theme, user) = all[i + c];
                    var r = new Rect(row.x + c * (cw + 6), row.y, cw, ch);
                    if (PresetCard(r, theme, user)) return; // list changed
                }
                GUILayout.Space(6);
            }
        }

        bool PresetCard(Rect r, UnityTheme t, bool user)
        {
            var e = Event.current;
            bool hover = r.Contains(e.mousePosition);
            bool current = ThemeEngine.Enabled && ThemeEngine.Theme.name == t.name;

            if (e.type == EventType.Repaint)
            {
                if (current || hover)
                    GUI.DrawTexture(new Rect(r.x - 2, r.y - 2, r.width + 4, r.height + 4), Texture2D.whiteTexture,
                        ScaleMode.StretchToFill, true, 0, current ? t.accent : new Color(1, 1, 1, 0.35f), 0, 8);
                GUI.DrawTexture(r, Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, t.panel, 0, 6);
                // header strip with gradient
                GUI.DrawTexture(new Rect(r.x, r.y, r.width, 18), Grad(t.headerTop, t.headerBottom, 16), ScaleMode.StretchToFill, true, 0, Color.white, 0, 6);
                EditorGUI.DrawRect(new Rect(r.x, r.y + 16, r.width, 2), t.accent);
                // little fake UI
                EditorGUI.DrawRect(new Rect(r.x + 6, r.y + 23, r.width * 0.35f, 5), t.text);
                EditorGUI.DrawRect(new Rect(r.x + 6, r.y + 31, r.width * 0.22f, 4), t.textDim);
                GUI.DrawTexture(new Rect(r.xMax - 34, r.y + 22, 28, 12), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, t.button, 0, 3);
                // swatches
                var sw = new[] { t.accent, t.selection, t.button, t.field, t.background };
                for (int i = 0; i < sw.Length; i++)
                    GUI.DrawTexture(new Rect(r.xMax - 8 - (sw.Length - i) * 9, r.yMax - 12, 8, 8), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, sw[i], 0, 4);
                m_CardName.normal.textColor = t.text;
                m_CardName.Draw(new Rect(r.x + 6, r.y, r.width - 56, r.height - 3), (user ? "★ " : "") + t.name, false, false, false, false);
            }

            if (user && hover)
            {
                var del = new Rect(r.xMax - 16, r.y + 1, 15, 15);
                if (GUI.Button(del, "×", EditorStyles.miniLabel) &&
                    EditorUtility.DisplayDialog("Delete preset", "Delete preset \"" + t.name + "\"?", "Delete", "Cancel"))
                {
                    var path = Path.Combine(ThemeEngine.PresetFolder, Safe(t.name) + ".json");
                    if (File.Exists(path)) File.Delete(path);
                    m_User = LoadUserPresets();
                    GUIUtility.ExitGUI();
                    return true;
                }
            }

            EditorGUIUtility.AddCursorRect(r, MouseCursor.Link);
            if (e.type == EventType.MouseDown && e.button == 0 && hover)
            {
                UseTheme(t);
                e.Use();
            }
            return false;
        }

        void DrawGenerator()
        {
            if (!Section("Generate", "Generate From One Colour")) return;
            m_GenAccent = EditorGUILayout.ColorField(new GUIContent("Accent"), m_GenAccent, true, false, false);
            m_GenTint = EditorGUILayout.Slider(new GUIContent("Colour Tint", "How much the accent colours the greys"), m_GenTint, 0f, 2f);
            m_GenBright = EditorGUILayout.Slider(new GUIContent("Brightness"), m_GenBright, 0.4f, 1.6f);
            GUILayout.Space(4);
            var r = GUILayoutUtility.GetRect(10, 28, GUILayout.ExpandWidth(true));
            float half = (r.width - 6) / 2f;
            if (FancyButton(new Rect(r.x, r.y, half, r.height), "✦  Generate Theme",
                    ThemeEngine.Lighten(m_GenAccent, 0.1f), Color.Lerp(m_GenAccent, Color.black, 0.4f)))
            {
                var name = "Custom #" + ColorUtility.ToHtmlStringRGB(m_GenAccent);
                UseTheme(UnityTheme.FromAccent(name, m_GenAccent, m_GenTint, m_GenBright));
            }
            if (FancyButton(new Rect(r.x + half + 6, r.y, half, r.height), "🎲  Surprise Me",
                    new Color(0.4f, 0.42f, 0.5f), new Color(0.22f, 0.23f, 0.28f)))
            {
                var t = UnityTheme.Random();
                m_GenAccent = t.accent;
                UseTheme(t);
            }
        }

        void DrawEditors()
        {
            var t = m_Edit;
            if (Section("Core", "Core Colours"))
            {
                t.name = EditorGUILayout.TextField("Theme Name", t.name);
                t.accent = Col("Accent", t.accent, "Selected tab stripe, focus outlines, sliders, toggles");
                t.panel = Col("Panel", t.panel, "Background of Inspector, Hierarchy, Project...");
                t.background = Col("Dock Background", t.background, "Behind the tabs and between panels");
                t.border = Col("Borders", t.border);
                t.selection = Col("Selection", t.selection);
            }
            if (Section("Headers", "Headers, Toolbars & Tabs"))
            {
                t.headerTop = Col("Title Bars", t.headerTop, "Inspector component headers, column headers, footers");
                t.headerBottom = Col("Toolbars", t.headerBottom, "Window toolbars (Scene, Project, Console...)");
                t.tabActive = Col("Active Tab", t.tabActive);
                t.tabInactive = Col("Inactive Tab", t.tabInactive);
                GradientPreview(t);
            }
            if (Section("Controls", "Buttons & Fields"))
            {
                t.button = Col("Button", t.button);
                t.buttonHover = Col("Button Hover", t.buttonHover);
                t.field = Col("Input Field", t.field);
                t.roundedControls = EditorGUILayout.Toggle(new GUIContent("Rounded Corners", "Applies to UI Toolkit controls"), t.roundedControls);
                using (new EditorGUI.DisabledScope(!t.roundedControls))
                    t.cornerRadius = EditorGUILayout.IntSlider("Corner Radius", t.cornerRadius, 0, 8);
            }
            if (Section("Text", "Text"))
            {
                t.recolorText = EditorGUILayout.Toggle("Recolour Text", t.recolorText);
                using (new EditorGUI.DisabledScope(!t.recolorText))
                {
                    t.text = Col("Text", t.text);
                    t.textDim = Col("Dim Text", t.textDim);
                }
            }
            if (Section("Rows", "Hierarchy & Project"))
            {
                t.rowStripes = EditorGUILayout.Toggle("Zebra Stripes", t.rowStripes);
                using (new EditorGUI.DisabledScope(!t.rowStripes))
                    t.stripeOpacity = EditorGUILayout.Slider("Stripe Strength", t.stripeOpacity, 0f, 0.25f);
                t.selectionAccentBar = EditorGUILayout.Toggle("Selection Accent Bar", t.selectionAccentBar);
                t.headerRows = EditorGUILayout.Toggle(new GUIContent("Header Rows", "GameObjects named \"--- Name\" or \"// Name\" are drawn as coloured header bars"), t.headerRows);
                EditorGUILayout.LabelField(" ", "Tip: name an empty GameObject \"--- Lights ---\"", EditorStyles.miniLabel);
            }
        }

        void GradientPreview(UnityTheme t)
        {
            var r = GUILayoutUtility.GetRect(10, 26, GUILayout.ExpandWidth(true));
            r.xMin += EditorGUIUtility.labelWidth;
            if (Event.current.type != EventType.Repaint) return;
            var top = t.gradients ? t.headerTop : t.headerBottom;
            GUI.DrawTexture(r, Grad(top, t.headerBottom), ScaleMode.StretchToFill, true, 0, Color.white, 0, 4);
            var tab = new Rect(r.x + 8, r.y + 4, 70, r.height - 4);
            GUI.DrawTexture(tab, Grad(t.gradients ? ThemeEngine.Lighten(t.tabActive, 0.07f) : t.tabActive, t.tabActive), ScaleMode.StretchToFill);
            EditorGUI.DrawRect(new Rect(tab.x, tab.y, tab.width, 2), t.accent);
            var tab2 = new Rect(tab.xMax + 2, tab.y, 70, tab.height);
            GUI.DrawTexture(tab2, Grad(t.gradients ? ThemeEngine.Lighten(t.tabInactive, 0.04f) : t.tabInactive, t.tabInactive), ScaleMode.StretchToFill);
            var ls = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, normal = { textColor = t.text } };
            GUI.Label(tab, "Scene", ls);
            ls.normal.textColor = t.textDim;
            GUI.Label(tab2, "Game", ls);
        }

        void DrawFiles()
        {
            if (!Section("Files", "Save, Export & Import")) return;
            using (new EditorGUILayout.HorizontalScope())
            {
                m_SaveName = EditorGUILayout.TextField(m_SaveName);
                if (GUILayout.Button("Save As Preset", GUILayout.Width(110)))
                {
                    Directory.CreateDirectory(ThemeEngine.PresetFolder);
                    var t = m_Edit.Clone();
                    t.name = m_SaveName;
                    File.WriteAllText(Path.Combine(ThemeEngine.PresetFolder, Safe(m_SaveName) + ".json"), JsonUtility.ToJson(t, true));
                    m_User = LoadUserPresets();
                    m_Edit.name = m_SaveName;
                    ThemeEngine.SetTheme(m_Edit.Clone(), ThemeEngine.Enabled);
                }
            }
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Export .json…"))
                {
                    var p = EditorUtility.SaveFilePanel("Export theme", "", Safe(m_Edit.name), "json");
                    if (!string.IsNullOrEmpty(p)) File.WriteAllText(p, JsonUtility.ToJson(m_Edit, true));
                }
                if (GUILayout.Button("Import .json…"))
                {
                    var p = EditorUtility.OpenFilePanel("Import theme", "", "json");
                    if (!string.IsNullOrEmpty(p))
                    {
                        try
                        {
                            var t = JsonUtility.FromJson<UnityTheme>(File.ReadAllText(p));
                            if (t != null) UseTheme(t);
                        }
                        catch (Exception ex) { EditorUtility.DisplayDialog("Import failed", ex.Message, "OK"); }
                    }
                }
                if (GUILayout.Button("Open Folder"))
                {
                    Directory.CreateDirectory(ThemeEngine.PresetFolder);
                    EditorUtility.RevealInFinder(Path.GetFullPath(ThemeEngine.PresetFolder) + "/");
                }
            }
        }

        static Color Col(string label, Color c, string tip = null) =>
            EditorGUILayout.ColorField(new GUIContent(label, tip), c, true, false, false);

        static string Safe(string n)
        {
            foreach (var ch in Path.GetInvalidFileNameChars()) n = n.Replace(ch, '_');
            return string.IsNullOrWhiteSpace(n) ? "Theme" : n;
        }

        static List<UnityTheme> LoadUserPresets()
        {
            var list = new List<UnityTheme>();
            if (!Directory.Exists(ThemeEngine.PresetFolder)) return list;
            foreach (var f in Directory.GetFiles(ThemeEngine.PresetFolder, "*.json"))
            {
                try
                {
                    var t = JsonUtility.FromJson<UnityTheme>(File.ReadAllText(f));
                    if (t != null) list.Add(t);
                }
                catch { }
            }
            return list;
        }
    }
}
