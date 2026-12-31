// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using MdlUnityImporter;
using S = MdlUnityImporter.SourceStudioStyle;

namespace SourceVMTUnity2022.Editor
{
    /// <summary>
    /// Source Filmmaker-inspired custom inspectors for the Source shader family.
    /// Place this file in an Assets/Editor folder.
    /// </summary>
    public sealed class SourceMaterialStudioGUI_SFMStyle : ShaderGUI
    {
        private static readonly string[] GenericTabNames =
        {
            "SETUP", "SURFACE MAPS", "EFFECTS", "LIGHTING", "ANIMATION", "ADVANCED"
        };

        // Source Filmmaker palette (shared with every SFM Studio inspector)
        private static readonly Color Gold = S.Gold;
        private static readonly Color GoldBright = S.GoldBright;

        private static GUIStyle _frameOverlayStyle;
        private static Texture2D _frameOverlayTexture;

        private MaterialEditor _materialEditor;
        private MaterialProperty[] _properties;
        private static readonly Dictionary<string, int> SelectedTabByShader = new Dictionary<string, int>();
        private int _selectedTabIndex;
        private string _currentShaderName = "Source/SourceGeneric";

        private enum ShaderFamily
        {
            Generic,
            Particle,
            Refract,
            Skybox,
            Unlit
        }

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            _materialEditor = materialEditor;
            _properties = properties;
            _currentShaderName = GetCurrentShaderName();
            EnsureStyles();

            string[] tabNames = GetTabNames();
            if (!SelectedTabByShader.TryGetValue(_currentShaderName, out _selectedTabIndex))
                _selectedTabIndex = 0;
            _selectedTabIndex = Mathf.Clamp(_selectedTabIndex, 0, tabNames.Length - 1);

            DrawHeader();
            DrawTabs(tabNames);
            EditorGUILayout.Space(5);

            switch (GetShaderFamily())
            {
                case ShaderFamily.Particle:
                    DrawParticleTab(_selectedTabIndex);
                    break;
                case ShaderFamily.Refract:
                    DrawRefractTab(_selectedTabIndex);
                    break;
                case ShaderFamily.Skybox:
                    DrawSkyboxTab(_selectedTabIndex);
                    break;
                case ShaderFamily.Unlit:
                    DrawUnlitTab(_selectedTabIndex);
                    break;
                default:
                    switch (_selectedTabIndex)
                    {
                        case 0: DrawSetupTab(); break;
                        case 1: DrawMapsTab(); break;
                        case 2: DrawEffectsTab(); break;
                        case 3: DrawLightingTab(); break;
                        case 4: DrawAnimationTab(); break;
                        case 5: DrawAdvancedTab(); break;
                    }
                    break;
            }

            EditorGUILayout.Space(4);
            DrawFooter();
        }

        private string GetCurrentShaderName()
        {
            if (_materialEditor != null && _materialEditor.targets != null)
            {
                foreach (UnityEngine.Object target in _materialEditor.targets)
                {
                    Material material = target as Material;
                    if (material != null && material.shader != null)
                        return material.shader.name;
                }
            }
            return "Source/SourceGeneric";
        }

