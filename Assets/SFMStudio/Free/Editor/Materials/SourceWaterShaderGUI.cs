// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using S = MdlUnityImporter.SourceStudioStyle;

namespace MdlUnityImporter
{
    /// <summary>SFM Studio inspector for "Source/Water": the Source Water VMT values, grouped like the other Source materials.</summary>
    public sealed class SourceWaterShaderGUI : ShaderGUI
    {
        private static readonly string[] TabNames = { "SURFACE", "UNDERWATER", "REFLECTION", "ADVANCED" };
        private static int tab;
        private MaterialEditor editor;
        private MaterialProperty[] properties;

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] props)
        {
            editor = materialEditor;
            properties = props;
            S.Ensure();
            bool cheap = Value("_Cheap") > 0.5f;
            S.DrawHeader("SOURCE FILMMAKER  /  MATERIAL", "WATER", "Source Water", "WATER  •  $NORMALMAP  •  $FOGCOLOR",
                cheap ? "CHEAP" : "EXPENSIVE",
                cheap ? "Cheap water ($forcecheap): reflection over the fog colour, no refraction."
                      : "Refracts what is under it, fades it into the water fog with depth, and reflects the map by fresnel, like SFM.");
            tab = S.TabStrip(Mathf.Clamp(tab, 0, TabNames.Length - 1), TabNames, 26f);
            EditorGUILayout.Space(5);
            switch (tab)
            {
                case 0:
                    S.BeginSection("WAVES", "$normalmap: two layers of the (animated) normal map scroll across each other");
                    Texture("_BumpMap", "Normal map ($normalmap)");
                    Prop("_BumpScale", "Wave strength");
                    Prop("_BumpScrollVector", "Layer 1 scroll (UV / s)");
                    Prop("_DetailNormalScrollVector", "Layer 2 scroll (UV / s)");
                    Prop("_DetailNormalTiling", "Layer 2 tiling");
                    Prop("_BumpAnimation", "Flipbook ($bumpframe): frames, columns, rows, fps");
                    S.EndSection();
                    S.BeginSection("SUN GLINT", "Sparkles where the sun reflects off the waves");
                    Prop("_SunGlint", "Glint strength");
                    Prop("_SunGlintPower", "Glint sharpness");
                    S.EndSection();
                    break;
                case 1:
                    S.BeginSection("REFRACTION", "What you see through the water", cheap ? 0 : 1);
                    Prop("_RefractTint", "Tint ($refracttint)");
                    Prop("_RefractAmount", "Distortion ($refractamount)");
                    S.EndSection();
                    S.BeginSection("WATER FOG", "$fogcolor / $fogstart / $fogend: deep water turns murky, shallow water stays clear");
                    Prop("_FogColor", "Fog colour ($fogcolor)");
                    Prop("_FogStart", "Clear down to (m)");
                    Prop("_FogEnd", "Fully murky at (m)");
                    Prop("_ShoreSoftness", "Soft shoreline (m)");
                    Prop("_FogFallback", "Fog without a depth texture");
                    S.Status(S.MutedText, "Depth fog and soft shores need the camera depth texture: a directional light with shadows (VRChat too).");
                    S.EndSection();
                    break;
                case 2:
                    S.BeginSection("REFLECTION", "$reflecttint / $envmap: the map reflects more at grazing angles");
                    Prop("_ReflectTint", "Tint ($reflecttint)");
                    Prop("_ReflectStrength", "Strength");
                    Prop("_ReflectAmount", "Wave distortion ($reflectamount)");
                    Prop("_FresnelPower", "Fresnel power");
                    Prop("_MinReflect", "Reflection looking straight down");
                    Texture("_EnvCube", "Cubemap ($envmap, empty = reflection probe)");
                    S.EndSection();
                    break;
                default:
                    S.BeginSection("CHEAP WATER", "$forcecheap: no refraction, for far-away or low-end water", cheap ? 1 : 0);
                    Toggle("_Cheap", "Cheap water");
                    using (new EditorGUI.DisabledScope(!cheap)) Prop("_CheapOpacity", "Opacity");
                    S.EndSection();
                    S.BeginSection("RENDERING");
                    Prop("_Cull", "Cull (Off = also seen from under water)");
                    Toggle("_SFMFogReceive", "Fades into SFM fog");
                    editor.RenderQueueField();
                    editor.EnableInstancingField();
                    S.EndSection();
                    break;
            }
        }

        private MaterialProperty Find(string name) { return FindProperty(name, properties, false); }
        private float Value(string name) { MaterialProperty p = Find(name); return p != null ? p.floatValue : 0f; }
        private void Prop(string name, string label) { MaterialProperty p = Find(name); if (p != null) editor.ShaderProperty(p, label); }

        private void Toggle(string name, string label)
        {
            MaterialProperty p = Find(name);
            if (p == null) return;
            EditorGUI.BeginChangeCheck();
            bool on = EditorGUILayout.Toggle(label, p.floatValue > 0.5f);
            if (EditorGUI.EndChangeCheck()) p.floatValue = on ? 1f : 0f;
        }

        private void Texture(string name, string label)
        {
            MaterialProperty p = Find(name);
            if (p == null) return;
            editor.TexturePropertySingleLine(new GUIContent(label), p);
            if ((p.flags & MaterialProperty.PropFlags.NoScaleOffset) == 0)
            {
                EditorGUI.indentLevel++;
                editor.TextureScaleOffsetProperty(p);
                EditorGUI.indentLevel--;
            }
        }
    }
}
