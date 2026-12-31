// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Shared "Source Filmmaker" look for every SFM tool window and inspector (SFM Studio, Particle Editor,
    /// SFM -> VRChat, material and component inspectors). Colours and shapes follow SFM's own interface: flat charcoal
    /// panels, softly bevelled grey buttons, small framed tabs, dark list headers and slate-blue selection.
    /// </summary>
    internal static class SourceStudioStyle
    {
        // ---- palette. The names stay as they are: released Pro builds read these fields.
        public static readonly Color Gold = Rgb(138, 149, 186);          // accent: SFM's slate blue
        public static readonly Color GoldBright = Rgb(255, 251, 209);    // text and frame of the selected item
        public static readonly Color GoldDark = Rgb(70, 77, 96);
        public static readonly Color HeaderColor = Rgb(50, 50, 50);
        public static readonly Color PanelColor = Rgb(54, 54, 54);
        public static readonly Color InnerPanelColor = Rgb(38, 38, 39);
        public static readonly Color TabColor = Rgb(46, 46, 46);
        public static readonly Color ActiveTabColor = Rgb(79, 86, 104);
        public static readonly Color MutedText = Rgb(158, 158, 158);
        public static readonly Color Text = Rgb(205, 205, 205);
        public static readonly Color Line = Rgb(28, 28, 28);
        public static readonly Color RowAlt = new Color(1f, 1f, 1f, 0.028f);
        public static readonly Color RowHover = new Color(1f, 1f, 1f, 0.06f);
        public static readonly Color Good = new Color(0.47f, 0.80f, 0.42f, 1f);
        public static readonly Color Warn = new Color(0.98f, 0.74f, 0.28f, 1f);
        public static readonly Color Bad = new Color(0.95f, 0.40f, 0.34f, 1f);
        private static readonly Color Frame = Rgb(78, 78, 78);           // thin light frame around panels and lists
        private static readonly Color HeadText = Rgb(212, 212, 212);

        private static Color Rgb(int r, int g, int b) { return new Color(r / 255f, g / 255f, b / 255f, 1f); }

        public static GUIStyle Header, Brand, Title, Subtitle, Corner, Section, Caption, Panel, Tab, ActiveTab, Chip, Button, ActiveButton, Stat;
        public static GUIStyle Primary, Card, CardTitle, Segment, ActiveSegment, Log, DropZone;
        public static GUIStyle Toolbar, ToolLabel, PaneHead, PaneTitle, PaneDetail, Viewport, Cell, MiniSegment, MiniActiveSegment,
            SliderThumb, BadgeText, EmptyTitle, EmptyHint, RowName, RowNameSelected, RowFolder, RowMod, SectionHead, SectionTitle,
            TabBar, FlatTab, FlatTabOn, Pill;
        public static GUIStyle PaneTitleBig;
        private static GUIStyle HeaderDetail;

        private static readonly List<Texture2D> textures = new List<Texture2D>();
        private static readonly Dictionary<string, int> SelectedTabs = new Dictionary<string, int>();

        public static void Ensure()
        {
            if (Header != null && HeaderDetail != null && textures.Count > 0 && textures[0] != null) return;
            textures.Clear();

            // graded, bevelled backgrounds (9-sliced so the 1px frame stays crisp)
            Color none = new Color(0f, 0f, 0f, 0f);
            Texture2D header = Grad(Rgb(66, 67, 68), Rgb(44, 44, 45), Rgb(34, 34, 34), new Color(1f, 1f, 1f, 0.05f));
            Texture2D panel = Grad(Rgb(58, 58, 58), Rgb(55, 55, 55), Frame, none);
            Texture2D inner = Grad(InnerPanelColor, InnerPanelColor, Rgb(70, 70, 70), none);
            Texture2D tab = Grad(Rgb(90, 88, 86), Rgb(76, 75, 74), Rgb(110, 109, 106), none);
            Texture2D tabHover = Grad(Rgb(99, 97, 95), Rgb(82, 81, 79), Rgb(132, 129, 125), none);
            Texture2D tabDown = Grad(Rgb(34, 33, 33), Rgb(46, 46, 46), Rgb(109, 104, 99), none);
            Texture2D check = Grad(Rgb(44, 47, 56), Rgb(60, 65, 79), Rgb(124, 133, 158), none);
            Texture2D checkHover = Grad(Rgb(50, 53, 63), Rgb(67, 73, 89), Rgb(150, 160, 187), none);
            Texture2D main = Grad(Rgb(93, 102, 125), Rgb(70, 77, 96), Rgb(124, 133, 158), none);
            Texture2D mainHover = Grad(Rgb(106, 116, 142), Rgb(80, 88, 109), Rgb(150, 160, 187), none);
            Texture2D mainDown = Grad(Rgb(56, 62, 78), Rgb(70, 77, 96), Rgb(124, 133, 158), none);
            Texture2D card = panel;
            Texture2D drop = Grad(Rgb(42, 42, 43), Rgb(46, 46, 47), Rgb(98, 104, 122), none);
            RectOffset bevel = new RectOffset(2, 2, 2, 2);

            Header = new GUIStyle { normal = { background = header }, border = bevel, padding = new RectOffset(10, 10, 6, 6), margin = new RectOffset(0, 0, 0, 0) };
            Brand = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10, padding = new RectOffset(0, 0, 0, 0), normal = { textColor = MutedText } };
            Title = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleLeft, fontSize = 13, fontStyle = FontStyle.Bold, normal = { textColor = Rgb(235, 235, 235) } };
            Subtitle = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10, wordWrap = true, normal = { textColor = MutedText } };
            HeaderDetail = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = MutedText } };
            Corner = new GUIStyle(EditorStyles.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } };
            Section = new GUIStyle(EditorStyles.label) { fontSize = 11, normal = { textColor = HeadText }, margin = new RectOffset(0, 0, 3, 0) };
            Caption = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, normal = { textColor = MutedText } };
            Panel = new GUIStyle { normal = { background = panel }, border = bevel, padding = new RectOffset(9, 9, 3, 9), margin = new RectOffset(4, 4, 2, 2) };
            Tab = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 11,
                fontStyle = FontStyle.Normal,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 24,
                stretchWidth = true,
                overflow = new RectOffset(0, 0, 0, 0),
                border = bevel,
                normal = { background = tab, textColor = Rgb(220, 220, 220) },
                hover = { background = tabHover, textColor = Color.white },
                active = { background = tabDown, textColor = Color.white },
                focused = { background = tab, textColor = Rgb(220, 220, 220) },
                onNormal = { background = check, textColor = Color.white },
                onHover = { background = checkHover, textColor = Color.white },
                margin = new RectOffset(1, 1, 1, 1),
                padding = new RectOffset(3, 3, 2, 2)
            };
            ActiveTab = new GUIStyle(Tab)
            {
                normal = { background = check, textColor = Color.white },
                hover = { background = checkHover, textColor = Color.white },
                active = { background = tabDown, textColor = Color.white },
                focused = { background = check, textColor = Color.white }
            };
            Chip = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 10, border = bevel, normal = { background = inner, textColor = Text }, padding = new RectOffset(6, 6, 4, 4) };
            Button = new GUIStyle(Tab) { margin = new RectOffset(3, 3, 3, 3), padding = new RectOffset(8, 8, 2, 2) };
            ActiveButton = new GUIStyle(Button)   // the main action of a section
            {
                normal = { background = main, textColor = Color.white },
                hover = { background = mainHover, textColor = Color.white },
                active = { background = mainDown, textColor = Color.white },
                focused = { background = main, textColor = Color.white },
                onNormal = { background = main, textColor = Color.white },
                onHover = { background = mainHover, textColor = Color.white }
            };
            Stat = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleCenter, border = bevel, clipping = TextClipping.Clip, normal = { background = inner, textColor = Text }, padding = new RectOffset(8, 8, 3, 3), margin = new RectOffset(2, 2, 1, 1) };
            TabBar = new GUIStyle { padding = new RectOffset(6, 6, 5, 0), margin = new RectOffset(0, 0, 0, 0) };
            Texture2D tabOff = Grad(Rgb(47, 47, 47), Rgb(43, 43, 43), Rgb(70, 70, 70), none);
            Texture2D tabOffHover = Grad(Rgb(60, 60, 60), Rgb(50, 50, 50), Rgb(86, 86, 86), none);
            Texture2D tabOn = Grad(Rgb(74, 73, 72), Rgb(56, 56, 56), Rgb(110, 109, 106), none);
            FlatTab = new GUIStyle(EditorStyles.label)
            {
                fontSize = 11, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip, border = bevel,
                padding = new RectOffset(8, 8, 0, 1), margin = new RectOffset(0, 1, 0, 0),
                normal = { background = tabOff, textColor = Rgb(166, 166, 166) },
                hover = { background = tabOffHover, textColor = Rgb(225, 225, 225) }
            };
            FlatTabOn = new GUIStyle(FlatTab)
            {
                normal = { background = tabOn, textColor = Color.white },
                hover = { background = tabOn, textColor = Color.white }
            };
            Pill = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(18, 9, 0, 0), normal = { textColor = Text } };

            Primary = new GUIStyle(ActiveButton) { fontSize = 12, fixedHeight = 30, margin = new RectOffset(4, 4, 6, 6) };
            Card = new GUIStyle { normal = { background = card }, border = bevel, padding = new RectOffset(9, 9, 3, 9), margin = new RectOffset(6, 6, 4, 6) };
            CardTitle = new GUIStyle(EditorStyles.label) { fontSize = 11, normal = { textColor = HeadText } };
            Segment = new GUIStyle(Tab) { fixedHeight = 21, fontSize = 11, margin = new RectOffset(0, 0, 1, 1) };
            ActiveSegment = new GUIStyle(ActiveTab) { fixedHeight = 21, fontSize = 11, margin = new RectOffset(0, 0, 1, 1) };
            Log = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true, fontSize = 11, normal = { textColor = Text } };
            DropZone = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleCenter, border = bevel, normal = { background = drop, textColor = MutedText } };

            // browser panes (SFM's asset browser: dark headers, viewport backdrop, framed cells)
            Texture2D paneHead = Grad(Rgb(33, 33, 34), Rgb(25, 25, 26), Frame, none);
            Texture2D viewport = Grad(new Color(0.33f, 0.33f, 0.33f), new Color(0.19f, 0.19f, 0.19f), Line, new Color(1f, 1f, 1f, 0.06f));
            Texture2D cell = Grad(Rgb(54, 54, 54), Rgb(48, 48, 48), Rgb(70, 70, 70), none);
            Texture2D cellHover = Grad(Rgb(66, 66, 67), Rgb(58, 58, 58), Rgb(110, 109, 106), none);
            Texture2D cellOn = Grad(Rgb(93, 102, 125), Rgb(70, 77, 96), Rgb(150, 160, 187), none);
            Texture2D thumb = Grad(Rgb(150, 150, 150), Rgb(105, 105, 105), Rgb(40, 40, 40), none);
            Toolbar = new GUIStyle { normal = { background = header }, border = bevel, padding = new RectOffset(8, 8, 5, 5), margin = new RectOffset(0, 0, 0, 4) };
            ToolLabel = new GUIStyle(Section) { alignment = TextAnchor.MiddleLeft, margin = new RectOffset(2, 4, 0, 0), fixedHeight = 20 };
            PaneHead = new GUIStyle { normal = { background = paneHead }, border = bevel };
            PaneTitle = new GUIStyle(Section) { alignment = TextAnchor.MiddleLeft, margin = new RectOffset(0, 0, 0, 0), padding = new RectOffset(8, 0, 0, 0), clipping = TextClipping.Clip };
            PaneTitleBig = new GUIStyle(EditorStyles.boldLabel) { fontSize = 12, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = Rgb(235, 235, 235) } };
            PaneDetail = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = MutedText } };
            Viewport = new GUIStyle { normal = { background = viewport }, border = bevel };
            Cell = new GUIStyle { normal = { background = cell }, hover = { background = cellHover }, onNormal = { background = cellOn }, onHover = { background = cellOn }, border = bevel };
            MiniSegment = new GUIStyle(Segment) { fixedHeight = 16, fontSize = 9, padding = new RectOffset(6, 6, 1, 1), margin = new RectOffset(0, 0, 0, 0) };
            MiniActiveSegment = new GUIStyle(ActiveSegment) { fixedHeight = 16, fontSize = 9, padding = new RectOffset(6, 6, 1, 1), margin = new RectOffset(0, 0, 0, 0) };
            SliderThumb = new GUIStyle { normal = { background = thumb }, hover = { background = thumb }, active = { background = thumb }, border = bevel, fixedWidth = 10, fixedHeight = 12 };
            BadgeText = new GUIStyle(EditorStyles.miniBoldLabel) { fontSize = 8, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(0, 0, 0, 0), normal = { textColor = new Color(0.1f, 0.08f, 0.05f, 1f) } };
            EmptyTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = Rgb(225, 225, 225) } };
            EmptyHint = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = MutedText } };
            RowName = new GUIStyle(EditorStyles.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0), normal = { textColor = Text } };
            RowNameSelected = new GUIStyle(RowName) { normal = { textColor = GoldBright } };
            RowFolder = new GUIStyle(RowName) { fontSize = 10, normal = { textColor = new Color(0.55f, 0.56f, 0.57f, 1f) } };
            RowMod = new GUIStyle(RowName) { fontSize = 10, normal = { textColor = Gold } };

            // section title strip (SFM list header: dark graded bar)
            SectionHead = new GUIStyle { normal = { background = Grad(Rgb(33, 33, 34), Rgb(25, 25, 26), Rgb(25, 25, 26), none) }, border = bevel };
            SectionTitle = new GUIStyle(Section) { fontSize = 11, alignment = TextAnchor.MiddleLeft, margin = new RectOffset(0, 0, 0, 0), padding = new RectOffset(0, 0, 0, 0), clipping = TextClipping.Clip };
        }

        /// <summary>Label width that keeps long SFM labels readable in narrow and wide inspectors.</summary>
        public static void InspectorWidths()
        {
            EditorGUIUtility.labelWidth = Mathf.Clamp((EditorGUIUtility.currentViewWidth - 40f) * 0.44f, 150f, 290f);
        }

        /// <summary>
        /// Window / inspector header: breadcrumb, title with its subtitle, a coloured status pill on the right and an
        /// optional one-line description. <paramref name="corner"/> is kept for callers but no longer drawn (it repeated the brand).
        /// </summary>
        public static void DrawHeader(string brand, string corner, string title, string subtitle, string chip, string description)
        {
            Ensure();
            using (new EditorGUILayout.VerticalScope(Header))
            {
                EditorGUILayout.BeginHorizontal(GUILayout.Height(24f));
                DrawLogos();
                GUILayout.Label(new GUIContent(title, Nice(brand)), Title, GUILayout.ExpandWidth(false), GUILayout.Height(24f));
                if (!string.IsNullOrEmpty(subtitle) && EditorGUIUtility.currentViewWidth > 360f)
                {
                    GUILayout.Space(4f);
                    GUILayout.Label(Nice(subtitle), HeaderDetail, GUILayout.MinWidth(20f), GUILayout.Height(24f));
                }
                GUILayout.FlexibleSpace();
                if (!string.IsNullOrEmpty(chip))
                {
                    using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(false)))
                    {
                        GUILayout.Space(2f);
                        StatusPill(Nice(chip.Replace('\n', ' ')), ChipColor(chip));
                    }
                }
                EditorGUILayout.EndHorizontal();
                if (!string.IsNullOrEmpty(description)) EditorGUILayout.LabelField(SfmNaming.T(description), Caption);
            }
            InspectorWidths();
        }

        // ---- logos (Assets/SFMStudio/Editor/Icons, found by GUID so the folder can move)
        public const string SfmLogoGuid = "22e489fa90984f01b9be002616bb51a3";
        public const string UnityLogoGuid = "26fc64d079b846bfac53f9916a208a69";
        private static Texture2D sfmLogo, unityLogo;

        public static Texture2D SfmLogo { get { return sfmLogo != null ? sfmLogo : (sfmLogo = LoadByGuid(SfmLogoGuid)); } }
        public static Texture2D UnityLogo { get { return unityLogo != null ? unityLogo : (unityLogo = LoadByGuid(UnityLogoGuid)); } }

        private static Texture2D LoadByGuid(string guid)
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            return string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Window tab title with the SFM logo.</summary>
        public static GUIContent WindowTitle(string text)
        {
            return new GUIContent(text, SfmLogo);
        }

        /// <summary>"SFM logo  >  Unity logo" at the left of every SFM tool header.</summary>
        private static void DrawLogos()
        {
            Texture2D sfm = SfmLogo, unity = UnityLogo;
            if (sfm == null && unity == null) return;
            if (EditorGUIUtility.currentViewWidth < 420f || sfm == null || unity == null)
            {
                // narrow inspectors: just one logo
                Rect small = GUILayoutUtility.GetRect(24f, 24f, GUILayout.Width(24f), GUILayout.Height(24f));
                if (Event.current.type == EventType.Repaint) GUI.DrawTexture(small, sfm != null ? sfm : unity, ScaleMode.ScaleToFit);
                GUILayout.Space(6f);
                return;
            }
            Rect r = GUILayoutUtility.GetRect(58f, 24f, GUILayout.Width(58f), GUILayout.Height(24f));
            if (Event.current.type == EventType.Repaint)
            {
                GUI.DrawTexture(new Rect(r.x, r.y, 24f, 24f), sfm, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(r.x + 26f, r.y, 10f, 24f), "›", HeaderDetail);
                GUI.DrawTexture(new Rect(r.x + 36f, r.y + 2f, 20f, 20f), unity, ScaleMode.ScaleToFit);
            }
            GUILayout.Space(6f);
        }

        /// <summary>Lamp colour for a header chip: red for "NO ..." / missing, green for connected / ready, amber otherwise.</summary>
        public static Color ChipColor(string chip)
        {
            string c = (chip ?? string.Empty).ToUpperInvariant();
            if (c.StartsWith("NO ") || c.Contains("MISSING") || c.Contains("ERROR") || c.Contains("NOT ")) return Bad;
            if (c.Contains("CONNECTED") || c.Contains("READY") || c == "OK" || c.Contains(" OK")) return Good;
            return Gold;
        }

        /// <summary>Rounded-looking dark pill with a coloured dot, laid out at its natural width.</summary>
        public static void StatusPill(string text, Color dot)
        {
            Ensure();
            GUIContent content = new GUIContent(text);
            Vector2 size = Pill.CalcSize(content);
            Rect r = GUILayoutUtility.GetRect(size.x, 20f, GUILayout.Width(size.x), GUILayout.Height(20f));
            if (Event.current.type != EventType.Repaint) return;
            Stat.Draw(r, GUIContent.none, false, false, false, false);
            Rect lamp = new Rect(r.x + 8f, r.y + 6f, 7f, 7f);
            EditorGUI.DrawRect(new Rect(lamp.x - 1f, lamp.y - 1f, lamp.width + 2f, lamp.height + 2f), new Color(0f, 0f, 0f, 0.5f));
            EditorGUI.DrawRect(lamp, dot);
            EditorGUI.DrawRect(new Rect(lamp.x, lamp.y, lamp.width, 2f), Color.Lerp(dot, Color.white, 0.45f));
            Pill.Draw(r, content, false, false, false, false);
        }

        /// <summary>A divider: an accent line with a darker under-edge.</summary>
        public static void GoldRule(float height = 2f)
        {
            Rect r = EditorGUILayout.GetControlRect(false, height + 1f);
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, height), Gold);
            EditorGUI.DrawRect(new Rect(r.x, r.y + height, r.width, 1f), GoldDark);
        }

        /// <summary>Draws a tab strip that remembers its selection per key. Wraps onto two rows when narrow.</summary>
        public static int DrawTabs(string key, string[] names)
        {
            Ensure();
            int selected;
            if (!SelectedTabs.TryGetValue(key, out selected)) selected = 0;
            selected = Mathf.Clamp(selected, 0, names.Length - 1);
            selected = TabStrip(selected, SfmNaming.T(names), 28f);
            SelectedTabs[key] = selected;
            EditorGUILayout.Space(6);
            return selected;
        }

        /// <summary>SFM's tabs: small framed tabs from the left, the open one taller and brighter. Wraps when narrow. Returns the selected index.</summary>
        public static int TabStrip(int selected, string[] names, float height = 26f)
        {
            Ensure();
            height = Mathf.Min(height, 24f);
            float room = Mathf.Max(80f, EditorGUIUtility.currentViewWidth - 40f);
            EditorGUILayout.BeginVertical(TabBar);
            for (int i = 0; i < names.Length;)
            {
                EditorGUILayout.BeginHorizontal(GUILayout.Height(height));
                float used = 0f;
                bool first = true;
                for (; i < names.Length; i++)
                {
                    bool on = i == selected;
                    GUIContent label = new GUIContent(Nice(names[i]));
                    float width = Mathf.Max(52f, Mathf.Ceil(FlatTab.CalcSize(label).x) + 6f);
                    if (!first && used + width > room) break;
                    used += width + 1f;
                    first = false;
                    Rect r = GUILayoutUtility.GetRect(width, height, FlatTab, GUILayout.Width(width), GUILayout.Height(height));
                    if (!on) r.yMin += 2f;
                    if (GUI.Button(r, label, on ? FlatTabOn : FlatTab)) { selected = i; GUI.FocusControl(null); GUI.changed = true; }
                }
                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
            Rect rule = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(rule, Frame);
            return selected;
        }

        // Titles are written in capitals in the code; SFM writes its own in normal case.
        private static readonly HashSet<string> KeepCapitals = new HashSet<string>
        {
            "SFM", "FX", "MDL", "VMT", "VTF", "PCF", "DMX", "BSP", "FBX", "AO", "UV", "PC", "HUD", "MB", "2D", "3D", "LOD", "PBR", "RGB", "HDR",
            "CP", "ID", "IK", "NPR", "DX", "PRO", "ON", "OFF", "OK", "SDK", "DUDV", "T"
        };
        private static readonly HashSet<string> KeepSmall = new HashSet<string> { "A", "AN", "AND", "THE", "OF", "TO", "IN", "FOR", "FROM", "WITH", "IS", "IT", "AT", "BY" };
        private static readonly Dictionary<string, string> NiceNames = new Dictionary<string, string>();

        /// <summary>"SURFACE MAPS" -> "Surface Maps" (acronyms stay). Text that already has small letters is returned as it is.</summary>
        private static string Nice(string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string done;
            if (NiceNames.TryGetValue(text, out done)) return done;
            done = text;
            bool small = false;
            foreach (char c in text) if (char.IsLower(c)) { small = true; break; }
            if (!small)
            {
                System.Text.StringBuilder result = new System.Text.StringBuilder();
                for (int i = 0; i < text.Length;)
                {
                    if (!char.IsLetterOrDigit(text[i])) { result.Append(text[i++]); continue; }
                    int end = i;
                    while (end < text.Length && (char.IsLetterOrDigit(text[end]) || text[end] == '\'')) end++;
                    string word = text.Substring(i, end - i);
                    if (i > 0 && text[i - 1] == '$') result.Append(word.ToLowerInvariant());
                    else if (word == "VRCHAT") result.Append("VRChat");
                    else if (word == "ON" && i > 0 && end < text.Length) result.Append("on");
                    else if (KeepCapitals.Contains(word)) result.Append(word == "PRO" ? "Pro" : word == "ON" ? "On" : word == "OFF" ? "Off" : word);
                    else if (i > 0 && KeepSmall.Contains(word)) result.Append(word.ToLowerInvariant());
                    else result.Append(word[0]).Append(word.Substring(1).ToLowerInvariant());
                    i = end;
                }
                done = result.ToString();
            }
            if (NiceNames.Count > 2000) NiceNames.Clear();   // some titles carry counts
            NiceNames[text] = done;
            return done;
        }

        /// <summary>A segmented choice (like SFM's toolbar toggles).</summary>
        public static int Segmented(int selected, string[] names)
        {
            Ensure();
            EditorGUILayout.BeginHorizontal();
            for (int i = 0; i < names.Length; i++)
                if (GUILayout.Button(names[i], i == selected ? ActiveSegment : Segment)) { selected = i; GUI.FocusControl(null); }
            EditorGUILayout.EndHorizontal();
            return selected;
        }

        public static void BeginSection(string title, string caption = null)
        {
            BeginSection(title, caption, -1);
        }

        /// <summary>
        /// A bevelled panel with an SFM title strip. <paramref name="state"/>: -1 no lamp, 0 shows an OFF lamp, 1 an ON lamp
        /// (for sections that have a master switch). Title and caption follow the SFM / Unity naming mode.
        /// </summary>
        public static void BeginSection(string title, string caption, int state)
        {
            Ensure();
            Rect panel = EditorGUILayout.BeginVertical(Panel);
            if (Event.current.type == EventType.Repaint) SectionHead.Draw(new Rect(panel.x + 1f, panel.y + 1f, panel.width - 2f, 21f), false, false, false, false);
            Rect head = EditorGUILayout.GetControlRect(false, 18f);
            float lampWidth = 0f;
            if (state >= 0)
            {
                string text = state > 0 ? "ON" : "OFF";
                lampWidth = Mathf.Max(30f, BadgeText.CalcSize(new GUIContent(text)).x + 12f);
                Badge(new Rect(head.xMax - lampWidth, head.y + 3f, lampWidth, 12f), text, state > 0 ? Good : Rgb(120, 120, 120));
            }
            GUI.Label(new Rect(head.x, head.y - 1f, head.width - lampWidth - 6f, head.height), Nice(SfmNaming.T(title)), SectionTitle);
            EditorGUILayout.Space(4);
            if (!string.IsNullOrEmpty(caption))
            {
                EditorGUILayout.LabelField(SfmNaming.T(caption), Caption);
                EditorGUILayout.Space(4);
            }
        }

        /// <summary>On/off row: name and what it does on the left, switch on the right. Click anywhere on it.</summary>
        public static bool Switch(string label, bool value, string description = null, string tooltip = null)
        {
            Ensure();
            bool tall = !string.IsNullOrEmpty(description);
            Rect row = GUILayoutUtility.GetRect(0f, tall ? 38f : 26f, GUILayout.ExpandWidth(true));
            row.xMin += EditorGUI.indentLevel * 14f;
            bool hover = GUI.enabled && row.Contains(Event.current.mousePosition);
            float middle = row.y + row.height * 0.5f;
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(row, hover ? new Color(0.26f, 0.26f, 0.26f) : new Color(0.19f, 0.19f, 0.19f));
                Outline(row, Line, 1f);
                Color on = GUI.enabled ? Gold : GoldDark;
                if (value) EditorGUI.DrawRect(new Rect(row.x + 1f, row.y + 1f, 2f, row.height - 2f), on);

                Rect track = new Rect(row.xMax - 44f, middle - 7f, 34f, 14f);
                EditorGUI.DrawRect(new Rect(track.x - 1f, track.y - 1f, track.width + 2f, track.height + 2f), Line);
                EditorGUI.DrawRect(track, value ? on : new Color(0.10f, 0.105f, 0.11f));
                Rect knob = new Rect(value ? track.xMax - 13f : track.x + 1f, track.y + 1f, 12f, 12f);
                EditorGUI.DrawRect(knob, GUI.enabled ? new Color(0.92f, 0.92f, 0.9f) : new Color(0.5f, 0.5f, 0.5f));
            }
            GUIStyle labelStyle = value ? RowNameSelected : RowName;
            float textWidth = row.width - 64f;
            GUI.Label(new Rect(row.x + 10f, tall ? row.y + 2f : row.y, textWidth, tall ? 18f : row.height), new GUIContent(label, tooltip ?? description), labelStyle);
            if (tall)
            {
                GUIStyle small = new GUIStyle(Caption) { wordWrap = false, clipping = TextClipping.Clip };
                GUI.Label(new Rect(row.x + 10f, row.y + 18f, textWidth, 16f), new GUIContent(description, description), small);
            }
            if (GUI.enabled && Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition))
            {
                value = !value;
                GUI.changed = true;
                GUI.FocusControl(null);
                Event.current.Use();
            }
            GUILayout.Space(2f);
            return value;
        }

        public static void EndSection()
        {
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);
        }

        /// <summary>A framed card with a dark title strip (SFM property panel).</summary>
        public static void BeginCard(string title)
        {
            Ensure();
            Rect r = EditorGUILayout.BeginVertical(Card);
            if (Event.current.type == EventType.Repaint) SectionHead.Draw(new Rect(r.x + 1f, r.y + 1f, r.width - 2f, 21f), false, false, false, false);
            Rect head = EditorGUILayout.GetControlRect(false, 18f);
            GUI.Label(new Rect(head.x, head.y - 1f, head.width, head.height), Nice(title), CardTitle);
            GUILayout.Space(4f);
        }

        public static void EndCard() { EditorGUILayout.EndVertical(); }

        /// <summary>A status line with a coloured lamp.</summary>
        public static void Status(Color color, string text, float maxWidth = 0f)
        {
            Ensure();
            using (new EditorGUILayout.HorizontalScope())
            {
                Rect dot = GUILayoutUtility.GetRect(14f, 16f, GUILayout.Width(14f));
                if (Event.current.type == EventType.Repaint)
                {
                    Rect lamp = new Rect(dot.x + 2, dot.y + 4, 8, 8);
                    EditorGUI.DrawRect(new Rect(lamp.x - 1, lamp.y - 1, lamp.width + 2, lamp.height + 2), Line);
                    EditorGUI.DrawRect(lamp, color);
                    EditorGUI.DrawRect(new Rect(lamp.x, lamp.y, lamp.width, 2f), Color.Lerp(color, Color.white, 0.45f));
                }
                if (maxWidth > 0f) GUILayout.Label(text, Log, GUILayout.MaxWidth(maxWidth));
                else GUILayout.Label(text, Log);
            }
        }

        public static void DrawFooter(string left, string right)
        {
            Ensure();
            EditorGUILayout.Space(2);
            Rect bar = EditorGUILayout.BeginHorizontal(GUILayout.Height(20f));
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(new Rect(bar.x - 4f, bar.y, bar.width + 8f, bar.height), HeaderColor);
                EditorGUI.DrawRect(new Rect(bar.x - 4f, bar.y, bar.width + 8f, 1f), Frame);
            }
            GUILayout.Space(4f);
            GUILayout.Label(string.IsNullOrEmpty(left) ? "Ready" : left, Caption, GUILayout.Height(20f));
            GUILayout.FlexibleSpace();
            GUILayout.Label(Nice(right), Brand, GUILayout.Height(20f));
            GUILayout.Space(2f);
            EditorGUILayout.EndHorizontal();
        }

        public static void DrawStats(params string[] values)
        {
            Ensure();
            EditorGUILayout.BeginHorizontal();
            foreach (string value in values) GUILayout.Label(Nice(value), Stat, GUILayout.Height(22), GUILayout.MinWidth(40f));
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Background of a list row: selected (slate blue), hovered, or alternating stripe.</summary>
        public static void Row(Rect row, int index, bool selected)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (selected) EditorGUI.DrawRect(row, ActiveTabColor);
            else if (row.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(row, RowHover);
            else if ((index & 1) == 1) EditorGUI.DrawRect(row, RowAlt);
        }

        /// <summary>Header bar of a browser pane: dark strip, title and muted detail.</summary>
        public static void PaneHeader(Rect r, string title, string detail = null)
        {
            Ensure();
            if (Event.current.type != EventType.Repaint) return;
            PaneHead.Draw(r, false, false, false, false);
            title = Nice(title);
            float w = PaneTitle.CalcSize(new GUIContent(title)).x;
            PaneTitle.Draw(new Rect(r.x, r.y, Mathf.Min(w, r.width), r.height - 1f), title, false, false, false, false);
            if (!string.IsNullOrEmpty(detail))
                PaneDetail.Draw(new Rect(r.x + w + 6f, r.y, Mathf.Max(0f, r.width - w - 6f), r.height - 1f), detail, false, false, false, false);
        }

        /// <summary>Dark pane body with a 1px frame.</summary>
        public static void Pane(Rect r)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(r, InnerPanelColor);
            Outline(r, Frame, 1f);
        }

        /// <summary>SFM viewport backdrop (soft grey gradient with a bevelled frame).</summary>
        public static void ViewportBack(Rect r)
        {
            Ensure();
            if (Event.current.type == EventType.Repaint) Viewport.Draw(r, false, false, false, false);
        }

        public static void Outline(Rect r, Color c, float t)
        {
            if (Event.current.type != EventType.Repaint) return;
            EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, t), c);
            EditorGUI.DrawRect(new Rect(r.x, r.yMax - t, r.width, t), c);
            EditorGUI.DrawRect(new Rect(r.x, r.y, t, r.height), c);
            EditorGUI.DrawRect(new Rect(r.xMax - t, r.y, t, r.height), c);
        }

        /// <summary>Small filled tag ("IMPORTED", a system number ...). Returns its width.</summary>
        public static float Badge(Rect at, string text, Color fill)
        {
            Ensure();
            float w = Mathf.Max(at.height, BadgeText.CalcSize(new GUIContent(text)).x + 8f);
            Rect r = new Rect(at.x, at.y, w, at.height);
            if (Event.current.type == EventType.Repaint)
            {
                EditorGUI.DrawRect(new Rect(r.x - 1, r.y - 1, r.width + 2, r.height + 2), new Color(0f, 0f, 0f, 0.45f));
                EditorGUI.DrawRect(r, fill);
                EditorGUI.DrawRect(new Rect(r.x, r.y, r.width, 1f), Color.Lerp(fill, Color.white, 0.4f));
                BadgeText.Draw(r, text, false, false, false, false);
            }
            return w;
        }

        /// <summary>Message in the middle of an empty pane.</summary>
        public static void EmptyState(Rect r, string title, string hint)
        {
            Ensure();
            float w = Mathf.Min(r.width - 24f, 340f);
            float hintH = string.IsNullOrEmpty(hint) ? 0f : EmptyHint.CalcHeight(new GUIContent(hint), w);
            float y = r.y + (r.height - 22f - hintH) * 0.5f;
            GUI.Label(new Rect(r.x + (r.width - w) * 0.5f, y, w, 22f), title, EmptyTitle);
            if (hintH > 0f) GUI.Label(new Rect(r.x + (r.width - w) * 0.5f, y + 22f, w, hintH), hint, EmptyHint);
        }

        /// <summary>Slider on a thin dark track.</summary>
        public static float Slider(Rect r, float value, float min, float max)
        {
            Ensure();
            if (Event.current.type == EventType.Repaint)
            {
                Rect track = new Rect(r.x + 4f, r.y + r.height * 0.5f - 2f, r.width - 8f, 4f);
                EditorGUI.DrawRect(new Rect(track.x - 1, track.y - 1, track.width + 2, track.height + 2), Line);
                EditorGUI.DrawRect(track, new Color(0.09f, 0.09f, 0.095f, 1f));
                float t = Mathf.InverseLerp(min, max, value);
                EditorGUI.DrawRect(new Rect(track.x, track.y, track.width * t, track.height), GoldDark);
            }
            return GUI.HorizontalSlider(new Rect(r.x, r.y + (r.height - 12f) * 0.5f, r.width, 12f), value, min, max, GUIStyle.none, SliderThumb);
        }

        /// <summary>One file in a browser list: name first, folder muted after it, optional mod and IMPORTED tag.</summary>
        public static void FileRow(Rect row, int index, bool selected, string mod, string relativePath, bool imported)
        {
            Ensure();
            Row(row, index, selected);
            if (Event.current.type != EventType.Repaint) return;
            float x = row.x + 9f, right = row.xMax - 4f;
            if (imported)
            {
                float bw = BadgeText.CalcSize(new GUIContent("IMPORTED")).x + 8f;
                Badge(new Rect(right - bw, row.y + (row.height - 12f) * 0.5f, bw, 12f), "IMPORTED", new Color(0.55f, 0.78f, 0.45f, 1f));
                right -= bw + 6f;
            }
            if (!string.IsNullOrEmpty(mod))
            {
                RowMod.Draw(new Rect(x, row.y, 68f, row.height), mod, false, false, false, false);
                x += 72f;
            }
            int slash = relativePath.LastIndexOf('/');
            string name = slash >= 0 ? relativePath.Substring(slash + 1) : relativePath;
            string folder = slash > 0 ? relativePath.Substring(0, slash) : string.Empty;
            GUIStyle nameStyle = selected ? RowNameSelected : RowName;
            float nw = Mathf.Min(nameStyle.CalcSize(new GUIContent(name)).x, Mathf.Max(0f, right - x));
            nameStyle.Draw(new Rect(x, row.y, nw, row.height), name, false, false, false, false);
            if (folder.Length > 0 && right - x - nw > 30f)
                RowFolder.Draw(new Rect(x + nw + 8f, row.y + 1f, right - x - nw - 8f, row.height), folder, false, false, false, false);
        }

        /// <summary>A vertical gradient, used behind 3D previews (SFM viewport backdrop).</summary>
        public static void Gradient(Rect rect, Color top, Color bottom)
        {
            if (Event.current.type != EventType.Repaint) return;
            const int bands = 24;
            for (int i = 0; i < bands; i++)
            {
                float a = i / (float)bands, b = (i + 1) / (float)bands;
                EditorGUI.DrawRect(new Rect(rect.x, rect.y + rect.height * a, rect.width, Mathf.Ceil(rect.height * (b - a)) + 1f), Color.Lerp(top, bottom, (a + b) * 0.5f));
            }
        }

        private static Texture2D Grad(Color top, Color bottom, Color border, Color highlight)
        {
            const int w = 6, h = 24;
            Texture2D texture = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave, name = "SFM Studio UI", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            Color[] px = new Color[w * h];
            for (int y = 0; y < h; y++)
            {
                // texture rows start at the bottom
                Color c = Color.Lerp(bottom, top, y / (float)(h - 1));
                for (int x = 0; x < w; x++)
                {
                    Color p = c;
                    if (y == h - 2 && x > 0 && x < w - 1) p = Color.Lerp(c, new Color(highlight.r, highlight.g, highlight.b, 1f), highlight.a);
                    if (x == 0 || x == w - 1 || y == 0 || y == h - 1) p = border;
                    if ((x == 0 || x == w - 1) && (y == 0 || y == h - 1)) p = new Color(border.r, border.g, border.b, border.a * 0.35f);
                    px[y * w + x] = p;
                }
            }
            texture.SetPixels(px);
            texture.Apply();
            textures.Add(texture);
            return texture;
        }
    }
}
