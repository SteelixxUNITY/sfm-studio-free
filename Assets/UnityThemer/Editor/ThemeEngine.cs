using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;
using UnityEngine.UIElements;

namespace UnityThemer
{
    /// <summary>
    /// Applies a <see cref="UnityTheme"/> to the whole Unity editor, and can always undo it.
    ///
    /// Unity 2022 draws its editor from colour variables (--unity-colors-* and --theme-*):
    ///  * IMGUI windows (tabs, hierarchy, project, most inspectors) use Unity's "style catalog",
    ///    which Unity builds from its own USS files PLUS any project file whose path contains
    ///    "/Editor/" and ends in "dark.uss". We generate exactly such a file with the theme's
    ///    colours and ask Unity to rebuild the catalog.
    ///  * UI Toolkit windows (main toolbar, new inspectors, package manager...) get a second
    ///    generated stylesheet attached at runtime that overrides the same variables.
    ///
    /// Reset = empty the catalog file, rebuild, detach the stylesheet. Nothing in the Unity
    /// install or your project settings is ever modified.
    /// </summary>
    [InitializeOnLoad]
    public static class ThemeEngine
    {
        public const string Folder = "UserSettings/UnityThemer";
        public static string PresetFolder => Folder + "/Presets";
        static string SettingsPath => Folder + "/settings.json";

        const string GenFolder = "Assets/UnityThemer/Generated";
        const string UssPath = GenFolder + "/UnityThemerTheme.uss";                 // UI Toolkit panels
        // Unity only picks up catalog sheets whose path contains "/stylesheets/extensions/"
        const string CatalogFolder = "Assets/UnityThemer/Editor/StyleSheets/Extensions";
        const string CatalogPath = CatalogFolder + "/dark.uss";                     // IMGUI style catalog
        const string CatalogEmpty = "/* Unity Themer: theme off - Unity's stock colours are used. */\n";

        public static ThemerSettings Settings { get; private set; }
        public static event Action Changed;

        static StyleSheet s_Sheet;
        static double s_NextPanelScan, s_ApplyDue = -1, s_SaveDue = -1;

        static ThemeEngine()
        {
            Load();
            EditorApplication.update += Tick;
            EditorApplication.hierarchyWindowItemOnGUI += RowDecor.OnHierarchyItem;
            EditorApplication.projectWindowItemOnGUI += RowDecor.OnProjectItem;
            EditorApplication.delayCall += () =>
            {
                LegacyCleanup.Run();
                if (Settings.enabled) { s_ApplyDue = 0; }
                else if (File.Exists(CatalogPath) && File.ReadAllText(CatalogPath) != CatalogEmpty) ResetToDefault();
            };
        }

        // ================================================================== public API

        public static bool Enabled => Settings != null && Settings.enabled;
        public static UnityTheme Theme => Settings.theme;

        /// <summary>Change the theme. Applying is debounced so colour-picker drags stay smooth.</summary>
        public static void SetTheme(UnityTheme theme, bool apply = true)
        {
            Settings.theme = theme;
            QueueSave();
            if (apply && Settings.enabled) s_ApplyDue = EditorApplication.timeSinceStartup + 0.15;
            InternalEditorUtility.RepaintAllViews(); // row decorations update instantly
            Changed?.Invoke();
        }

        public static void Enable()
        {
            Settings.enabled = true;
            Save();
            Apply(Settings.theme);
            Changed?.Invoke();
        }

        /// <summary>Puts the Unity editor back to its stock look.</summary>
        [MenuItem("Tools/Unity Themer/Reset To Unity Default %&#r", priority = 1)]
        public static void ResetToDefault()
        {
            Settings.enabled = false;
            Save();
            s_ApplyDue = -1;
            try
            {
                WriteIfChanged(CatalogPath, CatalogEmpty, CatalogFolder);
                RebuildCatalog();
                DetachSheet();
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Unity Themer] Reset hit a problem. Delete Assets/UnityThemer/Editor/StyleSheets and restart Unity to be 100% stock.\n" + e);
            }
            InternalEditorUtility.RepaintAllViews();
            Changed?.Invoke();
        }