        private bool IsLongRangeTerrainShader()
        {
            return _currentShaderName.IndexOf("long range terrain", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        private ShaderFamily GetShaderFamily()
        {
            string name = _currentShaderName.ToLowerInvariant();
            if (name.Contains("sourceparticle")) return ShaderFamily.Particle;
            if (name.Contains("sourcerefract")) return ShaderFamily.Refract;
            if (name.Contains("skybox6sided")) return ShaderFamily.Skybox;
            if (name.Contains("unlitgeneric")) return ShaderFamily.Unlit;
            return ShaderFamily.Generic;
        }

        private string[] GetTabNames()
        {
            switch (GetShaderFamily())
            {
                case ShaderFamily.Particle:
                    return new[] { "SETUP", "TEXTURES", "PARTICLE FX", "DEPTH / FOG", "ANIMATION", "ADVANCED" };
                case ShaderFamily.Refract:
                    return new[] { "SETUP", "REFRACTION", "NORMAL MAPS", "REFLECTION", "ANIMATION", "ADVANCED" };
                case ShaderFamily.Skybox:
                    return new[] { "SKYBOX FACES", "COLOR & EXPOSURE", "UV / ROTATION" };
                case ShaderFamily.Unlit:
                    return new[] { "SETUP", "SURFACE MAPS", "EFFECTS", "ANIMATION", "ADVANCED" };
                default:
                    return GenericTabNames;
            }
        }

        private string GetDisplayShaderName()
        {
            string name = _currentShaderName.ToLowerInvariant();
            if (name.Contains("long range terrain")) return "SourceGeneric Terrain";
            if (name.Contains("sourcegeneric")) return "SourceGeneric";
            if (name.Contains("sourceparticle")) return "SourceParticle";
            if (name.Contains("sourcerefract")) return "SourceRefract";
            if (name.Contains("skybox6sided")) return "Skybox6Sided";
            if (name.Contains("unlitgeneric")) return "UnlitGeneric";
            int slash = _currentShaderName.LastIndexOf('/');
            return slash >= 0 ? _currentShaderName.Substring(slash + 1) : _currentShaderName;
        }

        private string GetShaderChipText()
        {
            switch (GetShaderFamily())
            {
                case ShaderFamily.Particle: return "SOURCE\nPARTICLE";
                case ShaderFamily.Refract: return "SOURCE\nREFRACT";
                case ShaderFamily.Skybox: return "SKYBOX\n6-SIDED";
                case ShaderFamily.Unlit: return "SOURCE\nUNLIT";
                default:
                    return _currentShaderName.ToLowerInvariant().Contains("long range terrain")
                        ? "SOURCE\nTERRAIN" : "SOURCE\nGENERIC";
            }
        }

        private string GetShaderDescription()
        {
            switch (GetShaderFamily())
            {
                case ShaderFamily.Particle: return "Particle color, sprite textures, soft intersections and blend state.";
                case ShaderFamily.Refract: return "Refraction, scrolling normals, reflections and glass edge controls.";
                case ShaderFamily.Skybox: return "Six-sided skybox faces, color tint, exposure and rotation.";
                case ShaderFamily.Unlit: return "Base surface, self illumination, flipbook animation and blend state.";
                default:
                    return _currentShaderName.ToLowerInvariant().Contains("long range terrain")
                        ? "Long-range terrain blending, surface maps, lighting and VTF-style animation."
                        : "Surface maps, lighting, VTF-style animation and extended values.";
            }
        }

        private void DrawHeader()
        {
            S.DrawHeader("SOURCE FILMMAKER  /  MATERIAL EDITOR", "VMT", GetDisplayShaderName(),
                SfmNaming.UnityNames ? "SOURCE MATERIAL  •  UNITY NAMES" : "SOURCE MATERIAL CONTROLS  •  UNITY 2022",
                GetShaderChipText(), GetShaderDescription());
        }

        private void DrawTabs(string[] tabNames)
        {
            int next = S.TabStrip(_selectedTabIndex, SfmNaming.T(tabNames), 26f);
            if (next != _selectedTabIndex)
            {
                _selectedTabIndex = next;
                SelectedTabByShader[_currentShaderName] = next;
            }
        }

        private void DrawSetupTab()
        {
            BeginSection("BASE SURFACE", "Albedo, color tinting and core material behavior");
            DrawTexture("_MainTex", "Base texture");
            DrawProperty("_Color", "Base tint");
            DrawProperty("_Color2", "Secondary tint");
            DrawFlag("_BlendTintByBaseAlphaEnabled", "Blend secondary tint using base alpha");
            EndSection();

            BeginSection("RENDER BEHAVIOR", "Choose how the material blends with the scene");
            DrawBlendMode();
            DrawRenderQueue();
            DrawProperty("_Cutoff", "Alpha-test cutoff");
            DrawProperty("_Cull", "Face culling");
            DrawFlagPair("_VertexColor", "Use vertex color", "_VertexAlpha", "Use vertex alpha");
            EndSection();

            BeginSection("BASE UV MOTION", "Scrolling and optional UV distortion", "_BaseDistortionEnabled");
            DrawProperty("_BaseScrollVector", "Texture scroll speed (XY)");
            DrawFlag("_BaseDistortionEnabled", "Enable base UV distortion");
            DrawTexture("_BaseDistortionMap", "Distortion map");
            DrawProperty("_BaseDistortionStrength", "Distortion strength");
            DrawProperty("_BaseDistortionScrollVector", "Distortion scroll speed");
            EndSection();
        }

        private void DrawMapsTab()
        {
            if (IsLongRangeTerrainShader())
            {
                BeginSection("LONG-RANGE TERRAIN BLENDING", "Secondary texture blending and procedural terrain tint. These controls only appear on this terrain shader.");
                DrawTexture("_BaseTex2", "Secondary layer texture");
                DrawFlag("_HasBaseTex2", "Enable secondary texture layer");
                DrawFlag("_DisplacementBlendEnabled", "Enable vertex-alpha / displacement blending");
                DrawTexture("_BlendModulateTex", "Blend range mask (R/G)");
                DrawFlag("_HasBlendModulateTexture", "Use blend range mask");
                DrawProperty("_DisplacementBlendSoftness", "Displacement blend softness");
                EndSection();

                BeginSection("PROCEDURAL TERRAIN TINT", "Seamless world-space tinting; the original warm terrain colors are preserved.", "_TerrainMode");
                DrawFlag("_TerrainMode", "Enable procedural terrain tint");
                DrawProperty("_TerrainDirtColor", "Terrain tint color");
                DrawProperty("_TerrainBlendStrength", "Terrain tint strength");
                DrawProperty("_TerrainNoiseScale", "World noise scale");
                DrawProperty("_TerrainNoiseSoftness", "Noise transition softness");
                DrawProperty("_TerrainNoiseDetail", "Fine noise detail");
                DrawProperty("_TerrainSlopeInfluence", "Slope tint influence");
                EndSection();
            }

            BeginSection("NORMAL MAPPING", "Normal detail and surface response");
            DrawTexture("_BumpMap", "Normal map");
            DrawProperty("_BumpScale", "Normal strength");
            DrawProperty("_BumpScrollVector", "Normal scroll speed");
            DrawFlag("_HasDetailNormal", "Enable second normal map");
            DrawTexture("_DetailNormalMap", "Second normal map");
            DrawProperty("_DetailNormalScale", "Second normal strength");
            DrawProperty("_DetailNormalScrollVector", "Second normal scroll speed");
            EndSection();

            BeginSection("DETAIL LAYER", "Add texture detail over the base surface");
            DrawTexture("_DetailTex", "Detail texture");
            DrawProperty("_DetailScale", "Detail tiling");
            DrawProperty("_DetailBlendFactor", "Detail blend");
            DrawProperty("_DetailBlendMode", "Detail blend mode");
            DrawProperty("_DetailScrollVector", "Detail scroll speed");
            EndSection();

            BeginSection("LIGHT WARP & MASKS", "Optional lookup ramps and lighting masks");
            DrawFlag("_HasLightWarpTexture", "Enable light warp ramp");
            DrawTexture("_LightWarpTexture", "Light warp ramp");
            DrawFlag("_HasSelfIllumMask", "Use separate self-illumination mask");
            DrawTexture("_SelfIllumMask", "Self-illumination mask");
            DrawFlag("_HasEnvMapMask", "Use separate environment mask");
            DrawTexture("_EnvMapMask", "Environment mask");
            DrawFlag("_NormalMapAlphaEnvMapMaskEnabled", "Use normal-map alpha as environment mask");
            EndSection();
        }

        private void DrawEffectsTab()
        {
            BeginSection("SELF ILLUMINATION", "Add a steady glow using a tint and mask", "_SelfIllum");
            DrawFlag("_SelfIllum", "Enable self illumination");
            DrawProperty("_SelfIllumTint", "Glow tint");
            DrawProperty("_SelfIllumStrength", "Glow brightness");
            DrawFlag("_HasSelfIllumMask", "Use separate glow mask");
            DrawTexture("_SelfIllumMask", "Glow mask");
            EndSection();

            BeginSection("EMISSIVE FLOW", "Scrolling, distorted emissive texture blending", "_EmissiveBlendEnabled");
            DrawFlag("_EmissiveBlendEnabled", "Enable emissive flow");
            DrawTexture("_EmissiveBlendTex", "Emissive texture");
            DrawTexture("_EmissiveBlendBaseTex", "Emissive mask");
            DrawTexture("_EmissiveBlendFlowTex", "Flow map");
            DrawProperty("_EmissiveBlendSourceFlow", "Flow map is UV (Source)");
            DrawProperty("_EmissiveBlendTint", "Emissive tint (HDR)");
            DrawProperty("_EmissiveBlendStrength", "Emissive strength");
            DrawProperty("_EmissiveBlendFlowDistortion", "Flow distortion");
            DrawProperty("_EmissiveBlendFlicker", "Flicker amount");
            DrawProperty("_EmissiveBlendScrollVector", "Flow scroll speed");
            DrawProperty("_EmissiveBlendTextureScrollVector", "Emissive texture scroll speed");
            EndSection();
        }

        private void DrawLightingTab()
        {
            BeginSection("SFM ACCURATE SHADING", "Light this material with the VertexLitGeneric rules Source Filmmaker uses", "_SFMShading");
            DrawFlag("_SFMShading", "Use SFM accurate shading");
            DrawFlag("_HasPhongMaskTex", "Mask Phong with the normal map alpha");
            DrawTexture("_PhongMaskTex", "Phong mask (normal alpha)");
            DrawFlagPair("_BaseMapAlphaPhongMask", "Mask from base alpha", "_InvertPhongMask", "Invert mask");
            DrawFlagPair("_PhongExponentFromTexture", "Exponent from texture (1-150)", "_RimMask", "Rim mask in exponent alpha");
            DrawFlag("_BaseAlphaEnvMapMask", "Environment mask from base alpha");
            DrawFlag("_SFMFogReceive", "Receive SFM Fog when translucent / additive");
            DrawFlag("_SFMGlowIgnoresFX", "Glow stays bright through SFM Fog / AO");
            DrawSfmFxMode();
            EndSection();

            BeginSection("PHONG SPECULAR", "Source-style highlights and exponent maps", "_Phong");
            DrawFlag("_Phong", "Enable Phong highlights");
            DrawProperty("_PhongTint", "Phong tint");
            DrawProperty("_PhongBoost", "Phong boost");
            DrawProperty("_PhongExponent", "Phong exponent");
            DrawFlag("_HasPhongExponentTexture", "Use exponent texture");
            DrawTexture("_PhongExponentTexture", "Phong exponent texture");
            DrawFlag("_HasPhongWarpTexture", "Use Phong warp lookup");
            DrawTexture("_PhongWarpTexture", "Phong warp lookup");
            DrawProperty("_PhongFresnelRanges", "Fresnel min / max / exponent");
            DrawFlagPair("_PhongAlbedoTint", "Tint specular by albedo", "_PhongDisableHalfLambert", "Disable Half-Lambert for Phong");
            DrawFlag("_HalfLambert", "Enable Half-Lambert shading");
            DrawProperty("_LightingNeutrality", "Neutralize colored scene lighting");
            EndSection();

            BeginSection("RIM LIGHT & AMBIENT", "Edge lighting and ambient fill", "_RimLight");
            DrawFlag("_RimLight", "Enable rim lighting");
            DrawProperty("_RimLightExponent", "Rim exponent");
            DrawProperty("_RimLightBoost", "Rim boost");
            DrawProperty("_DirectLightStrength", "Direct light strength");
            DrawProperty("_ShadowFill", "Shadow fill / dark-area lift");
            DrawProperty("_AmbientLift", "Ambient fill");
            EndSection();

            BeginSection("ENVIRONMENT REFLECTION", "Environment specular response", "_EnvMapEnabled");
            DrawFlag("_EnvMapEnabled", "Enable environment map response");
            DrawProperty("_EnvMapTint", "Environment tint");
            DrawFlag("_HasEnvCube", "Use material's own cubemap ($envmap)");
            DrawTexture("_EnvCube", "Own cubemap (off = scene reflection probe)");
            DrawFlag("_EnvFollowScene", "Own cubemap dims in dark scenes (like an SFM map)");
            DrawProperty("_EnvMapContrast", "Reflection contrast ($envmapcontrast)");
            DrawProperty("_EnvMapSaturation", "Reflection saturation ($envmapsaturation)");
            DrawProperty("_EnvMapFresnel", "Environment Fresnel");
            DrawFlag("_HasEnvMapMask", "Use environment mask");
            DrawTexture("_EnvMapMask", "Environment mask");
            DrawFlag("_NormalMapAlphaEnvMapMaskEnabled", "Use normal-map alpha as mask");
            EndSection();
        }

        /// <summary>The movement a VMT's proxies made (pulsing, turning, flicker...): on / off, speed and what it moves.</summary>
        private void DrawVmtMotion()
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty("_ProxyTex") || materials[0].GetTexture("_ProxyTex") == null) return;
            BeginSection("VMT ANIMATION", "Movement from this material's SFM proxies", "_ProxyOn");
            DrawFlag("_ProxyOn", "Play it");
            DrawRawFloat("_ProxySpeed", "Speed", 0f, 4f);
            Vector4 a = materials[0].GetVector("_ProxyUseA"), b = materials[0].GetVector("_ProxyUseB"), c = materials[0].GetVector("_ProxyUseC");
            List<string> what = new List<string>();
            if (a.x > 0.5f) what.Add("base texture position");
            if (a.y > 0.5f) what.Add("normal map position");
            if (a.z > 0.5f) what.Add("detail position");
            if (a.w > 0.5f) what.Add("second texture position");
            if (b.x > 0.5f) what.Add("tint and transparency");
            if (b.y > 0.5f) what.Add("second tint, detail blend");
            if (b.z > 0.5f) what.Add("glow color");
            if (b.w > 0.5f) what.Add("reflection tint, phong boost");
            if (c.x > 0.5f) what.Add("emissive blend");
            if (c.y > 0.5f) what.Add("texture frame");
            if (c.z > 0.5f) what.Add("refraction");
            EditorGUILayout.LabelField("Moves: " + string.Join(", ", what.ToArray()) + ". While it plays, those settings are ignored here. Repeats every " +
                materials[0].GetFloat("_ProxyPeriod").ToString("0.##") + " s.", EditorStyles.wordWrappedMiniLabel);
            EndSection();
        }

