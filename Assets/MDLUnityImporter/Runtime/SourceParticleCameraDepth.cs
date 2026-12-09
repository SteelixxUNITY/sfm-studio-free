// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>Requests camera depth when an imported Source particle material uses depth blending.</summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Source PCF/Particle Camera Depth")]
    public sealed class SourceParticleCameraDepth : MonoBehaviour
    {
        private static readonly Dictionary<Camera, DepthTextureMode> OriginalModes = new Dictionary<Camera, DepthTextureMode>();
        private static int activeUsers;

        private void OnEnable()
        {
            if (activeUsers++ == 0) Camera.onPreCull += EnableDepthForCamera;
        }

        private void OnDisable()
        {
            activeUsers = Mathf.Max(0, activeUsers - 1);
            if (activeUsers != 0) return;
            Camera.onPreCull -= EnableDepthForCamera;
            foreach (KeyValuePair<Camera, DepthTextureMode> entry in OriginalModes)
                if (entry.Key != null) entry.Key.depthTextureMode = entry.Value;
            OriginalModes.Clear();
        }

        private static void EnableDepthForCamera(Camera camera)
        {
            if (camera == null) return;
            if (!OriginalModes.ContainsKey(camera)) OriginalModes.Add(camera, camera.depthTextureMode);
            camera.depthTextureMode |= DepthTextureMode.Depth;
        }
    }
}
