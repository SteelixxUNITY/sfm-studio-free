using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace UnityThemer
{
    /// <summary>
    /// Early versions of the themer recoloured GUIStyle textures in memory. If such changes are
    /// still alive in this editor session, put the original styles back from the snapshot.
    /// (A Unity restart also clears them, since none of it was ever saved to disk.)
    /// </summary>
    static class LegacyCleanup
    {
        public static void Run()
        {
            var snap = ThemeSnapshot.Find();
            if (!snap)
            {
                DestroyTextures();
                return;
            }

            var skins = new List<(GUISkin skin, string oldIndex)>();
            void Add(EditorSkin kind, string idx)
            {
                try { var s = EditorGUIUtility.GetBuiltinSkin(kind); if (s) skins.Add((s, idx)); } catch { }
            }
            Add(EditorSkin.Inspector, "0");
            Add(EditorSkin.Game, "1");
            Add(EditorSkin.Scene, null);

            int restored = 0;
            foreach (var (skin, oldIndex) in skins)
            {
                var counts = new Dictionary<string, int>();
                foreach (GUIStyle s in skin)
                {
                    if (s == null) continue;
                    var n = s.name ?? "";
                    counts.TryGetValue(n, out int c);
                    counts[n] = c + 1;
                    var states = new[] { s.normal, s.hover, s.active, s.focused, s.onNormal, s.onHover, s.onActive, s.onFocused };
                    var rec = snap.Get(skin.name + "/" + n + "#" + c);
                    if (rec == null && oldIndex != null) rec = snap.Get(oldIndex + "/" + n + "#" + c);
                    if (rec == null) continue;
                    ThemeSnapshot.Restore(rec, s, states);
                    restored++;
                }
            }

            foreach (var f in snap.fields)
            {
                var type = typeof(Editor).Assembly.GetType(f.type);
                var field = type?.GetField(f.field, System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public);
                try { field?.SetValue(null, f.value); } catch { }
            }

            ThemeSnapshot.Destroy();
            DestroyTextures();
            if (restored > 0)
                Debug.Log($"[Unity Themer] Restored {restored} editor styles changed by an earlier version.");
        }

        static void DestroyTextures()
        {
            foreach (var t in Resources.FindObjectsOfTypeAll<Texture2D>())
                if (t && t.name.StartsWith("UnityThemer_") && (t.hideFlags & HideFlags.DontSave) != 0)
                    Object.DestroyImmediate(t);
        }
    }
}
