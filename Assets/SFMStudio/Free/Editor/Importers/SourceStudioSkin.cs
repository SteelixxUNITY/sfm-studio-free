// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Gives an SFM Studio window its own background, fields, drop-downs, tick boxes and scrollbars, so it keeps SFM's
    /// colours whatever theme the Unity editor uses. Wrap a window's OnGUI in it:
    /// <c>using (SourceStudioSkin.Window(position)) { ... }</c>
    /// The styles are swapped only while that window draws and are put back afterwards, so the rest of Unity is untouched.
    /// </summary>
    internal struct SourceStudioSkin : IDisposable
    {
        private static readonly BindingFlags Instance = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
        private static readonly FieldInfo CurrentStyles = typeof(EditorStyles).GetField("s_Current", BindingFlags.Static | BindingFlags.NonPublic);
        private static readonly List<Texture2D> textures = new List<Texture2D>();
        private static GUISkin skin;
        private static object styles, stylesMadeFrom;
        private static int depth;

        private GUISkin oldSkin;
        private object oldStyles;
        private bool active;

        public static SourceStudioSkin Window(Rect position)
        {
            SourceStudioStyle.Ensure();
            SourceStudioSkin scope = new SourceStudioSkin();
            if (Event.current != null && Event.current.type == EventType.Repaint)
                EditorGUI.DrawRect(new Rect(0f, 0f, position.width, position.height), SourceStudioStyle.PanelColor);
            if (depth > 0) return scope;
            try { Build(); }
            catch (Exception) { styles = null; }   // a Unity version with other internals: keep Unity's own controls
            if (skin == null) return scope;
            scope.oldSkin = GUI.skin;
            GUI.skin = skin;
            if (styles != null && CurrentStyles != null)
            {
                scope.oldStyles = CurrentStyles.GetValue(null);
                CurrentStyles.SetValue(null, styles);
            }
            scope.active = true;
            depth++;
            return scope;
        }

        public void Dispose()
        {
            if (!active) return;
            active = false;
            depth--;
            if (oldStyles != null) CurrentStyles.SetValue(null, oldStyles);
            GUI.skin = oldSkin;
        }

        // ------------------------------------------------------------------ building the styles once

        private static Color Grey(int v) { return new Color(v / 255f, v / 255f, v / 255f, 1f); }

        private static void Build()
        {
            object current = CurrentStyles != null ? CurrentStyles.GetValue(null) : null;
            if (skin != null && textures.Count > 0 && textures[0] != null && ReferenceEquals(stylesMadeFrom, current)) return;
            foreach (Texture2D old in textures) if (old != null) UnityEngine.Object.DestroyImmediate(old);
            textures.Clear();
            if (skin != null) UnityEngine.Object.DestroyImmediate(skin);

            Color frame = Grey(78), frameHover = Grey(98), focus = new Color(0.55f, 0.61f, 0.60f, 1f);
            Texture2D field = Box(Grey(44), Grey(48), frame), fieldHover = Box(Grey(46), Grey(50), frameHover), fieldFocus = Box(Grey(40), Grey(44), focus);
            Texture2D button = Box(Grey(77), Grey(89), Grey(109)), buttonHover = Box(Grey(82), Grey(98), Grey(130)), buttonDown = Box(Grey(46), Grey(34), Grey(106));
            Texture2D help = Box(Grey(46), Grey(48), Grey(70));
            Texture2D popup = Popup(Grey(77), Grey(89), Grey(109), 175), popupHover = Popup(Grey(82), Grey(98), Grey(130), 235), popupDown = Popup(Grey(46), Grey(34), Grey(106), 235);
            Texture2D search = Search(Grey(42), frame), searchFocus = Search(Grey(38), focus);
            Texture2D off = Check(Grey(44), Grey(98), 0), offHover = Check(Grey(48), Grey(128), 0), on = Check(Grey(44), Grey(108), 1), onHover = Check(Grey(50), Grey(140), 1), mixed = Check(Grey(44), Grey(108), 2);

            stylesMadeFrom = current;
            skin = UnityEngine.Object.Instantiate(GUI.skin);
            skin.name = "SFM Studio";
            skin.hideFlags = HideFlags.HideAndDontSave;
            skin.settings.selectionColor = new Color(0.30f, 0.36f, 0.48f, 1f);
            skin.settings.cursorColor = Color.white;
            skin.button = Skinned(skin.button, button, buttonHover, buttonDown, null, 2, SourceStudioStyle.Text);
            skin.textField = Skinned(skin.textField, field, fieldHover, fieldFocus, fieldFocus, 2, SourceStudioStyle.Text);
            skin.textArea = Skinned(skin.textArea, field, fieldHover, fieldFocus, fieldFocus, 2, SourceStudioStyle.Text);
            skin.box = Skinned(skin.box, help, help, help, null, 2, SourceStudioStyle.Text);
            skin.toggle = Tick(skin.toggle, off, offHover, on, onHover);
            Texture2D track = Box(Grey(43), Grey(43), Grey(35)), thumbV = Bar(true), thumbH = Bar(false);
            skin.verticalScrollbar = Skinned(skin.verticalScrollbar, track, track, track, null, 2, null);
            skin.horizontalScrollbar = Skinned(skin.horizontalScrollbar, track, track, track, null, 2, null);
            skin.verticalScrollbarThumb = Skinned(skin.verticalScrollbarThumb, thumbV, thumbV, thumbV, null, 2, null);
            skin.horizontalScrollbarThumb = Skinned(skin.horizontalScrollbarThumb, thumbH, thumbH, thumbH, null, 2, null);

            styles = null;
            if (current == null) return;
            object made = typeof(object).GetMethod("MemberwiseClone", Instance).Invoke(current, null);
            foreach (string name in new[] { "m_TextField", "m_MiniTextField", "m_NumberField", "m_ObjectField", "m_TextArea" })
                Change(made, name, s => Skinned(s, field, fieldHover, fieldFocus, fieldFocus, 2, SourceStudioStyle.Text));
            foreach (string name in new[] { "m_MiniButton", "m_MiniButtonLeft", "m_MiniButtonMid", "m_MiniButtonRight" })
                Change(made, name, s => Skinned(s, button, buttonHover, buttonDown, null, 2, SourceStudioStyle.Text));
            foreach (string name in new[] { "m_Popup", "m_LayerMaskField", "m_MiniPullDown", "m_DropDownList" })
                Change(made, name, s =>
                {
                    GUIStyle p = Skinned(s, popup, popupHover, popupDown, null, 2, SourceStudioStyle.Text);
                    p.border = new RectOffset(3, 16, 9, 9);
                    p.padding = new RectOffset(Mathf.Max(5, s.padding.left), 16, s.padding.top, s.padding.bottom);
                    return p;
                });
            Change(made, "m_HelpBox", s => Skinned(s, help, help, help, null, 2, SourceStudioStyle.Text));
            Change(made, "m_Toggle", s => Tick(s, off, offHover, on, onHover));
            Change(made, "m_ToggleMixed", s => Tick(s, mixed, mixed, mixed, mixed));
            Change(made, "m_ToolbarSearchField", s =>
            {
                GUIStyle f = Skinned(s, search, search, searchFocus, searchFocus, 2, SourceStudioStyle.Text);
                f.border = new RectOffset(18, 3, 8, 8);
                f.padding = new RectOffset(18, Mathf.Max(4, s.padding.right), s.padding.top, s.padding.bottom);
                return f;
            });
            // the light editor skin has black text, which can't be read on SFM's dark panels
            if (!EditorGUIUtility.isProSkin)
                foreach (string name in new[] { "m_Label", "m_BoldLabel", "m_MiniLabel", "m_MiniBoldLabel", "m_WordWrappedLabel", "m_WordWrappedMiniLabel", "m_Foldout", "m_LargeLabel" })
                    Change(made, name, s =>
                    {
                        GUIStyle l = new GUIStyle(s) { name = string.Empty };
                        foreach (GUIStyleState state in States(l)) state.textColor = SourceStudioStyle.Text;
                        return l;
                    });
            styles = made;
        }

        private static void Change(object target, string field, Func<GUIStyle, GUIStyle> make)
        {
            FieldInfo info = typeof(EditorStyles).GetField(field, Instance);
            GUIStyle old = info != null ? info.GetValue(target) as GUIStyle : null;
            if (old != null) info.SetValue(target, make(old));
        }

        private static GUIStyleState[] States(GUIStyle s)
        {
            return new[] { s.normal, s.hover, s.active, s.focused, s.onNormal, s.onHover, s.onActive, s.onFocused };
        }

        /// <summary>A copy that keeps the size and font of a Unity style but draws our backgrounds (an empty name keeps editor themes out of it).</summary>
        private static GUIStyle Skinned(GUIStyle from, Texture2D normal, Texture2D hover, Texture2D active, Texture2D focused, int border, Color? text)
        {
            GUIStyle s = new GUIStyle(from) { name = string.Empty, border = new RectOffset(border, border, border, border), overflow = new RectOffset(0, 0, 0, 0) };
            GUIStyleState[] states = States(s);
            Texture2D[] backs = { normal, hover, active, focused != null ? focused : normal, active, active, active, active };
            for (int i = 0; i < states.Length; i++)
            {
                states[i].background = backs[i];
                states[i].scaledBackgrounds = new Texture2D[0];
                if (text.HasValue) states[i].textColor = i == 0 ? text.Value : Color.white;
            }
            return s;
        }

        private static GUIStyle Tick(GUIStyle from, Texture2D off, Texture2D offHover, Texture2D on, Texture2D onHover)
        {
            GUIStyle s = new GUIStyle(from) { name = string.Empty, border = new RectOffset(15, 0, 15, 0), overflow = new RectOffset(0, 0, 0, 0) };
            s.padding = new RectOffset(18, s.padding.right, s.padding.top, s.padding.bottom);
            GUIStyleState[] states = States(s);
            Texture2D[] backs = { off, offHover, offHover, off, on, onHover, onHover, on };
            for (int i = 0; i < states.Length; i++)
            {
                states[i].background = backs[i];
                states[i].scaledBackgrounds = new Texture2D[0];
                states[i].textColor = SourceStudioStyle.Text;
            }
            return s;
        }

        // ------------------------------------------------------------------ textures (x, y from the top left)

        private static Texture2D Paint(int width, int height, Func<int, int, Color> pixel)
        {
            Texture2D texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave, name = "SFM Studio skin", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp
            };
            Color[] pixels = new Color[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++) pixels[(height - 1 - y) * width + x] = pixel(x, y);
            texture.SetPixels(pixels);
            texture.Apply();
            textures.Add(texture);
            return texture;
        }

        private static Color Framed(int x, int y, int w, int h, Color bottom, Color top, Color border)
        {
            bool edgeX = x == 0 || x == w - 1, edgeY = y == 0 || y == h - 1;
            if (edgeX && edgeY) return new Color(border.r, border.g, border.b, 0.35f);
            if (edgeX || edgeY) return border;
            return Color.Lerp(top, bottom, y / (float)(h - 1));
        }

        private static Texture2D Box(Color bottom, Color top, Color border)
        {
            return Paint(6, 18, (x, y) => Framed(x, y, 6, 18, bottom, top, border));
        }

        private static Texture2D Popup(Color bottom, Color top, Color border, int arrow)
        {
            return Paint(24, 19, (x, y) =>
            {
                int dy = y - 8, dx = Mathf.Abs(x - 15);
                if (dy >= 0 && dy < 4 && dx <= 3 - dy) return Grey(arrow);
                return Framed(x, y, 24, 19, bottom, top, border);
            });
        }

        private static Texture2D Search(Color fill, Color border)
        {
            return Paint(26, 17, (x, y) =>
            {
                float ring = Mathf.Abs(Vector2.Distance(new Vector2(x, y), new Vector2(8f, 7f)) - 2.9f);
                if (ring < 0.65f || (x - y == 1 && x >= 11 && x <= 13)) return Grey(170);
                return Framed(x, y, 26, 17, fill, fill, border);
            });
        }

        private static Texture2D Bar(bool vertical)
        {
            return Paint(15, 15, (x, y) =>
            {
                float t = Mathf.Abs((vertical ? x : y) - 7f) / 7f;
                return Framed(x, y, 15, 15, Color.Lerp(Grey(96), Grey(76), t), Color.Lerp(Grey(96), Grey(76), t), Grey(104));
            });
        }

        /// <summary>state: 0 empty, 1 ticked, 2 mixed. The last row and column stay clear, they are what the style stretches.</summary>
        private static Texture2D Check(Color fill, Color border, int state)
        {
            return Paint(16, 16, (x, y) =>
            {
                int bx = x - 1, by = y - 2;
                if (bx < 0 || by < 0 || bx > 12 || by > 12) return new Color(0f, 0f, 0f, 0f);
                if (state == 1)
                {
                    float left = Mathf.Abs((bx - 3f) - (by - 6f)) / 1.414f, right = Mathf.Abs((bx - 5.5f) + (by - 8.5f)) / 1.414f;
                    if ((bx >= 3 && bx <= 5 && by >= 5 && left < 1.05f) || (bx >= 5 && bx <= 10 && by >= 3 && by <= 9 && right < 1.05f)) return Grey(235);
                }
                if (state == 2 && bx >= 3 && bx <= 9 && by >= 5 && by <= 7) return Grey(210);
                return Framed(bx, by, 13, 13, fill, fill, border);
            });
        }
    }
}