        [MenuItem("Tools/Unity Themer/Open Theme Editor", priority = 0)]
        static void OpenWindow() => ThemerWindow.Open();

        // ================================================================== apply

        public static void Apply(UnityTheme t)
        {
            try
            {
                if (!EditorGUIUtility.isProSkin)
                    Debug.LogWarning("[Unity Themer] Themes are built for Unity's dark editor theme (Preferences > General > Editor Theme > Dark).");

                // 1) IMGUI: style catalog extension
                WriteIfChanged(CatalogPath, BuildCatalogUss(t), CatalogFolder);
                RebuildCatalog();

                // 2) UI Toolkit: runtime stylesheet on every editor panel
                WriteAndAttachSheet(t);

                InternalEditorUtility.RepaintAllViews();
            }
            catch (Exception e)
            {
                Debug.LogError("[Unity Themer] Applying the theme failed, so everything was reset to default.\n" + e);
                ResetToDefault();
            }
        }

        static void Tick()
        {
            double now = EditorApplication.timeSinceStartup;
            if (s_SaveDue > 0 && now >= s_SaveDue) { s_SaveDue = -1; Save(); }
            if (!Enabled) return;

            if (s_ApplyDue >= 0 && now >= s_ApplyDue && !EditorApplication.isCompiling && !EditorApplication.isUpdating)
            {
                s_ApplyDue = -1;
                Apply(Settings.theme);
            }

            if (now >= s_NextPanelScan)
            {
                s_NextPanelScan = now + 0.75;
                AttachSheetToAllPanels(); // catches newly opened windows
            }
        }

        // ------------------------------------------------------------------ IMGUI style catalog

        static readonly Type s_EditorResources = typeof(Editor).Assembly.GetType("UnityEditor.Experimental.EditorResources");

