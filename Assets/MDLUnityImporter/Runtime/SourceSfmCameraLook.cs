// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>
    /// The part of Source Filmmaker's picture that comes from its camera instead of the scene: glow, exposure, ambient
    /// occlusion strength, depth of field and motion blur. Uses the settings of the session camera that is rendering
    /// (<see cref="SourceSfmCamera"/>); the Scene view shows the camera of the current shot. Cameras without their own
    /// settings use the ones here.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("SFM Studio/SFM Camera Look")]
    public sealed class SourceSfmCameraLook : MonoBehaviour
    {
        [Tooltip("SFM camera Bloom Scale: how strong bright parts glow. 0 turns the glow off.")]
        [Range(0f, 4f)] public float bloomScale = 0.28f;
        [Tooltip("SFM camera Bloom Width: how far the glow spreads.")]
        [Range(1f, 32f)] public float bloomWidth = 9f;
        [Tooltip("SFM camera Tone Map Scale: overall exposure. 1 = unchanged.")]
        [Range(0f, 8f)] public float toneMapScale = 1f;
        [Tooltip("Also show it in the Scene view.")]
        public bool showInSceneView = true;
        [Tooltip("Use it on every camera in the scene, not only on cameras inside this object.")]
        public bool allCameras;
        [HideInInspector] public Shader shader;

        private const CameraEvent Event = CameraEvent.BeforeImageEffects;
        private const RenderTextureFormat Format = RenderTextureFormat.ARGBHalf;
        private static readonly int SceneId = Shader.PropertyToID("_SfmLookScene");
        private static readonly int TempId = Shader.PropertyToID("_SfmLookTemp");
        private static readonly int BlurAId = Shader.PropertyToID("_SfmLookBlurA");
        private static readonly int BlurBId = Shader.PropertyToID("_SfmLookBlurB");
        private static readonly int BloomTexId = Shader.PropertyToID("_SfmBloomTex");
        private static readonly int StepId = Shader.PropertyToID("_SfmBlurStep");
        private static readonly int SettingsId = Shader.PropertyToID("_SfmLook");
        private static readonly int LensId = Shader.PropertyToID("_SfmLens");
        private static readonly int AoId = Shader.PropertyToID("_SFMAoCamera");
        private static readonly int AoTintId = Shader.PropertyToID("_SFMAoCameraTint");

        [System.NonSerialized] private Material material;
        private readonly Dictionary<Camera, CommandBuffer> buffers = new Dictionary<Camera, CommandBuffer>();
        private SourceSfmCamera[] sessionCameras;

        private void OnEnable()
        {
            sessionCameras = null;
            Camera.onPreCull += Prepare;
            Camera.onPreRender += BeforeRender;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= Prepare;
            Camera.onPreRender -= BeforeRender;
            Shader.SetGlobalVector(AoId, Vector4.zero);
            foreach (KeyValuePair<Camera, CommandBuffer> pair in buffers)
            {
                if (pair.Key != null) pair.Key.RemoveCommandBuffer(Event, pair.Value);
                pair.Value.Release();
            }
            buffers.Clear();
            if (material != null) DestroyImmediate(material);
            material = null;
        }

        private bool AppliesTo(Camera camera)
        {
            if (camera.cameraType == CameraType.SceneView) return true;
            return camera.cameraType == CameraType.Game && (allCameras || camera.transform.IsChildOf(transform));
        }

        /// <summary>The session camera of the shot that is showing now, or null.</summary>
        public SourceSfmCamera CurrentCamera
        {
            get
            {
                foreach (SourceSfmCamera item in GetComponentsInChildren<SourceSfmCamera>(true))
                {
                    Camera shot = item.GetComponent<Camera>();
                    if (shot != null && shot.isActiveAndEnabled) return item;
                }
                return null;
            }
        }

        /// <summary>The settings for this camera: its own, or (Scene view) those of the shot that is showing.</summary>
        private SourceSfmCamera SettingsFor(Camera camera)
        {
            SourceSfmCamera own = camera.GetComponent<SourceSfmCamera>();
            if (own != null) return own;
            if (sessionCameras == null || (sessionCameras.Length > 0 && sessionCameras[0] == null))
                sessionCameras = GetComponentsInChildren<SourceSfmCamera>(true);
            for (int i = 0; i < sessionCameras.Length; i++)
            {
                if (sessionCameras[i] == null) { sessionCameras = null; return null; }
                Camera shot = sessionCameras[i].GetComponent<Camera>();
                if (shot != null && shot.isActiveAndEnabled) return sessionCameras[i];
            }
            return null;
        }

        private void Prepare(Camera camera)
        {
            if (camera == null) return;
            bool applies = AppliesTo(camera);
            SourceSfmCamera settings = applies ? SettingsFor(camera) : null;
            // The AO quad (SFMStyle/ScreenSpaceAO) takes the camera's own strength and radius while w is 1.
            if (settings != null)
            {
                Shader.SetGlobalVector(AoId, new Vector4(settings.aoStrength, Mathf.Max(0.001f, settings.aoRadius), settings.aoBias, 1f));
                Shader.SetGlobalColor(AoTintId, settings.aoTint);
            }
            else Shader.SetGlobalVector(AoId, Vector4.zero);
            if (!applies) return;
            // Light beams end at the characters in front of them, AO, fog and depth of field all read the depth texture.
            camera.depthTextureMode |= DepthTextureMode.Depth;
            if (settings != null && settings.motionBlur && camera.cameraType == CameraType.Game) camera.depthTextureMode |= DepthTextureMode.MotionVectors;
        }

        private void BeforeRender(Camera camera)
        {
            // The buffer stays on the camera until its next frame: onPostRender comes before the image effects event.
            CommandBuffer buffer;
            if (camera != null && buffers.TryGetValue(camera, out buffer)) camera.RemoveCommandBuffer(Event, buffer);
            else buffer = null;
            if (camera == null || !AppliesTo(camera)) return;
            bool sceneView = camera.cameraType == CameraType.SceneView;
            if (sceneView && !showInSceneView) return;

            SourceSfmCamera own = SettingsFor(camera);
            float glow = own != null ? own.bloomScale : bloomScale, width = own != null ? own.bloomWidth : bloomWidth;
            float exposure = own != null ? own.toneMapScale : toneMapScale, fade = own != null && !sceneView ? Mathf.Clamp01(own.fade) : 0f;
            // Blurring by distance or movement only makes sense from the shot's own camera.
            bool focus = own != null && !sceneView && own.depthOfField && own.aperture > 0f && own.FocusDistance > 0.01f && !camera.orthographic;
            bool motion = own != null && !sceneView && own.motionBlur && Application.isPlaying && own.shutterSpeed > 0f;
            if (glow <= 0f && Mathf.Approximately(exposure, 1f) && fade <= 0f && !focus && !motion) return;
            if (material == null)
            {
                Shader source = shader != null ? shader : Shader.Find("Hidden/SFM/Camera Look");
                if (source == null || !source.isSupported) return;
                material = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            }

            if (buffer == null)
            {
                buffer = new CommandBuffer { name = "SFM Camera Look" };
                buffers.Add(camera, buffer);
            }
            buffer.Clear();

            int w = Mathf.Max(1, camera.pixelWidth), h = Mathf.Max(1, camera.pixelHeight);
            int smallWidth = Mathf.Max(1, w / 4), smallHeight = Mathf.Max(1, h / 4);
            buffer.GetTemporaryRT(SceneId, w, h, 0, FilterMode.Bilinear, Format, RenderTextureReadWrite.Linear);
            buffer.GetTemporaryRT(BlurAId, smallWidth, smallHeight, 0, FilterMode.Bilinear, Format, RenderTextureReadWrite.Linear);
            buffer.GetTemporaryRT(BlurBId, smallWidth, smallHeight, 0, FilterMode.Bilinear, Format, RenderTextureReadWrite.Linear);
            buffer.SetGlobalVector(SettingsId, new Vector4(glow, width, exposure * (1f - fade), 0f));
            buffer.Blit(BuiltinRenderTextureType.CameraTarget, SceneId);
            if (focus || motion)
            {
                buffer.GetTemporaryRT(TempId, w, h, 0, FilterMode.Bilinear, Format, RenderTextureReadWrite.Linear);
                float tangent = Mathf.Tan(camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
                // x: blur radius in pixels for something infinitely far away, y: focus distance, z: largest radius, w: shutter / frame time
                float distance = focus ? own.FocusDistance : 1f;
                float lens = focus ? own.aperture / (distance * Mathf.Max(tangent, 1e-4f)) * h * 0.5f : 0f;
                float shutter = motion ? own.shutterSpeed / Mathf.Max(Time.deltaTime, 1e-4f) : 0f;
                buffer.SetGlobalVector(LensId, new Vector4(lens, distance, h * 0.03f, Mathf.Min(shutter, 2f)));
                if (motion) { buffer.Blit(SceneId, TempId, material, 4); buffer.Blit(TempId, SceneId); }
                if (focus) { buffer.Blit(SceneId, TempId, material, 3); buffer.Blit(TempId, SceneId); }
                buffer.ReleaseTemporaryRT(TempId);
            }
            buffer.Blit(SceneId, BlurAId, material, 0);
            // bloomWidth is in pixels of SFM's 720p-high frame; keep the same look at any resolution.
            float unit = h / 720f;
            buffer.SetGlobalVector(StepId, new Vector4(unit / smallWidth, 0f, 0f, 0f));
            buffer.Blit(BlurAId, BlurBId, material, 1);
            buffer.SetGlobalVector(StepId, new Vector4(0f, unit / smallHeight, 0f, 0f));
            buffer.Blit(BlurBId, BlurAId, material, 1);
            buffer.SetGlobalTexture(BloomTexId, BlurAId);
            buffer.Blit(SceneId, BuiltinRenderTextureType.CameraTarget, material, 2);
            buffer.ReleaseTemporaryRT(SceneId);
            buffer.ReleaseTemporaryRT(BlurAId);
            buffer.ReleaseTemporaryRT(BlurBId);
            camera.AddCommandBuffer(Event, buffer);
        }
    }
}
