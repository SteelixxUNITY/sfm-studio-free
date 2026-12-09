using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityThemer
{
    /// <summary>A full editor theme. Everything here is plain data, saved as JSON.</summary>
    [Serializable]
    public class UnityTheme
    {
        public string name = "Custom";

        [Header("Core")]
        public Color accent;
        public Color background;     // behind tabs / docking area
        public Color panel;          // window contents (inspector, hierarchy, project...)
        public Color border;

        [Header("Headers & tabs")]
        public bool gradients = true;
        public Color headerTop;
        public Color headerBottom;
        public Color tabActive;
        public Color tabInactive;

        [Header("Controls")]
        public Color button;
        public Color buttonHover;
        public Color field;
        public Color selection;
        public bool roundedControls = true;
        [Range(0, 8)] public int cornerRadius = 4;

        [Header("Text")]
        public bool recolorText = true;
        public Color text;
        public Color textDim;

        [Header("Hierarchy & Project")]
        public bool rowStripes = true;
        [Range(0f, 0.25f)] public float stripeOpacity = 0.05f;
        public bool selectionAccentBar = true;
        public bool headerRows = true; // objects named "--- Name" or "// Name" become header bars

        public UnityTheme Clone() => JsonUtility.FromJson<UnityTheme>(JsonUtility.ToJson(this));

        // ------------------------------------------------------------------ generation

        /// <summary>Builds a whole, harmonious dark theme from one accent colour.</summary>
        public static UnityTheme FromAccent(string name, Color accent, float tint = 1f, float brightness = 1f)
        {
            Color.RGBToHSV(accent, out float h, out float s, out _);
            float ts = Mathf.Clamp01(s * tint);
            Color C(float sat, float val) => Color.HSVToRGB(h, Mathf.Clamp01(ts * sat), Mathf.Clamp01(val * brightness));

            return new UnityTheme
            {
                name = name,
                accent = accent,
                background = C(0.50f, 0.115f),
                panel = C(0.40f, 0.175f),
                border = C(0.50f, 0.085f),
                headerTop = C(0.62f, 0.27f),
                headerBottom = C(0.52f, 0.20f),
                tabActive = C(0.45f, 0.23f),
                tabInactive = C(0.50f, 0.135f),
                button = C(0.48f, 0.29f),
                buttonHover = C(0.65f, 0.38f),
                field = C(0.40f, 0.12f),
                selection = Color.HSVToRGB(h, Mathf.Clamp01(s * 0.75f), 0.52f * Mathf.Lerp(1f, brightness, 0.5f)),
                text = Color.HSVToRGB(h, Mathf.Clamp01(ts * 0.07f), 0.88f),
                textDim = Color.HSVToRGB(h, Mathf.Clamp01(ts * 0.10f), 0.58f),
            };
        }

        public static UnityTheme Random()
        {
            var hue = UnityEngine.Random.value;
            var accent = Color.HSVToRGB(hue, UnityEngine.Random.Range(0.55f, 0.95f), UnityEngine.Random.Range(0.8f, 1f));
            return FromAccent("Random " + Mathf.RoundToInt(hue * 360) + "°", accent,
                UnityEngine.Random.Range(0.6f, 1.3f), UnityEngine.Random.Range(0.85f, 1.15f));
        }

        public static List<UnityTheme> BuiltInPresets()
        {
            var list = new List<UnityTheme>
            {
                FromAccent("Midnight Purple", Hex("#A55BFF"), 1.1f),
                FromAccent("Ocean", Hex("#3AA0FF")),
                FromAccent("Cyber", Hex("#00E5FF"), 1.2f, 0.95f),
                FromAccent("Emerald", Hex("#2ECC71"), 0.9f),
                FromAccent("Ember", Hex("#FF7A30"), 0.9f),
                FromAccent("Rose", Hex("#FF4F8B")),
                FromAccent("Blood Moon", Hex("#E02B3A"), 1.1f, 0.9f),
                FromAccent("Gold", Hex("#E8B53A"), 0.7f),
                FromAccent("Frost", Hex("#88C0D0"), 0.8f, 1.08f),
                FromAccent("Graphite", Hex("#7C8DA6"), 0.25f, 1.05f),
            };
            // A pure-black OLED flavour
            var oled = FromAccent("OLED", Hex("#B388FF"), 0.5f, 0.45f);
            oled.text = new Color(0.86f, 0.86f, 0.9f);
            oled.textDim = new Color(0.55f, 0.55f, 0.6f);
            oled.selection = Hex("#5B3FA8");
            list.Add(oled);
            return list;
        }

        public static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }

    [Serializable]
    public class ThemerSettings
    {
        public bool enabled;
        public UnityTheme theme = UnityTheme.BuiltInPresets()[0];
    }
}