        private void DrawAnimationTab()
        {
            DrawVmtMotion();
            BeginSection("FLIPBOOK PLAYBACK", "Animate the base texture using a frame grid", "_FlipbookEnabled");
            DrawFlag("_FlipbookEnabled", "Enable flipbook animation");
            DrawFlag("_FlipbookSmooth", "Smooth (blend between frames)");
            DrawRawFloat("_AnimationSpeed", "Global animation speed", 0f, 10f);
            DrawFlag("_BaseFlipbookBlend", "Blend between base flipbook frames");
            DrawRawEnum("_BaseAnimationPlayback", "Base playback mode", new[] { "Loop", "Ping-pong", "Clamp" });
            DrawFlag("_BaseTextureWhite", "Force base texture RGB to white");
            DrawStartFrameControl();
            EndSection();

            BeginSection("BASE TEXTURE / FRAME SELECTOR", "Click a tile to set the base start frame. Frame numbering follows this shader's UV layout.");
            DrawTexture("_MainTex", "Base texture / sprite sheet");
            DrawBaseFramePreview();
            EndSection();

            BeginSection("ANIMATION LAYOUTS", "Frames, columns, rows and frames per second");
            DrawRawVector("_BaseAnimation", "Base animation (frames / columns / rows / FPS)");
            DrawRawVector("_BumpAnimation", "Normal animation (frames / columns / rows / FPS)");
            DrawRawVector("_DetailAnimation", "Detail animation (frames / columns / rows / FPS)");
            DrawRawVector("_DetailNormalAnimation", "Second normal animation (frames / columns / rows / FPS)");
            DrawRawVector("_SelfIllumAnimation", "Self-illumination animation (frames / columns / rows / FPS)");
            DrawRawVector("_EmissiveBlendAnimation", "Emissive animation (frames / columns / rows / FPS)");
            EndSection();

            BeginSection("MOTION SUMMARY", "Independent UV scroll speeds for each texture layer");
            DrawProperty("_BaseScrollVector", "Base scroll");
            DrawProperty("_DetailScrollVector", "Detail scroll");
            DrawProperty("_BumpScrollVector", "Normal scroll");
            DrawProperty("_DetailNormalScrollVector", "Second normal scroll");
            DrawProperty("_EmissiveBlendScrollVector", "Flow scroll");
            DrawProperty("_EmissiveBlendTextureScrollVector", "Emissive scroll");
            EndSection();
        }

