// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.
using UnityEngine;
using UnityEngine.Rendering;

namespace MdlUnityImporter
{
    /// <summary>
    /// Keeps a copy of a spot light's shadow map for its light beam. Unity hands shadow maps only to things drawn before
    /// the sky, so a beam that used them was painted over wherever the sky is behind it. With its own copy the beam draws
    /// after the sky and is still cut sharply by the characters. VRChat strips this script: there the beam falls back to
    /// shadows worked out from the depth texture.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Light))]
    [AddComponentMenu("SFM Studio/SFM Beam Shadow")]
    public sealed class SfmBeamShadow : MonoBehaviour
    {
        public const string ConeName = "VolumetricCone";
        /// <summary>After the sky and other see-through things, like SFM's light shafts.</summary>
        public const int BeamQueue = 3010;

        [HideInInspector] public Shader shader;

        private const int MaxSize = 2048;
        private static readonly int MapId = Shader.PropertyToID("_SfmBeamShadowMap");
        private static readonly int MatrixId = Shader.PropertyToID("_SfmBeamShadowMatrix");
        private static readonly int OnId = Shader.PropertyToID("_SfmBeamShadowOn");
        private static readonly int SourceId = Shader.PropertyToID("_SfmShadowSource");

        private Light beamLight;
        private MeshRenderer cone;
        private MeshFilter coneMesh;
        private RenderTexture map;
        private CommandBuffer copy;
        private Material material;
        private MaterialPropertyBlock block;

        private void OnEnable()
        {
            beamLight = GetComponent<Light>();
            Camera.onPreCull += Prepare;
        }

        private void OnDisable()
        {
            Camera.onPreCull -= Prepare;
            Release();
        }

        private void Release()
        {
            if (copy != null)
            {
                if (beamLight != null) beamLight.RemoveCommandBuffer(LightEvent.AfterShadowMap, copy);
                copy.Release();
                copy = null;
            }
            if (cone != null && block != null)
            {
                block.SetFloat(OnId, 0f);
                cone.SetPropertyBlock(block);
            }
            if (map != null) { map.Release(); DestroyImmediate(map); map = null; }
            if (material != null) { DestroyImmediate(material); material = null; }
        }

        private bool Setup()
        {
            if (cone == null)
            {
                Transform child = transform.Find(ConeName);
                cone = child != null ? child.GetComponent<MeshRenderer>() : null;
                coneMesh = child != null ? child.GetComponent<MeshFilter>() : null;
                if (cone == null) return false;
            }
            if (map != null && map.IsCreated() && copy != null) return true;
            Release();

            Shader source = shader != null ? shader : Shader.Find("Hidden/SFM/Beam Shadow");
            if (source == null || !source.isSupported) return false;
            material = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
            int size = beamLight.shadowCustomResolution > 0 ? Mathf.Clamp(beamLight.shadowCustomResolution, 256, MaxSize) : MaxSize;
            map = new RenderTexture(size, size, 24, RenderTextureFormat.Shadowmap)
            {
                name = "SFM Beam Shadow", hideFlags = HideFlags.HideAndDontSave, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp
            };
            map.Create();
            // Nothing blocks the light until Unity has drawn its first shadow map.
            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = map;
            GL.Clear(true, false, Color.clear, 1f);
            RenderTexture.active = previous;

            copy = new CommandBuffer { name = "SFM Beam Shadow" };
            copy.SetShadowSamplingMode(BuiltinRenderTextureType.CurrentActive, ShadowSamplingMode.RawDepth);
            copy.SetGlobalTexture(SourceId, BuiltinRenderTextureType.CurrentActive);
            copy.SetRenderTarget(map);
            copy.DrawProcedural(Matrix4x4.identity, material, 0, MeshTopology.Triangles, 3);
            beamLight.AddCommandBuffer(LightEvent.AfterShadowMap, copy);
            return true;
        }

        private void Prepare(Camera camera)
        {
            if (camera == null || beamLight == null || !beamLight.isActiveAndEnabled || beamLight.type != LightType.Spot) return;
            if ((camera.cullingMask & (1 << gameObject.layer)) == 0 || !Setup() || !cone.enabled || !cone.gameObject.activeInHierarchy) return;
            Material beam = cone.sharedMaterial;
            // Beams imported by older versions still sit in front of the sky.
            if (beam != null && beam.renderQueue <= 2500) beam.renderQueue = BeamQueue;

            bool shadows = beamLight.shadows != LightShadows.None && beamLight.shadowStrength > 0f;
            Matrix4x4 view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one).inverse;
            Matrix4x4 projection = Matrix4x4.Perspective(beamLight.spotAngle, 1f, Mathf.Max(beamLight.shadowNearPlane, beamLight.range * 0.0001f), beamLight.range);
            bool top = SystemInfo.graphicsUVStartsAtTop, reversed = SystemInfo.usesReversedZBuffer;
            Matrix4x4 toTexture = Matrix4x4.identity;
            toTexture.m00 = 0.5f; toTexture.m03 = 0.5f;
            toTexture.m11 = top ? -0.5f : 0.5f; toTexture.m13 = 0.5f;
            if (!reversed) { toTexture.m22 = 0.5f; toTexture.m23 = 0.5f; }
            if (block == null) block = new MaterialPropertyBlock();
            cone.GetPropertyBlock(block);
            block.SetTexture(MapId, map);
            block.SetMatrix(MatrixId, toTexture * GL.GetGPUProjectionMatrix(projection, true) * view);
            block.SetFloat(OnId, shadows ? 1f : 0f);
            cone.SetPropertyBlock(block);

            // Unity only draws a shadow map for things that catch shadows and are drawn before the sky. This draws nothing,
            // but it catches them everywhere in the beam, so everything that can cut the beam is in the map.
            if (shadows && coneMesh != null && coneMesh.sharedMesh != null)
                Graphics.DrawMesh(coneMesh.sharedMesh, cone.transform.localToWorldMatrix, material, cone.gameObject.layer, camera, 0, null,
                    ShadowCastingMode.Off, true, null, false);
        }
    }
}
