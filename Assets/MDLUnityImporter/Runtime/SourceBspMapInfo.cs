// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Data the BSP importer read from a Source map: where its 3D skybox sits, the sun, ambient and fog.
    /// SFM Studio uses it to set the scene's lighting to match the map and to re-bake the sky.
    /// It lives on an EditorOnly child of the map, so it is stripped from builds and uploads.
    /// </summary>
    [AddComponentMenu("")]
    [DisallowMultipleComponent]
    public sealed class SourceBspMapInfo : MonoBehaviour
    {
        public string mapName;
        public string bspPath;
        public float sourceScale = 0.01f;

        [Header("Sky")]
        public string skyName;
        public bool hasSky3D;
        [Tooltip("sky_camera position, in the map's local Unity space (the 3D skybox miniature).")]
        public Vector3 skyCameraPosition;
        [Tooltip("sky_camera scale (Source default 16): the 3D skybox is drawn this many times larger.")]
        public float skyScale = 16f;
        [Tooltip("The 3D skybox room is drawn live in 3D: scaled by skyScale around the sky_camera, so its " +
                 "mountains sit around the map at full size with real parallax, like Source. The baked panorama " +
                 "then only holds the 2D skybox.")]
        public bool sky3DProjected;
        public Material skyMaterial;
        public Material sky2DMaterial;
        public Texture2D skyPanorama;
        public int skyBakeSize = 2048;

        [Header("Lighting")]
        public bool hasSun;
        public Color sunColor = Color.white;
        public float sunIntensity = 1f;
        public Quaternion sunRotation = Quaternion.Euler(50f, -30f, 0f);
        public Color ambientColor = new Color(0.2f, 0.2f, 0.22f);
        public Texture2D lightmap;

        [Header("Fog")]
        public bool fogEnabled;
        public Color fogColor = Color.gray;
        public float fogStart;
        public float fogEnd = 1000f;
        [Tooltip("env_fog_controller fogmaxdensity (0..1).")]
        public float fogMaxDensity = 1f;
        [Tooltip("Light travel direction of the sun (for the fog's sun glow).")]
        public Vector3 sunDirection = new Vector3(0.3f, -0.8f, 0.4f);
    }
}
