using UnityEditor;
using UnityEngine;

namespace UnityThemer
{
    /// <summary>Hierarchy / Project extras: zebra stripes, selection accent bar, header rows.</summary>
    static class RowDecor
    {
        static GUIStyle s_HeaderLabel;

        public static void OnHierarchyItem(int instanceID, Rect row)
        {
            if (!ThemeEngine.Enabled || Event.current.type != EventType.Repaint) return;
            var t = ThemeEngine.Theme;

            var full = new Rect(32, row.y, row.xMax + 64, row.height);

            // header rows: GameObjects named "--- Name" or "// Name"
            if (t.headerRows)
            {
                var go = EditorUtility.InstanceIDToObject(instanceID) as GameObject;
                if (go)
                {
                    var n = go.name;
                    string label = null;
                    if (n.StartsWith("---")) label = n.Trim('-', ' ');
                    else if (n.StartsWith("//")) label = n.Substring(2).Trim();
                    if (label != null)
                    {
                        var bar = new Rect(row.x - 2, row.y, row.width + 4, row.height);
                        DrawGradient(bar, Color.Lerp(t.accent, t.panel, 0.25f), Color.Lerp(t.accent, t.panel, 0.65f));
                        if (s_HeaderLabel == null)
                            s_HeaderLabel = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
                        s_HeaderLabel.normal.textColor = Color.white;
                        GUI.Label(bar, label.ToUpperInvariant(), s_HeaderLabel);
                        return;
                    }
                }
            }

            Stripe(full, t);
            if (t.selectionAccentBar && Selection.Contains(instanceID))
                EditorGUI.DrawRect(new Rect(full.x, row.y, 2, row.height), t.accent);
        }

        public static void OnProjectItem(string guid, Rect row)
        {
            if (!ThemeEngine.Enabled || Event.current.type != EventType.Repaint) return;
            if (row.height > 20) return; // grid/icon view: leave alone
            var t = ThemeEngine.Theme;
            var full = new Rect(0, row.y, row.xMax + 64, row.height);
            Stripe(full, t);
            if (t.selectionAccentBar && !string.IsNullOrEmpty(guid))
            {
                foreach (var g in Selection.assetGUIDs)
                    if (g == guid) { EditorGUI.DrawRect(new Rect(row.x - 16, row.y, 2, row.height), t.accent); break; }
            }
        }

        static void Stripe(Rect full, UnityTheme t)
        {
            if (!t.rowStripes || t.stripeOpacity <= 0f) return;
            int index = Mathf.RoundToInt(full.y / Mathf.Max(1f, full.height));
            if ((index & 1) == 0) return;
            var c = t.text;
            c.a = t.stripeOpacity;
            EditorGUI.DrawRect(full, c);
        }

        static Texture2D s_Grad;
        static Color s_GradA, s_GradB;

        static void DrawGradient(Rect r, Color left, Color right)
        {
            if (!s_Grad || s_GradA != left || s_GradB != right)
            {
                if (!s_Grad)
                    s_Grad = new Texture2D(64, 1, TextureFormat.RGBA32, false)
                    { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp, name = "ThemerRowGradient" };
                for (int x = 0; x < 64; x++) s_Grad.SetPixel(x, 0, Color.Lerp(left, right, x / 63f));
                s_Grad.Apply();
                s_GradA = left; s_GradB = right;
            }
            GUI.DrawTexture(r, s_Grad, ScaleMode.StretchToFill);
        }
    }
}
