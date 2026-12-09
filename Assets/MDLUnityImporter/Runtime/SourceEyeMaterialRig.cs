// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using UnityEngine;

namespace MdlUnityImporter
{
    [Serializable]
    public sealed class SourceEyeMaterialLink
    {
        public Renderer renderer;
        public int materialSlot = -1;
    }

    [Serializable]
    public sealed class SourceEyeMaterialRigEntry
    {
        public string name;
        public int eyeIndex = -1;
        public Transform control;
        public Transform pupilTarget;
        public Vector3 pupilRestLocalPosition;
        public SourceEyeMaterialLink[] links = new SourceEyeMaterialLink[0];
    }

    [DefaultExecutionOrder(1100)]
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeMaterialRig : MonoBehaviour
    {
        [SerializeField] private bool enabledRig = true;
        [SerializeField] private bool followEyeAim = true;
        [SerializeField, Range(0f, 0.5f)] private float aimToUv = 0.35f;
        [SerializeField, Range(0f, 2f)] private float aimSizeInfluence = 0f;
        [SerializeField] private bool usePupilTargets = true;
        [SerializeField, Range(0.1f, 20f)] private float pupilTargetToUv = 4f;
        [SerializeField] private Transform[] pupilTargets = new Transform[0];
        [SerializeField] private Vector3[] pupilTargetRestLocalPositions = new Vector3[0];
        [SerializeField] private int[] pupilTargetInstanceIds = new int[0];
        [SerializeField] private SourceEyeMaterialRigEntry[] eyes = new SourceEyeMaterialRigEntry[0];

        // Unity objects cannot be constructed in a MonoBehaviour field initializer.
        // This component is also ExecuteAlways and may be created while importing MDLs.
        private MaterialPropertyBlock propertyBlock;
        private static readonly int[] eyeSphereCenterScalePropertyIds =
        {
            Shader.PropertyToID("_EyeSphereCenterScale0"), Shader.PropertyToID("_EyeSphereCenterScale1"),
            Shader.PropertyToID("_EyeSphereCenterScale2"), Shader.PropertyToID("_EyeSphereCenterScale3"),
            Shader.PropertyToID("_EyeSphereCenterScale4"), Shader.PropertyToID("_EyeSphereCenterScale5"),
            Shader.PropertyToID("_EyeSphereCenterScale6"), Shader.PropertyToID("_EyeSphereCenterScale7")
        };
        private static readonly int[] eyeSphereRotationPropertyIds =
        {
            Shader.PropertyToID("_EyeSphereRotation0"), Shader.PropertyToID("_EyeSphereRotation1"),
            Shader.PropertyToID("_EyeSphereRotation2"), Shader.PropertyToID("_EyeSphereRotation3"),
            Shader.PropertyToID("_EyeSphereRotation4"), Shader.PropertyToID("_EyeSphereRotation5"),
            Shader.PropertyToID("_EyeSphereRotation6"), Shader.PropertyToID("_EyeSphereRotation7")
        };
        private static readonly int eyeSphereValid0PropertyId = Shader.PropertyToID("_EyeSphereValid0");
        private static readonly int eyeSphereValid1PropertyId = Shader.PropertyToID("_EyeSphereValid1");
        private readonly Vector4[] controlCache = new Vector4[8];
        private readonly Matrix4x4[] eyeLocalToWorldCache = new Matrix4x4[8];
        private readonly bool[] eyeSphereFrameValidCache = new bool[8];
        private readonly int[] cacheRendererIds = new int[8];
        private int lastControlHash;
        private bool hasControlHash;

        public bool EnabledRig { get { return enabledRig; } set { enabledRig = value; } }
        public bool FollowEyeAim { get { return followEyeAim; } set { followEyeAim = value; } }
        public float AimToUv { get { return aimToUv; } set { aimToUv = Mathf.Clamp(value, 0f, 0.5f); } }
        public bool UsePupilTargets { get { return usePupilTargets; } set { usePupilTargets = value; } }
        public float PupilTargetToUv { get { return pupilTargetToUv; } set { pupilTargetToUv = Mathf.Max(0.1f, value); } }
        public SourceEyeMaterialRigEntry[] Eyes { get { return eyes; } }
        public Transform[] PupilTargets { get { return pupilTargets; } }

        public void Configure(SourceEyeMaterialRigEntry[] entries)
        {
            eyes = entries ?? new SourceEyeMaterialRigEntry[0];
            EnsurePupilTargetArrays(eyes.Length, true);
            Apply(true);
        }

        public void ConfigurePupilTargets(Transform[] targets, bool captureNeutral)
        {
            pupilTargets = targets ?? new Transform[0];
            EnsurePupilTargetArrays(pupilTargets.Length, captureNeutral);
            for (int i = 0; i < eyes.Length && i < pupilTargets.Length; i++)
                if (eyes[i] != null)
                    eyes[i].pupilTarget = pupilTargets[i];
            Apply(true);
        }

        public void CapturePupilNeutral()
        {
            EnsurePupilTargetArrays(pupilTargets != null ? pupilTargets.Length : 0, true);
        }

        private void OnEnable() { EnsurePupilTargetArrays(pupilTargets != null ? pupilTargets.Length : 0, false); Apply(true); }
        private void OnValidate() { EnsurePupilTargetArrays(pupilTargets != null ? pupilTargets.Length : 0, false); Apply(true); }
        private void LateUpdate() { Apply(false); }

        private void EnsurePupilTargetArrays(int count, bool captureNew)
        {
            if (pupilTargets == null) pupilTargets = new Transform[0];

            if (pupilTargetRestLocalPositions == null || pupilTargetRestLocalPositions.Length != pupilTargets.Length)
            {
                Vector3[] oldPositions = pupilTargetRestLocalPositions;
                pupilTargetRestLocalPositions = new Vector3[pupilTargets.Length];
                int copy = oldPositions == null ? 0 : Mathf.Min(oldPositions.Length, pupilTargetRestLocalPositions.Length);
                for (int i = 0; i < copy; i++) pupilTargetRestLocalPositions[i] = oldPositions[i];
            }

            if (pupilTargetInstanceIds == null || pupilTargetInstanceIds.Length != pupilTargets.Length)
            {
                int[] oldIds = pupilTargetInstanceIds;
                pupilTargetInstanceIds = new int[pupilTargets.Length];
                int copy = oldIds == null ? 0 : Mathf.Min(oldIds.Length, pupilTargetInstanceIds.Length);
                for (int i = 0; i < copy; i++) pupilTargetInstanceIds[i] = oldIds[i];
            }

            for (int i = 0; i < pupilTargets.Length; i++)
            {
                Transform target = pupilTargets[i];
                int id = target != null ? target.GetInstanceID() : 0;
                if (captureNew || pupilTargetInstanceIds[i] != id)
                {
                    pupilTargetRestLocalPositions[i] = target != null ? target.localPosition : Vector3.zero;
                    pupilTargetInstanceIds[i] = id;
                }
            }
        }

        private Vector2 GetPupilTargetOffset(int index)
        {
            if (!usePupilTargets || pupilTargets == null || index < 0 || index >= pupilTargets.Length)
                return Vector2.zero;
            Transform target = pupilTargets[index];
            if (target == null || pupilTargetRestLocalPositions == null || index >= pupilTargetRestLocalPositions.Length)
                return Vector2.zero;
            Vector3 delta = target.localPosition - pupilTargetRestLocalPositions[index];
            return new Vector2(delta.x, delta.y) * pupilTargetToUv;
        }

        private void Apply(bool force)
        {
            if (!enabledRig || eyes == null) return;
            if (propertyBlock == null) propertyBlock = new MaterialPropertyBlock();

            SourceEyeRig eyeRig = GetComponent<SourceEyeRig>();
            int controlHash = 17;
            for (int i = 0; i < eyes.Length; i++)
            {
                SourceEyeMaterialRigEntry entry = eyes[i];
                if (entry == null || entry.control == null) continue;
                SourceEyeMaterialControl control = entry.control.GetComponent<SourceEyeMaterialControl>();
                if (control == null) continue;

                Vector2 offset = control.UvOffset + GetPupilTargetOffset(i);
                float size = control.Size;
                float rotationDegrees = control.RotationDegrees;
                if (followEyeAim && eyeRig != null)
                {
                    Vector2 aim = eyeRig.GetMaterialAimUv(i);
                    offset += aim * aimToUv;
                    size *= 1f + aim.magnitude * aimSizeInfluence;
                }
                Matrix4x4 eyeLocalToWorld = GetEyeLocalToWorld(eyeRig, i, entry);
                unchecked
                {
                    controlHash = controlHash * 31 + entry.eyeIndex;
                    controlHash = controlHash * 31 + Mathf.RoundToInt(offset.x * 100000f);
                    controlHash = controlHash * 31 + Mathf.RoundToInt(offset.y * 100000f);
                    controlHash = controlHash * 31 + Mathf.RoundToInt(size * 100000f);
                    controlHash = controlHash * 31 + Mathf.RoundToInt(rotationDegrees * 1000f);
                    for (int row = 0; row < 4; row++)
                        for (int column = 0; column < 4; column++)
                            controlHash = controlHash * 31 + Mathf.RoundToInt(eyeLocalToWorld[row, column] * 10000f);
                }

                if (entry.links == null) continue;
                for (int j = 0; j < entry.links.Length; j++)
                {
                    SourceEyeMaterialLink link = entry.links[j];
                    if (link == null || link.renderer == null) continue;
                    Material[] materials = link.renderer.sharedMaterials;
                    if (link.materialSlot < 0 || link.materialSlot >= materials.Length) continue;
                    Material material = materials[link.materialSlot];
                    if (material == null || material.shader == null ||
                        !string.Equals(material.shader.name, "Source/EyeRefract", StringComparison.OrdinalIgnoreCase)) continue;
                    unchecked
                    {
                        controlHash = controlHash * 31 + material.GetInstanceID();
                        if (material.HasProperty("_EyeUvMode"))
                            controlHash = controlHash * 31 + Mathf.RoundToInt(material.GetFloat("_EyeUvMode") * 1000f);
                        if (material.HasProperty("_IrisSize"))
                            controlHash = controlHash * 31 + Mathf.RoundToInt(material.GetFloat("_IrisSize") * 1000f);
                        if (material.HasProperty("_IrisRotation"))
                            controlHash = controlHash * 31 + Mathf.RoundToInt(material.GetFloat("_IrisRotation") * 1000f);
                        if (material.HasProperty("_IrisOffset"))
                        {
                            Vector4 baseOffset = material.GetVector("_IrisOffset");
                            controlHash = controlHash * 31 + Mathf.RoundToInt(baseOffset.x * 100000f);
                            controlHash = controlHash * 31 + Mathf.RoundToInt(baseOffset.y * 100000f);
                        }
                    }
                }
            }
            if (!force && hasControlHash && controlHash == lastControlHash) return;
            lastControlHash = controlHash;
            hasControlHash = true;

            for (int i = 0; i < eyes.Length; i++)
            {
                SourceEyeMaterialRigEntry entry = eyes[i];
                if (entry == null || entry.control == null || entry.links == null) continue;
                SourceEyeMaterialControl control = entry.control.GetComponent<SourceEyeMaterialControl>();
                if (control == null) continue;

                Vector2 ownOffset = control.UvOffset + GetPupilTargetOffset(i);
                float ownSize = control.Size;
                float ownRotation = control.RotationDegrees * Mathf.Deg2Rad;
                if (followEyeAim && eyeRig != null)
                {
                    Vector2 aim = eyeRig.GetMaterialAimUv(i);
                    ownOffset += aim * aimToUv;
                    ownSize *= 1f + aim.magnitude * aimSizeInfluence;
                }

                for (int j = 0; j < entry.links.Length; j++)
                {
                    SourceEyeMaterialLink link = entry.links[j];
                    if (link == null || link.renderer == null) continue;
                    Material[] sharedMaterials = link.renderer.sharedMaterials;
                    if (link.materialSlot < 0 || link.materialSlot >= sharedMaterials.Length) continue;
                    Material material = sharedMaterials[link.materialSlot];
                    if (material == null || material.shader == null ||
                        !string.Equals(material.shader.name, "Source/EyeRefract", StringComparison.OrdinalIgnoreCase)) continue;

                    for (int k = 0; k < controlCache.Length; k++)
                    {
                        controlCache[k] = new Vector4(0f, 0f, 1f, 0f);
                        cacheRendererIds[k] = 0;
                        eyeLocalToWorldCache[k] = Matrix4x4.identity;
                        eyeSphereFrameValidCache[k] = false;
                    }

                    for (int k = 0; k < eyes.Length; k++)
                    {
                        SourceEyeMaterialRigEntry other = eyes[k];
                        if (other == null || other.control == null || other.links == null ||
                            other.eyeIndex < 0 || other.eyeIndex >= controlCache.Length) continue;
                        bool sameSlot = false;
                        for (int q = 0; q < other.links.Length; q++)
                        {
                            SourceEyeMaterialLink otherLink = other.links[q];
                            if (otherLink != null && otherLink.renderer == link.renderer && otherLink.materialSlot == link.materialSlot)
                            {
                                sameSlot = true;
                                break;
                            }
                        }
                        if (!sameSlot) continue;

                        SourceEyeMaterialControl otherControl = other.control.GetComponent<SourceEyeMaterialControl>();
                        if (otherControl == null) continue;
                        Vector2 offset = otherControl.UvOffset + GetPupilTargetOffset(k);
                        float size = otherControl.Size;
                        float rotation = otherControl.RotationDegrees * Mathf.Deg2Rad;
                        if (followEyeAim && eyeRig != null)
                        {
                            Vector2 aim = eyeRig.GetMaterialAimUv(k);
                            offset += aim * aimToUv;
                            size *= 1f + aim.magnitude * aimSizeInfluence;
                        }
                        controlCache[other.eyeIndex] = new Vector4(offset.x, offset.y, size, rotation);
                        eyeLocalToWorldCache[other.eyeIndex] = GetEyeLocalToWorld(eyeRig, k, other);
                        eyeSphereFrameValidCache[other.eyeIndex] = true;
                    }

                    propertyBlock.Clear();
                    link.renderer.GetPropertyBlock(propertyBlock, link.materialSlot);
                    propertyBlock.SetFloat("_UsePerEyeControls", 1f);
                    // Keep the material's inspector values as the base settings. The shader
                    // adds the per-eye control values as offsets/scales/rotation deltas. In
                    // particular, preserve MeshUVStable so stretched meshes do not lose the iris.
                    propertyBlock.SetVector("_IrisOffset", material.GetVector("_IrisOffset"));
                    propertyBlock.SetFloat("_IrisSize", material.GetFloat("_IrisSize"));
                    propertyBlock.SetFloat("_IrisRotation", material.GetFloat("_IrisRotation"));
                    propertyBlock.SetVector("_IrisControl0", controlCache[0]);
                    propertyBlock.SetVector("_IrisControl1", controlCache[1]);
                    propertyBlock.SetVector("_IrisControl2", controlCache[2]);
                    propertyBlock.SetVector("_IrisControl3", controlCache[3]);
                    propertyBlock.SetVector("_IrisControl4", controlCache[4]);
                    propertyBlock.SetVector("_IrisControl5", controlCache[5]);
                    propertyBlock.SetVector("_IrisControl6", controlCache[6]);
                    propertyBlock.SetVector("_IrisControl7", controlCache[7]);
                    Vector4 valid0 = Vector4.zero;
                    Vector4 valid1 = Vector4.zero;
                    float eyeRadius = material.HasProperty("_EyeballRadius")
                        ? Mathf.Max(0.0001f, material.GetFloat("_EyeballRadius")) : 0.012f;
                    for (int k = 0; k < eyeSphereCenterScalePropertyIds.Length; k++)
                    {
                        Matrix4x4 eyeFrame = eyeLocalToWorldCache[k];
                        Vector3 frameUp = eyeFrame.MultiplyVector(Vector3.up);
                        Vector3 frameForward = eyeFrame.MultiplyVector(Vector3.forward);
                        Quaternion frameRotation = Quaternion.LookRotation(frameForward, frameUp);
                        Vector3 center = eyeFrame.MultiplyPoint3x4(Vector3.zero);
                        propertyBlock.SetVector(eyeSphereCenterScalePropertyIds[k],
                            new Vector4(center.x, center.y, center.z, eyeRadius));
                        propertyBlock.SetVector(eyeSphereRotationPropertyIds[k],
                            new Vector4(frameRotation.x, frameRotation.y, frameRotation.z, frameRotation.w));
                        if (eyeSphereFrameValidCache[k])
                        {
                            if (k < 4) valid0[k] = 1f;
                            else valid1[k - 4] = 1f;
                        }
                    }
                    propertyBlock.SetVector(eyeSphereValid0PropertyId, valid0);
                    propertyBlock.SetVector(eyeSphereValid1PropertyId, valid1);
                    link.renderer.SetPropertyBlock(propertyBlock, link.materialSlot);
                }
            }
        }

        private static Matrix4x4 GetEyeLocalToWorld(SourceEyeRig eyeRig, int index, SourceEyeMaterialRigEntry entry)
        {
            if (eyeRig != null && eyeRig.Eyes != null && index >= 0 && index < eyeRig.Eyes.Length)
            {
                SourceEyeRigEntry eye = eyeRig.Eyes[index];
                if (eye != null)
                {
                    Transform parent = eye.bone != null ? eye.bone : eye.followParent;
                    if (parent != null)
                    {
                        Vector3 forward = eye.restForwardLocal.sqrMagnitude > 1e-8f
                            ? eye.restForwardLocal.normalized : Vector3.forward;
                        Vector3 up = eye.restUpLocal.sqrMagnitude > 1e-8f
                            ? eye.restUpLocal.normalized : Vector3.up;
                        up = Vector3.ProjectOnPlane(up, forward);
                        if (up.sqrMagnitude < 1e-8f) up = Vector3.up;
                        Matrix4x4 eyeFrame = Matrix4x4.TRS(eye.restCenterLocal,
                            Quaternion.LookRotation(forward, up.normalized), Vector3.one);
                        return parent.localToWorldMatrix * eyeFrame;
                    }
                }
            }

            Transform control = entry != null ? entry.control : null;
            if (control == null) return Matrix4x4.identity;
            Matrix4x4 localFrame = Matrix4x4.TRS(control.localPosition, control.localRotation, Vector3.one);
            Matrix4x4 localToWorld = control.parent != null
                ? control.parent.localToWorldMatrix * localFrame
                : Matrix4x4.TRS(control.position, control.rotation, Vector3.one);
            return localToWorld;
        }
    }
}
