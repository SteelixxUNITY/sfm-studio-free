// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>
    /// Live lighting of an imported Source map, in one place: the sun, the scene ambient, the map's baked ambient
    /// for props and characters, lightmap brightness and tint, the map's lights, the sky, SFM fog and SFM AO.
    /// Its inspector applies every change straight away, so the scene and game views update while you drag.
    /// Sits on the map root (next to <see cref="SourceBspAmbientLighting"/>), so it survives into play mode.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("SFM Studio/Source Map Lighting")]
    public sealed class SourceBspLightingController : MonoBehaviour
    {
        public const string FogQuadName = "SFM Fog";
        public const string AoQuadName = "SFM AO";
        public const string Sky3DName = "3D Skybox";

        // ---- sun (light_environment)
        public bool sunEnabled = true;
        [Tooltip("Colour of the sun light (as you see it).")]
        public Color sunColor = Color.white;
        [Range(0f, 8f)] public float sunIntensity = 1f;
        [Tooltip("Height of the sun above the horizon: 90 = straight down (noon), 0 = at the horizon.")]
        [Range(-10f, 90f)] public float sunPitch = 50f;
        [Tooltip("Compass direction the sun shines towards.")]
        [Range(-180f, 180f)] public float sunYaw = -30f;
        public LightShadows sunShadows = LightShadows.Soft;
        [Range(0f, 1f)] public float sunShadowStrength = 1f;

        // ---- scene ambient (anything without a map ambient receiver)
        public bool driveSceneAmbient = true;
        [Tooltip("Flat scene ambient (Lighting window) for objects that are not lit by the map's ambient cubes.")]
        public Color ambientColor = new Color(0.2f, 0.2f, 0.22f, 1f);
        [Range(0f, 4f)] public float ambientIntensity = 1f;

        // ---- map ambient (VRAD ambient cubes, for props and characters)
        [Range(0f, 4f)] public float mapAmbientIntensity = 1f;
        public bool ambientBoost = true;
        [Range(0f, 1f)] public float ambientMin = 0.3f;
        [Range(1f, 10f)] public float ambientFactor = 5f;
        [ColorUsage(false, true)] public Color ambientFloor = new Color(0.03f, 0.04f, 0.06f, 1f);

        // ---- world (lightmapped brushes, terrain and static props' baked light)
        [Tooltip("Multiplies the map's baked lightmaps (1 = as baked by VRAD).")]
        [Range(0f, 4f)] public float lightmapBrightness = 1f;
        [Tooltip("Colours the map's baked light (white = as baked).")]
        public Color worldTint = Color.white;

        // ---- map lights (light / light_spot, for characters and props)
        public bool mapLightsEnabled = true;
        [Range(0f, 4f)] public float mapLightIntensity = 1f;
        [Range(0.1f, 4f)] public float mapLightRange = 1f;

        // ---- sky
        public Material skyMaterial;
        public Color skyTint = Color.white;
        [Range(0f, 8f)] public float skyExposure = 1f;
        [Range(0f, 360f)] public float skyRotation;
        public bool show3DSkybox = true;

        // ---- fog (SFM Fog quad, env_fog_controller)
        public bool fogEnabled;
        public Color fogColor = Color.gray;
        [Tooltip("In the map's own units (scaled with the map).")]
        public float fogStart;
        [Tooltip("In the map's own units (scaled with the map).")]
        public float fogEnd = 40f;
        [Range(0f, 1f)] public float fogMaxDensity = 1f;
        [Range(0f, 3f)] public float fogSunGlow = 0.15f;

        // ---- AO (SFM AO quad)
        public bool aoEnabled = true;
        [Range(0f, 4f)] public float aoIntensity = 1.1f;
        [Range(0.05f, 3f)] public float aoRadius = 0.6f;
        [Range(0f, 1f)] public float aoSmoothness = 1f;
        public Color aoTint = new Color(0.03f, 0.028f, 0.03f, 1f);
        public float aoFadeStart = 25f;
        public float aoFadeEnd = 90f;

        [Serializable]
        private struct LightBase
        {
            public Light light;
            public float intensity;
            public float range;
        }

        [SerializeField, HideInInspector] private List<LightBase> lightBases = new List<LightBase>();
        [SerializeField, HideInInspector] private bool initialized;

        public bool IsInitialized { get { return initialized; } }

        private static readonly int WorldGradeId = Shader.PropertyToID("_SourceBspWorldGrade");

        // 1: scene ambient / dark-room floor no longer use light_environment's sky blue as is (blue props).
        [SerializeField, HideInInspector] private int ambientVersion;

        private void OnEnable()
        {
            UpgradeAmbient();
            ApplyWorldGrade();
        }

        /// <summary>
        /// Maps imported before the ambient fix carry the sky-blue scene ambient and floor. Swap them for the new
        /// values, but only where they still equal what the importer wrote (hand-picked colours are kept).
        /// </summary>
        private void UpgradeAmbient()
        {
            if (ambientVersion >= 1) return;
            ambientVersion = 1;
            SourceBspMapInfo info = GetComponentInChildren<SourceBspMapInfo>(true);
            if (info == null || !initialized) return;
            bool changed = false;
            if (Near(ambientColor, info.ambientColor.gamma)) { ambientColor = SourceBspAmbientLighting.SceneAmbientFromSky(info.ambientColor); changed = true; }
            if (Near(ambientFloor, info.ambientColor * 0.25f)) { ambientFloor = SourceBspAmbientLighting.FloorFromSky(info.ambientColor); changed = true; }
            SourceBspAmbientLighting ambient = GetComponent<SourceBspAmbientLighting>();
            if (ambient != null && Near(ambient.ambientFloor, info.ambientColor * 0.25f)) ambient.ambientFloor = ambientFloor;
            if (changed && isActiveAndEnabled) Apply();
        }

        private static bool Near(Color a, Color b)
        {
            return Mathf.Abs(a.r - b.r) < 0.003f && Mathf.Abs(a.g - b.g) < 0.003f && Mathf.Abs(a.b - b.b) < 0.003f;
        }

        private void OnDisable()
        {
            // Back to plain lightmaps, unless another map's controller is still on.
            foreach (SourceBspLightingController other in FindObjectsOfType<SourceBspLightingController>())
                if (other != this && other.isActiveAndEnabled) { other.ApplyWorldGrade(); return; }
            Shader.SetGlobalVector(WorldGradeId, Vector4.zero);
        }

        private void Reset()
        {
            SourceBspMapInfo info = GetComponentInChildren<SourceBspMapInfo>(true);
            CaptureFromScene(info);
        }

        // ------------------------------------------------------------------ setup

        /// <summary>Back to the map as imported: the values the importer read from the .bsp.</summary>
        public void ResetToMap(SourceBspMapInfo info)
        {
            SourceBspAmbientLighting ambient = GetComponent<SourceBspAmbientLighting>();
            // AO defaults are tuned for maps imported at 0.01 m per Source unit, shown at scale 1.
            float s = (info != null && info.sourceScale > 0f ? info.sourceScale : 0.01f) * SceneScale / 0.01f;
            if (info != null)
            {
                sunEnabled = info.hasSun || FindSun() != null;
                sunColor = info.sunColor.gamma;
                sunIntensity = info.sunIntensity;
                SetSunFromRotation(info.sunRotation);
                ambientColor = SourceBspAmbientLighting.SceneAmbientFromSky(info.ambientColor);
                ambientFloor = SourceBspAmbientLighting.FloorFromSky(info.ambientColor);
                skyMaterial = info.skyMaterial;
                fogEnabled = info.fogEnabled;
                fogColor = info.fogColor;
                fogStart = info.fogStart;
                fogEnd = info.fogEnd;
                fogMaxDensity = info.fogMaxDensity;
            }
            sunShadows = LightShadows.Soft;
            sunShadowStrength = 1f;
            ambientIntensity = 1f;
            mapAmbientIntensity = 1f;
            ambientBoost = true;
            ambientMin = 0.3f;
            ambientFactor = 5f;
            if (info == null && ambient != null) ambientFloor = ambient.ambientFloor;
            lightmapBrightness = 1f;
            worldTint = Color.white;
            mapLightsEnabled = true;
            mapLightIntensity = 1f;
            mapLightRange = 1f;
            skyTint = Color.white;
            skyExposure = 1f;
            skyRotation = 0f;
            show3DSkybox = true;
            fogSunGlow = 0.15f;
            aoEnabled = true;
            aoIntensity = 1.1f;
            aoRadius = 0.6f * s;
            aoSmoothness = 1f;
            aoTint = new Color(0.03f, 0.028f, 0.03f, 1f);
            aoFadeStart = 25f * s;
            aoFadeEnd = 90f * s;
            initialized = true;
        }

        /// <summary>Starts from what the scene shows now (keeps earlier hand tweaks), filling gaps from the map.</summary>
        public void CaptureFromScene(SourceBspMapInfo info)
        {
            ResetToMap(info);
            Light sun = FindSun();
            if (sun != null)
            {
                sunEnabled = sun.enabled && sun.gameObject.activeInHierarchy;
                sunColor = sun.color;
                sunIntensity = sun.intensity;
                sunShadows = sun.shadows;
                sunShadowStrength = sun.shadowStrength;
                SetSunFromRotation(sun.transform.localRotation);
            }
            if (RenderSettings.ambientMode == AmbientMode.Flat) { ambientColor = RenderSettings.ambientLight; ambientIntensity = 1f; }
            SourceBspAmbientLighting ambient = GetComponent<SourceBspAmbientLighting>();
            if (ambient != null)
            {
                mapAmbientIntensity = ambient.intensity;
                ambientBoost = ambient.ambientBoost;
                ambientMin = ambient.ambientMin;
                ambientFactor = ambient.ambientFactor;
                ambientFloor = ambient.ambientFloor;
            }
            if (skyMaterial != null)
            {
                if (skyMaterial.HasProperty("_Tint")) skyTint = skyMaterial.GetColor("_Tint");
                if (skyMaterial.HasProperty("_Exposure")) skyExposure = skyMaterial.GetFloat("_Exposure");
                if (skyMaterial.HasProperty("_Rotation")) skyRotation = skyMaterial.GetFloat("_Rotation");
            }
            Transform sky3D = transform.Find(Sky3DName);
            if (sky3D != null) show3DSkybox = sky3D.gameObject.activeSelf;
            float scale = Mathf.Max(1e-6f, SceneScale);
            Material fog = FxMaterial(FogQuadName, out GameObject fogQuad);
            if (fog != null)
            {
                fogEnabled = fogQuad.activeSelf;
                fogColor = Get(fog, "_FogColor", fogColor);
                fogStart = Get(fog, "_LinStart", fogStart * scale) / scale;
                fogEnd = Get(fog, "_LinEnd", fogEnd * scale) / scale;
                fogMaxDensity = Get(fog, "_LinMax", fogMaxDensity);
                fogSunGlow = Get(fog, "_SunIntensity", fogSunGlow);
            }
            Material ao = FxMaterial(AoQuadName, out GameObject aoQuad);
            if (ao != null)
            {
                aoEnabled = aoQuad.activeSelf;
                aoIntensity = Get(ao, "_Intensity", aoIntensity);
                aoRadius = Get(ao, "_Radius", aoRadius);
                aoSmoothness = Get(ao, "_Smoothness", aoSmoothness);
                aoTint = Get(ao, "_Tint", aoTint);
                aoFadeStart = Get(ao, "_FadeStart", aoFadeStart);
                aoFadeEnd = Get(ao, "_FadeEnd", aoFadeEnd);
            }
            initialized = true;
        }

        private void SetSunFromRotation(Quaternion rotation)
        {
            Vector3 d = rotation * Vector3.forward;
            sunPitch = Mathf.Asin(Mathf.Clamp(-d.y, -1f, 1f)) * Mathf.Rad2Deg;
            sunYaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        }

        public Quaternion SunLocalRotation { get { return Quaternion.Euler(sunPitch, sunYaw, 0f); } }

        public void SetSunWorldDirection(Vector3 worldDirection)
        {
            Light sun = FindSun();
            Vector3 d = sun != null && sun.transform.parent != null
                ? sun.transform.parent.InverseTransformDirection(worldDirection)
                : worldDirection;
            if (d.sqrMagnitude < 1e-8f) return;
            SetSunFromRotation(Quaternion.LookRotation(d.normalized));
        }

        public float SceneScale { get { return Mathf.Abs(transform.lossyScale.x); } }

        // ------------------------------------------------------------------ apply

        /// <summary>Pushes every setting to the scene. Call after any change.</summary>
        public void Apply()
        {
            if (!initialized) return;
            ApplySun();
            ApplyAmbient();
            ApplyWorldGrade();
            ApplyMapLights();
            ApplySky();
            ApplyFog();
            ApplyAo();
        }

        public Light FindSun()
        {
            foreach (Light light in GetComponentsInChildren<Light>(true))
                if (light.type == LightType.Directional) return light;
            return null;
        }

        private void ApplySun()
        {
            Light sun = FindSun();
            if (sun == null) return;
            sun.enabled = sunEnabled;
            sun.color = sunColor;
            sun.intensity = sunIntensity;
            sun.shadows = sunShadows;
            sun.shadowStrength = sunShadowStrength;
            sun.transform.localRotation = SunLocalRotation;
            if (driveSceneAmbient) RenderSettings.sun = sun;
        }

        private void ApplyAmbient()
        {
            if (driveSceneAmbient)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                Color c = ambientColor * ambientIntensity;
                c.a = 1f;
                RenderSettings.ambientLight = c;
            }
            SourceBspAmbientLighting ambient = GetComponent<SourceBspAmbientLighting>();
            if (ambient == null) return;
            bool changed = ambient.intensity != mapAmbientIntensity || ambient.ambientBoost != ambientBoost ||
                           ambient.ambientMin != ambientMin || ambient.ambientFactor != ambientFactor || ambient.ambientFloor != ambientFloor;
            ambient.intensity = mapAmbientIntensity;
            ambient.ambientBoost = ambientBoost;
            ambient.ambientMin = ambientMin;
            ambient.ambientFactor = ambientFactor;
            ambient.ambientFloor = ambientFloor;
            if (changed) SourceBspAmbientReceiver.RefreshAll();
        }

        private void ApplyWorldGrade()
        {
            if (!initialized) return;
            Color tint = QualitySettings.activeColorSpace == ColorSpace.Linear ? worldTint.linear : worldTint;
            Shader.SetGlobalVector(WorldGradeId, new Vector4(tint.r * lightmapBrightness, tint.g * lightmapBrightness, tint.b * lightmapBrightness, 1f));
        }

        private void ApplyMapLights()
        {
            Dictionary<Light, LightBase> known = new Dictionary<Light, LightBase>();
            for (int i = lightBases.Count - 1; i >= 0; i--)
            {
                if (lightBases[i].light == null) { lightBases.RemoveAt(i); continue; }
                known[lightBases[i].light] = lightBases[i];
            }
            foreach (Light light in GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional) continue;
                LightBase b;
                if (!known.TryGetValue(light, out b))
                {
                    b = new LightBase { light = light, intensity = light.intensity, range = light.range };
                    lightBases.Add(b);
                }
                light.enabled = mapLightsEnabled;
                light.intensity = b.intensity * mapLightIntensity;
                light.range = b.range * mapLightRange;
            }
        }

        /// <summary>The map lights' current values become their 1x base (after editing a light by hand).</summary>
        public void RebaseMapLights()
        {
            lightBases.Clear();
            foreach (Light light in GetComponentsInChildren<Light>(true))
                if (light.type != LightType.Directional)
                    lightBases.Add(new LightBase { light = light, intensity = light.intensity, range = light.range });
            mapLightIntensity = 1f;
            mapLightRange = 1f;
        }

        public int MapLightCount(out int on)
        {
            int count = 0;
            on = 0;
            foreach (Light light in GetComponentsInChildren<Light>(true))
            {
                if (light.type == LightType.Directional) continue;
                count++;
                if (light.enabled && light.gameObject.activeInHierarchy) on++;
            }
            return count;
        }

        private void ApplySky()
        {
            if (skyMaterial != null)
            {
                if (skyMaterial.HasProperty("_Tint")) skyMaterial.SetColor("_Tint", skyTint);
                if (skyMaterial.HasProperty("_Exposure")) skyMaterial.SetFloat("_Exposure", skyExposure);
                if (skyMaterial.HasProperty("_Rotation")) skyMaterial.SetFloat("_Rotation", skyRotation);
            }
            Transform sky3D = transform.Find(Sky3DName);
            if (sky3D != null && sky3D.gameObject.activeSelf != show3DSkybox) sky3D.gameObject.SetActive(show3DSkybox);
        }

        private void ApplyFog()
        {
            Material m = FxMaterial(FogQuadName, out GameObject quad);
            if (m == null) return;
            float scale = SceneScale;
            m.SetColor("_FogColor", fogColor);
            m.SetFloat("_LinStart", fogStart * scale);
            m.SetFloat("_LinEnd", Mathf.Max(fogStart + 0.01f, fogEnd) * scale);
            m.SetFloat("_LinMax", fogMaxDensity);
            m.SetFloat("_SkyDistance", fogEnd * scale);
            Light sun = FindSun();
            if (sun != null) m.SetVector("_SunDir", sun.transform.forward);
            m.SetColor("_SunColor", sunColor);
            m.SetFloat("_SunIntensity", sunEnabled ? fogSunGlow : 0f);
            if (quad.activeSelf != fogEnabled) quad.SetActive(fogEnabled);
        }

        private void ApplyAo()
        {
            Material m = FxMaterial(AoQuadName, out GameObject quad);
            if (m == null) return;
            m.SetFloat("_Intensity", aoIntensity);
            m.SetFloat("_Radius", aoRadius);
            m.SetFloat("_Smoothness", aoSmoothness);
            m.SetColor("_Tint", aoTint);
            m.SetFloat("_FadeStart", aoFadeStart);
            m.SetFloat("_FadeEnd", Mathf.Max(aoFadeStart + 0.01f, aoFadeEnd));
            if (quad.activeSelf != aoEnabled) quad.SetActive(aoEnabled);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>The material of a scene FX quad (SFM Fog / SFM AO), active or not, in this map's scene.</summary>
        public Material FxMaterial(string quadName, out GameObject quad)
        {
            quad = FindFxQuad(quadName);
            Renderer renderer = quad != null ? quad.GetComponent<Renderer>() : null;
            return renderer != null ? renderer.sharedMaterial : null;
        }

        [NonSerialized] private readonly Dictionary<string, GameObject> fxCache = new Dictionary<string, GameObject>();
        [NonSerialized] private float fxMissTime = -1f;

        /// <summary>Look for the SFM Fog / SFM AO quads again (after adding one).</summary>
        public void ForgetFx() { fxCache.Clear(); fxMissTime = -1f; }

        public GameObject FindFxQuad(string quadName)
        {
            GameObject cached;
            if (fxCache.TryGetValue(quadName, out cached) && cached != null && cached.name == quadName) return cached;
            // A missing quad is looked for again at most twice a second (big maps have thousands of renderers).
            float now = Time.realtimeSinceStartup;
            if (fxCache.ContainsKey(quadName) && cached == null && now - fxMissTime < 0.5f) return null;
            fxCache.Clear();
            fxMissTime = now;
            foreach (Renderer r in FindObjectsOfType<Renderer>(true))
            {
                if (r.gameObject.scene != gameObject.scene) continue;
                if (r.name == FogQuadName || r.name == AoQuadName) fxCache[r.name] = r.gameObject;
            }
            if (!fxCache.ContainsKey(FogQuadName)) fxCache[FogQuadName] = null;
            if (!fxCache.ContainsKey(AoQuadName)) fxCache[AoQuadName] = null;
            fxCache.TryGetValue(quadName, out cached);
            return cached;
        }

        private static float Get(Material m, string name, float fallback) { return m.HasProperty(name) ? m.GetFloat(name) : fallback; }
        private static Color Get(Material m, string name, Color fallback) { return m.HasProperty(name) ? m.GetColor(name) : fallback; }
    }
}
