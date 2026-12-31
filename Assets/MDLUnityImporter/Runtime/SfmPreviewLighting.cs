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
    /// Lights the scene the way SFM's model browser lights a model, so imported Source models can be
    /// compared with SFM: a flat 0.4 grey ambient (Source's default ambient cube), one white light at
    /// 1.0 shining straight down (CPotteryWheelPanel::CreateDefaultLights), and optionally the scene's
    /// own lights muted. Disabling or removing the component restores the scene's lighting exactly.
    /// Editor-only: tagged EditorOnly so it never ends up in a build or upload.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("SFM/SFM Preview Lighting")]
    public sealed class SfmPreviewLighting : MonoBehaviour
    {
        [Tooltip("Ambient light on every side (linear). SFM's model browser uses 0.4.")]
        [Range(0f, 2f)] public float ambient = 0.4f;
        [Tooltip("Brightness of the white key light. SFM's model browser uses 1.0.")]
        [Range(0f, 4f)] public float keyLight = 1f;
        [Tooltip("Turn the scene's other lights off while previewing (coloured stage lights tint the model).")]
        public bool muteOtherLights = true;

        [Serializable]
        private sealed class SavedState
        {
            public AmbientMode ambientMode;
            public Color ambientLight;
            public Color ambientSky;
            public Color ambientEquator;
            public Color ambientGround;
            public float ambientIntensity;
            public List<Light> mutedLights = new List<Light>();
        }

        [SerializeField, HideInInspector] private bool applied;
        [SerializeField, HideInInspector] private SavedState saved = new SavedState();
        [SerializeField, HideInInspector] private Light key;

        private void OnEnable()
        {
            Apply();
        }

        private void OnDisable()
        {
            Restore();
        }

        private void OnValidate() { Refresh(); }

        /// <summary>Applies changed values straight away.</summary>
        public void Refresh()
        {
            if (isActiveAndEnabled && applied)
            {
                SetAmbient();
                if (key != null) key.intensity = keyLight;
                if (muteOtherLights) MuteLights();
                else UnmuteLights();
            }
        }

        /// <summary>Puts the SFM lighting in place (the editor calls this again after a scene save).</summary>
        public void Apply()
        {
            if (!applied)
            {
                saved.ambientMode = RenderSettings.ambientMode;
                saved.ambientLight = RenderSettings.ambientLight;
                saved.ambientSky = RenderSettings.ambientSkyColor;
                saved.ambientEquator = RenderSettings.ambientEquatorColor;
                saved.ambientGround = RenderSettings.ambientGroundColor;
                saved.ambientIntensity = RenderSettings.ambientIntensity;
                saved.mutedLights.Clear();
                applied = true;
            }

            SetAmbient();
            EnsureKeyLight();
            key.enabled = true;

            if (muteOtherLights) MuteLights();
        }

        private void MuteLights()
        {
            foreach (Light light in FindObjectsOfType<Light>())
            {
                if (light == null || light == key || !light.enabled) continue;
                if (!saved.mutedLights.Contains(light)) saved.mutedLights.Add(light);
                light.enabled = false;
            }
        }

        private void UnmuteLights()
        {
            foreach (Light light in saved.mutedLights)
                if (light != null) light.enabled = true;
            saved.mutedLights.Clear();
        }

        /// <summary>Puts the scene's own lighting back (also done before every scene save and build).</summary>
        public void Restore()
        {
            if (!applied) return;
            RenderSettings.ambientMode = saved.ambientMode;
            RenderSettings.ambientLight = saved.ambientLight;
            RenderSettings.ambientSkyColor = saved.ambientSky;
            RenderSettings.ambientEquatorColor = saved.ambientEquator;
            RenderSettings.ambientGroundColor = saved.ambientGround;
            RenderSettings.ambientIntensity = saved.ambientIntensity;
            DynamicGI.UpdateEnvironment();
            UnmuteLights();
            if (key != null) key.enabled = false;
            applied = false;
        }

        private void SetAmbient()
        {
            RenderSettings.ambientMode = AmbientMode.Flat;
            // RenderSettings colours are gamma; store the value that is `ambient` in linear.
            float gamma = QualitySettings.activeColorSpace == ColorSpace.Linear ? Mathf.LinearToGammaSpace(ambient) : ambient;
            RenderSettings.ambientLight = new Color(gamma, gamma, gamma, 1f);
            RenderSettings.ambientIntensity = 1f;
            DynamicGI.UpdateEnvironment();
        }

        private void EnsureKeyLight()
        {
            if (key == null)
            {
                Transform existing = transform.Find("SFM Key Light");
                GameObject keyObject = existing != null ? existing.gameObject : new GameObject("SFM Key Light");
                keyObject.transform.SetParent(transform, false);
                try { keyObject.tag = "EditorOnly"; } catch (UnityException) { }
                key = keyObject.GetComponent<Light>();
                if (key == null) key = keyObject.AddComponent<Light>();
            }
            key.type = LightType.Directional;
            key.color = Color.white;
            key.intensity = keyLight;
            key.shadows = LightShadows.None;
            key.renderMode = LightRenderMode.ForcePixel;
            // Source's default light points along -Z (down, Z is up): Unity world down.
            key.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        }
    }
}
