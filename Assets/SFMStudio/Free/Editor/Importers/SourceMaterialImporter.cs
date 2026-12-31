// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEditor.AssetImporters;
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>Imports Source 1 KeyValues VMT materials, including six-sided skybox materials.</summary>
    [ScriptedImporter(20, "vmt")] // 20: "x.vmt" as a texture name. 19: every material proxy (SourceVmtMotion), top-down texture transforms, UnlitTwoTexture, decals, still frames, AO mark. 17: UnlitGeneric $color2 tint. 16: patch "include" with a "materials/" prefix (map cubemap patches: water, glass) resolves. 15: Water -> Source/Water (depth fog, fresnel reflection, animated normals). 14: texture paths resolved in on-disk case + import textures first (white props). 13: Water -> refract + DuDv flow. 12: SFM picks the <shader>_hdr_dx9/_dx9 fallback block; $envmapcontrast/saturation
    public sealed class SourceVmtImporter : ScriptedImporter
    {
        /// <summary>One channel of a VMT colour as Source's shaders get it (gamma to linear, table steps included).</summary>
        internal static float LinearChannel(float value) { return SourceLinearChannel(value, PlayerSettings.colorSpace == ColorSpace.Linear); }

        public override void OnImportAsset(AssetImportContext context)
        {
            try
            {
                SourceVmtData source = SourceVmtData.Parse(File.ReadAllText(context.assetPath));
                ResolvePatchMaterial(context, context.assetPath, source, new HashSet<string>(StringComparer.OrdinalIgnoreCase));
                SourceVmtMotion motion = SourceVmtMotion.Prepare(source);
                // Source starts blending by itself as soon as something fades $alpha.
                if (motion != null && motion.FadesOut && !IsEnabled(source.Get("$additive")) && !IsEnabled(source.Get("$alphatest"))) source.Set("$translucent", "1");
                Material material = CreateMaterial(context, source);
                if (motion != null) motion.Apply(context, material);
                material.name = Path.GetFileNameWithoutExtension(context.assetPath);
                context.AddObjectToAsset("material", material);
                context.SetMainObject(material);
            }
            catch (Exception exception)
            {
                context.LogImportError("Source VMT material import failed: " + exception.Message);
            }
        }

        private static void ResolvePatchMaterial(AssetImportContext context, string assetPath,
            SourceVmtData source, HashSet<string> visited)
        {
            if (source == null)
                return;

            string fullAssetPath = assetPath.Replace('\\', '/');
            if (!visited.Add(fullAssetPath))
                return;

            string include = FirstValue(source.Get("$include"), source.Get("include"));
            if (string.IsNullOrWhiteSpace(include))
                return;

            string includeAssetPath = FindIncludedVmtPath(assetPath, include);
            if (string.IsNullOrEmpty(includeAssetPath))
            {
                context.LogImportWarning("Source VMT patch include was not found: " + include);
                return;
            }

            context.DependsOnSourceAsset(includeAssetPath);

            SourceVmtData parent = SourceVmtData.Parse(File.ReadAllText(includeAssetPath));
            ResolvePatchMaterial(context, includeAssetPath, parent, visited);

            // Parent values provide defaults; patch values win.
            parent.MergeFrom(source);
            source.CopyFrom(parent);
        }

        private static string FindIncludedVmtPath(string currentAssetPath, string include)
        {
            string normalized = include.Trim().Trim('"').Replace('\\', '/');
            while (normalized.StartsWith("/", StringComparison.Ordinal))
                normalized = normalized.Substring(1);
            if (normalized.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring(0, normalized.Length - 4);
            // Map cubemap patches (vbsp) include "materials/foo/bar.vmt", relative to the game root.
            if (normalized.StartsWith("materials/", StringComparison.OrdinalIgnoreCase))
                normalized = normalized.Substring("materials/".Length);

            List<string> candidates = new List<string>();
            string currentDir = Path.GetDirectoryName(currentAssetPath).Replace('\\', '/');
            candidates.Add(currentDir + "/" + normalized + ".vmt");
            candidates.Add("Assets/materials/" + normalized + ".vmt");
            candidates.Add("Assets/Materials/" + normalized + ".vmt");
            candidates.Add("Assets/" + normalized + ".vmt");

            string normalizedCurrentAssetPath = currentAssetPath.Replace('\\', '/');
            int materialsIndex = normalizedCurrentAssetPath.IndexOf("/materials/", StringComparison.OrdinalIgnoreCase);
            if (materialsIndex >= 0)
                candidates.Add(normalizedCurrentAssetPath.Substring(0, materialsIndex + 11) + normalized + ".vmt");

            for (int i = 0; i < candidates.Count; i++)
            {
                string candidate = candidates[i].Replace("//", "/");
                if (File.Exists(Path.Combine(Application.dataPath, "..", candidate.Replace('/', Path.DirectorySeparatorChar))))
                    return candidate;
                if (candidate.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) &&
                    AssetDatabase.LoadAssetAtPath<TextAsset>(candidate) != null)
                    return candidate;
            }

            return null;
        }

        private static Material CreateMaterial(AssetImportContext context, SourceVmtData source)
        {
            bool isEye = string.Equals(source.Shader, "EyeRefract", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(source.Shader, "eyes", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(source.Shader, "eyeball", StringComparison.OrdinalIgnoreCase) ||
                         !string.IsNullOrEmpty(source.Get("$iris"));

            if (isEye)
            {
                Material eye = CreateEyeMaterial(context, source);
                if (eye != null)
                    return eye;
            }

            return CreateGenericMaterial(context, source);
        }

        private static Material CreateEyeMaterial(AssetImportContext context, SourceVmtData source)
        {
            Shader eyeShader = Shader.Find("Source/EyeRefract");
            if (eyeShader == null)
                return null;

            bool legacyEyes = string.Equals(source.Shader, "eyes", StringComparison.OrdinalIgnoreCase) ||
                              string.Equals(source.Shader, "eyeball", StringComparison.OrdinalIgnoreCase);

            string irisName = FirstValue(source.Get("$iris"), source.Get("$iristex"));
            if (string.IsNullOrEmpty(irisName)) irisName = source.Get("$iristexture");
            Texture2D iris = LoadTexture(context, irisName);
            Texture2D sclera = LoadTexture(context, source.Get("$basetexture"));
            if (sclera == null && SourceMissing.Expected(source.Get("$basetexture"))) sclera = SourceMissing.Asset;
            Texture2D cornea = LoadTexture(context, FirstValue(source.Get("$corneatexture"), source.Get("$cornea")));
            Texture2D ambient = LoadTexture(context, FirstValue(source.Get("$ambientoccltexture"), source.Get("$ambientocclusiontexture")));
            Texture2D lightwarp = LoadTexture(context, source.Get("$lightwarptexture"));

            // If an EyeRefract VMT has a broken/moved $iris path, try the most common
            // sibling names before falling back to a procedural iris. This does not replace
            // a valid Source texture; it only repairs paths that are easy to resolve.
            if (iris == null && !string.IsNullOrWhiteSpace(irisName))
                iris = FindSiblingEyeTexture(context, irisName);
            if (iris == null && SourceMissing.Expected(irisName)) iris = SourceMissing.Asset;

            bool hasIris = iris != null;
            bool hasSclera = sclera != null;
            bool fullEyeTexture = legacyEyes || (!hasIris && hasSclera);

            Material material = new Material(eyeShader);
            material.name = source.Shader + "_Eye";

            if (material.HasProperty("_IrisTex")) material.SetTexture("_IrisTex", iris);
            if (material.HasProperty("_ScleraTex")) material.SetTexture("_ScleraTex", sclera);
            if (material.HasProperty("_CorneaTex")) material.SetTexture("_CorneaTex", cornea);
            if (material.HasProperty("_OcclusionTex")) material.SetTexture("_OcclusionTex", ambient);
            if (material.HasProperty("_LightwarpTex")) material.SetTexture("_LightwarpTex", lightwarp);

            if (material.HasProperty("_EyeMode")) material.SetFloat("_EyeMode", legacyEyes ? 1f : 0f);
            if (material.HasProperty("_EyeTextureMode")) material.SetFloat("_EyeTextureMode", fullEyeTexture ? 1f : 0f);
            if (material.HasProperty("_IrisTexturePresent")) material.SetFloat("_IrisTexturePresent", hasIris ? 1f : 0f);
            if (material.HasProperty("_ScleraTexturePresent")) material.SetFloat("_ScleraTexturePresent", hasSclera ? 1f : 0f);
            if (material.HasProperty("_HasSclera")) material.SetFloat("_HasSclera", hasSclera ? 1f : 0f);
            if (material.HasProperty("_EyeLookAtCamera")) material.SetFloat("_EyeLookAtCamera", 1f);
            if (material.HasProperty("_CorneaTexturePresent")) material.SetFloat("_CorneaTexturePresent", cornea != null ? 1f : 0f);
            if (material.HasProperty("_OcclusionTexturePresent")) material.SetFloat("_OcclusionTexturePresent", ambient != null ? 1f : 0f);
            if (material.HasProperty("_LightwarpTexturePresent")) material.SetFloat("_LightwarpTexturePresent", lightwarp != null ? 1f : 0f);
            // Map Source's sphere-raytrace toggle onto the Unity UV mode. EyeSphereFollow
            // uses the eye center and orientation provided by the importer/eye rig; disabling
            // Source raytracing keeps the original stable mesh UV behavior.
            string raytraceValue = source.Get("$raytracesphere");
            bool raytraceSphere = string.IsNullOrWhiteSpace(raytraceValue) || IsEnabled(raytraceValue);
            string sphereKillValue = source.Get("$spheretexkillcombo");
            bool sphereTexKillCombo = string.IsNullOrWhiteSpace(sphereKillValue) || IsEnabled(sphereKillValue);
            if (material.HasProperty("_RaytraceSphere")) material.SetFloat("_RaytraceSphere", raytraceSphere ? 1f : 0f);
            if (material.HasProperty("_SphereTexKillCombo")) material.SetFloat("_SphereTexKillCombo", sphereTexKillCombo ? 1f : 0f);
            if (material.HasProperty("_EyeUvMode")) material.SetFloat("_EyeUvMode", raytraceSphere ? 1f : 0f);

            Color tint = ParseColor(FirstValue(source.Get("$color"), source.Get("$eyecolor")), Color.white);
            tint.a *= Mathf.Clamp01(ParseFloat(source.Get("$alpha"), 1f));
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", tint);

            float glossiness = Mathf.Clamp01(ParseFloat(source.Get("$glossiness"), ParseFloat(source.Get("$phongexponent"), 0.8f)));
            float dilation = Mathf.Clamp01(ParseFloat(source.Get("$dilation"), 0.5f));
            float parallax = Mathf.Max(0f, ParseFloat(source.Get("$parallaxstrength"), 0.25f));
            float corneaBump = Mathf.Max(0f, ParseFloat(source.Get("$corneabumpstrength"), 0.65f));
            float eyeballRadius = Mathf.Max(0.000001f, ParseFloat(source.Get("$eyeballradius"), 0.012f));
            float irisScale = Mathf.Max(0.0001f, ParseFloat(FirstValue(source.Get("$irisscale"), source.Get("$scale")), 1f));
            float irisRadius = Mathf.Clamp(ParseFloat(source.Get("$irisradius"), legacyEyes ? 0.36f : 0.40f), 0.08f, 0.49f);
            float irisSize = Mathf.Clamp(ParseFloat(FirstValue(source.Get("$irissize"), source.Get("$eyesize")), 1.0f), 0.15f, 8f);
            float irisFresnelExp = Mathf.Max(0.1f, ParseFloat(source.Get("$irisfresnelexponent"), 4f));

            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", glossiness);
            if (material.HasProperty("_Glossiness")) material.SetFloat("_Glossiness", glossiness);
            if (material.HasProperty("_Dilation")) material.SetFloat("_Dilation", dilation);
            if (material.HasProperty("_ParallaxStrength")) material.SetFloat("_ParallaxStrength", parallax);
            if (material.HasProperty("_CorneaBumpStrength")) material.SetFloat("_CorneaBumpStrength", corneaBump);
            if (material.HasProperty("_EyeballRadius")) material.SetFloat("_EyeballRadius", eyeballRadius);
            if (material.HasProperty("_IrisScale")) material.SetFloat("_IrisScale", irisScale);
            if (material.HasProperty("_IrisSize")) material.SetFloat("_IrisSize", irisSize);
            if (material.HasProperty("_IrisRadius")) material.SetFloat("_IrisRadius", irisRadius);
            if (material.HasProperty("_IrisMaskMode")) material.SetFloat("_IrisMaskMode", 0f);
            if (material.HasProperty("_IrisColorMaskStrength")) material.SetFloat("_IrisColorMaskStrength", 1.15f);
            if (material.HasProperty("_IrisAlphaThreshold")) material.SetFloat("_IrisAlphaThreshold", 0.03f);
            if (material.HasProperty("_IrisFresnelExponent")) material.SetFloat("_IrisFresnelExponent", irisFresnelExp);

            Vector4 ambientColor = ParseVector4(source.Get("$ambientocclcolor"), new Vector4(0.33f, 0.33f, 0.33f, 1f));
            if (material.HasProperty("_AmbientOcclColor")) material.SetVector("_AmbientOcclColor", ambientColor);

            if (material.HasProperty("_HalfLambert"))
                material.SetFloat("_HalfLambert", IsEnabled(source.Get("$halflambert")) ? 1f : 0f);

            ConfigureAlpha(material, false, false);

            ApplyTextureTransform(material, "_ScleraTex", source, "$basetexturetransform");
            ApplyTextureTransform(material, "_IrisTex", source, "$iristransform", "$basetexturetransform");
            ApplyTextureTransform(material, "_CorneaTex", source, "$corneatexturetransform");
            ApplyTextureTransform(material, "_OcclusionTex", source, "$ambientoccltexturetransform");

            ConfigureTextureWrap(material, "_ScleraTex", source);
            ConfigureTextureWrap(material, "_IrisTex", source);
            ConfigureTextureWrap(material, "_CorneaTex", source);
            ConfigureTextureWrap(material, "_OcclusionTex", source);

            if (!hasIris && !hasSclera)
                Debug.LogWarning("Source eye material has no readable $iris or $basetexture. A procedural eye fallback will be used. Shader=" + source.Shader + " iris=" + irisName);
            else if (!hasIris && !legacyEyes)
                Debug.LogWarning("Source EyeRefract material could not resolve $iris; using the procedural iris fallback. iris=" + irisName);

            return material;
        }

        private static Texture2D FindSiblingEyeTexture(AssetImportContext context, string sourceName)
        {
            string normalized = NormalizeTextureName(sourceName);
            if (string.IsNullOrEmpty(normalized)) return null;
            int slash = normalized.LastIndexOf('/');
            string directory = slash >= 0 ? normalized.Substring(0, slash) : string.Empty;
            string file = slash >= 0 ? normalized.Substring(slash + 1) : normalized;
            string[] guesses = { file, "iris", "eye_iris", "eyes_iris" };
            for (int i = 0; i < guesses.Length; i++)
            {
                string candidate = string.IsNullOrEmpty(directory) ? guesses[i] : directory + "/" + guesses[i];
                Texture2D texture = LoadTexture(context, candidate);
                if (texture != null) return texture;
            }
            return null;
        }

        private static Material CreateGenericMaterial(AssetImportContext context, SourceVmtData source)
        {
            string baseTextureName = source.Get("$basetexture");
            Texture2D baseTexture = LoadTexture(context, baseTextureName);
            // Source "Water" is drawn with the refract shader: animated $normalmap flow, $bumpmap DuDv,
            // refraction tint and fresnel reflection.
            bool water = IsWaterShader(source.Shader);
            bool refract = water || string.Equals(source.Shader, "Refract", StringComparison.OrdinalIgnoreCase);
            if (string.Equals(source.Shader, "sky", StringComparison.OrdinalIgnoreCase))
            {
                Texture2D[] skyFaces = LoadSkyFaces(context, baseTextureName);
                Shader skyShader = Shader.Find("Source/Skybox6Sided");
                if (skyShader != null && AllPresent(skyFaces))
                {
                    Material sky = new Material(skyShader);
                    sky.SetTexture("_FrontTex", skyFaces[0]);
                    sky.SetTexture("_BackTex", skyFaces[1]);
                    sky.SetTexture("_LeftTex", skyFaces[2]);
                    sky.SetTexture("_RightTex", skyFaces[3]);
                    sky.SetTexture("_UpTex", skyFaces[4]);
                    sky.SetTexture("_DownTex", skyFaces[5]);
                    return sky;
                }
            }

            // A named texture that isn't there shows SFM's checkerboard instead of plain white
            if (baseTexture == null && !refract && SourceMissing.Expected(baseTextureName))
            {
                baseTexture = SourceMissing.Asset;
                context.LogImportWarning("Texture not found: " + baseTextureName + " (shown as the pink and black checkerboard). Add its game/content folder under Assets > Source Resource Folders...");
            }

            if (SourceParticleMaterialBuilder.IsSpriteCardVmtShader(source.Shader))
            {
                // Particle sprite VMTs use the same Source/SpriteCard shader as PCF imports.
                bool refractCard = string.Equals(source.Shader, "SpriteCardRefract", StringComparison.OrdinalIgnoreCase);
                Texture2D extra = refractCard
                    ? LoadTexture(context, FirstValue(source.Get("$normalmap"), FirstValue(source.Get("$bumpmap"), source.Get("$dudvmap"))))
                    : LoadTexture(context, source.Get("$ramptexture"));
                Material card = SourceParticleMaterialBuilder.CreateSpriteCardMaterial(source, baseTexture, extra);
                card.name = source.Shader + "_Source";
                return card;
            }

            bool twoTexture = string.Equals(source.Shader, "UnlitTwoTexture", StringComparison.OrdinalIgnoreCase);
            bool decal = string.Equals(source.Shader, "DecalModulate", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(source.Shader, "Modulate", StringComparison.OrdinalIgnoreCase);
            bool particle = string.Equals(source.Shader, "SpriteCard", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(source.Shader, "ParticleSphere", StringComparison.OrdinalIgnoreCase) ||
                            (!twoTexture && !decal && HasSourceParticleMaterialFeatures(source));
            bool unlit = twoTexture || decal || string.Equals(source.Shader, "UnlitGeneric", StringComparison.OrdinalIgnoreCase) ||
                         string.Equals(source.Shader, "Sprite", StringComparison.OrdinalIgnoreCase);
            string shaderName = particle ? "Source/SourceParticle" :
                water && Shader.Find("Source/Water") != null ? "Source/Water" :
                refract ? "Source/SourceRefract" : unlit ? "Source/UnlitGeneric" : "Source/SourceGeneric";
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
                throw new InvalidOperationException("Unity could not find the custom Source shader '" + shaderName + "'. Check the Unity Console for shader compile errors.");

            Material result = new Material(shader);
            result.enableInstancing = true;
            result.name = source.Shader + "_Source";
            SetFloatIfPresent(result, "_LightingNeutrality", 0.85f);
            if (baseTexture != null)
                SetTextureIfPresent(result, "_MainTex", baseTexture);
            SetFloatIfPresent(result, "_ProceduralFallbackMode", particle && baseTexture == null ? 1f : 0f);

            Color tint = ParseColor(source.Get("$color"), Color.white);
            tint.a *= Mathf.Clamp01(ParseFloat(source.Get("$alpha"), 1f));
            SetSourceColor(result, "_Color", tint, true);
            SetSourceColor(result, "_Color2", ParseColor(source.Get("$color2"), Color.white), true);
            if (!result.HasProperty("_Color2") && !string.IsNullOrWhiteSpace(source.Get("$color2")))
            {
                // UnlitGeneric has one tint in Unity: Source multiplies $color and $color2 (after its gamma conversion).
                Color second = ParseColor(source.Get("$color2"), Color.white);
                SetSourceColor(result, "_Color", new Color(SourceLinearChannel(tint.r, true) * SourceLinearChannel(second.r, true),
                    SourceLinearChannel(tint.g, true) * SourceLinearChannel(second.g, true),
                    SourceLinearChannel(tint.b, true) * SourceLinearChannel(second.b, true), tint.a), false);
            }
            SetFloatIfPresent(result, "_BlendTintByBaseAlphaEnabled", IsEnabled(source.Get("$blendtintbybasealpha")) ? 1f : 0f);

            // On Water the DX9 surface normal is $normalmap and $bumpmap is the UV88 DuDv flow map.
            Texture2D normal = water
                ? LoadTexture(context, source.Get("$normalmap"))
                : LoadTexture(context, FirstValue(source.Get("$bumpmap"),
                    FirstValue(source.Get("$normalmap"), source.Get("$bumpmap2"))));
            Texture2D duDv = refract
                ? LoadTexture(context, water ? FirstValue(source.Get("$dudvmap"), source.Get("$bumpmap")) : source.Get("$dudvmap"))
                : null;
            if (duDv != null && result.HasProperty("_DuDvMap"))
            {
                // SFM's DX9 Refract / Water shaders never read the DuDv map (it is a DX8 fallback) when a
                // normal map is present, so it is kept in its slot but only switched on without one.
                result.SetTexture("_DuDvMap", duDv);
                SetFloatIfPresent(result, "_HasDuDv", normal == null ? 1f : 0f);
            }
            Texture2D secondNormal = LoadTexture(context, FirstValue(source.Get("$normalmap2"),
                FirstValue(source.Get("$detailnormal"), source.Get("$bumpmap2"))));
            SetTextureIfPresent(result, "_BumpMap", normal);
            SetFloatIfPresent(result, "_BumpScale", ParseFloat(source.Get("$bumpscale"), 1f));

            Texture2D detail = LoadTexture(context, source.Get("$detail"));
            SetTextureIfPresent(result, "_DetailTex", detail);
            Vector2 detailScale = detail != null ? DetailScale(source) : Vector2.one;
            SetFloatIfPresent(result, "_DetailScale", detailScale.x);
            // Without a $detail texture Source skips the detail combine entirely. Leaving the factor on would
            // mod2x the base against Unity's default "gray" texture (0.21 in linear) and darken it - with
            // gman_facehirez's $detailblendfactor 1.7 the face went almost black.
            SetFloatIfPresent(result, "_DetailBlendFactor", detail != null ? ParseFloat(source.Get("$detailblendfactor"), 1f) : 0f);
            SetFloatIfPresent(result, "_DetailBlendMode",
                detail != null ? Mathf.Clamp(Mathf.RoundToInt(ParseFloat(source.Get("$detailblendmode"), 0f)), 0, 10) : 0f);
            int detailMode = detail != null ? Mathf.RoundToInt(ParseFloat(source.Get("$detailblendmode"), 0f)) : 0;
            // Source reads a non-mod2x detail as sRGB colour; if the shared PNG was imported linear
            // (because it is also a mask somewhere), the shader decodes it.
            SetFloatIfPresent(result, "_DetailTexIsLinear", detail != null && detailMode != 0 && IsLinearTextureAsset(detail) ? 1f : 0f);

            Texture2D detailNormal = secondNormal;
            SetTextureIfPresent(result, "_DetailNormalMap", detailNormal);
            SetFloatIfPresent(result, "_HasDetailNormal", detailNormal != null ? 1f : 0f);

            Texture2D environmentMask = LoadTexture(context, source.Get("$envmapmask"));
            SetTextureIfPresent(result, "_EnvMapMask", environmentMask);
            SetFloatIfPresent(result, "_HasEnvMapMask", environmentMask != null ? 1f : 0f);
            SetFloatIfPresent(result, "_EnvMapEnabled", string.IsNullOrWhiteSpace(source.Get("$envmap")) ? 0f : 1f);
            SetSourceColor(result, "_EnvMapTint", ParseColor(source.Get("$envmaptint"), Color.white), true);
            // A named $envmap is the material's own cubemap; "env_cubemap" means the nearest scene probe.
            Cubemap environmentCube = LoadCubemap(context, source.Get("$envmap"));
            SetTextureIfPresent(result, "_EnvCube", environmentCube);
            SetFloatIfPresent(result, "_HasEnvCube", environmentCube != null ? 1f : 0f);
            SetFloatIfPresent(result, "_EnvMapFresnel", Mathf.Clamp01(ParseFloat(source.Get("$envmapfresnel"), 0f)));
            SetFloatIfPresent(result, "_EnvMapContrast", Mathf.Clamp01(ParseFloat(source.Get("$envmapcontrast"), 0f)));
            SetFloatIfPresent(result, "_EnvMapSaturation", Mathf.Clamp01(ParseColor(source.Get("$envmapsaturation"), Color.white).r));
            SetFloatIfPresent(result, "_NormalMapAlphaEnvMapMaskEnabled",
                normal != null && IsEnabled(source.Get("$normalmapalphaenvmapmask")) ? 1f : 0f);

            Texture2D emission = LoadTexture(context, FirstValue(source.Get("$selfillummask"), source.Get("$selfillumtexture")));
            bool selfIllum = IsEnabled(source.Get("$selfillum"));
            SetTextureIfPresent(result, "_SelfIllumMask", emission);
            SetFloatIfPresent(result, "_HasSelfIllumMask", emission != null ? 1f : 0f);
            SetFloatIfPresent(result, "_SelfIllum", selfIllum ? 1f : 0f);
            Color selfIllumTint = ParseColor(source.Get("$selfillumtint"), Color.white);
            // Source passes $selfillumtint to the shader unconverted (SetPixelShaderConstant_W),
            // negative channels included; the raw vector keeps those for the SFM lighting path.
            SetSourceColor(result, "_SelfIllumTint", selfIllumTint, false);
            bool negativeTint = selfIllumTint.r < 0f || selfIllumTint.g < 0f || selfIllumTint.b < 0f;
            SetVectorIfPresent(result, "_SelfIllumTintRaw", new Vector4(selfIllumTint.r, selfIllumTint.g, selfIllumTint.b, negativeTint ? 1f : 0f));
            SetFloatIfPresent(result, "_SelfIllumStrength", Mathf.Max(0f, ParseFloat(source.Get("$selfillumstrength"), 1f)));

            Texture2D emissiveBlend = LoadTexture(context, source.Get("$emissiveblendtexture"));
            Texture2D emissiveBlendBase = LoadTexture(context, source.Get("$emissiveblendbasetexture"));
            Texture2D emissiveBlendFlow = LoadTexture(context, source.Get("$emissiveblendflowtexture"));
            SetTextureIfPresent(result, "_EmissiveBlendTex", emissiveBlend);
            SetTextureIfPresent(result, "_EmissiveBlendBaseTex", emissiveBlendBase);
            SetTextureIfPresent(result, "_EmissiveBlendFlowTex", emissiveBlendFlow);
            // Source reads the emissive base texture as sRGB; decode it if the PNG was imported linear.
            SetFloatIfPresent(result, "_EmissiveBlendBaseIsLinear", emissiveBlendBase != null && IsLinearTextureAsset(emissiveBlendBase) ? 1f : 0f);
            bool emissiveBlendEnabled = IsEnabled(source.Get("$emissiveblendenabled")) &&
                emissiveBlend != null && emissiveBlendBase != null;
            SetFloatIfPresent(result, "_EmissiveBlendEnabled", emissiveBlendEnabled ? 1f : 0f);
            // Source reads the blend texture at the flow map's RG; without a flow map fall back to mesh UVs.
            SetFloatIfPresent(result, "_EmissiveBlendSourceFlow", emissiveBlendFlow != null ? 1f : 0f);
            SetSourceColor(result, "_EmissiveBlendTint", ParseHdrColor(source.Get("$emissiveblendtint"), Color.white), false);
            SetFloatIfPresent(result, "_EmissiveBlendStrength", Mathf.Clamp01(ParseFloat(source.Get("$emissiveblendstrength"), 1f)));
            SetFloatIfPresent(result, "_EmissiveBlendFlowDistortion", Mathf.Clamp(ParseFloat(source.Get("$emissiveblendflowdistortion"), 0.5f), 0f, 5f));
            SetFloatIfPresent(result, "_EmissiveBlendFlicker", Mathf.Clamp(ParseFloat(source.Get("$emissiveblendflicker"), 0f), 0f, 1f));
            SetVectorIfPresent(result, "_EmissiveBlendScrollVector", ParseVector2(source.Get("$emissiveblendscrollvector"), new Vector2(0.11f, 0.124f)));

            if (refract)
            {
                Texture2D refractTintTexture = LoadTexture(context, source.Get("$refracttinttexture"));
                SetTextureIfPresent(result, "_RefractTintTexture", refractTintTexture);
                SetSourceColor(result, "_RefractTint", ParseColor(source.Get("$refracttint"), Color.white), true);
                SetSourceColor(result, "_Color", ParseColor(source.Get("$color"), Color.white), true);
                SetFloatIfPresent(result, "_Alpha", Mathf.Clamp01(ParseFloat(source.Get("$alpha"), 1f)));
                SetFloatIfPresent(result, "_RefractAmount", Mathf.Max(0f, ParseFloat(source.Get("$refractamount"), 0.05f)));
                // Source Refract: screen offset = normal.xy * normal.a * $refractamount (scale 100 = exact).
                SetFloatIfPresent(result, "_RefractDistortionScale", Mathf.Clamp(ParseFloat(source.Get("$refractdistortionscale"), 100f), 0f, 100f));
                // Source samples the tint texture with the normal map's UVs and doubles it.
                SetFloatIfPresent(result, "_RefractTintUsesBumpUv", 1f);
                SetFloatIfPresent(result, "_RefractTintTextureScale", refractTintTexture != null ? 2f : 1f);
                SetFloatIfPresent(result, "_BlurAmount", Mathf.Clamp(ParseFloat(source.Get("$bluramount"), 0f), 0f, 2f));
                SetSourceColor(result, "_EnvMapTint", ParseColor(source.Get("$envmaptint"), Color.white), true);
                SetFloatIfPresent(result, "_FresnelReflection", Mathf.Clamp01(ParseFloat(source.Get("$fresnelreflection"), 1f)));
                SetFloatIfPresent(result, "_EnvMapContrast", Mathf.Clamp01(ParseFloat(source.Get("$envmapcontrast"), 0f)));
                SetFloatIfPresent(result, "_EnvMapSaturation", Mathf.Clamp01(ParseColor(source.Get("$envmapsaturation"), Color.white).r));
                ApplyTextureTransform(result, "_RefractTintTexture", source, "$refracttinttexturetransform");
                if (water)
                {
                    // Water reflects $reflecttexture (or $envmap) by fresnel, tinted by $reflecttint.
                    bool reflects = !string.IsNullOrWhiteSpace(source.Get("$reflecttexture")) ||
                                    !string.IsNullOrWhiteSpace(source.Get("$envmap"));
                    SetFloatIfPresent(result, "_EnvMapEnabled", reflects ? 1f : 0f);
                    Color reflectTint = ParseColor(FirstValue(source.Get("$reflecttint"), source.Get("$envmaptint")), Color.white);
                    float reflectAmount = Mathf.Clamp01(ParseFloat(source.Get("$reflectamount"), 1f));
                    SetSourceColor(result, "_EnvMapTint", reflectTint, true);
                    SetFloatIfPresent(result, "_FresnelReflection", 0f);
                    SetFloatIfPresent(result, "_RefractAmount", Mathf.Clamp01(ParseFloat(source.Get("$refractamount"), 1f)));
                    SetFloatIfPresent(result, "_DuDvStrength", 0.25f * Mathf.Max(reflectAmount, 0.25f));
                }
            }

            if (water && shaderName == "Source/Water") ApplyWaterSettings(context, source, result, normal, duDv);

            SetFloatIfPresent(result, "_Phong", IsEnabled(source.Get("$phong")) ? 1f : 0f);
            SetSourceColor(result, "_PhongTint", ParseColor(source.Get("$phongtint"), Color.white), false);
            SetFloatIfPresent(result, "_PhongBoost", ParseFloat(source.Get("$phongboost"), 1f));
            float phongExponent = Mathf.Max(1f, ParseFloat(source.Get("$phongexponent"), 24f));
            SetFloatIfPresent(result, "_PhongExponent", phongExponent);
            SetVectorIfPresent(result, "_PhongFresnelRanges", ParseVector4(source.Get("$phongfresnelranges"), new Vector4(0.5f, 1f, 5f, 0f)));
            if (IsEnabled(source.Get("$selfillumfresnel")))
            {
                // skin_dx9_helper: [min max exp] -> scale 1 - min / max, bias min / max, brightness max
                Vector4 range = ParseVector4(source.Get("$selfillumfresnelminmaxexp"), new Vector4(0f, 1f, 1f, 0f));
                float bias = range.y != 0f ? range.x / range.y : 0f;
                SetVectorIfPresent(result, "_SelfIllumFresnel", new Vector4(1f - bias, bias, range.z, Mathf.Max(0.0001f, range.y)));
            }
            string phongAlbedoTint = source.Get("$phongalbedotint");
            SetFloatIfPresent(result, "_PhongAlbedoTint",
                string.IsNullOrWhiteSpace(phongAlbedoTint) || IsEnabled(phongAlbedoTint) ? 1f : 0f);
            SetFloatIfPresent(result, "_HalfLambert", IsEnabled(source.Get("$halflambert")) ? 1f : 0f);
            SetFloatIfPresent(result, "_PhongDisableHalfLambert", IsEnabled(source.Get("$phongdisablehalflambert")) ? 1f : 0f);
            Texture2D lightWarpTexture = LoadTexture(context, source.Get("$lightwarptexture"));
            Texture2D phongWarpTexture = LoadTexture(context, source.Get("$phongwarptexture"));
            SetTextureIfPresent(result, "_LightWarpTexture", lightWarpTexture);
            SetTextureIfPresent(result, "_PhongWarpTexture", phongWarpTexture);
            SetFloatIfPresent(result, "_HasLightWarpTexture", lightWarpTexture != null ? 1f : 0f);
            SetFloatIfPresent(result, "_HasPhongWarpTexture", phongWarpTexture != null ? 1f : 0f);
            SetFloatIfPresent(result, "_VertexColor", IsEnabled(source.Get("$vertexcolor")) ? 1f : 0f);
            SetFloatIfPresent(result, "_VertexAlpha", IsEnabled(source.Get("$vertexalpha")) ? 1f : 0f);
            SetVectorIfPresent(result, "_PowerFunction", ParseVector4(source.Get("$powerfunction"), Vector4.one));
            SetFloatIfPresent(result, "_OverbrightFactor", Mathf.Max(0f, ParseFloat(source.Get("$overbrightfactor"), 1f)));
            SetFloatIfPresent(result, "_AddSelf", Mathf.Max(0f, ParseFloat(source.Get("$addself"), IsEnabled(source.Get("$addself")) ? 1f : 0f)));
            SetFloatIfPresent(result, "_AddOverBlend", IsEnabled(source.Get("$addoverblend")) ? 1f : 0f);
            SetFloatIfPresent(result, "_ExtractGreenAlpha", IsEnabled(source.Get("$extractgreenalpha")) ? 1f : 0f);
            Texture2D baseTexture2 = LoadTexture(context, FirstValue(source.Get("$addbasetexture2"), source.Get("$basetexture2")));
            Texture2D rampTexture = LoadTexture(context, source.Get("$ramptexture"));
            SetTextureIfPresent(result, "_BaseTex2", baseTexture2);
            SetFloatIfPresent(result, "_HasBaseTex2", baseTexture2 != null ? 1f : 0f);
            SetTextureIfPresent(result, "_RampTex", rampTexture);
            SetFloatIfPresent(result, "_HasRampTex", rampTexture != null ? 1f : 0f);
            SetFloatIfPresent(result, "_DepthBlend", IsEnabled(source.Get("$depthblend")) ? 1f : 0f);
            SetFloatIfPresent(result, "_DepthBlendScale", Mathf.Max(0f, ParseFloat(source.Get("$depthblendscale"), 1f)));
            SetFloatIfPresent(result, "_InverseDepthBlend", IsEnabled(source.Get("$inversedepthblend")) ? 1f : 0f);
            SetFloatIfPresent(result, "_SoftParticlesEnabled", IsEnabled(source.Get("$depthblend")) ? 1f : 0f);
            if (IsEnabled(source.Get("$depthblend"))) result.EnableKeyword("SOFTPARTICLES_ON");
            else result.DisableKeyword("SOFTPARTICLES_ON");
            SetFloatIfPresent(result, "_NoFog", IsEnabled(source.Get("$nofog")) ? 1f : 0f);
            SetFloatIfPresent(result, "_Mod2x", IsEnabled(source.Get("$mod2x")) ? 1f : 0f);
            SetFloatIfPresent(result, "_ZTest", IsEnabled(source.Get("$ignorez")) ? (float)CompareFunction.Always : (float)CompareFunction.LessEqual);
            SetFloatIfPresent(result, "_MaxSize", Mathf.Max(0f, ParseFloat(source.Get("$maxsize"), 0f)));
            SetFloatIfPresent(result, "_BlendFrames", IsEnabled(source.Get("$blendframes")) ? 1f : 0f);
            SetFloatIfPresent(result, "_RimLight", IsEnabled(source.Get("$rimlight")) ? 1f : 0f);
            SetFloatIfPresent(result, "_RimLightExponent", Mathf.Max(0.1f, ParseFloat(source.Get("$rimlightexponent"), 4f)));
            SetFloatIfPresent(result, "_RimLightBoost", ParseFloat(source.Get("$rimlightboost"), 1f));

            Texture2D phongExponentTexture = LoadTexture(context, source.Get("$phongexponenttexture"));
            SetTextureIfPresent(result, "_PhongExponentTexture", phongExponentTexture);
            SetFloatIfPresent(result, "_HasPhongExponentTexture", phongExponentTexture != null ? 1f : 0f);

            ApplyTextureTransform(result, "_MainTex", source, "$basetexturetransform");
            ApplyTextureTransform(result, "_BaseTex2", source, "$basetexture2transform");
            ApplyTextureTransform(result, "_Texture2", source, "$texture2transform", "$basetexture2transform");
            ApplyTextureTransform(result, "_RampTex", source, "$ramptexturetransform");
            ApplyTextureTransform(result, "_SelfIllumMask", source, "$selfillummasktransform");
            ApplyTextureTransform(result, "_BumpMap", source, "$bumptransform", "$bumpmaptransform");
            ApplyTextureTransform(result, "_DetailTex", source, detailScale, "$detailtexturetransform", "$detailtransform");
            ApplyTextureTransform(result, "_DetailNormalMap", source, "$detailnormaltransform", "$bumptransform2", "$bumpmaptransform2");
            ApplyTextureTransform(result, "_EnvMapMask", source, "$envmapmasktransform");
            ApplyTextureTransform(result, "_SelfIllumMask", source, "$selfillummasktransform");
            ApplyTextureTransform(result, "_EmissiveBlendTex", source, "$emissiveblendtexturetransform");
            ApplyTextureTransform(result, "_EmissiveBlendBaseTex", source, "$emissiveblendbasetexturetransform");
            ApplyTextureTransform(result, "_EmissiveBlendFlowTex", source, "$emissiveblendflowtexturetransform");
            ApplyTextureTransform(result, "_PhongExponentTexture", source, "$phongexponenttexturetransform");
            ConfigureTextureWrap(result, "_MainTex", source);
            ConfigureTextureWrap(result, "_BaseTex2", source);
            ConfigureTextureWrap(result, "_Texture2", source);
            ConfigureTextureWrap(result, "_RampTex", source);
            ConfigureTextureWrap(result, "_SelfIllumMask", source);
            ConfigureTextureWrap(result, "_BumpMap", source);
            ConfigureTextureWrap(result, "_DetailTex", source);
            ConfigureTextureWrap(result, "_DetailNormalMap", source);
            ConfigureTextureWrap(result, "_EnvMapMask", source);
            ConfigureTextureWrap(result, "_SelfIllumMask", source);
            ConfigureTextureWrap(result, "_EmissiveBlendTex", source);
            ConfigureTextureWrap(result, "_EmissiveBlendBaseTex", source);
            ConfigureTextureWrap(result, "_EmissiveBlendFlowTex", source);
            ConfigureTextureWrap(result, "_PhongExponentTexture", source);
            // Without a transform of their own, the glow mask and the shine map sit exactly on the base texture.
            SetFloatIfPresent(result, "_MasksFollowBase", string.IsNullOrWhiteSpace(source.Get("$selfillummasktransform")) &&
                string.IsNullOrWhiteSpace(source.Get("$phongexponenttexturetransform")) ? 1f : 0f);
            ConfigureSourceBlend(result, source);
            if (unlit) ConfigureUnlit(context, result, source, twoTexture, decal);
            ApplyAnimatedTextureProxies(context, result, source);
            ApplyStillFrames(result, source);
            if (!particle && !refract && !unlit && SourceSfmImportOptions.AccurateShading)
                ApplySfmAccurateShading(context, result, source, phongExponentTexture != null);
            if (unlit && SourceSfmImportOptions.UnlitFogDepth && result.HasProperty("_Mode"))
                SetFloatIfPresent(result, "_SFMDepthWrite", result.GetFloat("_Mode") < 1.5f ? 1f : 0f);
            if (IsShaderMissingInSfm(source.Shader))
                MakeInvisibleOverlay(result);
            if (refract)
            {
                bool waterShader = result.shader != null && result.shader.name == "Source/Water";
                // Water draws just before other transparents (so particles and glass over it still blend on top)
                // and from both sides: Source shows the surface from below as well.
                result.renderQueue = waterShader ? 2990 : (int)RenderQueue.Transparent;
                if (waterShader) SetFloatIfPresent(result, "_Cull", (float)CullMode.Off);
                result.SetOverrideTag("RenderType", "Transparent");
            }
            return result;
        }

        /// <summary>
        /// Switches a new SourceGeneric material to the lighting rules Source Filmmaker uses for
        /// VertexLitGeneric: masked phong, 1-150 exponent maps, three-point fresnel ranges, masked rim
        /// light and self-illumination that replaces (not adds to) the lit colour.
        /// </summary>
        private static void ApplySfmAccurateShading(AssetImportContext context, Material material,
            SourceVmtData source, bool hasExponentTexture)
        {
            if (material == null || !material.HasProperty("_SFMShading")) return;
            material.SetFloat("_SFMShading", 1f);
            SetFloatIfPresent(material, "_LightingNeutrality", 0f);
            SetFloatIfPresent(material, "_AmbientLift", 0f);

            string bumpName = FirstValue(source.Get("$bumpmap"), FirstValue(source.Get("$normalmap"), source.Get("$bumpmap2")));
            Texture2D phongMask = string.IsNullOrWhiteSpace(bumpName)
                ? null
                : LoadTexture(context, NormalizeTextureName(bumpName) + "_phongmask");
            SetTextureIfPresent(material, "_PhongMaskTex", phongMask);
            SetFloatIfPresent(material, "_HasPhongMaskTex", phongMask != null ? 1f : 0f);
            SetFloatIfPresent(material, "_BaseMapAlphaPhongMask", IsEnabled(source.Get("$basemapalphaphongmask")) ? 1f : 0f);
            SetFloatIfPresent(material, "_InvertPhongMask", IsEnabled(source.Get("$invertphongmask")) ? 1f : 0f);
            SetFloatIfPresent(material, "_BaseAlphaEnvMapMask", IsEnabled(source.Get("$basealphaenvmapmask")) ? 1f : 0f);

            // skin_dx9_helper: a $phongexponent > 0 wins; otherwise the exponent is 1 + 149 * map.r,
            // and with no exponent texture the map is white, so 150 (a pin-point highlight).
            string exponent = source.Get("$phongexponent");
            float exponentValue = ParseFloat(exponent, 0f);
            bool exponentFromMap = exponentValue <= 0f;
            SetFloatIfPresent(material, "_PhongExponent", exponentFromMap ? 150f : Mathf.Clamp(exponentValue, 1f, 256f));
            SetFloatIfPresent(material, "_PhongExponentFromTexture", exponentFromMap && hasExponentTexture ? 1f : 0f);
            SetFloatIfPresent(material, "_RimMask", hasExponentTexture && IsEnabled(source.Get("$rimmask")) ? 1f : 0f);
            // The albedo tint (exponent map green) and a constant $phongtint are exclusive in Source:
            // the albedo tint is used only when the VMT gives no (or an all-zero) $phongtint.
            string phongTintText = source.Get("$phongtint");
            Color phongTint = ParseColor(phongTintText, Color.black);
            bool noConstantTint = string.IsNullOrWhiteSpace(phongTintText) ||
                (phongTint.r == 0f && phongTint.g == 0f && phongTint.b == 0f);
            SetFloatIfPresent(material, "_PhongAlbedoTint",
                hasExponentTexture && IsEnabled(source.Get("$phongalbedotint")) && noConstantTint ? 1f : 0f);

            // VertexLitGeneric with $phong and a bump map, light warp or base-alpha phong mask is drawn
            // by Source's skin shader, which uses $envmaptint unconverted (linear).
            bool phong = IsEnabled(source.Get("$phong"));
            bool skinPath = phong && (!string.IsNullOrWhiteSpace(bumpName) ||
                !string.IsNullOrWhiteSpace(source.Get("$lightwarptexture")) ||
                IsEnabled(source.Get("$basemapalphaphongmask")));
            SetFloatIfPresent(material, "_SourceSkinPath", skinPath ? 1f : 0f);
            // SFM gives these materials ambient occlusion ($ambientocclusion is 1 there unless the VMT says otherwise).
            SetFloatIfPresent(material, "_SFMStencil", skinPath && ParseFloat(source.Get("$ambientocclusion"), 1f) >= 0.25f ? 128f : 0f);
            if (skinPath)
                SetSourceColor(material, "_EnvMapTint", ParseColor(source.Get("$envmaptint"), Color.white), false);
            else if (phong)
                SetFloatIfPresent(material, "_Phong", 0f); // plain VertexLitGeneric has no phong in Source

            // Translucent / additive: premultiplied blending, so Source's separate ONE/ONE emissive pass
            // is not faded by the base alpha (the shader scales only the lit colour by alpha).
            float mode = material.HasProperty("_Mode") ? material.GetFloat("_Mode") : 0f;
            bool additiveBlend = material.HasProperty("_DstBlend") && Mathf.RoundToInt(material.GetFloat("_DstBlend")) == (int)BlendMode.One;
            bool premultiply = mode > 1.5f && material.HasProperty("_SrcBlend") &&
                Mathf.RoundToInt(material.GetFloat("_SrcBlend")) == (int)BlendMode.SrcAlpha;
            SetFloatIfPresent(material, "_SFMPremultiplied", premultiply ? 1f : 0f);
            if (premultiply)
            {
                SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.One);
                SetFloatIfPresent(material, "_DstBlend", additiveBlend ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha);
            }
            SetVectorIfPresent(material, "_PhongFresnelRanges",
                ParseVector4(source.Get("$phongfresnelranges"), new Vector4(0f, 0.5f, 1f, 0f)));
        }

        private static bool HasSourceParticleMaterialFeatures(SourceVmtData source)
        {
            string[] keys = { "$powerfunction", "$overbrightfactor", "$addself", "$addoverblend",
                "$extractgreenalpha", "$depthblend", "$ramptexture", "$maxsize", "$blendframes",
                "$mod2x", "$ignorez" };
            for (int i = 0; i < keys.Length; i++)
                if (!string.IsNullOrWhiteSpace(source.Get(keys[i]))) return true;
            return false;
        }

        /// <summary>What UnlitGeneric / UnlitTwoTexture / the decal shaders have beyond a plain texture.</summary>
        private static void ConfigureUnlit(AssetImportContext context, Material material, SourceVmtData source, bool twoTexture, bool decal)
        {
            SetFloatIfPresent(material, "_SourceSelfIllum", 1f);
            if (twoTexture)
            {
                Texture2D second = LoadTexture(context, FirstValue(source.Get("$texture2"), source.Get("$basetexture2")));
                SetTextureIfPresent(material, "_Texture2", second);
                SetFloatIfPresent(material, "_HasTexture2", second != null ? 1f : 0f);
            }
            if (IsEnabled(source.Get("$ignorez"))) SetFloatIfPresent(material, "_ZTest", (float)CompareFunction.Always);
            if (!decal) return;
            // DecalModulate and $mod2x: grey leaves what is behind alone, darker darkens, brighter brightens. Plain Modulate multiplies.
            bool twice = IsEnabled(source.Get("$mod2x")) || !string.Equals(source.Shader, "Modulate", StringComparison.OrdinalIgnoreCase);
            SetFloatIfPresent(material, "_DecalBlend", twice ? 2f : 1f);
            SetFloatIfPresent(material, "_Mode", 2f);
            SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.DstColor);
            SetFloatIfPresent(material, "_DstBlend", twice ? (float)BlendMode.SrcColor : (float)BlendMode.Zero);
            SetFloatIfPresent(material, "_ZWrite", 0f);
            SetFloatIfPresent(material, "_SFMFogReceive", 0f); // it only changes what is behind it, which already has fog
            material.renderQueue = (int)RenderQueue.AlphaTest + 40;
            material.SetOverrideTag("RenderType", "Transparent");
        }

        private static readonly string[,] FrameTextures =
        {
            { "_MainTex", "_BaseAnimation" }, { "_BumpMap", "_BumpAnimation" }, { "_DetailTex", "_DetailAnimation" }, { "_DetailNormalMap", "_DetailNormalAnimation" },
            { "_SelfIllumMask", "_SelfIllumAnimation" }, { "_EmissiveBlendTex", "_EmissiveBlendAnimation" }, { "_Texture2", "_Texture2Animation" },
            { "_RefractTintTexture", "_RefractTintAnimation" }, { "_DuDvMap", "_DuDvAnimation" }
        };

        /// <summary>A texture with several frames shows one of them ($frame), not the whole sheet, when nothing plays it.</summary>
        private static void ApplyStillFrames(Material material, SourceVmtData source)
        {
            for (int i = 0; i < FrameTextures.GetLength(0); i++)
            {
                string texture = FrameTextures[i, 0], animation = FrameTextures[i, 1];
                if (!material.HasProperty(texture) || !material.HasProperty(animation) || material.GetTexture(texture) == null) continue;
                if (material.GetVector(animation).x > 1.5f) continue; // plays already
                SourceVmtAtlasMetadata atlas = ReadAtlasMetadata(material.GetTexture(texture));
                if (atlas == null || atlas.frames < 2) continue;
                material.SetVector(animation, new Vector4(atlas.frames, atlas.columns, atlas.rows, 0f));
                SetFloatIfPresent(material, "_FlipbookEnabled", 1f);
                if (texture == "_MainTex") SetFloatIfPresent(material, "_BaseAnimationStartFrame", Mathf.Clamp(Mathf.Floor(ParseFloat(source.Get("$frame"), 0f)), 0f, atlas.frames - 1));
            }
        }

        private static void ApplyAnimatedTextureProxies(AssetImportContext context, Material material, SourceVmtData source)
        {
            if (material == null || source == null) return;
            foreach (SourceVmtProxy proxy in source.Proxies)
            {
                if (!string.Equals(proxy.Name, "AnimatedTexture", StringComparison.OrdinalIgnoreCase)) continue;
                string target = proxy.Get("animatedtexturevar").Trim().TrimStart('$').ToLowerInvariant();
                string textureProperty = null;
                string animationProperty = null;
                switch (target)
                {
                    case "basetexture": textureProperty = "_MainTex"; animationProperty = "_BaseAnimation"; break;
                    case "normalmap":
                    case "bumpmap":
                    case "dudvmap": textureProperty = "_BumpMap"; animationProperty = "_BumpAnimation"; break;
                    case "normalmap2":
                    case "bumpmap2": textureProperty = "_DetailNormalMap"; animationProperty = "_DetailNormalAnimation"; break;
                    case "detail": textureProperty = "_DetailTex"; animationProperty = "_DetailAnimation"; break;
                    case "selfillummask":
                    case "selfillumtexture": textureProperty = "_SelfIllumMask"; animationProperty = "_SelfIllumAnimation"; break;
                    case "emissiveblendtexture": textureProperty = "_EmissiveBlendTex"; animationProperty = "_EmissiveBlendAnimation"; break;
                    case "refracttinttexture": textureProperty = "_RefractTintTexture"; animationProperty = "_RefractTintAnimation"; break;
                }
                // A DuDv map lives in its own slot on the refract/water shader.
                if (material.HasProperty("_DuDvMap") && material.GetTexture("_DuDvMap") != null &&
                    (target == "dudvmap" || (target == "bumpmap" && IsWaterShader(source.Shader))))
                {
                    textureProperty = "_DuDvMap";
                    animationProperty = "_DuDvAnimation";
                }
                if (string.IsNullOrEmpty(textureProperty) || !material.HasProperty(animationProperty)) continue;
                Texture texture = material.GetTexture(textureProperty);
                if (texture == null) continue;

                SourceVmtAtlasMetadata atlas = ReadAtlasMetadata(texture);
                if (atlas == null || atlas.frames < 2)
                {
                    string assetPath = AssetDatabase.GetAssetPath(texture);
                    string sidecar = AtlasSidecarPath(assetPath);
                    if (!string.IsNullOrEmpty(sidecar) && File.Exists(Path.Combine(Application.dataPath, "..", sidecar)))
                        context.DependsOnSourceAsset(sidecar);
                    context.LogImportWarning("AnimatedTexture proxy for $" + target + " needs a multi-frame VTF or a frame-atlas texture. Use SFM Studio > MATERIALS > Animated Texture Atlas for separately exported frames, then reimport this VMT.");
                    continue;
                }

                float fps = Mathf.Max(0f, ParseFloat(proxy.Get("animatedtextureframerate"), 10f));
                // A VTF whose frame count has no tidy grid is resampled over every cell (29 frames -> 30 cells);
                // scale the rate so one loop still takes as long as in SFM.
                if (atlas.sourceFrames > 1 && atlas.sourceFrames != atlas.frames)
                    fps *= atlas.frames / (float)atlas.sourceFrames;
                material.SetVector(animationProperty, new Vector4(atlas.frames, atlas.columns, atlas.rows, fps));
                // Any animated texture (base, normal / DuDv, detail, glow, refract tint) needs playback on.
                if (material.HasProperty("_FlipbookEnabled"))
                    material.SetFloat("_FlipbookEnabled", 1f);
                string atlasAssetPath = AssetDatabase.GetAssetPath(texture);
                string atlasSidecar = AtlasSidecarPath(atlasAssetPath);
                if (!string.IsNullOrEmpty(atlasSidecar) && File.Exists(Path.Combine(Application.dataPath, "..", atlasSidecar)))
                    context.DependsOnSourceAsset(atlasSidecar);
            }
        }

        private static SourceVmtAtlasMetadata ReadAtlasMetadata(Texture texture)
        {
            if (texture == null) return null;
            string texturePath = AssetDatabase.GetAssetPath(texture).Replace('\\', '/');
            string sidecarPath = AtlasSidecarPath(texturePath);
            if (!string.IsNullOrEmpty(sidecarPath))
            {
                string absolutePath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", sidecarPath));
                if (File.Exists(absolutePath))
                {
                    SourceVmtAtlasMetadata sidecarMetadata = ParseAtlasMetadata(File.ReadAllText(absolutePath));
                    if (sidecarMetadata != null) return sidecarMetadata;
                }
            }

            // Only a VTF with several frames carries frame data. Its header says so; loading everything in it is slow.
            if (!HasSeveralFrames(texturePath)) return null;
            UnityEngine.Object[] subAssets = AssetDatabase.LoadAllAssetsAtPath(texturePath);
            for (int i = 0; i < subAssets.Length; i++)
            {
                TextAsset metadataAsset = subAssets[i] as TextAsset;
                if (metadataAsset == null || !string.Equals(metadataAsset.name, "SourceVtfAtlasMetadata", StringComparison.Ordinal)) continue;
                SourceVmtAtlasMetadata metadata = ParseAtlasMetadata(metadataAsset.text);
                if (metadata != null) return metadata;
            }
            return null;
        }

        private static bool HasSeveralFrames(string texturePath)
        {
            if (!texturePath.EndsWith(".vtf", StringComparison.OrdinalIgnoreCase)) return false;
            try
            {
                using (FileStream file = File.OpenRead(Path.GetFullPath(Path.Combine(Application.dataPath, "..", texturePath))))
                {
                    byte[] header = new byte[26];
                    return file.Read(header, 0, 26) == 26 && BitConverter.ToUInt16(header, 24) > 1;
                }
            }
            catch (IOException) { return true; }
        }

        private static SourceVmtAtlasMetadata ParseAtlasMetadata(string json)
        {
            try
            {
                SourceVmtAtlasMetadata metadata = JsonUtility.FromJson<SourceVmtAtlasMetadata>(json);
                if (metadata == null || metadata.frames < 2 || metadata.columns < 1 || metadata.rows < 1 ||
                    metadata.frames > metadata.columns * metadata.rows) return null;
                return metadata;
            }
            catch { return null; }
        }

        private static string AtlasSidecarPath(string textureAssetPath)
        {
            return string.IsNullOrEmpty(textureAssetPath) ? null : textureAssetPath.Replace('\\', '/') + ".atlas.json";
        }

        [Serializable]
        private sealed class SourceVmtAtlasMetadata
        {
            public int frames = 1;
            public int columns = 1;
            public int rows = 1;
            public int sourceFrames = 0;
        }

        // Shaders from other Source branches (Dota 2 "CustomHero" etc.) that SFM's material system does
        // not ship. Ported models often keep them as an extra overlay layer (e.g. an $additive rim/mask
        // pass on top of a VertexLitGeneric base). SFM cannot draw them as normal shading, so rendering
        // them as SourceGeneric washes the real base layer out. They are imported as a layer that draws nothing.
        private static readonly HashSet<string> ShadersMissingInSfm = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CustomHero", "GlobalLitSimple", "SpecialFX"
        };

        /// <summary>
        /// Source Water: $fogcolor / $fogstart / $fogend (inches) fade what is under the surface by how much water the
        /// view crosses; $refracttint / $reflecttint tint the two halves; $forcecheap (or no refraction) is cheap water.
        /// </summary>
        private static void ApplyWaterSettings(AssetImportContext context, SourceVmtData source, Material result, Texture2D normal, Texture2D duDv)
        {
            const float InchesToMeters = 0.01f; // SFM Studio imports at 0.01 Unity units per Source unit (models, maps, sessions)
            SetTextureIfPresent(result, "_BumpMap", normal);
            SetFloatIfPresent(result, "_HasDuDv", normal == null && duDv != null ? 1f : 0f);
            if (duDv != null) SetTextureIfPresent(result, "_DuDvMap", duDv);
            SetSourceColor(result, "_RefractTint", ParseColor(source.Get("$refracttint"), Color.white), true);
            SetSourceColor(result, "_ReflectTint", ParseColor(FirstValue(source.Get("$reflecttint"), source.Get("$envmaptint")), Color.white), true);
            SetFloatIfPresent(result, "_RefractAmount", Mathf.Clamp01(ParseFloat(source.Get("$refractamount"), 0.5f)));
            SetFloatIfPresent(result, "_ReflectAmount", Mathf.Clamp01(ParseFloat(source.Get("$reflectamount"), 0.5f)));
            Color fog = ParseColor(source.Get("$fogcolor"), new Color(0.12f, 0.16f, 0.14f));
            fog.a = 1f;
            SetSourceColor(result, "_FogColor", fog, true);
            float fogStart = ParseFloat(source.Get("$fogstart"), 0f) * InchesToMeters;
            float fogEnd = ParseFloat(source.Get("$fogend"), 160f) * InchesToMeters;
            SetFloatIfPresent(result, "_FogStart", Mathf.Max(0f, fogStart));
            SetFloatIfPresent(result, "_FogEnd", Mathf.Max(fogStart + 0.05f, fogEnd));
            bool expensive = IsEnabled(source.Get("$forceexpensive"));
            bool cheap = !expensive && (IsEnabled(source.Get("$forcecheap")) ||
                (string.IsNullOrWhiteSpace(source.Get("$refracttexture")) && !string.IsNullOrWhiteSpace(source.Get("$basetexture"))));
            SetFloatIfPresent(result, "_Cheap", cheap ? 1f : 0f);
            bool reflects = !string.IsNullOrWhiteSpace(source.Get("$reflecttexture")) || !string.IsNullOrWhiteSpace(source.Get("$envmap"));
            SetFloatIfPresent(result, "_ReflectStrength", reflects ? 1f : 0.35f);
            Cubemap cube = LoadCubemap(context, source.Get("$envmap"));
            SetTextureIfPresent(result, "_EnvCube", cube);
            SetFloatIfPresent(result, "_HasEnvCube", cube != null ? 1f : 0f);
            // Cheap water scrolls $scroll1 / $scroll2 ("[u v scale]"); keep a gentle default motion otherwise.
            Vector4 s1 = ParseVector4(source.Get("$scroll1"), Vector4.zero);
            Vector4 s2 = ParseVector4(source.Get("$scroll2"), Vector4.zero);
            if (s1.x != 0f || s1.y != 0f) SetVectorIfPresent(result, "_BumpScrollVector", new Vector4(s1.x, s1.y, 0f, 0f));
            if (s2.x != 0f || s2.y != 0f) SetVectorIfPresent(result, "_DetailNormalScrollVector", new Vector4(s2.x, s2.y, 0f, 0f));
            if (s2.z > 0f) SetFloatIfPresent(result, "_DetailNormalTiling", Mathf.Clamp(s2.z, 0.1f, 4f));
            result.renderQueue = 2990;
        }

        private static bool IsWaterShader(string shader)
        {
            return string.Equals(shader, "Water", StringComparison.OrdinalIgnoreCase);
        }

        private static bool IsShaderMissingInSfm(string shader)
        {
            return !string.IsNullOrEmpty(shader) && ShadersMissingInSfm.Contains(shader.Trim());
        }

        private static void MakeInvisibleOverlay(Material material)
        {
            // Additive + black output adds nothing even when the SFM glow path rewrites alpha, so every
            // term that can add colour on its own (reflections, phong, rim, self-illum, emission) is off.
            SetColorIfPresent(material, "_Color", new Color(0f, 0f, 0f, 0f));
            SetFloatIfPresent(material, "_BlendTintByBaseAlphaEnabled", 0f);
            SetFloatIfPresent(material, "_EnvMapEnabled", 0f);
            SetColorIfPresent(material, "_EnvMapTint", Color.black);
            SetFloatIfPresent(material, "_Phong", 0f);
            SetFloatIfPresent(material, "_RimLight", 0f);
            SetFloatIfPresent(material, "_SelfIllum", 0f);
            SetFloatIfPresent(material, "_EmissiveBlendEnabled", 0f);
            SetFloatIfPresent(material, "_AmbientLift", 0f);
            // Detail glow modes (5/6) add light after shading; mod2x on a black base adds nothing.
            SetFloatIfPresent(material, "_DetailBlendMode", 0f);
            SetFloatIfPresent(material, "_SFMPremultiplied", 0f);
            SetFloatIfPresent(material, "_Mode", 3f);
            SetFloatIfPresent(material, "_SrcBlend", (float)BlendMode.SrcAlpha);
            SetFloatIfPresent(material, "_DstBlend", (float)BlendMode.One);
            SetFloatIfPresent(material, "_ZWrite", 0f);
            material.renderQueue = (int)RenderQueue.Transparent;
            material.SetOverrideTag("RenderType", "Transparent");
        }

        private static void ConfigureSourceBlend(Material material, SourceVmtData source)
        {
            bool cutout = IsEnabled(source.Get("$alphatest"));
            bool additive = IsEnabled(source.Get("$additive"));
            bool addOverBlend = !cutout && !additive && IsEnabled(source.Get("$addoverblend"));
            bool transparent = !cutout && !additive && !addOverBlend && (IsEnabled(source.Get("$translucent")) ||
                ParseFloat(source.Get("$alpha"), 1f) < 0.999f);
            float mode = cutout ? 1f : additive || addOverBlend ? 3f : transparent ? 2f : 0f;
            SetFloatIfPresent(material, "_Mode", mode);
            SetFloatIfPresent(material, "_Cutoff", Mathf.Clamp01(ParseFloat(source.Get("$alphatestreference"), 0.5f)));
            BlendMode sourceBlend = additive || transparent ? BlendMode.SrcAlpha : BlendMode.One;
            BlendMode destinationBlend = additive ? BlendMode.One : cutout || !transparent && !addOverBlend ? BlendMode.Zero : BlendMode.OneMinusSrcAlpha;
            SetFloatIfPresent(material, "_SrcBlend", (float)sourceBlend);
            SetFloatIfPresent(material, "_DstBlend", (float)destinationBlend);
            SetFloatIfPresent(material, "_ZWrite", cutout || mode == 0f ? 1f : 0f);
            SetFloatIfPresent(material, "_Cull", IsEnabled(source.Get("$nocull")) ? (float)CullMode.Off : (float)CullMode.Back);
            material.renderQueue = cutout ? (int)RenderQueue.AlphaTest : mode >= 2f ? (int)RenderQueue.Transparent : (int)RenderQueue.Geometry;
            material.SetOverrideTag("RenderType", cutout ? "TransparentCutout" : mode >= 2f ? "Transparent" : "Opaque");
        }

        private static void SetTextureIfPresent(Material material, string property, Texture texture)
        {
            if (material.HasProperty(property)) material.SetTexture(property, texture);
        }

        private static void SetColorIfPresent(Material material, string property, Color color)
        {
            if (material.HasProperty(property)) material.SetColor(property, color);
        }

        private static void SetFloatIfPresent(Material material, string property, float value)
        {
            if (material.HasProperty(property)) material.SetFloat(property, value);
        }

        private static void SetVectorIfPresent(Material material, string property, Vector4 value)
        {
            if (material.HasProperty(property)) material.SetVector(property, value);
        }

        private static void ConfigureAlpha(Material material, bool cutout, bool transparent)
        {
            if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
            if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
            if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", transparent ? 0f : 1f);
            if (cutout) material.EnableKeyword("_SOURCE_ALPHATEST");
            else material.DisableKeyword("_SOURCE_ALPHATEST");
            if (material.HasProperty("_Mode"))
            {
                material.SetFloat("_Mode", cutout ? 1f : transparent ? 3f : 0f);
                if (material.HasProperty("_SrcBlend")) material.SetFloat("_SrcBlend", (float)(transparent ? BlendMode.SrcAlpha : BlendMode.One));
                if (material.HasProperty("_DstBlend")) material.SetFloat("_DstBlend", (float)(transparent ? BlendMode.OneMinusSrcAlpha : BlendMode.Zero));
                if (material.HasProperty("_ZWrite")) material.SetFloat("_ZWrite", transparent ? 0f : 1f);
                if (cutout) material.EnableKeyword("_ALPHATEST_ON");
                if (transparent) material.EnableKeyword("_ALPHABLEND_ON");
                if (cutout) { material.DisableKeyword("_ALPHABLEND_ON"); material.DisableKeyword("_ALPHAPREMULTIPLY_ON"); }
                if (transparent) { material.DisableKeyword("_ALPHATEST_ON"); material.DisableKeyword("_ALPHAPREMULTIPLY_ON"); }
                if (!cutout && !transparent) { material.DisableKeyword("_ALPHATEST_ON"); material.DisableKeyword("_ALPHABLEND_ON"); material.DisableKeyword("_ALPHAPREMULTIPLY_ON"); }
            }
            if (cutout) { material.SetOverrideTag("RenderType", "TransparentCutout"); material.renderQueue = 2450; }
            else if (transparent) { material.SetOverrideTag("RenderType", "Transparent"); material.renderQueue = 3000; }
            else { material.SetOverrideTag("RenderType", "Opaque"); material.renderQueue = -1; }
        }

        private static Texture2D[] LoadSkyFaces(AssetImportContext context, string textureName)
        {
            Texture2D[] faces = new Texture2D[6];
            if (string.IsNullOrWhiteSpace(textureName)) return faces;
            string baseName = NormalizeTextureName(textureName);
            string[] suffixes = { "ft", "bk", "lf", "rt", "up", "dn" };
            for (int i = 0; i < suffixes.Length; i++)
                faces[i] = LoadTexture(context, baseName + suffixes[i]);
            return faces;
        }

        private static bool AllPresent(Texture2D[] values)
        {
            for (int i = 0; i < values.Length; i++) if (values[i] == null) return false;
            return true;
        }

        private static readonly Dictionary<string, string> TextureAssetCache =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    private static bool textureAssetCacheBuilt;
    private static int textureAssetCacheAssetCount = -1;

    internal static void InvalidateTextureAssetCache()
    {
        textureAssetCacheBuilt = false;
        textureAssetCacheAssetCount = -1;
        TextureAssetCache.Clear();
    }

    /// <summary>
    /// Loads the cubemap a VMT's $envmap names. The model importer writes it beside the other
    /// textures as "&lt;name&gt;_cube.exr" (HDR) or "_cube.png". A trailing ".hdr" is dropped, the way
    /// Source falls back from "x.hdr.vtf" to "x.vtf". Returns null for env_cubemap (scene probe).
    /// </summary>
    private static Cubemap LoadCubemap(AssetImportContext context, string sourceName)
    {
        string name = SourceEnvCubeName(sourceName);
        if (name == null) return null;
        string path = FindVtfPath(context.assetPath, name + "_cube");
        if (string.IsNullOrEmpty(path)) return null;
        context.DependsOnSourceAsset(path);
        return AssetDatabase.LoadAssetAtPath<Cubemap>(path);
    }

    /// <summary>The texture name of a named $envmap with any ".hdr" dropped, or null for env_cubemap / engine cubemaps.</summary>
    internal static string SourceEnvCubeName(string sourceName)
    {
        if (string.IsNullOrWhiteSpace(sourceName)) return null;
        string name = NormalizeTextureName(sourceName);
        if (string.IsNullOrEmpty(name)) return null;
        // "env_cubemap" is whatever cubemap the renderer binds. SFM's model view binds
        // editor/cubemap(.hdr) (CMDLPanel), which is what SFM previews and renders of a model
        // without a map show; optionally Unity's reflection probe is used instead.
        if (name.Equals("env_cubemap", StringComparison.OrdinalIgnoreCase))
            return SourceSfmImportOptions.SfmCubemapForEnvCubemap ? "editor/cubemap" : null;
        if (name.StartsWith("engine/", StringComparison.OrdinalIgnoreCase))
            return null;
        if (name.EndsWith(".hdr", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
        return string.IsNullOrEmpty(name) ? null : name;
    }

    // How a VMT colour reaches the shader. In Linear colour space Unity gamma-converts a plain Color
    // property but passes an [HDR] Color property unchanged, so the stored value depends on the
    // property. SetSourceColor stores whatever makes the shader see exactly Source's constant.

    /// <summary>
    /// Stores a VMT colour so the shader receives the value Source would. gammaConverted = true for
    /// $color, $color2, $envmaptint (non-skin), $refracttint: Source's SetPixelShaderConstantGammaToLinear
    /// (pow-2.2 table for values up to 1, 1.0 from 0.95, values above 1 unchanged, negatives 0).
    /// false for constants Source passes raw (linear): $phongtint, $emissiveblendtint, $selfillumtint,
    /// $envmaptint on the skin (phong) shader.
    /// </summary>
    private static void SetSourceColor(Material material, string property, Color sourceValue, bool gammaConverted)
    {
        if (material == null || !material.HasProperty(property)) return;
        if (PlayerSettings.colorSpace != ColorSpace.Linear)
        {
            material.SetColor(property, sourceValue);
            return;
        }
        Color linear = new Color(SourceLinearChannel(sourceValue.r, gammaConverted), SourceLinearChannel(sourceValue.g, gammaConverted),
            SourceLinearChannel(sourceValue.b, gammaConverted), sourceValue.a);
        bool hdr = false;
        Shader shader = material.shader;
        int index = shader != null ? shader.FindPropertyIndex(property) : -1;
        if (index >= 0) hdr = (shader.GetPropertyFlags(index) & ShaderPropertyFlags.HDR) != 0;
        material.SetColor(property, hdr ? linear : new Color(Mathf.LinearToGammaSpace(linear.r),
            Mathf.LinearToGammaSpace(linear.g), Mathf.LinearToGammaSpace(linear.b), linear.a));
    }

    private static float SourceLinearChannel(float v, bool gammaConverted)
    {
        if (v <= 0f) return 0f;
        if (!gammaConverted || v > 1f) return v;
        // mathlib GammaToLinear: a pow(x, 2.2) table over 8-bit steps, 1.0 from 0.95 up
        return v >= 0.95f ? 1f : Mathf.Pow(Mathf.Round(v * 255f) / 255f, 2.2f);
    }

    /// <summary>True when the texture asset is imported without sRGB (linear data).</summary>
    private static bool IsLinearTextureAsset(Texture texture)
    {
        if (texture == null) return false;
        TextureImporter importer = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(texture)) as TextureImporter;
        return importer != null && !importer.sRGBTexture;
    }

    private static Texture2D LoadTexture(AssetImportContext context, string sourceName)
    {
        if (string.IsNullOrWhiteSpace(sourceName)) return null;
        string textureAssetPath = FindVtfPath(context.assetPath, sourceName);
        if (string.IsNullOrEmpty(textureAssetPath)) return null;
        // DependsOnArtifact (not just the source file): Unity imports the texture BEFORE this VMT, so a texture
        // copied in the same batch is loadable here instead of coming back null (a white material).
        context.DependsOnArtifact(textureAssetPath);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(textureAssetPath);
    }

    private static string FindVtfPath(string vmtAssetPath, string sourceName)
    {
        string relative = NormalizeTextureName(sourceName);
        if (string.IsNullOrEmpty(relative)) return null;

        // Prefer Unity-readable exports (including packed animation atlases) when the Source VTF is also present.
        string[] extensions = { ".png", ".tga", ".dds", ".jpg", ".jpeg", ".psd", ".exr", ".tif", ".tiff", ".bmp", ".vtf" };
        List<string> candidates = new List<string>();
        string vmtDirectory = Path.GetDirectoryName(vmtAssetPath).Replace('\\', '/');
        string normalizedVmtPath = vmtAssetPath.Replace('\\', '/');
        int materialsIndex = normalizedVmtPath.IndexOf("/materials/", StringComparison.OrdinalIgnoreCase);

        for (int e = 0; e < extensions.Length; e++)
        {
            string ext = extensions[e];
            candidates.Add(vmtDirectory + "/" + relative + ext);
            if (materialsIndex >= 0)
                candidates.Add(normalizedVmtPath.Substring(0, materialsIndex + 11) + relative + ext);
        }

        string ancestor = vmtDirectory;
        int guard = 0;
        while (!string.IsNullOrEmpty(ancestor) && ancestor.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) && guard++ < 16)
        {
            for (int e = 0; e < extensions.Length; e++)
            {
                string ext = extensions[e];
                candidates.Add(ancestor + "/materials/" + relative + ext);
                candidates.Add(ancestor + "/" + relative + ext);
            }
            string parent = Path.GetDirectoryName(ancestor);
            if (string.IsNullOrEmpty(parent)) break;
            ancestor = parent.Replace('\\', '/');
            if (ancestor.Equals("Assets", StringComparison.OrdinalIgnoreCase)) break;
        }

        for (int e = 0; e < extensions.Length; e++)
        {
            string ext = extensions[e];
            candidates.Add("Assets/Materials/" + relative + ext);
            candidates.Add("Assets/materials/" + relative + ext);
            candidates.Add("Assets/" + relative + ext);
        }

        string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        for (int i = 0; i < candidates.Count; i++)
        {
            string candidate = candidates[i].Replace('\\', '/');
            string absolute = Path.Combine(projectRoot, candidate.Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(absolute)) return SourceMaterialImportUtility.OnDiskAssetPath(candidate) ?? candidate;
            string resolved = ResolveCaseInsensitivePath(absolute);
            if (!string.IsNullOrEmpty(resolved))
                return resolved.Substring(projectRoot.Length + 1).Replace('\\', '/');
        }

        // Source content is often mounted in a different folder than the VMT. Use a refreshed
        // AssetDatabase filename index as a fallback so eye textures resolve even when their
        // paths are not siblings or the current material folder.
        BuildTextureAssetCache();
        string key = relative.TrimStart('/').ToLowerInvariant();
        string found;
        if (TextureAssetCache.TryGetValue(key, out found)) return found;

        string fileName = Path.GetFileName(relative).ToLowerInvariant();
        if (TextureAssetCache.TryGetValue("#" + fileName, out found)) return found;
        return null;
    }

    private static void BuildTextureAssetCache()
    {
        string[] paths = AssetDatabase.GetAllAssetPaths();
        if (textureAssetCacheBuilt && paths.Length == textureAssetCacheAssetCount) return;
        TextureAssetCache.Clear();
        textureAssetCacheBuilt = true;
        textureAssetCacheAssetCount = paths.Length;
        // Prefer converted PNG/TGA assets so an explicitly generated animation atlas wins
        // when the original VTF is also present. Fall back to the VTF scripted importer last.
        for (int pass = 0; pass < 2; pass++)
        for (int i = 0; i < paths.Length; i++)
        {
            string path = paths[i].Replace('\\', '/');
            if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase)) continue;
            string extension = Path.GetExtension(path);
            bool isVtf = string.Equals(extension, ".vtf", StringComparison.OrdinalIgnoreCase);
            if (isVtf != (pass == 1)) continue;
            if (!string.Equals(extension, ".png", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".tga", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".dds", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".jpg", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(extension, ".jpeg", StringComparison.OrdinalIgnoreCase) && !isVtf) continue;

            string noExt = path.Substring(0, path.Length - extension.Length).TrimStart('/').ToLowerInvariant();
            string fileName = Path.GetFileNameWithoutExtension(path).ToLowerInvariant();
            if (!TextureAssetCache.ContainsKey(noExt)) TextureAssetCache.Add(noExt, path);

            int materialsIndex = noExt.IndexOf("/materials/", StringComparison.OrdinalIgnoreCase);
            if (materialsIndex >= 0)
            {
                string sourceRelative = noExt.Substring(materialsIndex + 11).TrimStart('/');
                if (!TextureAssetCache.ContainsKey(sourceRelative))
                    TextureAssetCache.Add(sourceRelative, path);
            }

            string fileKey = "#" + fileName;
            if (!TextureAssetCache.ContainsKey(fileKey)) TextureAssetCache.Add(fileKey, path);
        }
    }

    private static string NormalizeTextureName(string value)
    {
        string result = value.Trim().Trim('"').Replace('\\', '/');
        while (result.StartsWith("/", StringComparison.Ordinal)) result = result.Substring(1);
        if (result.StartsWith("materials/", StringComparison.OrdinalIgnoreCase)) result = result.Substring(10);
        result = SourceMaterialImportUtility.StripTextureExtension(result);
        string normalized = result;
        while (normalized.Contains("//")) normalized = normalized.Replace("//", "/");
        return normalized.TrimStart('/');
    }

        private static Vector2 DetailScale(SourceVmtData source)
        {
            string text = source.Get("$detailscale");
            if (string.IsNullOrWhiteSpace(text)) return new Vector2(4f, 4f); // Source's default
            Vector4 pair = ParseVector2(text, Vector2.zero);
            if (pair.x != 0f && pair.y != 0f) return new Vector2(pair.x, pair.y);
            float one = ParseFloat(text.Trim().Trim('[', ']', ' '), 4f);
            if (one == 0f) one = 1f;
            return new Vector2(one, one);
        }

        private static void ApplyTextureTransform(Material material, string property, SourceVmtData source, params string[] names)
        {
            ApplyTextureTransform(material, property, source, Vector2.zero, names);
        }

        /// <summary>
        /// Source texture transform -> Unity tiling, offset and rotation. Source counts V from the top, Unity from the bottom,
        /// so movement and rotation turn the other way. tiling: $detailscale, which the shader applies after the transform.
        /// </summary>
        private static void ApplyTextureTransform(Material material, string property, SourceVmtData source, Vector2 tiling, params string[] names)
        {
            if (material == null || !material.HasProperty(property)) return;
            SourceVmtTransform transform = SourceVmtTransform.Identity;
            bool found = false;
            for (int i = 0; i < names.Length && !found; i++)
            {
                found = source.Transforms.TryGetValue(names[i], out transform);
                if (found || string.IsNullOrWhiteSpace(source.Get(names[i]))) continue;
                transform = SourceVmtTransform.Parse(source.Get(names[i]));
                found = true;
            }
            bool tiled = tiling.x != 0f && tiling.y != 0f;
            if (!found && !tiled) return;
            if (!found) transform = SourceVmtTransform.Identity;
            if (tiled) transform = transform.Tiled(tiling.x, tiling.y);

            Vector3 u, v;
            transform.ToUnity(out u, out v);
            if (tiled) { u /= tiling.x; v /= tiling.x; } // the shader multiplies by _DetailScale again
            // u, v = rotate(uv * scale + offset - 0.5) + 0.5
            float degrees = 0f;
            Vector2 scale = new Vector2(u.x, v.y), offset = new Vector2(u.z, v.z);
            if (Mathf.Abs(u.y) > 1e-5f || Mathf.Abs(v.x) > 1e-5f)
            {
                float angle = Mathf.Atan2(v.x, u.x), s = Mathf.Sin(angle), c = Mathf.Cos(angle);
                scale = new Vector2(new Vector2(u.x, v.x).magnitude, -s * u.y + c * v.y);
                Vector2 moved = new Vector2(u.z - 0.5f, v.z - 0.5f);
                offset = new Vector2(c * moved.x + s * moved.y + 0.5f, -s * moved.x + c * moved.y + 0.5f);
                degrees = angle * Mathf.Rad2Deg;
            }
            material.SetTextureScale(property, scale);
            material.SetTextureOffset(property, offset);
            string rotationProperty = property == "_MainTex" || property == "_RefractTintTexture" ? "_SourceTextureRotation" : property + "Rotation";
            if (Mathf.Abs(degrees) > 0.01f && material.HasProperty(rotationProperty)) material.SetFloat(rotationProperty, degrees);
        }

        private static void ConfigureTextureWrap(Material material, string property, SourceVmtData source)
        {
            if (material == null || source == null || !material.HasProperty(property))
                return;

            Texture texture = material.GetTexture(property);
            if (texture == null) return;

            bool clampU = IsEnabled(source.Get("$clampu")) || IsEnabled(source.Get("$clamps"));
            bool clampV = IsEnabled(source.Get("$clampv")) || IsEnabled(source.Get("$clampt"));
            if (clampU || clampV)
                texture.wrapMode = TextureWrapMode.Clamp;
        }

        private static Vector4 ParseVector4(string text, Vector4 fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            string value = text.Trim().Trim('[', ']', '(', ')');
            string[] parts = value.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return fallback;

            float x = ParseFloat(parts[0], fallback.x);
            float y = ParseFloat(parts[1], fallback.y);
            float z = ParseFloat(parts[2], fallback.z);
            float w = parts.Length > 3 ? ParseFloat(parts[3], fallback.w) : fallback.w;
            return new Vector4(x, y, z, w);
        }

        private static Vector4 ParseVector2(string text, Vector2 fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return new Vector4(fallback.x, fallback.y, 0f, 0f);
            string value = text.Trim().Trim('[', ']', '(', ')');
            string[] parts = value.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) return new Vector4(fallback.x, fallback.y, 0f, 0f);
            return new Vector4(ParseFloat(parts[0], fallback.x), ParseFloat(parts[1], fallback.y), 0f, 0f);
        }

        private static string ResolveCaseInsensitivePath(string path)
        {
            if (string.IsNullOrEmpty(path)) return null;
            string full = Path.GetFullPath(path);
            if (File.Exists(full)) return full;
            // Windows ignores case by itself. Listing every folder for every guess made one material take a second.
            if (Path.DirectorySeparatorChar == '\\') return null;

            string root = Path.GetPathRoot(full);
            if (string.IsNullOrEmpty(root)) return null;

            string remainder = full.Substring(root.Length).TrimStart(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            string current = root;
            string[] parts = remainder.Split(new[] { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar },
                StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < parts.Length; i++)
            {
                if (!Directory.Exists(current)) return null;
                string exact = Path.Combine(current, parts[i]);
                if (File.Exists(exact) || Directory.Exists(exact))
                {
                    current = exact;
                    continue;
                }

                string[] entries;
                try { entries = Directory.GetFileSystemEntries(current); }
                catch { return null; }

                string match = null;
                for (int j = 0; j < entries.Length; j++)
                {
                    if (string.Equals(Path.GetFileName(entries[j]), parts[i], StringComparison.OrdinalIgnoreCase))
                    {
                        match = entries[j];
                        break;
                    }
                }

                if (match == null) return null;
                current = match;
            }

            return File.Exists(current) ? current : null;
        }

        private static string FirstValue(string first, string second) { return string.IsNullOrEmpty(first) ? second : first; }
        private static bool IsEnabled(string value) { return value == "1" || string.Equals(value, "true", StringComparison.OrdinalIgnoreCase); }

        private static float ParseFloat(string text, float fallback)
        {
            float result;
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out result) ? result : fallback;
        }

        private static Color ParseColor(string text, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            // Source: "[r g b]" is floats and may exceed 1 (HDR, e.g. "[2.0 2.6 9.0]");
            // "{r g b}" is 0-255 bytes. Only braces get divided by 255.
            string trimmed = text.Trim();
            bool bytes = trimmed.StartsWith("{");
            string value = trimmed.Trim('[', ']', '(', ')', '{', '}');
            string[] parts = value.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 1)
            {
                float s;
                if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out s)) return fallback;
                if (bytes) s /= 255f;
                return new Color(s, s, s, 1f);
            }
            if (parts.Length < 3) return fallback;
            float r, g, b;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out g) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out b)) return fallback;
            float a = parts.Length > 3 ? ParseFloat(parts[3], bytes ? 255f : 1f) : (bytes ? 255f : 1f);
            if (bytes) { r /= 255f; g /= 255f; b /= 255f; a /= 255f; }
            return new Color(r, g, b, a);
        }

        private static Color ParseHdrColor(string text, Color fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            string value = text.Trim().Trim('[', ']', '(', ')');
            string[] parts = value.Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 3) return fallback;
            float r, g, b;
            if (!float.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out r) ||
                !float.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out g) ||
                !float.TryParse(parts[2], NumberStyles.Float, CultureInfo.InvariantCulture, out b)) return fallback;
            float a = parts.Length > 3 ? ParseFloat(parts[3], 1f) : 1f;
            return new Color(r, g, b, a);
        }
    }

    /// <summary>Creates a normal editable .mat beside each imported VMT after Unity finishes its import pass.</summary>
    internal sealed class SourceVmtEditableMaterialPostprocessor : AssetPostprocessor
    {
        private static readonly HashSet<string> PendingVmtPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool callbackQueued;

        private static void OnPostprocessAllAssets(string[] importedAssets, string[] deletedAssets,
            string[] movedAssets, string[] movedFromAssetPaths)
        {
            if (importedAssets.Length > 0 || deletedAssets.Length > 0 || movedAssets.Length > 0 || movedFromAssetPaths.Length > 0)
                SourceVmtImporter.InvalidateTextureAssetCache();

            bool foundVmt = false;
            for (int i = 0; i < importedAssets.Length; i++)
            {
                string path = importedAssets[i].Replace('\\', '/');
                if (!path.StartsWith("Assets/", StringComparison.OrdinalIgnoreCase) ||
                    !path.EndsWith(".vmt", StringComparison.OrdinalIgnoreCase)) continue;
                PendingVmtPaths.Add(path);
                foundVmt = true;
            }

            if (foundVmt && !callbackQueued)
            {
                callbackQueued = true;
                EditorApplication.delayCall += CreateEditableMaterials;
            }
        }

        private static void CreateEditableMaterials()
        {
            callbackQueued = false;
            string[] paths = new string[PendingVmtPaths.Count];
            PendingVmtPaths.CopyTo(paths);
            PendingVmtPaths.Clear();
            for (int i = 0; i < paths.Length; i++)
                SourceMaterialImportUtility.EnsureEditableMaterialAsset(paths[i]);
            if (paths.Length > 0)
                AssetDatabase.SaveAssets();
        }
    }

    internal sealed class SourceVmtData
    {
        public string Shader;
        public readonly List<SourceVmtProxy> Proxies = new List<SourceVmtProxy>();
        /// <summary>Texture transforms worked out by proxies (they win over the VMT's own text).</summary>
        public readonly Dictionary<string, SourceVmtTransform> Transforms = new Dictionary<string, SourceVmtTransform>(StringComparer.OrdinalIgnoreCase);

        private readonly Dictionary<string, string> values =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> nestedValues =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, string> allValues =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public IEnumerable<KeyValuePair<string, string>> AllValues { get { return allValues; } }

        public string Get(string key)
        {
            string value;
            if (values.TryGetValue(key, out value))
                return value;
            return nestedValues.TryGetValue(key, out value) ? value : null;
        }

        /// <summary>Sets a top-level value (used to apply static material proxies at import).</summary>
        public void Set(string key, string value)
        {
            values[key] = value;
            allValues[key] = value;
        }

        public string GetAll(string key)
        {
            string value;
            return allValues.TryGetValue(key, out value) ? value : null;
        }

        public void CopyFrom(SourceVmtData other)
        {
            if (other == null) return;
            Shader = other.Shader;
            Transforms.Clear();
            foreach (KeyValuePair<string, SourceVmtTransform> pair in other.Transforms) Transforms[pair.Key] = pair.Value;
            values.Clear();
            nestedValues.Clear();
            allValues.Clear();
            Proxies.Clear();
            foreach (KeyValuePair<string, string> pair in other.values) values[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, string> pair in other.nestedValues) nestedValues[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, string> pair in other.allValues) allValues[pair.Key] = pair.Value;
            Proxies.AddRange(other.Proxies);
        }

        public void MergeFrom(SourceVmtData overlay)
        {
            if (overlay == null) return;
            if (!string.IsNullOrWhiteSpace(overlay.Shader) &&
                !string.Equals(overlay.Shader, "patch", StringComparison.OrdinalIgnoreCase))
                Shader = overlay.Shader;

            foreach (KeyValuePair<string, string> pair in overlay.values) values[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, string> pair in overlay.nestedValues) nestedValues[pair.Key] = pair.Value;
            foreach (KeyValuePair<string, string> pair in overlay.allValues) allValues[pair.Key] = pair.Value;
            // A patch replaces the parent's proxies of the same kind, but keeps all of its own (two scrolls are two scrolls).
            Proxies.RemoveAll(old => overlay.Proxies.Exists(added => string.Equals(old.Name, added.Name, StringComparison.OrdinalIgnoreCase)));
            Proxies.AddRange(overlay.Proxies);
        }

        public static SourceVmtData Parse(string text)
        {
            List<string> tokens = Tokenize(text);
            if (tokens.Count < 2)
                throw new InvalidDataException("The VMT file is empty or malformed.");

            int shaderIndex = 0;
            while (shaderIndex < tokens.Count && (tokens[shaderIndex] == "{" || tokens[shaderIndex] == "}"))
                shaderIndex++;
            if (shaderIndex >= tokens.Count)
                throw new InvalidDataException("The VMT shader name is missing.");

            SourceVmtData result = new SourceVmtData { Shader = tokens[shaderIndex] };

            // Walk the file as KeyValues: key, then either a value or a { block }. Values inside the
            // Proxies block are proxy settings (e.g. animatedTextureVar "$basetexture"), not material
            // parameters, so they are skipped here and read by ParseProxies instead.
            int depth = 0;
            bool sawOpening = false;
            int proxiesDepth = -1;
            // Shader fallback blocks ("VertexLitGeneric_hdr_dx9", "..._dx9", "..._dx8", ...): the material
            // system merges exactly one of them OVER the top-level keys. SFM runs DX9 with HDR, so it takes
            // "<shader>_hdr_dx9" if present, else "<shader>_dx9"; every other fallback block is never read.
            // (Combine metal: the _dx9 block's $envmaptint [.09 .1 .12] replaces the top-level [.56 .56 .75].)
            string shaderPrefix = result.Shader.ToLowerInvariant() + "_";
            var fallbackValues = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);
            var blockStack = new Stack<string>();
            string pendingBlock = null;
            string skippedFallbackBlock = null; // the outermost fallback block that is being ignored/collected
            int fallbackDepth = -1;
            for (int i = shaderIndex + 1; i < tokens.Count; i++)
            {
                string token = tokens[i];
                if (token == "{")
                {
                    depth++;
                    sawOpening = true;
                    string blockName = pendingBlock ?? string.Empty;
                    pendingBlock = null;
                    blockStack.Push(blockName);
                    if (fallbackDepth < 0 && blockName.StartsWith(shaderPrefix, StringComparison.OrdinalIgnoreCase))
                    {
                        fallbackDepth = depth;
                        skippedFallbackBlock = blockName;
                    }
                    continue;
                }
                if (token == "}")
                {
                    if (proxiesDepth >= 0 && depth <= proxiesDepth) proxiesDepth = -1;
                    if (fallbackDepth >= 0 && depth <= fallbackDepth) { fallbackDepth = -1; skippedFallbackBlock = null; }
                    if (blockStack.Count > 0) blockStack.Pop();
                    depth = Math.Max(0, depth - 1);
                    continue;
                }
                if (i + 1 >= tokens.Count)
                    break;

                string value = tokens[i + 1];
                if (value == "{")
                {
                    // a block name ("Proxies", ">=DX90", "Eyes_dx8", ...); its "{" is handled next
                    pendingBlock = token;
                    if (proxiesDepth < 0 && string.Equals(token, "proxies", StringComparison.OrdinalIgnoreCase))
                        proxiesDepth = depth + 1;
                    continue;
                }
                if (value == "}")
                    continue;
                i++; // the value belongs to this key
                if (proxiesDepth >= 0)
                    continue;

                if (!token.StartsWith("$", StringComparison.Ordinal) &&
                    !string.Equals(token, "include", StringComparison.OrdinalIgnoreCase))
                    continue;

                if (fallbackDepth >= 0)
                {
                    Dictionary<string, string> block;
                    if (!fallbackValues.TryGetValue(skippedFallbackBlock, out block))
                        fallbackValues[skippedFallbackBlock] = block = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    block[token] = value;
                    continue;
                }

                result.allValues[token] = value;

                if (sawOpening && depth <= 1)
                    result.values[token] = value;
                else
                    result.nestedValues[token] = value;
            }

            Dictionary<string, string> chosenFallback;
            if (fallbackValues.TryGetValue(shaderPrefix + "hdr_dx9", out chosenFallback) ||
                fallbackValues.TryGetValue(shaderPrefix + "dx9", out chosenFallback))
            {
                foreach (KeyValuePair<string, string> pair in chosenFallback)
                {
                    result.values[pair.Key] = pair.Value;
                    result.allValues[pair.Key] = pair.Value;
                }
            }

            ParseProxies(tokens, result.Proxies);

            // Some patch VMTs use a bare "include" key.
            string includeValue = result.Get("$include");
            if (string.IsNullOrEmpty(includeValue))
                includeValue = result.Get("include");
            if (!string.IsNullOrEmpty(includeValue))
            {
                result.allValues["$include"] = includeValue;
                result.values["$include"] = includeValue;
            }

            return result;
        }

        private static void ParseProxies(List<string> tokens, List<SourceVmtProxy> proxies)
        {
            for (int i = 0; i + 1 < tokens.Count; i++)
            {
                if (!string.Equals(tokens[i], "proxies", StringComparison.OrdinalIgnoreCase) || tokens[i + 1] != "{")
                    continue;

                i += 2;
                while (i < tokens.Count && tokens[i] != "}")
                {
                    string proxyName = tokens[i++];
                    if (i >= tokens.Count || tokens[i] != "{") continue;
                    i++;
                    int depth = 1;
                    SourceVmtProxy proxy = new SourceVmtProxy(proxyName);
                    while (i < tokens.Count && depth > 0)
                    {
                        string key = tokens[i++];
                        if (key == "{") { depth++; continue; }
                        if (key == "}") { depth--; continue; }
                        if (i >= tokens.Count) break;
                        if (tokens[i] == "{") { depth++; i++; continue; }
                        string value = tokens[i++];
                        if (depth == 1) proxy.Values[key] = value;
                    }
                    proxies.Add(proxy);
                }
                return;
            }
        }

        private static List<string> Tokenize(string text)
        {
            List<string> result = new List<string>();
            for (int i = 0; i < text.Length;)
            {
                char c = text[i];
                if (char.IsWhiteSpace(c)) { i++; continue; }
                if (c == '/' && i + 1 < text.Length && text[i + 1] == '/')
                {
                    i += 2;
                    while (i < text.Length && text[i] != '\n') i++;
                    continue;
                }
                if (c == '/' && i + 1 < text.Length && text[i + 1] == '*')
                {
                    i += 2;
                    while (i + 1 < text.Length && !(text[i] == '*' && text[i + 1] == '/')) i++;
                    i = Math.Min(text.Length, i + 2);
                    continue;
                }
                if (c == '{' || c == '}') { result.Add(c.ToString()); i++; continue; }
                if (c == '"')
                {
                    i++;
                    System.Text.StringBuilder quoted = new System.Text.StringBuilder();
                    while (i < text.Length)
                    {
                        if (text[i] == '\\' && i + 1 < text.Length &&
                            (text[i + 1] == '"' || text[i + 1] == '\\'))
                        {
                            quoted.Append(text[i + 1]);
                            i += 2;
                            continue;
                        }
                        if (text[i] == '"') { i++; break; }
                        quoted.Append(text[i++]);
                    }
                    result.Add(quoted.ToString());
                    continue;
                }
                int start = i;
                while (i < text.Length && !char.IsWhiteSpace(text[i]) && text[i] != '{' && text[i] != '}') i++;
                result.Add(text.Substring(start, i - start));
            }
            return result;
        }
    }

    internal sealed class SourceVmtProxy
    {
        public readonly string Name;
        public readonly Dictionary<string, string> Values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        public SourceVmtProxy(string name) { Name = name ?? string.Empty; }
        public string Get(string key)
        {
            string value;
            return Values.TryGetValue(key, out value) ? value : string.Empty;
        }
    }
}
