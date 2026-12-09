using System;
using System.Collections.Generic;
using UnityEngine;

namespace UnityThemer
{
    /// <summary>
    /// Stores Unity's ORIGINAL editor style values before the themer touches them.
    /// It is a hidden ScriptableObject so it survives script recompiles (domain reloads)
    /// together with the editor skin it describes. Nothing is ever written to disk.
    /// </summary>
    public class ThemeSnapshot : ScriptableObject
    {
        [Serializable]
        public class StateRec
        {
            public Texture2D background;
            public Texture2D[] scaled;
            public Color text;
        }

        [Serializable]
        public class StyleRec
        {
            public string key;
            public StateRec[] states;
            public int left, right, top, bottom;
        }

        [Serializable]
        public class FieldRec
        {
            public string type;
            public string field;
            public Color value;
        }

        public List<StyleRec> styles = new List<StyleRec>();
        public List<FieldRec> fields = new List<FieldRec>();

        [NonSerialized] Dictionary<string, StyleRec> m_Lookup;

        static ThemeSnapshot s_Instance;

        public static ThemeSnapshot Find()
        {
            if (s_Instance) return s_Instance;
            var all = Resources.FindObjectsOfTypeAll<ThemeSnapshot>();
            s_Instance = all.Length > 0 ? all[0] : null;
            return s_Instance;
        }

        public static ThemeSnapshot GetOrCreate()
        {
            if (Find()) return s_Instance;
            s_Instance = CreateInstance<ThemeSnapshot>();
            s_Instance.hideFlags = HideFlags.HideAndDontSave;
            s_Instance.name = "UnityThemer Snapshot";
            return s_Instance;
        }

        public static void Destroy()
        {
            foreach (var s in Resources.FindObjectsOfTypeAll<ThemeSnapshot>())
                DestroyImmediate(s);
            s_Instance = null;
        }

        public StyleRec Get(string key)
        {
            if (m_Lookup == null || m_Lookup.Count != styles.Count)
            {
                m_Lookup = new Dictionary<string, StyleRec>();
                foreach (var r in styles) m_Lookup[r.key] = r;
            }
            m_Lookup.TryGetValue(key, out var rec);
            return rec;
        }

        public void Capture(string key, GUIStyle style, GUIStyleState[] states)
        {
            if (Get(key) != null) return;
            var rec = new StyleRec
            {
                key = key,
                states = new StateRec[states.Length],
                left = style.border.left, right = style.border.right,
                top = style.border.top, bottom = style.border.bottom,
            };
            for (int i = 0; i < states.Length; i++)
            {
                var st = states[i];
                rec.states[i] = new StateRec
                {
                    background = st.background,
                    scaled = st.scaledBackgrounds != null ? (Texture2D[])st.scaledBackgrounds.Clone() : null,
                    text = st.textColor,
                };
            }
            styles.Add(rec);
            m_Lookup = null;
        }

        public static void Restore(StyleRec rec, GUIStyle style, GUIStyleState[] states)
        {
            for (int i = 0; i < states.Length && i < rec.states.Length; i++)
            {
                states[i].background = rec.states[i].background;
                states[i].scaledBackgrounds = rec.states[i].scaled;
                states[i].textColor = rec.states[i].text;
            }
            style.border = new RectOffset(rec.left, rec.right, rec.top, rec.bottom);
        }
    }
}