        static void RebuildCatalog()
        {
            const BindingFlags F = BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public;
            AssetDatabase.ImportAsset(CatalogPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
            if (s_EditorResources == null) return;
            s_EditorResources.GetField("s_RefreshGlobalStyleCatalog", F)?.SetValue(null, true);
            s_EditorResources.GetMethod("BuildCatalog", F, null, Type.EmptyTypes, null)?.Invoke(null, null);
            s_EditorResources.GetMethod("RefreshSkin", F, null, Type.EmptyTypes, null)?.Invoke(null, null);
        }

        static string BuildCatalogUss(UnityTheme t)
        {
            var sb = new StringBuilder();
            sb.AppendLine("/* Generated by Unity Themer (Tools > Unity Themer). Do not edit by hand. */");
            sb.AppendLine(":root {");
            AppendVariables(sb, t);
            sb.AppendLine("}");

            var text = TextColor(t);
            sb.AppendLine($".tab-close-button {{ background-color: {Css(t.tabInactive)}; }}");
            sb.AppendLine($".tab-close-button:focus {{ background-color: {Css(t.buttonHover)}; }}");
            sb.AppendLine($".tab-scroll-button {{ color: {Css(WithAlpha(text, 0.75f))}; }}");
            sb.AppendLine($".game-object-tree-view {{ -unity-object-tree-hovered-color: {Css(Mix(t.panel, t.selection, 0.3f))}; }}");
            sb.AppendLine($".game-object-tree-view-scene-visibility {{ -unity-object-hovered-color: {Css(Mix(t.panel, t.buttonHover, 0.5f))}; -unity-object-selected-color: {Css(t.selection)}; -unity-object-selected-no-focus-color: {Css(Mix(t.panel, t.selection, 0.4f))}; background-color: {Css(Darken(t.panel, 0.08f))}; }}");
            return sb.ToString();
        }

        // ------------------------------------------------------------------ UI Toolkit layer

        static void WriteAndAttachSheet(UnityTheme t)
        {
            var sb = new StringBuilder();
            sb.AppendLine("/* Generated by Unity Themer. Do not edit - change the theme in Tools > Unity Themer. */");
            // ":root, *" so the variables are defined on every element and beat Unity's own definitions
            sb.AppendLine(":root, * {");
            AppendVariables(sb, t);
            sb.AppendLine("}");
            if (t.roundedControls)
            {
                string r = t.cornerRadius + "px";
                // NOTE: not ".unity-base-field__input" - rounding that breaks toggle buttons (e.g. Play/Pause turn white)
                sb.AppendLine($".unity-button, .unity-base-text-field__input, .unity-base-popup-field__input, .unity-object-field__input, .unity-help-box {{ border-top-left-radius: {r}; border-top-right-radius: {r}; border-bottom-left-radius: {r}; border-bottom-right-radius: {r}; }}");
            }

            bool changed = WriteIfChanged(UssPath, sb.ToString(), GenFolder);
            if (changed || !s_Sheet)
            {
                if (changed) AssetDatabase.ImportAsset(UssPath, ImportAssetOptions.ForceSynchronousImport | ImportAssetOptions.ForceUpdate);
                var sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(UssPath);
                if (!sheet) return;
                DetachSheet(); // re-add so panels pick up the re-imported contents
                s_Sheet = sheet;
            }
            AttachSheetToAllPanels();
        }

        static void AttachSheetToAllPanels()
        {
            if (!s_Sheet)
            {
                if (!File.Exists(UssPath)) return;
                s_Sheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(UssPath);
                if (!s_Sheet) return;
            }
            foreach (var p in EditorPanels())
            {
                var root = p.visualTree;
                if (root != null && !root.styleSheets.Contains(s_Sheet)) root.styleSheets.Add(s_Sheet);
            }
        }

        static void DetachSheet()
        {
            var sheet = s_Sheet ? s_Sheet : AssetDatabase.LoadAssetAtPath<StyleSheet>(UssPath);
            if (sheet)
                foreach (var p in EditorPanels())
                {
                    var root = p.visualTree;
                    if (root != null && root.styleSheets.Contains(sheet)) root.styleSheets.Remove(sheet);
                }
            s_Sheet = null;
        }

        static MethodInfo s_PanelsIterator;

        static List<IPanel> EditorPanels()
        {
            var list = new List<IPanel>();
            try
            {
                if (s_PanelsIterator == null)
                {
                    var t = typeof(VisualElement).Assembly.GetType("UnityEngine.UIElements.UIElementsUtility");
                    s_PanelsIterator = t?.GetMethod("GetPanelsIterator", BindingFlags.Static | BindingFlags.NonPublic | BindingFlags.Public);
                }
                if (s_PanelsIterator != null && s_PanelsIterator.Invoke(null, null) is IEnumerator e)
                {
                    PropertyInfo valueProp = null;
                    while (e.MoveNext())
                    {
                        var kv = e.Current;
                        if (kv == null) continue;
                        valueProp ??= kv.GetType().GetProperty("Value");
                        if (valueProp?.GetValue(kv) is IPanel panel && panel.contextType == ContextType.Editor)
                            list.Add(panel);
                    }
                    if (list.Count > 0) return list;
                }
            }
            catch { /* fall back below */ }

            foreach (var w in Resources.FindObjectsOfTypeAll<EditorWindow>())
            {
                var p = w.rootVisualElement?.panel;
                if (p != null && !list.Contains(p)) list.Add(p);
            }
            return list;
        }

        // ------------------------------------------------------------------ colour mapping

        static Color TextColor(UnityTheme t) => t.recolorText ? t.text : new Color(0.824f, 0.824f, 0.824f);
        static Color DimColor(UnityTheme t) => t.recolorText ? t.textDim : new Color(0.5f, 0.5f, 0.5f);

        static void AppendVariables(StringBuilder sb, UnityTheme t)
        {
            var text = TextColor(t);
            var dim = DimColor(t);
            var pressed = Mix(t.button, t.accent, 0.45f);
            var stripe = WithAlpha(text, Mathf.Max(0.015f, t.stripeOpacity * 0.6f));

            var v = new List<(string, Color)>
            {
                // ---- Unity palette (shared by IMGUI catalog and UI Toolkit)
                ("--unity-colors-window-background", t.panel),
                ("--unity-colors-default-background", t.panel),
                ("--unity-colors-popup-background", t.panel),
                ("--unity-colors-preview-background", t.background),
                ("--unity-colors-play_mode-background", Mix(t.panel, t.accent, 0.15f)),
                ("--unity-colors-app_toolbar-background", t.background),
                ("--unity-colors-app_toolbar_button-background", t.button),
                ("--unity-colors-app_toolbar_button-background-hover", t.buttonHover),
                ("--unity-colors-app_toolbar_button-background-pressed", pressed),
                ("--unity-colors-app_toolbar_button-background-checked", pressed),
                ("--unity-colors-app_toolbar_button-border", t.border),
                ("--unity-colors-app_toolbar_button-border_accent", t.border),
                ("--unity-colors-toolbar-background", t.headerBottom),
                ("--unity-colors-toolbar-border", t.border),
                ("--unity-colors-toolbar_button-background", t.headerBottom),
                ("--unity-colors-toolbar_button-background-hover", t.buttonHover),
                ("--unity-colors-toolbar_button-background-checked", pressed),
                ("--unity-colors-toolbar_button-background-focus", t.buttonHover),
                ("--unity-colors-toolbar_button-border", t.border),
                ("--unity-colors-toolbar_button-text", text),
                ("--unity-colors-toolbar_button-text-hover", Lighten(text, 0.3f)),
                ("--unity-colors-toolbar_button-text-checked", Lighten(text, 0.3f)),
                ("--unity-colors-headerbar-background", t.headerTop),
                ("--unity-colors-headerbar_column-background", t.headerBottom),
                ("--unity-colors-headerbar_column-background-hover", t.buttonHover),
                ("--unity-colors-headerbar_column-background-pressed", pressed),
                ("--unity-colors-inspector_titlebar-background", t.headerTop),
                ("--unity-colors-inspector_titlebar-background-hover", Mix(t.headerTop, t.buttonHover, 0.5f)),
                ("--unity-colors-inspector_titlebar-border", t.border),
                ("--unity-colors-inspector_titlebar-border_accent", t.border),
                ("--unity-colors-button-background", t.button),
                ("--unity-colors-button-background-hover", t.buttonHover),
                ("--unity-colors-button-background-pressed", pressed),
                ("--unity-colors-button-background-hover_pressed", pressed),
                ("--unity-colors-button-background-focus", t.buttonHover),
                ("--unity-colors-button-border", t.border),
                ("--unity-colors-button-border_accent", t.border),
                ("--unity-colors-button-border-hover", t.border),
                ("--unity-colors-button-border-pressed", t.border),
                ("--unity-colors-button-border-focus", t.accent),
                ("--unity-colors-button-text", text),
                ("--unity-colors-dropdown-background", t.button),
                ("--unity-colors-dropdown-background-hover", t.buttonHover),
                ("--unity-colors-dropdown-border", t.border),
                ("--unity-colors-dropdown-border_accent", t.border),
                ("--unity-colors-dropdown-text", text),
                ("--unity-colors-input_field-background", t.field),
                ("--unity-colors-input_field-border", t.border),
                ("--unity-colors-input_field-border_accent", t.border),
                ("--unity-colors-input_field-border-hover", Mix(t.border, t.buttonHover, 0.6f)),
                ("--unity-colors-input_field-border-focus", t.accent),
                ("--unity-colors-object_field-background", t.field),
                ("--unity-colors-object_field-border", t.border),
                ("--unity-colors-object_field-border-hover", Mix(t.border, t.buttonHover, 0.6f)),
                ("--unity-colors-object_field-border-focus", t.accent),
                ("--unity-colors-object_field_button-background", t.button),
                ("--unity-colors-object_field_button-background-hover", t.buttonHover),
                ("--unity-colors-default-text", text),
                ("--unity-colors-default-text-hover", Lighten(text, 0.3f)),
                ("--unity-colors-label-text", text),
                ("--unity-colors-label-text-focus", Lighten(t.accent, 0.35f)),
                ("--unity-colors-window-text", text),
                ("--unity-colors-tab-text", text),
                ("--unity-colors-helpbox-text", text),
                ("--unity-colors-progress_bar-text", text),
                ("--unity-colors-preview-text", text),
                ("--unity-colors-label-text-disabled", dim),
                ("--unity-colors-button-text-disabled", dim),
                ("--unity-colors-toggle-text-disabled", dim),
                ("--unity-colors-input_field-text-disabled", dim),
                ("--unity-colors-highlight-background", t.selection),
                ("--unity-colors-highlight-background-hover", Mix(t.panel, t.selection, 0.35f)),
                ("--unity-colors-highlight-background-hover-lighter", Mix(t.panel, t.selection, 0.5f)),
                ("--unity-colors-highlight-background-inactive", Mix(t.panel, t.selection, 0.45f)),
                ("--unity-colors-highlight-text", Color.white),
                ("--unity-colors-tab-background", t.tabInactive),
                ("--unity-colors-tab-background-checked", t.tabActive),
                ("--unity-colors-tab-background-hover", Mix(t.tabInactive, t.buttonHover, 0.4f)),
                ("--unity-colors-helpbox-background", Lighten(t.panel, 0.04f)),
                ("--unity-colors-helpbox-border", t.border),
                ("--unity-colors-box-background", Lighten(t.panel, 0.03f)),
                ("--unity-colors-box-border", t.border),
                ("--unity-colors-default-border", t.border),
                ("--unity-colors-window-border", t.border),
                ("--unity-colors-separator-background", t.border),
                ("--unity-colors-tooltip-background", t.background),
                ("--unity-colors-tooltip-border", t.accent),
                ("--unity-colors-link-text", Lighten(t.accent, 0.25f)),
                ("--unity-colors-visited_link-text", t.accent),
                ("--unity-colors-progress_bar-background", t.field),
                ("--unity-colors-progress_bar-border", t.border),
                ("--unity-colors-progress_bar_progress-background", t.accent),
                ("--unity-colors-progress-background", t.accent),
                ("--unity-colors-scrollbar_groove-background", t.background),
                ("--unity-colors-scrollbar_groove-border", t.background),
                ("--unity-colors-scrollbar_thumb-background", t.button),
                ("--unity-colors-scrollbar_thumb-background-hover", t.buttonHover),
                ("--unity-colors-scrollbar_thumb-background-pressed", pressed),
                ("--unity-colors-scrollbar_thumb-border", t.background),
                ("--unity-colors-scrollbar_button-background", t.background),
                ("--unity-colors-slider_groove-background", t.field),
                ("--unity-colors-slider_thumb-background", Lighten(t.accent, 0.1f)),
                ("--unity-colors-slider_thumb-background-hover", Lighten(t.accent, 0.3f)),
                ("--unity-colors-slider_thumb-background-focus", Lighten(t.accent, 0.3f)),
                ("--unity-colors-slider_thumb-border", t.border),
                ("--unity-colors-minmax_slider_thumb-background", t.button),
                ("--unity-colors-toggle_checkmark-background", t.field),
                ("--unity-colors-toggle_checkmark-border", t.border),
                ("--unity-colors-toggle_checkmark-border-hover", t.accent),
                ("--unity-colors-toggle_checkmark-border-focus", t.accent),
                ("--unity-colors-alternated_rows-background", stripe),

                // ---- IMGUI "--theme-*" values that Unity hard-codes in its dark catalog
                ("--theme-window-background-color", WithAlpha(t.panel, 0.95f)),
                ("--theme-view-background-color-darker", Darken(t.panel, 0.02f)),
                ("--theme-view-background-color-lighter", Darken(t.panel, 0.05f)),
                ("--theme-header-item-background-color", Darken(t.headerBottom, 0.1f)),
                ("--theme-header-bar-background-color", t.headerTop),
                ("--theme-header-bar-background-color-hover", Lighten(t.headerTop, 0.05f)),
                ("--theme-footer-bar-background-color", t.headerTop),
                ("--theme-header-box-background-color", Mix(t.panel, t.headerBottom, 0.5f)),
                ("--theme-button-drop-down-background-color-checked", pressed),
                ("--theme-line-separator-color", t.border),
                ("--theme-line-separator-color-lighter", Mix(t.button, text, 0.15f)),
                ("--theme-frame-box-background-color", Lighten(t.panel, 0.06f)),
                ("--theme-frame-box-border-color", t.border),
                ("--theme-tab-border-color-active", t.accent),
            };

            foreach (var (name, col) in v)
                sb.Append("    ").Append(name).Append(": ").Append(Css(col)).AppendLine(";");

            // border shorthands Unity also hard-codes
            sb.AppendLine($"    --theme-window-border: 1px solid {Css(t.border)};");
            sb.AppendLine($"    --theme-box-border-2: 1px solid {Css(t.border)};");
            sb.AppendLine($"    --theme-toolbar-button-border: 1px solid {Css(t.border)};");
            sb.AppendLine($"    --theme-popup-border: 1px solid {Css(Mix(t.border, t.accent, 0.5f))};");
            sb.AppendLine($"    --theme-tab-border-active: 2px solid {Css(t.accent)};");
        }

        // ------------------------------------------------------------------ utilities

        static bool WriteIfChanged(string path, string content, string folder)
        {
            Directory.CreateDirectory(folder);
            if (File.Exists(path) && File.ReadAllText(path) == content) return false;
            File.WriteAllText(path, content);
            return true;
        }

        static string Css(Color c)
        {
            var c32 = (Color32)c;
            return string.Format(CultureInfo.InvariantCulture, "rgba({0}, {1}, {2}, {3:0.###})", c32.r, c32.g, c32.b, Mathf.Clamp01(c.a));
        }

        public static Color Lighten(Color c, float amount) { var o = Color.Lerp(c, Color.white, amount); o.a = c.a; return o; }
        public static Color Darken(Color c, float amount) { var o = Color.Lerp(c, Color.black, amount); o.a = c.a; return o; }
        static Color Mix(Color a, Color b, float t) { var o = Color.Lerp(a, b, t); o.a = 1f; return o; }
        static Color WithAlpha(Color c, float a) { c.a = a; return c; }

        // ------------------------------------------------------------------ persistence

        static void Load()
        {
            try
            {
                if (File.Exists(SettingsPath))
                    Settings = JsonUtility.FromJson<ThemerSettings>(File.ReadAllText(SettingsPath));
            }
            catch (Exception e) { Debug.LogWarning("[Unity Themer] Settings file unreadable, using defaults: " + e.Message); }
            if (Settings == null || Settings.theme == null) Settings = new ThemerSettings();
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Folder);
                File.WriteAllText(SettingsPath, JsonUtility.ToJson(Settings, true));
            }
            catch (Exception e) { Debug.LogWarning("[Unity Themer] Could not save settings: " + e.Message); }
        }

        static void QueueSave() => s_SaveDue = EditorApplication.timeSinceStartup + 0.5;
    }
}
