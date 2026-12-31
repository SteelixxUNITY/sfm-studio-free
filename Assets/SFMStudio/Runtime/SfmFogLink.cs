// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace SfmStudio
{
    /// <summary>
    /// Put this on the SFM Fog quad. It publishes that fog material's settings as global shader
    /// values so translucent and additive Source materials (which draw after the fog quad and would
    /// otherwise stay crisp at any distance) fade into the same fog as the solid scene behind them.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("SFM/SFM Fog Link")]
    public sealed class SfmFogLink : MonoBehaviour
    {
        [Tooltip("The SFMStyle/DepthFog material. Leave empty to use the material on this object's renderer.")]
        public Material fogMaterial;
        [Tooltip("Scales how strongly transparent Source materials are fogged (1 = same as solid geometry).")]
        [Range(0f, 2f)] public float transparentFogStrength = 1f;

        private static readonly int FogColorId = Shader.PropertyToID("_SFMFogColor");
        private static readonly int FogLinearId = Shader.PropertyToID("_SFMFogLinear");
        private static readonly int FogHeightId = Shader.PropertyToID("_SFMFogHeight");
        private static readonly int FogSunDirId = Shader.PropertyToID("_SFMFogSunDir");
        private static readonly int FogSunColorId = Shader.PropertyToID("_SFMFogSunColor");

        private Renderer cachedRenderer;

        private void OnEnable()
        {
            cachedRenderer = GetComponent<Renderer>();
            Camera.onPreCull -= HandleCameraPreCull;
            Camera.onPreCull += HandleCameraPreCull;
            Push();
        }

        private void OnDisable()
        {
            Camera.onPreCull -= HandleCameraPreCull;
            Shader.SetGlobalVector(FogLinearId, Vector4.zero);
        }

        private void OnValidate() { if (isActiveAndEnabled) Push(); }
        private void LateUpdate() { Push(); }
        private void HandleCameraPreCull(Camera renderingCamera) { if (this != null && isActiveAndEnabled) Push(); }

        private Material ResolveMaterial()
        {
            if (fogMaterial != null) return fogMaterial;
            if (cachedRenderer == null) cachedRenderer = GetComponent<Renderer>();
            return cachedRenderer != null ? cachedRenderer.sharedMaterial : null;
        }

        private void Push()
        {
            Material material = ResolveMaterial();
            bool rendererOff = cachedRenderer != null && fogMaterial == null && !cachedRenderer.enabled;
            if (material == null || rendererOff || !material.HasProperty("_FogColor"))
            {
                Shader.SetGlobalVector(FogLinearId, Vector4.zero);
                return;
            }

            // "Affects: Everything" already draws the fog quad over transparent surfaces.
            bool quadCoversTransparents = material.HasProperty("_AffectMode") && material.GetFloat("_AffectMode") > 0.5f;

            // shaders receive colour properties in linear space when the project is linear
            bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
            Color fogColor = material.GetColor("_FogColor");
            Color sunColor = material.HasProperty("_SunColor") ? material.GetColor("_SunColor") : Color.black;
            if (linear) { fogColor = fogColor.linear; sunColor = sunColor.linear; }
            float sunIntensity = Get(material, "_SunIntensity", 0f);
            Vector4 sunDir = material.HasProperty("_SunDir") ? material.GetVector("_SunDir") : new Vector4(0f, -1f, 0f, 0f);

            Shader.SetGlobalVector(FogColorId, new Vector4(fogColor.r, fogColor.g, fogColor.b, fogColor.a));
            Shader.SetGlobalVector(FogLinearId, new Vector4(Get(material, "_LinStart", 5f), Get(material, "_LinEnd", 120f),
                Get(material, "_LinMax", 0.8f), quadCoversTransparents ? 0f : Get(material, "_FogCurve", 1f) < 0.5f ? 2f : 1f));
            Shader.SetGlobalVector(FogHeightId, new Vector4(Get(material, "_Density", 0f), Get(material, "_FogHeight", 0f),
                Get(material, "_HeightFalloff", 0.15f), 0f));
            Shader.SetGlobalVector(FogSunDirId, new Vector4(sunDir.x, sunDir.y, sunDir.z, Get(material, "_SunPower", 8f)));
            Shader.SetGlobalVector(FogSunColorId, new Vector4(sunColor.r * sunIntensity, sunColor.g * sunIntensity,
                sunColor.b * sunIntensity, Get(material, "_Strength", 1f) * transparentFogStrength));
        }

        private static float Get(Material material, string property, float fallback)
        {
            return material.HasProperty(property) ? material.GetFloat(property) : fallback;
        }
    }
}
