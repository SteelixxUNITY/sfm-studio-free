// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    [Serializable]
    public sealed class SourceEyeRefractEmptyEntry
    {
        public string name = "Eye";
        [Range(0, 7)] public int eyeIndex;
        public Renderer eyeRenderer;
        public int materialSlot;
        public Transform eyeFrame;
        public Transform gazeTarget;
        [Min(0.0001f)] public float eyeballRadius = 0.012f;
    }

    /// <summary>
    /// Connects Blender-style eye-frame empties to Source/EyeRefract materials.
    /// Put one empty at each eyeball center, with local +Z pointing out through the cornea
    /// and local +Y pointing up. The shader picks the nearest assigned frame per fragment.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeRefractEmptyRig : MonoBehaviour
    {
        [SerializeField] private bool enabledRig = true;
        [SerializeField, Range(0f, 1f)] private float gazeToUv = 0.35f;
        [SerializeField] private SourceEyeRefractEmptyEntry[] eyes = new SourceEyeRefractEmptyEntry[0];

        private MaterialPropertyBlock propertyBlock;
        private bool hasAppliedRig;

        private static readonly int UsePerEyeControlsId = Shader.PropertyToID("_UsePerEyeControls");
        private static readonly int EyeUvModeId = Shader.PropertyToID("_EyeUvMode");
        private static readonly int RaytraceSphereId = Shader.PropertyToID("_RaytraceSphere");
        private static readonly int EyeSphereValid0Id = Shader.PropertyToID("_EyeSphereValid0");
        private static readonly int EyeSphereValid1Id = Shader.PropertyToID("_EyeSphereValid1");

        private static readonly int[] centerScaleIds =
        {
            Shader.PropertyToID("_EyeSphereCenterScale0"), Shader.PropertyToID("_EyeSphereCenterScale1"),
            Shader.PropertyToID("_EyeSphereCenterScale2"), Shader.PropertyToID("_EyeSphereCenterScale3"),
            Shader.PropertyToID("_EyeSphereCenterScale4"), Shader.PropertyToID("_EyeSphereCenterScale5"),
            Shader.PropertyToID("_EyeSphereCenterScale6"), Shader.PropertyToID("_EyeSphereCenterScale7")
        };

        private static readonly int[] rotationIds =
        {
            Shader.PropertyToID("_EyeSphereRotation0"), Shader.PropertyToID("_EyeSphereRotation1"),
            Shader.PropertyToID("_EyeSphereRotation2"), Shader.PropertyToID("_EyeSphereRotation3"),
            Shader.PropertyToID("_EyeSphereRotation4"), Shader.PropertyToID("_EyeSphereRotation5"),
            Shader.PropertyToID("_EyeSphereRotation6"), Shader.PropertyToID("_EyeSphereRotation7")
        };

        private static readonly int[] irisControlIds =
        {
            Shader.PropertyToID("_IrisControl0"), Shader.PropertyToID("_IrisControl1"),
            Shader.PropertyToID("_IrisControl2"), Shader.PropertyToID("_IrisControl3"),
            Shader.PropertyToID("_IrisControl4"), Shader.PropertyToID("_IrisControl5"),
            Shader.PropertyToID("_IrisControl6"), Shader.PropertyToID("_IrisControl7")
        };

        public bool EnabledRig { get { return enabledRig; } set { enabledRig = value; } }
        public SourceEyeRefractEmptyEntry[] Eyes { get { return eyes; } }

        public int AutoAssignEyeFrames()
        {
            Dictionary<int, Transform> frames = new Dictionary<int, Transform>();
            Transform[] descendants = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++)
            {
                int index = GetConventionalEyeIndex(descendants[i].name);
                if (index >= 0 && !frames.ContainsKey(index)) frames.Add(index, descendants[i]);
            }
            if (frames.Count == 0) return 0;

            List<SourceEyeRefractEmptyEntry> assigned = new List<SourceEyeRefractEmptyEntry>();
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            for (int rendererIndex = 0; rendererIndex < renderers.Length; rendererIndex++)
            {
                Renderer eyeRenderer = renderers[rendererIndex];
                Material[] materials = eyeRenderer.sharedMaterials;
                for (int slot = 0; slot < materials.Length; slot++)
                {
                    Material material = materials[slot];
                    if (!IsEyeMaterial(material)) continue;
                    float radius = material.HasProperty("_EyeballRadius")
                        ? Mathf.Max(0.0001f, material.GetFloat("_EyeballRadius")) : 0.012f;
                    foreach (KeyValuePair<int, Transform> frame in frames)
                    {
                        assigned.Add(new SourceEyeRefractEmptyEntry
                        {
                            name = frame.Value.name,
                            eyeIndex = frame.Key,
                            eyeRenderer = eyeRenderer,
                            materialSlot = slot,
                            eyeFrame = frame.Value,
                            eyeballRadius = radius
                        });
                    }
                }
            }

            if (assigned.Count == 0) return 0;
            eyes = assigned.ToArray();
            Apply();
            return eyes.Length;
        }

        private void OnEnable() { Apply(); }
        private void LateUpdate() { Apply(); }
        private void OnValidate()
        {
            if (eyes == null) eyes = new SourceEyeRefractEmptyEntry[0];
            gazeToUv = Mathf.Clamp01(gazeToUv);
        }

        private void OnDrawGizmosSelected()
        {
            if (eyes == null) return;
            for (int i = 0; i < eyes.Length; i++)
            {
                SourceEyeRefractEmptyEntry eye = eyes[i];
                if (eye == null || eye.eyeFrame == null) continue;
                float radius = Mathf.Max(0.0001f, eye.eyeballRadius);
                Gizmos.color = new Color(0.2f, 0.85f, 1f, 0.9f);
                Gizmos.DrawWireSphere(eye.eyeFrame.position, radius);
                Gizmos.DrawRay(eye.eyeFrame.position, eye.eyeFrame.forward * radius * 2f);
                Gizmos.DrawRay(eye.eyeFrame.position, eye.eyeFrame.up * radius);
                if (eye.gazeTarget != null)
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawLine(eye.eyeFrame.position, eye.gazeTarget.position);
                }
            }
        }

        private void OnDisable()
        {
            ClearAppliedRig();
        }

        private void ClearAppliedRig()
        {
            if (!hasAppliedRig || eyes == null || propertyBlock == null) return;
            for (int i = 0; i < eyes.Length; i++)
            {
                SourceEyeRefractEmptyEntry eye = eyes[i];
                if (eye == null || eye.eyeRenderer == null || eye.materialSlot < 0) continue;
                Material[] materials = eye.eyeRenderer.sharedMaterials;
                if (eye.materialSlot >= materials.Length || !IsEyeMaterial(materials[eye.materialSlot])) continue;
                eye.eyeRenderer.GetPropertyBlock(propertyBlock, eye.materialSlot);
                propertyBlock.SetFloat(UsePerEyeControlsId, 0f);
                propertyBlock.SetVector(EyeSphereValid0Id, Vector4.zero);
                propertyBlock.SetVector(EyeSphereValid1Id, Vector4.zero);
                propertyBlock.SetFloat(EyeUvModeId, materials[eye.materialSlot].GetFloat("_EyeUvMode"));
                propertyBlock.SetFloat(RaytraceSphereId, materials[eye.materialSlot].GetFloat("_RaytraceSphere"));
                eye.eyeRenderer.SetPropertyBlock(propertyBlock, eye.materialSlot);
            }
            hasAppliedRig = false;
        }

        private void Apply()
        {
            if (!enabledRig || eyes == null || eyes.Length == 0)
            {
                ClearAppliedRig();
                return;
            }
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

            for (int first = 0; first < eyes.Length; first++)
            {
                SourceEyeRefractEmptyEntry link = eyes[first];
                if (!IsUsableLink(link)) continue;

                bool alreadyApplied = false;
                for (int previous = 0; previous < first; previous++)
                {
                    if (SameLink(link, eyes[previous]))
                    {
                        alreadyApplied = true;
                        break;
                    }
                }
                if (alreadyApplied) continue;

                Material[] materials = link.eyeRenderer.sharedMaterials;
                if (link.materialSlot >= materials.Length || !IsEyeMaterial(materials[link.materialSlot])) continue;
                Material material = materials[link.materialSlot];

                Vector4[] centers = new Vector4[8];
                Vector4[] rotations = new Vector4[8];
                Vector4[] controls = new Vector4[8];
                Vector4 valid0 = Vector4.zero;
                Vector4 valid1 = Vector4.zero;
                for (int index = 0; index < 8; index++)
                {
                    centers[index] = new Vector4(0f, 0f, 0f, 0.012f);
                    rotations[index] = new Vector4(0f, 0f, 0f, 1f);
                    controls[index] = new Vector4(0f, 0f, 1f, 0f);
                }

                for (int i = 0; i < eyes.Length; i++)
                {
                    SourceEyeRefractEmptyEntry eye = eyes[i];
                    if (!SameLink(link, eye) || eye.eyeFrame == null || eye.eyeIndex < 0 || eye.eyeIndex > 7) continue;
                    int index = eye.eyeIndex;
                    Vector3 center = eye.eyeFrame.position;
                    Quaternion rotation = eye.eyeFrame.rotation;
                    centers[index] = new Vector4(center.x, center.y, center.z, Mathf.Max(0.0001f, eye.eyeballRadius));
                    rotations[index] = new Vector4(rotation.x, rotation.y, rotation.z, rotation.w);
                    Vector2 gazeOffset = GetGazeOffset(eye);
                    controls[index] = new Vector4(gazeOffset.x, gazeOffset.y, 1f, 0f);
                    SetMaskBit(index, ref valid0, ref valid1);
                }

                propertyBlock.Clear();
                link.eyeRenderer.GetPropertyBlock(propertyBlock, link.materialSlot);
                propertyBlock.SetFloat(UsePerEyeControlsId, 1f);
                propertyBlock.SetFloat(EyeUvModeId, 1f);
                propertyBlock.SetFloat(RaytraceSphereId, 1f);
                propertyBlock.SetVector(EyeSphereValid0Id, valid0);
                propertyBlock.SetVector(EyeSphereValid1Id, valid1);
                for (int index = 0; index < 8; index++)
                {
                    propertyBlock.SetVector(centerScaleIds[index], centers[index]);
                    propertyBlock.SetVector(rotationIds[index], rotations[index]);
                    propertyBlock.SetVector(irisControlIds[index], controls[index]);
                }
                link.eyeRenderer.SetPropertyBlock(propertyBlock, link.materialSlot);
            }
            hasAppliedRig = true;
        }

        private Vector2 GetGazeOffset(SourceEyeRefractEmptyEntry eye)
        {
            if (eye.gazeTarget == null || eye.eyeFrame == null) return Vector2.zero;
            Vector3 targetInEye = eye.eyeFrame.InverseTransformPoint(eye.gazeTarget.position);
            float depth = Mathf.Max(Mathf.Abs(targetInEye.z), Mathf.Max(0.001f, eye.eyeballRadius * 2f));
            return new Vector2(targetInEye.x, targetInEye.y) / depth * gazeToUv;
        }

        private static void SetMaskBit(int index, ref Vector4 valid0, ref Vector4 valid1)
        {
            int component = index & 3;
            if (index < 4) valid0[component] = 1f;
            else valid1[component] = 1f;
        }

        private static bool IsUsableLink(SourceEyeRefractEmptyEntry eye)
        {
            return eye != null && eye.eyeRenderer != null && eye.materialSlot >= 0;
        }

        private static bool SameLink(SourceEyeRefractEmptyEntry a, SourceEyeRefractEmptyEntry b)
        {
            return a != null && b != null && a.eyeRenderer == b.eyeRenderer && a.materialSlot == b.materialSlot;
        }

        private static bool IsEyeMaterial(Material material)
        {
            return material != null && material.shader != null &&
                   string.Equals(material.shader.name, "Source/EyeRefract", StringComparison.OrdinalIgnoreCase);
        }

        private static int GetConventionalEyeIndex(string objectName)
        {
            if (string.IsNullOrEmpty(objectName)) return -1;
            string key = objectName.ToLowerInvariant().Replace("_", "").Replace("-", "").Replace(" ", "");
            if (key == "eye0" || key == "lefteye" || key == "eyel") return 0;
            if (key == "eye1" || key == "righteye" || key == "eyer") return 1;
            return -1;
        }
    }
}
