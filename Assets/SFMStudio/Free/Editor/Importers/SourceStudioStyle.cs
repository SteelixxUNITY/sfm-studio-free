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
    /// SFM -> VRChat, material and component inspectors): SFM's dark charcoal panels and amber/gold highlights,
    /// with the bevelled, softly graded buttons and tabs of SFM's Qt interface.
    /// </summary>
    internal static class SourceStudioStyle
    {
        // ---- palette (SFM: charcoal greys + amber)
        public static readonly Color Gold = new Color(0.91f, 0.54f, 0.12f, 1f);
        public static readonly Color GoldBright = new Color(1f, 0.68f, 0.22f, 1f);
        public static readonly Color GoldDark = new Color(0.55f, 0.32f, 0.07f, 1f);
        public static readonly Color HeaderColor = new Color(0.15f, 0.155f, 0.16f, 1f);
        public static readonly Color PanelColor = new Color(0.19f, 0.195f, 0.20f, 1f);
        public static readonly Color InnerPanelColor = new Color(0.12f, 0.125f, 0.13f, 1f);
        public static readonly Color TabColor = new Color(0.22f, 0.225f, 0.23f, 1f);
        public static readonly Color ActiveTabColor = new Color(0.62f, 0.37f, 0.10f, 1f);
        public static readonly Color MutedText = new Color(0.70f, 0.71f, 0.72f, 1f);
        public static readonly Color Text = new Color(0.88f, 0.88f, 0.88f, 1f);
        public static readonly Color Line = new Color(0.07f, 0.07f, 0.075f, 1f);
        public static readonly Color RowAlt = new Color(1f, 1f, 1f, 0.025f);
        public static readonly Color RowHover = new Color(1f, 0.68f, 0.22f, 0.10f);
        public static readonly Color Good = new Color(0.47f, 0.80f, 0.42f, 1f);
        public static readonly Color Warn = new Color(0.98f, 0.74f, 0.28f, 1f);
        public static readonly Color Bad = new Color(0.95f, 0.40f, 0.34f, 1f);

        public static GUIStyle Header, Brand, Title, Subtitle, Corner, Section, Caption, Panel, Tab, ActiveTab, Chip, Button, ActiveButton, Stat;
        public static GUIStyle Primary, Card, CardTitle, Segment, ActiveSegment, Log, DropZone;
        public static GUIStyle Toolbar, ToolLabel, PaneHead, PaneTitle, PaneDetail, Viewport, Cell, MiniSegment, MiniActiveSegment,
            SliderThumb, BadgeText, EmptyTitle, EmptyHint, RowName, RowNameSelected, RowFolder, RowMod, SectionHead, SectionTitle,
            TabBar, FlatTab, FlatTabOn, Pill;

        private static readonly List<Texture2D> textures = new List<Texture2D>();
        private static readonly Dictionary<string, int> SelectedTabs = new Dictionary<string, int>();

        public static void Ensure()
        {
            if (Header != null && textures.Count > 0 && textures[0] != null) return;
            textures.Clear();

            // graded, bevelled backgrounds (9-sliced so the 1px highlight / shadow stay crisp)
            Texture2D header = Grad(new Color(0.155f, 0.16f, 0.165f), new Color(0.14f, 0.145f, 0.15f), Line, new Color(1f, 1f, 1f, 0.03f));
            Texture2D panel = Grad(new Color(0.195f, 0.2f, 0.205f), new Color(0.185f, 0.19f, 0.195f), Line, new Color(1f, 1f, 1f, 0.04f));
            Texture2D inner = Grad(InnerPanelColor, InnerPanelColor, Line, new Color(0f, 0f, 0f, 0.25f));
            Texture2D tab = Grad(new Color(0.255f, 0.26f, 0.265f), new Color(0.225f, 0.23f, 0.235f), Line, new Color(1f, 1f, 1f, 0.07f));
            Texture2D tabHover = Grad(new Color(0.305f, 0.31f, 0.315f), new Color(0.27f, 0.275f, 0.28f), new Color(0.40f, 0.26f, 0.09f), new Color(1f, 1f, 1f, 0.10f));
            Texture2D tabDown = Grad(new Color(0.17f, 0.175f, 0.18f), new Color(0.22f, 0.225f, 0.23f), Line, new Color(0f, 0f, 0f, 0.3f));
            Texture2D gold = Grad(new Color(0.84f, 0.51f, 0.14f), new Color(0.70f, 0.41f, 0.10f), new Color(0.25f, 0.13f, 0.02f), new Color(1f, 0.85f, 0.5f, 0.45f));
            Texture2D goldHover = Grad(new Color(0.93f, 0.59f, 0.19f), new Color(0.78f, 0.47f, 0.13f), new Color(0.25f, 0.13f, 0.02f), new Color(1f, 0.9f, 0.6f, 0.55f));
            Texture2D goldDown = Grad(new Color(0.55f, 0.31f, 0.07f), new Color(0.75f, 0.45f, 0.12f), new Color(0.25f, 0.13f, 0.02f), new Color(0f, 0f, 0f, 0.3f));
            Texture2D card = Grad(new Color(0.205f, 0.21f, 0.215f), new Color(0.18f, 0.185f, 0.19f), Line, new Color(1f, 1f, 1f, 0.05f));
            Texture2D drop = Grad(new Color(0.11f, 0.115f, 0.12f), new Color(0.13f, 0.135f, 0.14f), new Color(0.40f, 0.26f, 0.09f), new Color(0f, 0f, 0f, 0.2f));
            RectOffset bevel = new RectOffset(2, 2, 2, 2);

            Header = new GUIStyle { normal = { background = header }, border = bevel, padding = new RectOffset(12, 10, 8, 8), margin = new RectOffset(0, 0, 0, 0) };
            Brand = new GUIStyle(EditorStyles.miniLabel) { fontSize = 9, fontStyle = FontStyle.Bold, padding = new RectOffset(0, 0, 0, 0), normal = { textColor = new Color(0.85f, 0.58f, 0.26f, 1f) } };
            Title = new GUIStyle(EditorStyles.boldLabel) { fontSize = 15, fontStyle = FontStyle.Bold, normal = { textColor = new Color(1f, 0.92f, 0.78f, 1f) } };
            Subtitle = new GUIStyle(EditorStyles.miniLabel) { fontSize = 10, wordWrap = true, normal = { textColor = MutedText } };
            Corner = new GUIStyle(EditorStyles.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter, normal = { textColor = Gold } };
            Section = new GUIStyle(EditorStyles.boldLabel) { fontSize = 10, fontStyle = FontStyle.Bold, normal = { textColor = GoldBright }, margin = new RectOffset(0, 0, 3, 0) };
            Caption = new GUIStyle(EditorStyles.miniLabel) { wordWrap = true, normal = { textColor = MutedText } };
            Panel = new GUIStyle { normal = { background = panel }, border = bevel, padding = new RectOffset(12, 12, 9, 11), margin = new RectOffset(4, 4, 2, 2) };
            Tab = new GUIStyle(EditorStyles.miniButton)
            {
                fontSize = 10,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
                fixedHeight = 27,
                stretchWidth = true,
                border = bevel,
                normal = { background = tab, textColor = new Color(0.86f, 0.86f, 0.86f, 1f) },
                hover = { background = tabHover, textColor = Color.white },
                active = { background = tabDown, textColor = GoldBright },
                focused = { background = tab, textColor = new Color(0.86f, 0.86f, 0.86f, 1f) },
                onNormal = { background = gold, textColor = Color.white },
                onHover = { background = goldHover, textColor = Color.white },
                margin = new RectOffset(1, 1, 1, 1),
                padding = new RectOffset(3, 3, 2, 2)
            };
            ActiveTab = new GUIStyle(Tab)
            {
                normal = { background = gold, textColor = Color.white },
                hover = { background = goldHover, textColor = Color.white },
                active = { background = goldDown, textColor = Color.white },
                onNormal = { background = gold, textColor = Color.white }
            };
            Chip = new GUIStyle(EditorStyles.helpBox) { alignment = TextAnchor.MiddleCenter, fontSize = 9, fontStyle = FontStyle.Bold, border = bevel, normal = { background = inner, textColor = GoldBright }, padding = new RectOffset(6, 6, 4, 4) };
            Button = new GUIStyle(Tab) { fixedHeight = 28, fontSize = 11, fontStyle = FontStyle.Normal, margin = new RectOffset(2, 2, 2, 2), padding = new RectOffset(8, 8, 2, 2) };
            ActiveButton = new GUIStyle(ActiveTab) { fixedHeight = 28, fontSize = 11, fontStyle = FontStyle.Bold, margin = new RectOffset(2, 2, 2, 2), padding = new RectOffset(8, 8, 2, 2) };
            Stat = new GUIStyle(EditorStyles.miniBoldLabel) { alignment = TextAnchor.MiddleCenter, border = bevel, clipping = TextClipping.Clip, normal = { background = inner, textColor = new Color(1f, 0.9f, 0.7f, 1f) }, padding = new RectOffset(8, 8, 3, 3), margin = new RectOffset(2, 2, 1, 1) };
            TabBar = new GUIStyle { normal = { background = Grad(InnerPanelColor, InnerPanelColor, InnerPanelColor, new Color(0f, 0f, 0f, 0f)) }, border = bevel, padding = new RectOffset(6, 6, 4, 0), margin = new RectOffset(0, 0, 0, 0) };
            FlatTab = new GUIStyle(EditorStyles.label)
            {
                fontSize = 10, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter, clipping = TextClipping.Clip, border = bevel,
                padding = new RectOffset(8, 8, 0, 2), margin = new RectOffset(1, 1, 0, 0),
                normal = { textColor = new Color(0.66f, 0.67f, 0.68f, 1f) },
                hover = { background = Grad(new Color(1f, 1f, 1f, 0.05f), new Color(1f, 1f, 1f, 0.03f), new Color(0f, 0f, 0f, 0f), new Color(0f, 0f, 0f, 0f)), textColor = Color.white }
            };
            FlatTabOn = new GUIStyle(FlatTab)
            {
                normal = { background = Grad(new Color(0.215f, 0.22f, 0.225f), new Color(0.195f, 0.2f, 0.205f), new Color(0f, 0f, 0f, 0f), new Color(1f, 1f, 1f, 0.06f)), textColor = GoldBright },
                hover = { background = Grad(new Color(0.235f, 0.24f, 0.245f), new Color(0.205f, 0.21f, 0.215f), new Color(0f, 0f, 0f, 0f), new Color(1f, 1f, 1f, 0.08f)), textColor = GoldBright }
            };
            Pill = new GUIStyle(EditorStyles.miniBoldLabel) { fontSize = 9, alignment = TextAnchor.MiddleLeft, padding = new RectOffset(18, 9, 0, 0), normal = { textColor = Text } };

            Primary = new GUIStyle(ActiveTab) { fontSize = 12, fixedHeight = 38, margin = new RectOffset(4, 4, 6, 6) };
            Card = new GUIStyle { normal = { background = card }, border = bevel, padding = new RectOffset(12, 10, 8, 10), margin = new RectOffset(6, 6, 4, 6) };
            CardTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 11, fontStyle = FontStyle.Bold, normal = { textColor = GoldBright } };
            Segment = new GUIStyle(Tab) { fixedHeight = 22, fontSize = 10, margin = new RectOffset(0, 0, 1, 1) };
            ActiveSegment = new GUIStyle(ActiveTab) { fixedHeight = 22, fontSize = 10, margin = new RectOffset(0, 0, 1, 1) };
            Log = new GUIStyle(EditorStyles.label) { wordWrap = true, richText = true, fontSize = 11, normal = { textColor = Text } };
            DropZone = new GUIStyle(EditorStyles.centeredGreyMiniLabel) { alignment = TextAnchor.MiddleCenter, border = bevel, normal = { background = drop, textColor = MutedText } };

            // browser panes (SFM's asset browser: graded pane headers, viewport backdrop, bevelled cells)
            Texture2D paneHead = Grad(new Color(0.235f, 0.24f, 0.245f), new Color(0.165f, 0.17f, 0.175f), Line, new Color(1f, 1f, 1f, 0.08f));
            Texture2D viewport = Grad(new Color(0.33f, 0.335f, 0.34f), new Color(0.19f, 0.195f, 0.2f), Line, new Color(1f, 1f, 1f, 0.06f));
            Texture2D cell = Grad(new Color(0.215f, 0.22f, 0.225f), new Color(0.17f, 0.175f, 0.18f), Line, new Color(1f, 1f, 1f, 0.07f));
            Texture2D cellHover = Grad(new Color(0.27f, 0.265f, 0.25f), new Color(0.2f, 0.195f, 0.185f), new Color(0.40f, 0.26f, 0.09f), new Color(1f, 0.85f, 0.5f, 0.12f));
            Texture2D cellOn = Grad(new Color(0.42f, 0.27f, 0.09f), new Color(0.27f, 0.17f, 0.05f), Gold, new Color(1f, 0.85f, 0.5f, 0.35f));
            Texture2D thumb = Grad(new Color(1f, 0.72f, 0.3f), new Color(0.72f, 0.42f, 0.1f), new Color(0.25f, 0.13f, 0.02f), new Color(1f, 0.95f, 0.75f, 0.6f));
            Toolbar = new GUIStyle { normal = { background = header }, border = bevel, padding = new RectOffset(8, 8, 5, 5), margin = new RectOffset(0, 0, 0, 4) };
            ToolLabel = new GUIStyle(Section) { alignment = TextAnchor.MiddleLeft, margin = new RectOffset(2, 4, 0, 0), fixedHeight = 20 };
            PaneHead = new GUIStyle { normal = { background = paneHead }, border = bevel };
            PaneTitle = new GUIStyle(Section) { alignment = TextAnchor.MiddleLeft, margin = new RectOffset(0, 0, 0, 0), padding = new RectOffset(8, 0, 0, 0), clipping = TextClipping.Clip };
            PaneDetail = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, normal = { textColor = MutedText } };
            Viewport = new GUIStyle { normal = { background = viewport }, border = bevel };
            Cell = new GUIStyle { normal = { background = cell }, hover = { background = cellHover }, onNormal = { background = cellOn }, onHover = { background = cellOn }, border = bevel };
            MiniSegment = new GUIStyle(Segment) { fixedHeight = 16, fontSize = 9, padding = new RectOffset(6, 6, 1, 1), margin = new RectOffset(0, 0, 0, 0) };
            MiniActiveSegment = new GUIStyle(ActiveSegment) { fixedHeight = 16, fontSize = 9, padding = new RectOffset(6, 6, 1, 1), margin = new RectOffset(0, 0, 0, 0) };
            SliderThumb = new GUIStyle { normal = { background = thumb }, hover = { background = thumb }, active = { background = thumb }, border = bevel, fixedWidth = 10, fixedHeight = 12 };
            BadgeText = new GUIStyle(EditorStyles.miniBoldLabel) { fontSize = 8, alignment = TextAnchor.MiddleCenter, padding = new RectOffset(0, 0, 0, 0), normal = { textColor = new Color(0.1f, 0.08f, 0.05f, 1f) } };
            EmptyTitle = new GUIStyle(EditorStyles.boldLabel) { fontSize = 13, alignment = TextAnchor.MiddleCenter, wordWrap = true, normal = { textColor = GoldBright } };
            EmptyHint = new GUIStyle(EditorStyles.miniLabel) { alignment = TextAnchor.UpperCenter, wordWrap = true, normal = { textColor = MutedText } };
            RowName = new GUIStyle(EditorStyles.label) { fontSize = 11, alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, padding = new RectOffset(0, 0, 0, 0), normal = { textColor = Text } };
            RowNameSelected = new GUIStyle(RowName) { fontStyle = FontStyle.Bold, normal = { textColor = Color.white } };
            RowFolder = new GUIStyle(RowName) { fontSize = 10, normal = { textColor = new Color(0.55f, 0.56f, 0.57f, 1f) } };
            RowMod = new GUIStyle(RowName) { fontSize = 10, fontStyle = FontStyle.Bold, normal = { textColor = new Color(0.85f, 0.62f, 0.3f, 1f) } };

            // section title strip (SFM property-panel header: graded bar, amber edge, gold under-line)
            Texture2D sectionHead = Grad(new Color(0.245f, 0.25f, 0.255f), new Color(0.195f, 0.2f, 0.205f), Line, new Color(1f, 1f, 1f, 0.07f));
            SectionHead = new GUIStyle { normal = { background = sectionHead }, border = bevel };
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
                EditorGUILayout.BeginHorizontal();
                DrawLogos();
                EditorGUILayout.BeginVertical();
                if (!string.IsNullOrEmpty(brand)) GUILayout.Label(brand, Brand);
                EditorGUILayout.BeginHorizontal();
                GUILayout.Label(title, Title, GUILayout.ExpandWidth(false));
                if (!string.IsNullOrEmpty(subtitle))
                {
                    GUILayout.Space(6f);
                    using (new EditorGUILayout.VerticalScope())
                    {
                        GUILayout.Space(5f);
                        GUILayout.Label(subtitle, Subtitle);
                    }
                }
                EditorGUILayout.EndHorizontal();
                EditorGUILayout.EndVertical();
                GUILayout.FlexibleSpace();
                if (!string.IsNullOrEmpty(chip))
                {
                    using (new EditorGUILayout.VerticalScope(GUILayout.ExpandWidth(false)))
                    {
                        GUILayout.Space(6f);
                        StatusPill(chip.Replace('\n', ' '), ChipColor(chip));
                    }
                }
                EditorGUILayout.EndHorizontal();
                if (!string.IsNullOrEmpty(description))
                {
                    GUILayout.Space(2f);
                    EditorGUILayout.LabelField(SfmNaming.T(description), Caption);
                }
            }
            Rect rule = GUILayoutUtility.GetRect(1f, 1f, GUILayout.ExpandWidth(true));
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(rule, new Color(Gold.r, Gold.g, Gold.b, 0.55f));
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
            if (EditorGUIUtility.currentViewWidth < 420f)
            {
                // narrow inspectors: just the SFM logo
                if (sfm == null) return;
                Rect small = GUILayoutUtility.GetRect(34f, 34f, GUILayout.Width(34f), GUILayout.Height(34f));
                if (Event.current.type == EventType.Repaint) GUI.DrawTexture(small, sfm, ScaleMode.ScaleToFit);
                GUILayout.Space(8f);
                return;
            }
            Rect r = GUILayoutUtility.GetRect(92f, 42f, GUILayout.Width(92f), GUILayout.Height(42f));
            if (Event.current.type == EventType.Repaint)
            {
                if (sfm != null) GUI.DrawTexture(new Rect(r.x, r.y, 42f, 42f), sfm, ScaleMode.ScaleToFit);
                Color old = GUI.color;
                GUI.color = new Color(Gold.r, Gold.g, Gold.b, 0.8f);
                GUI.Label(new Rect(r.x + 44f, r.y + 11f, 12f, 20f), ">", Title);
                GUI.color = old;
                if (unity != null) GUI.DrawTexture(new Rect(r.x + 58f, r.y + 4f, 34f, 34f), unity, ScaleMode.ScaleToFit);
            }
            GUILayout.Space(10f);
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

        /// <summary>SFM's amber divider: a gold line with a darker under-edge.</summary>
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

        /// <summary>A flat tab bar with a gold underline on the open tab (wraps onto two rows when narrow). Returns the selected index.</summary>
        public static int TabStrip(int selected, string[] names, float height = 26f)
        {
            Ensure();
            float needed = 0f;
            foreach (string name in names) needed += Mathf.Max(64f, FlatTab.CalcSize(new GUIContent(name)).x + 14f);
            int perRow = EditorGUIUtility.currentViewWidth - 36f < needed ? Mathf.CeilToInt(names.Length / 2f) : names.Length;
            EditorGUILayout.BeginVertical(TabBar);
            for (int start = 0; start < names.Length; start += perRow)
            {
                EditorGUILayout.BeginHorizontal();
                for (int i = start; i < Mathf.Min(names.Length, start + perRow); i++)
                {
                    bool on = i == selected;
                    if (GUILayout.Button(names[i], on ? FlatTabOn : FlatTab, GUILayout.Height(height), GUILayout.MinWidth(40f))) { selected = i; GUI.FocusControl(null); }
                    Rect r = GUILayoutUtility.GetLastRect();
                    if (Event.current.type == EventType.Repaint)
                    {
                        if (on) EditorGUI.DrawRect(new Rect(r.x, r.yMax - 2f, r.width, 2f), Gold);
                        else if (r.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(new Rect(r.x + 6f, r.yMax - 1f, r.width - 12f, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.45f));
                    }
                }
                EditorGUILayout.EndHorizontal();
            }
            EditorGUILayout.EndVertical();
            return selected;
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
            EditorGUILayout.BeginVertical(Panel);
            Rect head = EditorGUILayout.GetControlRect(false, 18f);
            if (Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(head.x, head.y + 3f, 3f, 12f), Gold);
            head.xMin += 9f;
            float lampWidth = 0f;
            if (state >= 0)
            {
                string text = state > 0 ? "ON" : "OFF";
                lampWidth = Mathf.Max(30f, BadgeText.CalcSize(new GUIContent(text)).x + 12f);
                Badge(new Rect(head.xMax - lampWidth, head.y + 3f, lampWidth, 12f), text, state > 0 ? Good : new Color(0.38f, 0.385f, 0.39f, 1f));
            }
            GUI.Label(new Rect(head.x, head.y, head.width - lampWidth - 6f, head.height), SfmNaming.T(title), SectionTitle);
            if (!string.IsNullOrEmpty(caption))
            {
                EditorGUILayout.Space(1);
                EditorGUILayout.LabelField(SfmNaming.T(caption), Caption);
            }
            Rect hair = EditorGUILayout.GetControlRect(false, 1f);
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(new Rect(hair.x, hair.y + 3f, hair.width, 1f), new Color(1f, 1f, 1f, 0.06f));
            EditorGUILayout.Space(6);
        }

        public static void EndSection()
        {
            EditorGUILayout.EndVertical();
            EditorGUILayout.Space(6);
        }

        /// <summary>A bevelled card with an amber edge and title (SFM property panel).</summary>
        public static void BeginCard(string title)
        {
            Ensure();
            Rect r = EditorGUILayout.BeginVertical(Card);
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(new Rect(r.x, r.y + 1f, 3f, r.height - 2f), Gold);
            GUILayout.Label(title, CardTitle);
            GUILayout.Space(2f);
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
                EditorGUI.DrawRect(new Rect(bar.x - 4f, bar.y, bar.width + 8f, bar.height), InnerPanelColor);
                EditorGUI.DrawRect(new Rect(bar.x - 4f, bar.y, bar.width + 8f, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.4f));
            }
            GUILayout.Space(4f);
            GUILayout.Label(string.IsNullOrEmpty(left) ? "Ready" : left, Caption, GUILayout.Height(20f));
            GUILayout.FlexibleSpace();
            GUILayout.Label(right, Brand, GUILayout.Height(20f));
            GUILayout.Space(2f);
            EditorGUILayout.EndHorizontal();
        }

        public static void DrawStats(params string[] values)
        {
            Ensure();
            EditorGUILayout.BeginHorizontal();
            foreach (string value in values) GUILayout.Label(value, Stat, GUILayout.Height(22), GUILayout.MinWidth(40f));
            EditorGUILayout.EndHorizontal();
        }

        /// <summary>Background of a list row: selected (amber), hovered, or alternating stripe.</summary>
        public static void Row(Rect row, int index, bool selected)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (selected)
            {
                EditorGUI.DrawRect(row, ActiveTabColor);
                EditorGUI.DrawRect(new Rect(row.x, row.y, 3f, row.height), GoldBright);
            }
            else if (row.Contains(Event.current.mousePosition)) EditorGUI.DrawRect(row, RowHover);
            else if ((index & 1) == 1) EditorGUI.DrawRect(row, RowAlt);
        }

        /// <summary>Header bar of a browser pane: graded strip, amber title, muted detail and a gold under-line.</summary>
        public static void PaneHeader(Rect r, string title, string detail = null)
        {
            Ensure();
            if (Event.current.type != EventType.Repaint) return;
            PaneHead.Draw(r, false, false, false, false);
            EditorGUI.DrawRect(new Rect(r.x + 1, r.yMax - 2f, r.width - 2, 1f), new Color(Gold.r, Gold.g, Gold.b, 0.8f));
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
            Outline(r, Line, 1f);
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
            Rect line = new Rect(r.x + (r.width - 40f) * 0.5f, y - 8f, 40f, 2f);
            if (Event.current.type == EventType.Repaint) EditorGUI.DrawRect(line, new Color(Gold.r, Gold.g, Gold.b, 0.6f));
            GUI.Label(new Rect(r.x + (r.width - w) * 0.5f, y, w, 22f), title, EmptyTitle);
            if (hintH > 0f) GUI.Label(new Rect(r.x + (r.width - w) * 0.5f, y + 22f, w, hintH), hint, EmptyHint);
        }

        /// <summary>Gold-thumb slider on a thin dark track.</summary>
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
                Badge(new Rect(right - bw, row.y + (row.height - 12f) * 0.5f, bw, 12f), "IMPORTED", selected ? GoldBright : new Color(0.55f, 0.78f, 0.45f, 1f));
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