        private void DrawParticleTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    BeginSection("BASE PARTICLE SURFACE", "Primary sprite texture, color correction and alpha behavior");
                    DrawTexture("_MainTex", "Base texture");
                    DrawProperty("_Color", "Particle tint");
                    DrawProperty("_Color2", "Secondary tint");
                    DrawFlag("_BlendTintByBaseAlphaEnabled", "Blend secondary tint using texture alpha");
                    DrawProperty("_TextureColorMode", "Texture color mode");
                    DrawProperty("_ParticleIntensity", "Particle intensity");
                    DrawProperty("_HighlightCompression", "Highlight compression");
                    EndSection();
                    BeginSection("RENDER BEHAVIOR", "Blend and depth state for the particle material");
                    DrawBlendMode();
                    DrawRenderQueue();
                    DrawProperty("_Cutoff", "Alpha-test cutoff");
                    DrawProperty("_Cull", "Face culling");
                    DrawProperty("_ZTest", "Depth test");
                    DrawFlagPair("_VertexColor", "Use vertex color", "_VertexAlpha", "Use vertex alpha");
                    EndSection();
                    break;
                case 1:
                    BeginSection("PARTICLE TEXTURES", "Optional second layer, ramp lookup and glow mask");
                    DrawTexture("_BaseTex2", "Secondary base texture");
                    DrawFlag("_HasBaseTex2", "Enable secondary base texture");
                    DrawTexture("_RampTex", "Color ramp");
                    DrawFlag("_HasRampTex", "Enable color ramp");
                    DrawTexture("_SelfIllumMask", "Self-illumination mask");
                    DrawFlag("_HasSelfIllumMask", "Use self-illumination mask");
                    EndSection();
                    BeginSection("TEXTURE TRANSFORMS", "Unity tiling and offset");
                    DrawTextureTransform("_MainTex", "Base texture");
                    DrawTextureTransform("_BaseTex2", "Secondary base texture");
                    DrawTextureTransform("_RampTex", "Color ramp");
                    DrawTextureTransform("_SelfIllumMask", "Self-illumination mask");
                    EndSection();
                    break;
                case 2:
                    BeginSection("COLOR RESPONSE", "Source particle color math and overbright controls");
                    DrawProperty("_PowerFunction", "Power function (RGBA)");
                    DrawProperty("_OverbrightFactor", "Overbright factor");
                    DrawProperty("_AddSelf", "Add self");
                    DrawFlag("_AddOverBlend", "Use add-over blend");
                    DrawFlag("_ExtractGreenAlpha", "Use green channel as alpha");
                    DrawFlag("_Mod2x", "Enable Mod2x");
                    EndSection();
                    BeginSection("SELF ILLUMINATION", "Optional glow contribution", "_SelfIllum");
                    DrawFlag("_SelfIllum", "Enable self illumination");
                    DrawProperty("_SelfIllumTint", "Glow tint");
                    DrawProperty("_SelfIllumStrength", "Glow strength");
                    DrawFlag("_HasSelfIllumMask", "Use separate glow mask");
                    DrawTexture("_SelfIllumMask", "Glow mask");
                    EndSection();
                    break;
                case 3:
                    BeginSection("DEPTH SOFTENING", "Blend particle edges against scene depth", "_DepthBlend");
                    DrawFlag("_DepthBlend", "Enable depth softening");
                    DrawRawFloat("_DepthBlendScale", "Depth softening scale", 0f, 10f);
                    DrawFlag("_InverseDepthBlend", "Invert depth softening");
                    DrawFlag("_SoftParticlesEnabled", "Enable Unity soft particles");
                    EndSection();
                    BeginSection("FOG & FALLBACK", "Scene integration and legacy particle options");
                    DrawFlag("_NoFog", "Disable fog");
                    DrawRawFloat("_ProceduralFallbackMode", "Procedural fallback mode", 0f, 4f);
                    DrawRawFloat("_MaxSize", "Source max size", 0f, 1000f);
                    EndSection();
                    break;
                case 4:
                    BeginSection("SPRITE SHEET PLAYBACK", "Flipbook grid and frame rate controls", "_FlipbookEnabled");
                    DrawFlag("_FlipbookEnabled", "Enable animated texture");
                    DrawRawFloat("_AnimationSpeed", "Animation speed", 0f, 10f);
                    DrawProperty("_BaseAnimation", "Frames / columns / rows / FPS");
                    DrawProperty("_ParticleSheetGrid", "Particle sheet grid");
                    DrawFlag("_ParticleSystemSheetEnabled", "Use Unity particle-system sheet settings");
                    DrawFlag("_BlendFrames", "Blend neighboring sprite frames");
                    DrawProperty("_BaseScrollVector", "Texture scroll speed");
                    DrawTexture("_MainTex", "Sprite sheet texture");
                    EndSection();
                    break;
                default:
                    BeginSection("RENDER STATE", "These values are normally managed by Blend Mode");
                    DrawReadOnlyState("Source blend", "_SrcBlend");
                    DrawReadOnlyState("Destination blend", "_DstBlend");
                    DrawReadOnlyState("Depth write", "_ZWrite");
                    EditorGUILayout.HelpBox("Use Setup to change the blend mode. Texture assignments and project assets are not modified by this inspector unless you change a material field.", MessageType.Info);
                    EndSection();
                    SfmNaming.DrawSettingsPanel();
                    break;
            }
        }

        private void DrawRefractTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    BeginSection("REFRACT SURFACE", "Tint texture, material color and opacity");
                    DrawTexture("_RefractTintTexture", "Refraction tint texture");
                    DrawProperty("_RefractTint", "Refraction tint");
                    DrawProperty("_Color", "Material tint");
                    DrawProperty("_Alpha", "Opacity");
                    DrawProperty("_Cull", "Face culling");
                    DrawRenderQueue();
                    EndSection();
                    break;
                case 1:
                    BeginSection("SCREEN REFRACTION", "Distortion strength and blur response");
                    DrawProperty("_RefractAmount", "Refraction amount");
                    DrawProperty("_RefractDistortionScale", "Distortion strength");
                    DrawProperty("_BlurAmount", "Refraction blur");
                    if (FindProperty("_RefractTintTextureScale", _properties, false) != null)
                    {
                        DrawFlag("_RefractTintUsesBumpUv", "Tint texture follows normal UVs (Source)");
                        DrawProperty("_RefractTintTextureScale", "Tint texture multiplier (Source = 2)");
                    }
                    EndSection();
                    if (FindProperty("_DuDvMap", _properties, false) != null)
                    {
                        BeginSection("DUDV FLOW", "Source UV88 DuDv map: signed offsets that push the refraction (water flow)", "_HasDuDv");
                        DrawFlag("_HasDuDv", "Enable DuDv flow");
                        DrawTexture("_DuDvMap", "DuDv map");
                        DrawProperty("_DuDvStrength", "Flow strength");
                        DrawProperty("_DuDvScrollVector", "DuDv scroll speed");
                        DrawProperty("_DuDvAnimation", "DuDv flipbook layout");
                        EndSection();
                    }
                    BeginSection("TINT UV DISTORTION", "Optional animated distortion for the tint layer", "_RefractTintDistortionEnabled");
                    DrawFlag("_RefractTintDistortionEnabled", "Enable tint UV distortion");
                    DrawTexture("_RefractTintDistortionMap", "Distortion map");
                    DrawProperty("_RefractTintDistortionStrength", "Distortion strength");
                    DrawProperty("_RefractTintDistortionScroll", "Distortion scroll speed");
                    EndSection();
                    break;
                case 2:
                    BeginSection("NORMAL MAPS", "Scrolling surface normals for glass and liquid distortion");
                    DrawTexture("_BumpMap", "Normal map 1");
                    DrawProperty("_BumpScale", "Normal 1 strength");
                    DrawProperty("_BumpScrollVector", "Normal 1 scroll speed");
                    DrawTexture("_DetailNormalMap", "Normal map 2");
                    DrawProperty("_DetailNormalScale", "Normal 2 strength");
                    DrawProperty("_DetailNormalScrollVector", "Normal 2 scroll speed");
                    DrawFlag("_HasDetailNormal", "Enable second normal map");
                    DrawProperty("_BumpAnimation", "Normal 1 flipbook layout");
                    DrawProperty("_DetailNormalAnimation", "Normal 2 flipbook layout");
                    EndSection();
                    break;
                case 3:
                    BeginSection("ENVIRONMENT REFLECTION", "Reflection tint and surface response", "_EnvMapEnabled");
                    DrawFlag("_EnvMapEnabled", "Enable environment reflection");
                    DrawProperty("_EnvMapTint", "Reflection tint");
                    DrawProperty("_FresnelReflection", "Mirror reflection");
                    DrawProperty("_EnvMapContrast", "Reflection contrast");
                    DrawProperty("_EnvMapSaturation", "Reflection saturation");
                    EndSection();
                    BeginSection("GLASS EDGE FRESNEL", "Colored edge highlight");
                    DrawProperty("_GlassEdgeTint", "Fresnel edge tint");
                    DrawProperty("_GlassEdgeStrength", "Fresnel edge strength");
                    DrawProperty("_GlassFresnelPower", "Fresnel edge power");
                    EndSection();
                    if (FindProperty("_CoreGlowColor", _properties, false) != null)
                    {
                        BeginSection("CORE GLOW", "Light the glass gives off itself, from every view angle");
                        DrawProperty("_CoreGlowColor", "Core glow color (black = off)");
                        DrawProperty("_CoreGlowFalloff", "Center falloff (0 = flat)");
                        DrawProperty("_CoreGlowTextureMask", "Glow follows tint texture");
                        EndSection();
                    }
                    break;
                case 4:
                    BeginSection("VTF-STYLE ANIMATION", "Flipbook layouts and independent scroll rates");
                    DrawFlag("_FlipbookEnabled", "Enable flipbook animation");
                    DrawFlag("_FlipbookSmooth", "Smooth (blend between frames)");
                    DrawRawFloat("_AnimationSpeed", "Animation speed", 0f, 10f);
                    DrawProperty("_RefractTintAnimation", "Tint frames / columns / rows / FPS");
                    DrawProperty("_BumpAnimation", "Normal 1 frames / columns / rows / FPS");
                    DrawProperty("_DetailNormalAnimation", "Normal 2 frames / columns / rows / FPS");
                    if (FindProperty("_DuDvAnimation", _properties, false) != null)
                        DrawProperty("_DuDvAnimation", "DuDv frames / columns / rows / FPS");
                    DrawProperty("_RefractTintScrollVector", "Tint texture scroll");
                    DrawProperty("_BumpScrollVector", "Normal 1 scroll");
                    DrawProperty("_DetailNormalScrollVector", "Normal 2 scroll");
                    EndSection();
                    break;
                default:
                    BeginSection("UV ROTATION", "Per-texture rotation in degrees");
                    DrawRawFloat("_SourceTextureRotation", "Tint texture rotation", -360f, 360f);
                    DrawRawFloat("_BumpMapRotation", "Normal 1 rotation", -360f, 360f);
                    DrawRawFloat("_DetailNormalMapRotation", "Normal 2 rotation", -360f, 360f);
                    EndSection();
                    BeginSection("TEXTURE TRANSFORMS", "Unity tiling and offset controls");
                    DrawTextureTransform("_RefractTintTexture", "Tint texture");
                    DrawTextureTransform("_BumpMap", "Normal 1");
                    DrawTextureTransform("_DetailNormalMap", "Normal 2");
                    DrawTextureTransform("_RefractTintDistortionMap", "Tint distortion map");
                    EndSection();
                    SfmNaming.DrawSettingsPanel();
                    break;
            }
        }

        private void DrawSkyboxTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    BeginSection("CUBEMAP FACES", "Assign each face of the six-sided skybox texture set");
                    DrawTexture("_FrontTex", "Front (+Z)");
                    DrawTexture("_BackTex", "Back (-Z)");
                    DrawTexture("_LeftTex", "Left (-X)");
                    DrawTexture("_RightTex", "Right (+X)");
                    DrawTexture("_UpTex", "Up (+Y)");
                    DrawTexture("_DownTex", "Down (-Y)");
                    EndSection();
                    break;
                case 1:
                    BeginSection("SKYBOX COLOR", "Tint the skybox and control its overall brightness");
                    DrawProperty("_Tint", "Sky tint");
                    DrawProperty("_Exposure", "Exposure");
                    DrawProperty("_Rotation", "Rotation");
                    EndSection();
                    break;
                default:
                    BeginSection("FACE UV TRANSFORMS", "Optional tiling and offset for each skybox face");
                    DrawTextureTransform("_FrontTex", "Front (+Z)");
                    DrawTextureTransform("_BackTex", "Back (-Z)");
                    DrawTextureTransform("_LeftTex", "Left (-X)");
                    DrawTextureTransform("_RightTex", "Right (+X)");
                    DrawTextureTransform("_UpTex", "Up (+Y)");
                    DrawTextureTransform("_DownTex", "Down (-Y)");
                    EditorGUILayout.HelpBox("This shader uses six separate 2D textures. Check that each assigned face uses the expected orientation for your skybox.", MessageType.Info);
                    EndSection();
                    SfmNaming.DrawSettingsPanel();
                    break;
            }
        }

        private void DrawUnlitTab(int tab)
        {
            switch (tab)
            {
                case 0:
                    DrawVmtMotion();
                    BeginSection("BASE SURFACE", "Unlit texture color and tint");
                    DrawTexture("_MainTex", "Base texture");
                    DrawProperty("_Color", "Base tint");
                    DrawFlag("_VertexColor", "Use vertex color");
                    DrawFlag("_VertexAlpha", "Use vertex alpha");
                    EndSection();
                    BeginSection("RENDER BEHAVIOR", "How the unlit surface blends with the scene");
                    DrawBlendMode();
                    DrawRenderQueue();
                    DrawProperty("_Cutoff", "Alpha-test cutoff");
                    DrawProperty("_Cull", "Face culling");
                    EndSection();
                    BeginSection("SFM FOG & AO", "How this unlit surface works with the SFM Fog and AO quads");
                    DrawFlag("_SFMDepthWrite", "Solid: write depth so SFM Fog / AO see this surface");
                    DrawFlag("_SFMFogReceive", "Translucent / additive: fade into SFM Fog");
                    DrawSfmFxMode();
                    EndSection();
                    break;
                case 1:
                    BeginSection("EMISSIVE MAP", "Mask and tint controls for the glow layer");
                    DrawTexture("_SelfIllumMask", "Self-illumination mask");
                    DrawFlag("_HasSelfIllumMask", "Use separate self-illumination mask");
                    DrawProperty("_SelfIllumTint", "Glow tint");
                    DrawProperty("_SelfIllumStrength", "Glow strength");
                    EndSection();
                    break;
                case 2:
                    BeginSection("SELF ILLUMINATION", "Add an adjustable emissive contribution", "_SelfIllum");
                    DrawFlag("_SelfIllum", "Enable self illumination");
                    DrawProperty("_SelfIllumTint", "Glow tint");
                    DrawProperty("_SelfIllumStrength", "Glow brightness");
                    DrawTexture("_SelfIllumMask", "Glow mask");
                    EndSection();
                    break;
                case 3:
                    BeginSection("FLIPBOOK PLAYBACK", "Sprite sheet frames, timing and playback options", "_FlipbookEnabled");
                    DrawFlag("_FlipbookEnabled", "Enable flipbook animation");
                    DrawFlag("_FlipbookSmooth", "Smooth (blend between frames)");
                    DrawRawFloat("_AnimationSpeed", "Animation speed", 0f, 10f);
                    DrawFlag("_BaseFlipbookBlend", "Blend between base frames");
                    DrawRawEnum("_BaseAnimationPlayback", "Playback mode", new[] { "Loop", "Ping-pong", "Clamp" });
                    DrawFlag("_BaseTextureWhite", "Force base texture RGB to white");
                    DrawStartFrameControl();
                    DrawProperty("_BaseAnimation", "Base frames / columns / rows / FPS");
                    DrawProperty("_SelfIllumAnimation", "Glow frames / columns / rows / FPS");
                    DrawBaseFramePreview();
                    EndSection();
                    break;
                default:
                    BeginSection("TEXTURE TRANSFORM", "Unity tiling and offset controls");
                    DrawTextureTransform("_MainTex", "Base texture");
                    DrawProperty("_BaseScrollVector", "Base texture scroll speed");
                    DrawTextureTransform("_SelfIllumMask", "Glow mask");
                    EndSection();
                    BeginSection("DETAIL LAYER", "$detail of the VMT");
                    DrawTexture("_DetailTex", "Detail texture");
                    DrawProperty("_DetailScale", "Tiling");
                    DrawProperty("_DetailBlendFactor", "Blend amount");
                    DrawProperty("_DetailBlendMode", "Blend mode");
                    DrawProperty("_DetailScrollVector", "Scroll speed");
                    EndSection();
                    BeginSection("SECOND TEXTURE", "Multiplied over the base (UnlitTwoTexture)", "_HasTexture2");
                    DrawFlag("_HasTexture2", "Use a second texture");
                    DrawTexture("_Texture2", "Second texture");
                    DrawProperty("_Texture2ScrollVector", "Scroll speed");
                    EndSection();
                    BeginSection("RENDER STATE", "These values are normally managed by Blend Mode");
                    DrawReadOnlyState("Source blend", "_SrcBlend");
                    DrawReadOnlyState("Destination blend", "_DstBlend");
                    DrawReadOnlyState("Depth write", "_ZWrite");
                    EndSection();
                    SfmNaming.DrawSettingsPanel();
                    break;
            }
        }

        private void DrawStartFrameControl()
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty("_BaseAnimationStartFrame")) return;

            Vector4 layout = materials[0].HasProperty("_BaseAnimation")
                ? materials[0].GetVector("_BaseAnimation") : new Vector4(1, 1, 1, 0);
            int frameCount = Mathf.Clamp(Mathf.RoundToInt(layout.x), 1, 4096);
            int maxFrame = Mathf.Max(0, frameCount - 1);
            int current = Mathf.Clamp(Mathf.RoundToInt(materials[0].GetFloat("_BaseAnimationStartFrame")), 0, maxFrame);
            bool mixed = HasMixedFloat(materials, "_BaseAnimationStartFrame");

            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(SfmNaming.C("Base start frame"), GUILayout.Width(EditorGUIUtility.labelWidth));
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.IntField(current, GUILayout.MinWidth(55), GUILayout.MaxWidth(86));
            bool fieldChanged = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;
            if (fieldChanged)
            {
                next = Mathf.Clamp(next, 0, maxFrame);
                current = next;
                SetFloatOnMaterials(materials, "_BaseAnimationStartFrame", next, "Change base start frame");
            }
            EditorGUILayout.EndHorizontal();

            int sliderCurrent = Mathf.Clamp(current, 0, maxFrame);
            EditorGUI.BeginChangeCheck();
            int sliderNext = Mathf.RoundToInt(EditorGUILayout.Slider("", sliderCurrent, 0, maxFrame));
            bool sliderChanged = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;
            if (sliderChanged)
                SetFloatOnMaterials(materials, "_BaseAnimationStartFrame", sliderNext, "Change base start frame");

            EditorGUILayout.LabelField("0-based frame index. The outlined tile in the preview is the selected start frame.", S.Caption);
        }

        private void DrawBaseFramePreview()
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0) return;
            Material material = materials[0];
            Texture texture = material.HasProperty("_MainTex") ? material.GetTexture("_MainTex") : null;
            if (texture == null)
            {
                EditorGUILayout.HelpBox("Assign a Base texture above to preview and select frames.", MessageType.Info);
                return;
            }

            Vector4 layout = material.HasProperty("_BaseAnimation")
                ? material.GetVector("_BaseAnimation") : new Vector4(1, 1, 1, 0);
            int frameCount = Mathf.Clamp(Mathf.RoundToInt(layout.x), 1, 4096);
            int columns = Mathf.Clamp(Mathf.RoundToInt(layout.y), 1, 64);
            int rows = Mathf.Clamp(Mathf.RoundToInt(layout.z), 1, 64);
            int startFrame = Mathf.Clamp(Mathf.RoundToInt(material.GetFloat("_BaseAnimationStartFrame")), 0, Mathf.Max(0, frameCount - 1));

            float availableWidth = Mathf.Max(180f, EditorGUIUtility.currentViewWidth - 42f);
            float aspect = texture.height > 0 ? (float)texture.width / texture.height : 1f;
            float previewWidth = availableWidth;
            float previewHeight = previewWidth / Mathf.Max(0.05f, aspect);
            if (previewHeight > 260f)
            {
                previewHeight = 260f;
                previewWidth = previewHeight * aspect;
            }
            previewWidth = Mathf.Min(previewWidth, availableWidth);
            previewHeight = previewWidth / Mathf.Max(0.05f, aspect);

            Rect area = EditorGUILayout.GetControlRect(false, previewHeight + 4f);
            Rect preview = new Rect(area.x + (area.width - previewWidth) * 0.5f, area.y + 2f, previewWidth, previewHeight);
            EditorGUI.DrawRect(new Rect(preview.x - 1f, preview.y - 1f, preview.width + 2f, preview.height + 2f), new Color(0.05f, 0.05f, 0.05f, 1f));
            GUI.DrawTexture(preview, texture, ScaleMode.StretchToFill, false);

            float cellWidth = preview.width / columns;
            float cellHeight = preview.height / rows;
            for (int visualRow = 0; visualRow < rows; visualRow++)
            {
                for (int col = 0; col < columns; col++)
                {
                    // Shader UV coordinates start at the bottom-left, while GUI rectangles start at top-left.
                    int shaderRow = rows - 1 - visualRow;
                    int frameIndex = shaderRow * columns + col;
                    Rect cell = new Rect(preview.x + col * cellWidth, preview.y + visualRow * cellHeight, cellWidth, cellHeight);
                    if (frameIndex >= frameCount)
                        EditorGUI.DrawRect(cell, new Color(0.03f, 0.03f, 0.03f, 0.42f));

                    float line = Mathf.Max(1f, EditorGUIUtility.pixelsPerPoint);
                    EditorGUI.DrawRect(new Rect(cell.x, cell.y, cell.width, line), new Color(0f, 0f, 0f, 0.72f));
                    EditorGUI.DrawRect(new Rect(cell.x, cell.yMax - line, cell.width, line), new Color(0f, 0f, 0f, 0.72f));
                    EditorGUI.DrawRect(new Rect(cell.x, cell.y, line, cell.height), new Color(0f, 0f, 0f, 0.72f));
                    EditorGUI.DrawRect(new Rect(cell.xMax - line, cell.y, line, cell.height), new Color(0f, 0f, 0f, 0.72f));

                    if (frameIndex == startFrame)
                    {
                        EditorGUI.DrawRect(cell, new Color(Gold.r, Gold.g, Gold.b, 0.20f));
                        float border = Mathf.Max(2f, EditorGUIUtility.pixelsPerPoint * 2f);
                        EditorGUI.DrawRect(new Rect(cell.x, cell.y, cell.width, border), GoldBright);
                        EditorGUI.DrawRect(new Rect(cell.x, cell.yMax - border, cell.width, border), GoldBright);
                        EditorGUI.DrawRect(new Rect(cell.x, cell.y, border, cell.height), GoldBright);
                        EditorGUI.DrawRect(new Rect(cell.xMax - border, cell.y, border, cell.height), GoldBright);
                        if (cell.width >= 28f && cell.height >= 20f)
                        {
                            Rect tag = new Rect(cell.x + 2f, cell.y + 2f, Mathf.Max(20f, cell.width - 4f), Mathf.Min(16f, cell.height - 2f));
                            GUI.Label(tag, "START " + startFrame, _frameOverlayStyle);
                        }
                    }
                }
            }

            EditorGUIUtility.AddCursorRect(preview, MouseCursor.Link);
            Event evt = Event.current;
            if (evt.type == EventType.MouseDown && evt.button == 0 && preview.Contains(evt.mousePosition))
            {
                int col = Mathf.Clamp(Mathf.FloorToInt((evt.mousePosition.x - preview.x) / cellWidth), 0, columns - 1);
                int visualRow = Mathf.Clamp(Mathf.FloorToInt((evt.mousePosition.y - preview.y) / cellHeight), 0, rows - 1);
                int frame = (rows - 1 - visualRow) * columns + col;
                if (frame < frameCount)
                {
                    SetFloatOnMaterials(materials, "_BaseAnimationStartFrame", frame, "Select base flipbook frame");
                    evt.Use();
                }
            }

            EditorGUILayout.LabelField(string.Format("{0} frames  •  {1} columns  •  {2} rows  •  start: {3}", frameCount, columns, rows, startFrame), S.Caption);
            EditorGUILayout.LabelField("Frame 0 is at the bottom-left to match the current shader UV mapping. Click the highlighted grid to change the start frame.", S.Caption);
        }

        private void DrawAdvancedTab()
        {
            SfmNaming.DrawSettingsPanel();

            BeginSection("UV ROTATION", "Per-map rotation in degrees");
            DrawRawFloat("_SourceTextureRotation", "Base texture rotation", -360f, 360f);
            DrawRawFloat("_BumpMapRotation", "Normal map rotation", -360f, 360f);
            DrawRawFloat("_DetailTexRotation", "Detail texture rotation", -360f, 360f);
            DrawRawFloat("_DetailNormalMapRotation", "Second normal rotation", -360f, 360f);
            DrawRawFloat("_EnvMapMaskRotation", "Environment mask rotation", -360f, 360f);
            DrawRawFloat("_SelfIllumMaskRotation", "Self-illumination mask rotation", -360f, 360f);
            DrawRawFloat("_EmissiveBlendTexRotation", "Emissive texture rotation", -360f, 360f);
            DrawRawFloat("_EmissiveBlendBaseTexRotation", "Emissive mask rotation", -360f, 360f);
            DrawRawFloat("_EmissiveBlendFlowTexRotation", "Flow map rotation", -360f, 360f);
            DrawRawFloat("_PhongExponentTextureRotation", "Phong exponent rotation", -360f, 360f);
            EndSection();

            BeginSection("TEXTURE TRANSFORMS", "Tiling and offset for textures that support Unity UV transforms");
            DrawTextureTransform("_MainTex", "Base texture");
            DrawTextureTransform("_BumpMap", "Normal map");
            DrawTextureTransform("_DetailTex", "Detail texture");
            DrawTextureTransform("_DetailNormalMap", "Second normal map");
            DrawTextureTransform("_BaseDistortionMap", "Base distortion map");
            DrawTextureTransform("_EnvMapMask", "Environment mask");
            DrawTextureTransform("_SelfIllumMask", "Self-illumination mask");
            DrawTextureTransform("_EmissiveBlendTex", "Emissive texture");
            DrawTextureTransform("_EmissiveBlendBaseTex", "Emissive mask");
            DrawTextureTransform("_EmissiveBlendFlowTex", "Flow map");
            DrawTextureTransform("_PhongExponentTexture", "Phong exponent texture");
            EndSection();

            BeginSection("RENDER STATE", "These values are normally managed by Blend Mode");
            DrawReadOnlyState("Source blend", "_SrcBlend");
            DrawReadOnlyState("Destination blend", "_DstBlend");
            DrawReadOnlyState("Depth write", "_ZWrite");
            EditorGUILayout.HelpBox("Use the Setup tab to change blend mode. Changing it updates the blend factors, depth write, render type and queue together.", MessageType.Info);
            EndSection();

            BeginSection("EXTENDED NUMERIC CONTROLS", "Adjust each slider's range. The value box is not clamped to the selected slider limits or the shader's original Range() metadata.");
            DrawExtendedFloat("_BaseDistortionStrength", "Base distortion strength", 0f, 2f);
            DrawExtendedFloat("_BumpScale", "Normal strength", 0f, 12f);
            DrawExtendedFloat("_DetailScale", "Detail tiling", -100f, 100f);
            DrawExtendedFloat("_DetailBlendFactor", "Detail blend", -2f, 3f);
            DrawExtendedFloat("_DetailNormalScale", "Second normal strength", 0f, 12f);
            DrawExtendedFloat("_EnvMapFresnel", "Environment Fresnel", -1f, 5f);
            DrawExtendedFloat("_SelfIllumStrength", "Self-illumination strength", 0f, 100f);
            DrawExtendedFloat("_EmissiveBlendStrength", "Emissive strength", 0f, 100f);
            DrawExtendedFloat("_EmissiveBlendFlowDistortion", "Flow distortion", -20f, 20f);
            DrawExtendedFloat("_EmissiveBlendFlicker", "Emissive flicker", 0f, 10f);
            DrawExtendedFloat("_PhongBoost", "Phong boost", 0f, 100f);
            DrawExtendedFloat("_PhongExponent", "Phong exponent", 1f, 2048f);
            DrawExtendedFloat("_RimLightExponent", "Rim exponent", 0.01f, 512f);
            DrawExtendedFloat("_RimLightBoost", "Rim boost", 0f, 100f);
            DrawExtendedFloat("_AmbientLift", "Ambient lift", -2f, 10f);
            DrawExtendedFloat("_Cutoff", "Alpha cutoff", -1f, 2f);
            DrawExtendedFloat("_AnimationSpeed", "Animation speed", 0f, 100f);
            EndSection();
        }

        private void DrawFooter()
        {
            S.DrawFooter(GetDisplayShaderName().ToUpperInvariant() + "  •  VMT MATERIAL", "STUDIO UI");
            SfmNaming.DrawSwitchBar();
        }

        private void BeginSection(string title, string caption = null)
        {
            S.BeginSection(title, caption);
        }

        /// <summary>Section with an ON / OFF lamp that follows its master switch (when the shader has it).</summary>
        private void BeginSection(string title, string caption, string masterFlag)
        {
            Material[] materials = GetMaterials();
            int state = materials.Length > 0 && materials[0].HasProperty(masterFlag) ? (materials[0].GetFloat(masterFlag) > 0.5f ? 1 : 0) : -1;
            S.BeginSection(title, caption, state);
        }

        private void EndSection()
        {
            S.EndSection();
        }

        /// <summary>Two toggles side by side when there is room, stacked when the inspector is narrow.</summary>
        private void DrawFlagPair(string firstProperty, string firstLabel, string secondProperty, string secondLabel)
        {
            bool wide = EditorGUIUtility.currentViewWidth >= 560f;
            if (wide) EditorGUILayout.BeginHorizontal();
            DrawFlag(firstProperty, firstLabel);
            DrawFlag(secondProperty, secondLabel);
            if (wide) EditorGUILayout.EndHorizontal();
        }

        private void DrawProperty(string propertyName, string label = null)
        {
            MaterialProperty property = FindProperty(propertyName, _properties, false);
            if (property == null) return;

            GUIContent content = SfmNaming.C(label ?? property.displayName);
            if (property.type == MaterialProperty.PropType.Texture)
                _materialEditor.TexturePropertySingleLine(content, property);
            else
                _materialEditor.ShaderProperty(property, content);
        }

        private void DrawTexture(string propertyName, string label)
        {
            MaterialProperty property = FindProperty(propertyName, _properties, false);
            if (property == null) return;
            _materialEditor.TexturePropertySingleLine(SfmNaming.C(label), property);
        }

        private void DrawTextureTransform(string propertyName, string label)
        {
            MaterialProperty property = FindProperty(propertyName, _properties, false);
            if (property == null || property.type != MaterialProperty.PropType.Texture) return;
            EditorGUILayout.LabelField(SfmNaming.C(label), EditorStyles.miniBoldLabel);
            _materialEditor.TextureScaleOffsetProperty(property);
            EditorGUILayout.Space(2);
        }

        // Unity's Render Queue field: "From Shader" or a custom number. Blend Mode sets it to the usual value
        // for that mode (Geometry 2000, Alpha Test 2450, Transparent 3000); change it here afterwards to
        // control draw order, e.g. 3001+ to draw over other transparent materials.
        private void DrawRenderQueue()
        {
            _materialEditor.RenderQueueField();
        }

        private void DrawBlendMode()
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty("_Mode")) return;

            int current = Mathf.Clamp(Mathf.RoundToInt(materials[0].GetFloat("_Mode")), 0, 3);
            bool mixed = HasMixedFloat(materials, "_Mode");
            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.Popup(SfmNaming.C("Blend mode", "Sets blend factors, depth write, render type and queue together."), current,
                SfmNaming.T(new[] { "Opaque", "Alpha Test", "Translucent", "Additive" }));
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;

            if (changed)
            {
                Undo.RecordObjects(materials, "Change Source blend mode");
                foreach (Material material in materials)
                {
                    if (!material.HasProperty("_Mode")) continue;
                    material.SetFloat("_Mode", next);
                    ApplyBlendMode(material, next);
                    EditorUtility.SetDirty(material);
                }
                _materialEditor.PropertiesChanged();
            }
        }

        private static void ApplyBlendMode(Material material, int mode)
        {
            BlendMode sourceBlend;
            BlendMode destinationBlend;
            int depthWrite;
            string renderType;
            int renderQueue;

            switch (mode)
            {
                case 1: // Alpha test
                    sourceBlend = BlendMode.One;
                    destinationBlend = BlendMode.Zero;
                    depthWrite = 1;
                    renderType = "TransparentCutout";
                    renderQueue = (int)RenderQueue.AlphaTest;
                    break;
                case 2: // Translucent
                    sourceBlend = BlendMode.SrcAlpha;
                    destinationBlend = BlendMode.OneMinusSrcAlpha;
                    depthWrite = 0;
                    renderType = "Transparent";
                    renderQueue = (int)RenderQueue.Transparent;
                    break;
                case 3: // Additive
                    sourceBlend = BlendMode.SrcAlpha;
                    destinationBlend = BlendMode.One;
                    depthWrite = 0;
                    renderType = "Transparent";
                    renderQueue = (int)RenderQueue.Transparent;
                    break;
                default: // Opaque
                    sourceBlend = BlendMode.One;
                    destinationBlend = BlendMode.Zero;
                    depthWrite = 1;
                    renderType = "Opaque";
                    renderQueue = (int)RenderQueue.Geometry;
                    break;
            }

            // SFM-imported translucent/additive materials use premultiplied blending (_SFMPremultiplied):
            // the shader scales the lit colour by alpha itself, so the blend must not do it again.
            bool premultiplied = mode > 1 && material.HasProperty("_SFMPremultiplied") &&
                material.GetFloat("_SFMPremultiplied") > 0.5f;
            if (premultiplied) sourceBlend = BlendMode.One;
            if (mode < 2 && material.HasProperty("_SFMPremultiplied")) material.SetFloat("_SFMPremultiplied", 0f);
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)sourceBlend);
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)destinationBlend);
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", depthWrite);
            material.SetOverrideTag("RenderType", renderType);
            material.renderQueue = renderQueue;
        }

        private void DrawFlag(string propertyName, string label)
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty(propertyName)) return;
            bool value = materials[0].GetFloat(propertyName) > 0.5f;
            bool mixed = HasMixedFloat(materials, propertyName);

            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            bool next = EditorGUILayout.ToggleLeft(SfmNaming.C(label), value);
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;

            if (changed)
                SetFloatOnMaterials(materials, propertyName, next ? 1f : 0f, "Toggle " + label);
        }

        private void DrawRawFloat(string propertyName, string label, float min, float max)
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty(propertyName)) return;
            float value = materials[0].GetFloat(propertyName);
            bool mixed = HasMixedFloat(materials, propertyName);

            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            float next = EditorGUILayout.Slider(SfmNaming.C(label), value, min, max);
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;

            if (changed)
                SetFloatOnMaterials(materials, propertyName, next, "Change " + label);
        }

        /// <summary>Per-material opt-out of the SFM Fog / AO quads (stencil bits 32 and 64).</summary>
        private void DrawSfmFxMode()
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty("_SFMStencil")) return;
            float stored = materials[0].GetFloat("_SFMStencil"), sfmMark = stored >= 128f ? 128f : 0f; // bit 128: SFM itself gives it AO
            stored -= sfmMark;
            int value = stored >= 64f ? 2 : stored >= 16f ? 1 : 0;

            EditorGUI.showMixedValue = HasMixedFloat(materials, "_SFMStencil");
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.Popup("SFM Fog / AO on this material", value,
                new[] { "Fog and AO (normal)", "No fog", "No fog and no AO" });
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;

            if (changed)
                SetFloatOnMaterials(materials, "_SFMStencil", sfmMark + (next == 2 ? 96f : next == 1 ? 32f : 0f), "Change SFM Fog / AO mode");
        }

        private void DrawRawEnum(string propertyName, string label, string[] names)
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty(propertyName)) return;
            int value = Mathf.Clamp(Mathf.RoundToInt(materials[0].GetFloat(propertyName)), 0, names.Length - 1);
            bool mixed = HasMixedFloat(materials, propertyName);

            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            int next = EditorGUILayout.Popup(SfmNaming.C(label), value, names);
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;

            if (changed)
                SetFloatOnMaterials(materials, propertyName, next, "Change " + label);
        }

        private void DrawRawVector(string propertyName, string label)
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty(propertyName)) return;
            Vector4 value = materials[0].GetVector(propertyName);
            bool mixed = HasMixedVector(materials, propertyName);

            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            Vector4 next = EditorGUILayout.Vector4Field(SfmNaming.C(label), value);
            bool changed = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;

            if (changed)
            {
                Undo.RecordObjects(materials, "Change " + label);
                foreach (Material material in materials)
                {
                    if (!material.HasProperty(propertyName)) continue;
                    material.SetVector(propertyName, next);
                    EditorUtility.SetDirty(material);
                }
                _materialEditor.PropertiesChanged();
            }
        }

        private void DrawReadOnlyState(string label, string propertyName)
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty(propertyName)) return;
            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.FloatField(SfmNaming.C(label), materials[0].GetFloat(propertyName));
            }
        }

        private void DrawExtendedFloat(string propertyName, string label, float defaultMin, float defaultMax)
        {
            Material[] materials = GetMaterials();
            if (materials.Length == 0 || !materials[0].HasProperty(propertyName)) return;

            string minKey = "SourceMaterialStudio.RangeMin." + propertyName;
            string maxKey = "SourceMaterialStudio.RangeMax." + propertyName;
            float min = EditorPrefs.GetFloat(minKey, defaultMin);
            float max = EditorPrefs.GetFloat(maxKey, defaultMax);
            if (max <= min) max = min + 0.01f;

            float value = materials[0].GetFloat(propertyName);
            bool mixed = HasMixedFloat(materials, propertyName);
            EditorGUILayout.BeginHorizontal();
            GUILayout.Label(SfmNaming.C(label), GUILayout.Width(Mathf.Clamp(EditorGUIUtility.labelWidth * 0.8f, 118f, 200f)));

            EditorGUI.BeginChangeCheck();
            float nextMin = EditorGUILayout.FloatField(min, GUILayout.Width(48f));
            if (EditorGUI.EndChangeCheck())
            {
                min = Mathf.Min(nextMin, max - 0.01f);
                EditorPrefs.SetFloat(minKey, min);
            }

            float sliderValue = Mathf.Clamp(value, min, max);
            EditorGUI.BeginChangeCheck();
            float nextSlider = GUILayout.HorizontalSlider(sliderValue, min, max, GUILayout.MinWidth(50f));
            bool sliderChanged = EditorGUI.EndChangeCheck();

            EditorGUI.BeginChangeCheck();
            float nextMax = EditorGUILayout.FloatField(max, GUILayout.Width(48f));
            if (EditorGUI.EndChangeCheck())
            {
                max = Mathf.Max(nextMax, min + 0.01f);
                EditorPrefs.SetFloat(maxKey, max);
            }

            EditorGUI.showMixedValue = mixed;
            EditorGUI.BeginChangeCheck();
            float typedValue = EditorGUILayout.FloatField(value, GUILayout.Width(62f));
            bool valueChanged = EditorGUI.EndChangeCheck();
            EditorGUI.showMixedValue = false;
            EditorGUILayout.EndHorizontal();

            if (valueChanged)
                SetFloatOnMaterials(materials, propertyName, typedValue, "Set extended " + label);
            else if (sliderChanged)
                SetFloatOnMaterials(materials, propertyName, nextSlider, "Adjust extended " + label);
        }

        private void SetFloatOnMaterials(Material[] materials, string propertyName, float value, string undoLabel)
        {
            Undo.RecordObjects(materials, undoLabel);
            foreach (Material material in materials)
            {
                if (!material.HasProperty(propertyName)) continue;
                material.SetFloat(propertyName, value);
                EditorUtility.SetDirty(material);
            }
            _materialEditor.PropertiesChanged();
        }

        private Material[] GetMaterials()
        {
            List<Material> materials = new List<Material>();
            foreach (UnityEngine.Object target in _materialEditor.targets)
            {
                Material material = target as Material;
                if (material != null) materials.Add(material);
            }
            return materials.ToArray();
        }

        private bool HasMixedFloat(Material[] materials, string propertyName)
        {
            if (materials.Length < 2) return false;
            float value = materials[0].GetFloat(propertyName);
            for (int i = 1; i < materials.Length; i++)
            {
                if (materials[i].HasProperty(propertyName) && !Mathf.Approximately(value, materials[i].GetFloat(propertyName)))
                    return true;
            }
            return false;
        }

        private bool HasMixedVector(Material[] materials, string propertyName)
        {
            if (materials.Length < 2) return false;
            Vector4 value = materials[0].GetVector(propertyName);
            for (int i = 1; i < materials.Length; i++)
            {
                if (materials[i].HasProperty(propertyName) && materials[i].GetVector(propertyName) != value)
                    return true;
            }
            return false;
        }

        private static void EnsureStyles()
        {
            S.Ensure();
            if (_frameOverlayStyle != null && _frameOverlayTexture != null) return;
            _frameOverlayTexture = MakeTexture(new Color(0.60f, 0.30f, 0.04f, 0.94f));
            _frameOverlayStyle = new GUIStyle(EditorStyles.miniBoldLabel)
            {
                alignment = TextAnchor.MiddleCenter,
                wordWrap = true,
                fontSize = 8,
                normal = { background = _frameOverlayTexture, textColor = Color.white }
            };
        }

        private static Texture2D MakeTexture(Color color)
        {
            Texture2D texture = new Texture2D(1, 1, TextureFormat.RGBA32, false)
            {
                hideFlags = HideFlags.HideAndDontSave,
                name = "Source Material Studio UI"
            };
            texture.SetPixel(0, 0, color);
            texture.Apply();
            return texture;
        }
    }
}
