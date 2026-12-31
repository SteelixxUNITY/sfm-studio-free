// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// The look settings SFM keeps on every camera: glow, exposure, ambient occlusion, depth of field and motion blur.
    /// On each imported session camera, so every shot has its own (and the session animation can change them).
    /// <see cref="SourceSfmCameraLook"/> draws them.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Camera))]
    [AddComponentMenu("SFM Studio/SFM Camera")]
    public sealed class SourceSfmCamera : MonoBehaviour
    {
        [Header("Glow and exposure")]
        [Tooltip("Bloom Scale: how strong bright parts glow. 0 = off.")]
        [Range(0f, 4f)] public float bloomScale = 0.28f;
        [Tooltip("Bloom Width: how far the glow spreads.")]
        [Range(1f, 32f)] public float bloomWidth = 9f;
        [Tooltip("Tone Map Scale: overall brightness. 1 = unchanged.")]
        [Range(0f, 8f)] public float toneMapScale = 1f;

        [Header("Ambient occlusion (needs the SFM AO object in the scene)")]
        [Range(0f, 32f)] public float aoStrength = 1f;
        [Tooltip("In metres (SFM's default 15 units = 0.15).")]
        public float aoRadius = 0.15f;
        [Range(0f, 0.01f)] public float aoBias = 0.0005f;
        public Color aoTint = Color.black;

        [Header("Depth of field")]
        public bool depthOfField;
        [Tooltip("Distance that is sharp, in metres.")]
        public float focalDistance = 0.72f;
        [Tooltip("Keeps this object sharp, wherever it or the camera goes. Empty = use the distance above.")]
        public Transform focusTarget;
        [Tooltip("Lens radius in metres: bigger = blurrier background.")]
        public float aperture = 0.002f;

        [Header("Motion blur (Play mode)")]
        public bool motionBlur;
        [Tooltip("How long the shutter is open, in seconds.")]
        public float shutterSpeed = 0.0208f;

        [HideInInspector] public float fade; // 0-1, shot fade in / out to black

        /// <summary>How far away things are sharp right now, in metres along the view.</summary>
        public float FocusDistance
        {
            get
            {
                if (focusTarget == null) return focalDistance;
                Renderer shape = focusTarget.GetComponentInChildren<Renderer>();
                Vector3 point = shape != null && focusTarget.GetComponent<SkinnedMeshRenderer>() == null && focusTarget.childCount > 0 && focusTarget.GetComponent<Renderer>() == null
                    ? shape.bounds.center : focusTarget.position;
                return Mathf.Max(0.02f, Vector3.Dot(point - transform.position, transform.forward));
            }
        }
    }
}
