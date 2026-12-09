// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System.Collections.Generic;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditorInternal;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Inspector naming mode shared by every SFM / Source shader inspector.
    /// "SFM names" shows the Source Filmmaker / VMT terms (Phong, $selfillum, Half-Lambert...).
    /// "Unity names" rewrites the same labels into the words Unity users know (Specular, Emission, Wrapped diffuse...).
    /// Only the text changes: properties, values and the shaders themselves are untouched.
    /// Whatever mode is active, hovering a label shows the name from the other mode.
    /// </summary>
    internal static class SfmNaming
    {
        private const string PrefKey = "SfmStudio.Inspector.UnityNames";
        private static readonly Dictionary<string, string> Cache = new Dictionary<string, string>();
        private static int cachedMode = -1; // -1 = not read from EditorPrefs yet

        /// <summary>True = Unity names. Read once from EditorPrefs (labels ask for it many times per repaint).</summary>
        public static bool UnityNames
        {
            get
            {
                if (cachedMode < 0) cachedMode = EditorPrefs.GetBool(PrefKey, false) ? 1 : 0;
                return cachedMode == 1;
            }
            set
            {
                if (value == UnityNames) return;
                EditorPrefs.SetBool(PrefKey, value);
                cachedMode = value ? 1 : 0;
                InternalEditorUtility.RepaintAllViews();
            }
        }

        // ---------------------------------------------------------------------------------- public API

        /// <summary>Label text for the active mode.</summary>
        public static string T(string label)
        {
            if (string.IsNullOrEmpty(label) || !UnityNames) return label;
            return ToUnity(label);
        }

        /// <summary>Label text for every entry (tab strips).</summary>
        public static string[] T(string[] labels)
        {
            if (labels == null || !UnityNames) return labels;
            string[] result = new string[labels.Length];
            for (int i = 0; i < labels.Length; i++) result[i] = ToUnity(labels[i]);
            return result;
        }

        /// <summary>A label for the active mode whose tooltip tells the name used by the other mode.</summary>
        public static GUIContent C(string label, string tooltip = null)
        {
            if (string.IsNullOrEmpty(label)) return new GUIContent(label, tooltip ?? string.Empty);
            string unity = ToUnity(label);
            string tip = tooltip ?? string.Empty;
            if (unity != label)
            {
                string other = UnityNames ? "SFM / Source name:  " + label : "Unity name:  " + unity;
                tip = string.IsNullOrEmpty(tip) ? other : tip + "\n\n" + other;
            }
            return new GUIContent(UnityNames ? unity : label, tip);
        }

        /// <summary>Full settings panel (put in a shader inspector's ADVANCED tab).</summary>
        public static void DrawSettingsPanel()
        {
            SourceStudioStyle.BeginSection("INSPECTOR NAMING", "Choose which words this inspector uses. Only the labels change; your material, its values and the shader stay exactly the same.");
            int mode = SourceStudioStyle.Segmented(UnityNames ? 1 : 0, new[] { "SFM / SOURCE NAMES", "UNITY NAMES" });
            UnityNames = mode == 1;
            EditorGUILayout.Space(3);
            GUILayout.Label(UnityNames
                ? "Unity names: Phong is shown as Specular, self-illumination as Emission, Half-Lambert as Wrapped diffuse, $envmap as Reflection and so on. VMT parameter names ($basetexture...) are hidden."
                : "SFM names: the terms from Source Filmmaker, Hammer and the .vmt file (Phong, $selfillum, Half-Lambert, $envmap...).",
                SourceStudioStyle.Caption);
            GUILayout.Label("Tip: hover any label to see its name in the other mode. This setting is shared by every SFM / Source material inspector.", SourceStudioStyle.Caption);
            EditorGUILayout.Space(2);
            DrawGlossary();
            SourceStudioStyle.EndSection();
        }

        private static bool glossaryOpen;

        private static void DrawGlossary()
        {
            glossaryOpen = EditorGUILayout.Foldout(glossaryOpen, "SFM → Unity glossary", true);
            if (!glossaryOpen) return;
            for (int i = 0; i < Glossary.GetLength(0); i++)
            {
                Rect row = EditorGUILayout.GetControlRect(false, 16f);
                if (Event.current.type == EventType.Repaint && i % 2 == 0) EditorGUI.DrawRect(row, SourceStudioStyle.RowAlt);
                float half = row.width * 0.5f;
                GUI.Label(new Rect(row.x + 4f, row.y, half - 6f, row.height), Glossary[i, 0], SourceStudioStyle.RowName);
                GUI.Label(new Rect(row.x + half, row.y, half - 4f, row.height), Glossary[i, 1], SourceStudioStyle.RowMod);
            }
        }

        /// <summary>Compact switch drawn under every shader inspector's footer.</summary>
        public static void DrawSwitchBar()
        {
            SourceStudioStyle.Ensure();
            EditorGUILayout.Space(2);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(new GUIContent("LABELS", "Show SFM / Source terms or the Unity terms for the same settings. Also in the ADVANCED tab."), SourceStudioStyle.Brand, GUILayout.Width(46f));
            if (GUILayout.Button(new GUIContent("SFM", "Source Filmmaker / VMT names"), UnityNames ? SourceStudioStyle.MiniSegment : SourceStudioStyle.MiniActiveSegment, GUILayout.Width(54f)))
                UnityNames = false;
            if (GUILayout.Button(new GUIContent("UNITY", "Names Unity users know (Specular, Emission, Albedo...)"), UnityNames ? SourceStudioStyle.MiniActiveSegment : SourceStudioStyle.MiniSegment, GUILayout.Width(54f)))
                UnityNames = true;
            GUILayout.FlexibleSpace();
            EditorGUILayout.EndHorizontal();
        }

        // ---------------------------------------------------------------------------------- translation

        private static readonly string[,] Glossary =
        {
            { "Phong", "Specular highlights" },
            { "Phong exponent", "Specular glossiness" },
            { "Phong boost", "Specular intensity" },
            { "Phong warp", "Specular ramp" },
            { "Self-illumination ($selfillum)", "Emission" },
            { "Half-Lambert", "Wrapped diffuse" },
            { "Light warp", "Toon (lighting) ramp" },
            { "$basetexture", "Albedo / base map" },
            { "$bumpmap", "Normal map" },
            { "$envmap / environment map", "Reflection (cubemap / probe)" },
            { "Alpha test", "Cutout" },
            { "Translucent", "Transparent" },
            { "$overbrightfactor", "HDR brightness multiplier" },
            { "$depthblend", "Soft particles" },
            { "Flipbook / VTF animation", "Sprite sheet animation" },
            { "Mod2x", "Multiply ×2" },
            { "Sclera", "Eye white" },
            { "Dilation", "Pupil size" },
            { "DuDv map", "Distortion map" },
        };

        /// <summary>Exact overrides (case-insensitive) for labels / captions that read badly with word swaps.</summary>
        private static readonly Dictionary<string, string> Exact = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "SFM ACCURATE SHADING", "SOURCE LIGHTING MODEL" },
            { "Light this material with the VertexLitGeneric rules Source Filmmaker uses", "Use Source Filmmaker's lighting math (wrapped diffuse, Source specular) instead of a Unity Standard-like look" },
            { "Use SFM accurate shading", "Use Source lighting model" },
            { "Mask Phong with the normal map alpha", "Specular mask from normal map alpha" },
            { "Phong mask (normal alpha)", "Specular mask (normal map alpha)" },
            { "Mask from base alpha", "Specular mask from albedo alpha" },
            { "Exponent from texture (1-150)", "Glossiness from texture (1-150)" },
            { "Rim mask in exponent alpha", "Rim mask in glossiness map alpha" },
            { "Environment mask from base alpha", "Reflection mask from albedo alpha" },
            { "PHONG SPECULAR", "SPECULAR HIGHLIGHTS" },
            { "Source-style highlights and exponent maps", "Shiny highlights, glossiness and specular maps" },
            { "Enable Phong highlights", "Enable specular highlights" },
            { "Fresnel min / max / exponent", "Fresnel facing / side / edge" },
            { "Tint specular by albedo", "Tint specular by albedo (metal look)" },
            { "Neutralize colored scene lighting", "Remove light color tint" },
            { "Use material's own cubemap ($envmap)", "Use a custom reflection cubemap" },
            { "Own cubemap (off = scene reflection probe)", "Custom cubemap (empty = reflection probe)" },
            { "Own cubemap dims in dark scenes (like an SFM map)", "Dim custom cubemap in dark scenes" },
            { "Environment specular response", "Cubemap / reflection probe reflections" },
            { "Enable environment map response", "Enable reflections" },
            { "VTF-STYLE ANIMATION", "SPRITE SHEET ANIMATION" },
            { "Surface maps, lighting, VTF-style animation and extended values.", "Albedo, normal and specular maps, lighting, sprite sheet animation and extended values." },
            { "Flipbook layouts and independent scroll rates", "Sprite sheet layouts and independent UV scroll speeds" },
            { "LIGHT WARP & MASKS", "TOON RAMP & MASKS" },
            { "Optional lookup ramps and lighting masks", "Optional toon lighting ramp and emission / reflection masks" },
            { "Add a steady glow using a tint and mask", "Glow that is not affected by lighting" },
            { "Source particle color math and overbright controls", "Particle color math and HDR brightness" },
            { "Blend particle edges against scene depth", "Fade particles where they touch geometry" },
            { "Add self", "Additive self-glow" },
            { "Use add-over blend", "Use premultiplied (add-over) blend" },
            { "Raytrace sphere ($raytracesphere)", "Per-pixel sphere projection" },
            { "Raytrace sphere", "Per-pixel sphere projection" },
            { "Clip outside sphere ($spheretexkillcombo)", "Clip pixels outside the eyeball" },
            { "Source iris scale", "Iris scale" },
            { "OLD 'EYES' SHADER", "LEGACY EYE SHADER" },
        };

        /// <summary>VMT parameters → Unity wording.</summary>
        private static readonly Dictionary<string, string> Params = new Dictionary<string, string>(System.StringComparer.OrdinalIgnoreCase)
        {
            { "basetexture", "albedo map" }, { "basetexture2", "second albedo map" }, { "bumpmap", "normal map" }, { "normalmap", "normal map" },
            { "selfillum", "emission" }, { "selfillumtint", "emission color" }, { "selfillummask", "emission mask" },
            { "envmap", "reflection cubemap" }, { "envmapmask", "reflection mask" }, { "envmaptint", "reflection color" },
            { "envmapcontrast", "reflection contrast" }, { "envmapsaturation", "reflection saturation" },
            { "phong", "specular" }, { "phongexponent", "specular glossiness" }, { "phongboost", "specular intensity" },
            { "halflambert", "wrapped diffuse" }, { "lightwarptexture", "toon ramp" },
            { "overbrightfactor", "HDR brightness multiplier" }, { "addself", "additive self-glow" },
            { "blendframes", "blend sprite frames" }, { "maxlumframeblend1", "brightest-frame blend" }, { "maxlumframeblend2", "brightest-frame blend (2nd sequence)" },
            { "extractgreenalpha", "green channel as alpha" }, { "dualsequence", "second sprite sequence" }, { "sequence_blend_mode", "sequence blend mode" },
            { "depthblend", "soft particles" }, { "depthblendscale", "soft particle distance" }, { "inversedepthblend", "invert soft particles" },
            { "minsize", "min screen size" }, { "maxsize", "max screen size" }, { "startfadesize", "fade start screen size" }, { "endfadesize", "fade end screen size" },
            { "maxdistance", "max view distance" }, { "farfadeinterval", "distance fade length" }, { "nofog", "ignore fog" },
            { "ramptexture", "color ramp" }, { "addbasetexture2", "second texture amount" }, { "ignorez", "always on top (ZTest Always)" },
            { "refractamount", "distortion amount" }, { "refracttint", "distortion tint" },
            { "additive", "additive" }, { "addoverblend", "premultiplied add-over" }, { "mod2x", "multiply ×2" }, { "opaque", "opaque" },
            { "iris", "iris" }, { "corneatexture", "cornea" }, { "ambientoccltexture", "ambient occlusion" },
            { "parallaxstrength", "parallax depth" }, { "corneabumpstrength", "cornea bump" }, { "dilation", "pupil size" },
            { "raytracesphere", "per-pixel sphere projection" }, { "spheretexkillcombo", "clip outside eyeball" },
        };

        /// <summary>Word / phrase swaps applied in order (longest phrases first).</summary>
        private static readonly KeyValuePair<Regex, string>[] Rules = BuildRules(new[,]
        {
            { @"self[- ]?illumination mask", "emission mask" },
            { @"self[- ]?illumination", "emission" },
            { @"self[- ]?illum", "emission" },
            { @"glow stays bright", "emission stays bright" },
            { @"glow tint", "emission color" },
            { @"glow brightness", "emission intensity" },
            { @"glow strength", "emission intensity" },
            { @"glow mask", "emission mask" },
            { @"phong exponent texture", "glossiness map" },
            { @"phong exponent", "specular glossiness" },
            { @"exponent texture", "glossiness map" },
            { @"phong boost", "specular intensity" },
            { @"phong tint", "specular color" },
            { @"phong warp lookup", "specular ramp" },
            { @"phong warp", "specular ramp" },
            { @"phong mask", "specular mask" },
            { @"phong highlights", "specular highlights" },
            { @"phong", "specular" },
            { @"half[- ]?lambert", "wrapped diffuse" },
            { @"light ?warp ramp", "toon ramp" },
            { @"light ?warp", "toon ramp" },
            { @"environment map response", "reflections" },
            { @"environment reflection", "reflections" },
            { @"environment map", "reflection" },
            { @"environment mask", "reflection mask" },
            { @"environment tint", "reflection color" },
            { @"environment", "reflection" },
            { @"env ?map", "reflection" },
            { @"base texture", "albedo map" },
            { @"base tint", "albedo color" },
            { @"base alpha", "albedo alpha" },
            { @"base surface", "surface inputs" },
            { @"second normal map", "detail normal map" },
            { @"second normal", "detail normal" },
            { @"bump ?map", "normal map" },
            { @"alpha-test cutoff", "alpha clip threshold" },
            { @"alpha[- ]test", "cutout" },
            { @"translucent", "transparent" },
            { @"face culling", "render face (cull)" },
            { @"vtf-style", "sprite sheet" },
            { @"flipbook", "sprite sheet" },
            { @"rim exponent", "rim power" },
            { @"rim boost", "rim intensity" },
            { @"ambient lift", "ambient boost" },
            { @"overbright factor", "HDR brightness multiplier" },
            { @"overbright", "HDR brightness" },
            { @"mod2x", "multiply ×2" },
            { @"depth softening", "soft particles" },
            { @"depth blend", "soft particles" },
            { @"sclera", "eye white" },
            { @"pupil dilation", "pupil size" },
            { @"dilation", "pupil size" },
            { @"dudv", "distortion" },
            { @"vertexlitgeneric", "Source lit" },
            { @"exponent", "power" },
        });

        private static readonly Regex ParamInParens = new Regex(@"\s*\(\s*\$[A-Za-z0-9_]+\s*\)", RegexOptions.Compiled);
        private static readonly Regex ParamToken = new Regex(@"\$([A-Za-z0-9_]+)", RegexOptions.Compiled);
        private static readonly Regex Spaces = new Regex(@" {3,}", RegexOptions.Compiled);

        private static KeyValuePair<Regex, string>[] BuildRules(string[,] table)
        {
            var list = new KeyValuePair<Regex, string>[table.GetLength(0)];
            for (int i = 0; i < list.Length; i++)
                list[i] = new KeyValuePair<Regex, string>(
                    new Regex(@"(?<![A-Za-z])" + table[i, 0] + @"(?![A-Za-z])", RegexOptions.IgnoreCase | RegexOptions.Compiled), table[i, 1]);
            return list;
        }

        /// <summary>The Unity-mode text for a label (independent of the active mode).</summary>
        public static string ToUnity(string label)
        {
            if (string.IsNullOrEmpty(label)) return label;
            string cached;
            if (Cache.TryGetValue(label, out cached)) return cached;

            string text = label.Trim();
            string exact;
            if (Exact.TryGetValue(text, out exact))
            {
                Cache[label] = exact;
                return exact;
            }

            bool allCaps = IsAllCaps(text);

            // "Iris ($iris)" -> "Iris": the VMT name is only noise for Unity users (it stays in the tooltip)
            string stripped = ParamInParens.Replace(text, string.Empty);
            if (stripped.Trim().Length > 0) text = stripped;

            // "$overbrightfactor" -> "HDR brightness multiplier"
            bool startsWithParam = text.StartsWith("$");
            text = ParamToken.Replace(text, m =>
            {
                string friendly;
                return Params.TryGetValue(m.Groups[1].Value, out friendly) ? friendly : m.Groups[1].Value.Replace('_', ' ');
            });

            foreach (KeyValuePair<Regex, string> rule in Rules)
            {
                string replacement = rule.Value;
                text = rule.Key.Replace(text, m => MatchCase(m.Value, replacement, m.Index == 0));
            }

            text = Spaces.Replace(text, "  ").Trim();
            if (allCaps) text = text.ToUpperInvariant();
            else if ((startsWithParam || char.IsUpper(label.Trim()[0])) && text.Length > 0) text = char.ToUpperInvariant(text[0]) + text.Substring(1);

            Cache[label] = text;
            return text;
        }

        private static bool IsAllCaps(string s)
        {
            bool letters = false;
            foreach (char c in s)
            {
                if (!char.IsLetter(c)) continue;
                letters = true;
                if (char.IsLower(c)) return false;
            }
            return letters;
        }

        private static string MatchCase(string original, string replacement, bool atStart)
        {
            if (original.Length > 1 && IsAllCaps(original)) return replacement.ToUpperInvariant();
            // only capitalise at the start: "Use Phong warp" -> "Use specular ramp", not "Use Specular ramp"
            if (atStart && original.Length > 0 && char.IsUpper(original[0]) && replacement.Length > 0)
                return char.ToUpperInvariant(replacement[0]) + replacement.Substring(1);
            return replacement;
        }
    }
}
