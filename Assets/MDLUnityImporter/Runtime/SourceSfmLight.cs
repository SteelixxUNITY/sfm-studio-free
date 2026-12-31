// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Sits on every light imported from an SFM session. Source shaders read these numbers so the light fades with
    /// distance exactly like in Source Filmmaker (see SfmLights.cginc). The Light itself is already set to the closest
    /// match Unity's own falloff allows, so other shaders - and VRChat, which strips this script - still look right.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    [AddComponentMenu("SFM Studio/SFM Session Light")]
    public sealed class SourceSfmLight : MonoBehaviour
    {
        private const int MaxLights = 64;

        [Tooltip("SFM constantAttenuation. 0 for normal SFM lights.")]
        public float constantAttenuation;
        [Tooltip("SFM linearAttenuation, in Unity metres.")]
        public float linearAttenuation;
        [Tooltip("SFM quadraticAttenuation, in Unity metres squared. Bigger = the light reaches further before it dims.")]
        public float quadraticAttenuation = 0.15f;
        [Tooltip("Picture of a coloured gobo. Unity's light cookie only holds its brightness; Source materials take the colour from here.")]
        public Texture goboColor;
        [HideInInspector]
        [Tooltip("How much of the falloff is already inside Light.intensity (set by the importer).")]
        public float bakedFactor = 1f;

        private static readonly List<SourceSfmLight> Active = new List<SourceSfmLight>();
        private static readonly Vector4[] Positions = new Vector4[MaxLights];
        private static readonly Vector4[] Directions = new Vector4[MaxLights];
        private static readonly Vector4[] Attenuations = new Vector4[MaxLights];
        private static readonly int CountId = Shader.PropertyToID("_SfmLightCount");
        private static readonly int PositionId = Shader.PropertyToID("_SfmLightPos");
        private static readonly int DirectionId = Shader.PropertyToID("_SfmLightDir");
        private static readonly int AttenuationId = Shader.PropertyToID("_SfmLightAtten");
        private static bool hooked;
        private const int GoboSize = 256, MaxGobos = 16;
        private static readonly int GobosId = Shader.PropertyToID("_SfmGobos");
        private static readonly List<Texture> Gobos = new List<Texture>();
        private static readonly List<Texture> FrameGobos = new List<Texture>();
        private static RenderTexture goboArray;

        [System.NonSerialized] private Light cachedLight;

        private void OnEnable()
        {
            cachedLight = GetComponent<Light>();
            if (!Active.Contains(this)) Active.Add(this);
            // Sessions imported before beams had their own shadow map get it here, without importing again.
            if (transform.Find(SfmBeamShadow.ConeName) != null && GetComponent<SfmBeamShadow>() == null)
                gameObject.AddComponent<SfmBeamShadow>().hideFlags = HideFlags.DontSave;
            if (hooked) return;
            hooked = true;
            Camera.onPreCull += Publish;
        }

        private void OnDisable()
        {
            Active.Remove(this);
            if (Active.Count == 0) Shader.SetGlobalFloat(CountId, 0f);
        }

        /// <summary>
        /// Factor that turns "SFM intensity" into the (linear) intensity of a Unity light with this range, so both have
        /// the same brightness in the middle of the light's reach. Distances in Unity metres.
        /// </summary>
        public static float UnityFactor(float constant, float linear, float quadratic, float range)
        {
            range = Mathf.Max(range, 0.01f);
            float distance = range * 0.4f;
            float sfm = Mathf.Clamp01(constant + linear / distance + quadratic / (distance * distance));
            float unity = 1f / (1f + 25f * 0.4f * 0.4f);
            return sfm / unity;
        }

        private static float GoboSlice(Texture gobo)
        {
            if (gobo == null) return 0f;
            int index = FrameGobos.IndexOf(gobo);
            if (index < 0 && FrameGobos.Count < MaxGobos) { index = FrameGobos.Count; FrameGobos.Add(gobo); }
            return index + 1;
        }

        /// <summary>All coloured gobos in one texture array, rebuilt only when the set of gobos changes.</summary>
        private static void UpdateGobos()
        {
            if (FrameGobos.Count == 0) return;
            bool same = goboArray != null && goboArray.IsCreated() && Gobos.Count == FrameGobos.Count;
            for (int i = 0; same && i < Gobos.Count; i++) same = Gobos[i] == FrameGobos[i];
            if (!same)
            {
                if (goboArray != null) { goboArray.Release(); DestroyImmediate(goboArray); }
                goboArray = new RenderTexture(GoboSize, GoboSize, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
                {
                    dimension = UnityEngine.Rendering.TextureDimension.Tex2DArray, volumeDepth = FrameGobos.Count,
                    wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.HideAndDontSave
                };
                goboArray.Create();
                RenderTexture previous = RenderTexture.active;
                for (int i = 0; i < FrameGobos.Count; i++) Graphics.Blit(FrameGobos[i], goboArray, 0, i);
                RenderTexture.active = previous;
                Gobos.Clear();
                Gobos.AddRange(FrameGobos);
            }
            Shader.SetGlobalTexture(GobosId, goboArray);
        }

        private static void Publish(Camera camera)
        {
            int count = 0;
            FrameGobos.Clear();
            for (int i = Active.Count - 1; i >= 0; i--)
            {
                SourceSfmLight item = Active[i];
                if (item == null) { Active.RemoveAt(i); continue; }
                Light light = item.cachedLight;
                if (light == null || !light.enabled || light.type != LightType.Spot || count >= MaxLights) continue;
                Vector3 position = item.transform.position, forward = item.transform.forward;
                Positions[count] = new Vector4(position.x, position.y, position.z, Mathf.Max(item.bakedFactor, 1e-6f));
                Directions[count] = new Vector4(forward.x, forward.y, forward.z, light.range);
                Attenuations[count] = new Vector4(item.constantAttenuation, item.linearAttenuation, item.quadraticAttenuation, GoboSlice(item.goboColor));
                count++;
            }
            Shader.SetGlobalFloat(CountId, count);
            if (count == 0) return;
            UpdateGobos();
            Shader.SetGlobalVectorArray(PositionId, Positions);
            Shader.SetGlobalVectorArray(DirectionId, Directions);
            Shader.SetGlobalVectorArray(AttenuationId, Attenuations);
        }
    }
}
