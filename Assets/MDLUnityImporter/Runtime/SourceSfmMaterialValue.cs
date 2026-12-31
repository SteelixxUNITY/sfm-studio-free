// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// One material setting that is animated inside an SFM session ($alpha, $color, $selfillumtint, $phongboost ...).
    /// The session's animation clip changes <see cref="value"/>; this puts it on the material slots it belongs to, only
    /// for this model, without touching the material asset. Unity's own material curves would change every slot at once.
    /// </summary>
    [ExecuteAlways]
    [AddComponentMenu("")]
    public sealed class SourceSfmMaterialValue : MonoBehaviour
    {
        public Renderer[] renderers = new Renderer[0];
        public int[] slots = new int[0];
        [Tooltip("Shader property this drives.")]
        public string property;
        [Tooltip("Which parts of the property are animated; the others keep the material's value.")]
        public bool x = true, y, z, w;
        [Tooltip("A single number instead of a colour or vector.")]
        public bool single = true;
        public Vector4 value;

        private static MaterialPropertyBlock block;

        private void LateUpdate() { Apply(); }
        private void OnDidApplyAnimationProperties() { Apply(); }

        private void OnDisable()
        {
            for (int i = 0; i < renderers.Length && i < slots.Length; i++)
                if (renderers[i] != null) renderers[i].SetPropertyBlock(null, slots[i]);
        }

        public void Apply()
        {
            if (!isActiveAndEnabled || string.IsNullOrEmpty(property)) return;
            if (block == null) block = new MaterialPropertyBlock();
            for (int i = 0; i < renderers.Length && i < slots.Length; i++)
            {
                Renderer target = renderers[i];
                if (target == null) continue;
                // A slot's own block hides the renderer's (it holds the map's ambient light), so start from both.
                target.GetPropertyBlock(block, slots[i]);
                if (block.isEmpty) target.GetPropertyBlock(block);
                if (single) block.SetFloat(property, value.x);
                else
                {
                    Vector4 result = value;
                    if (!(x && y && z && w))
                    {
                        Material[] materials = target.sharedMaterials;
                        Material material = slots[i] < materials.Length ? materials[slots[i]] : null;
                        if (material == null || !material.HasProperty(property)) continue;
                        // colours are stored in gamma; shaders (and property blocks set as vectors) want linear
                        Color c = material.GetColor(property);
                        if (QualitySettings.activeColorSpace == ColorSpace.Linear) c = c.linear;
                        Vector4 own = block.HasVector(property) ? block.GetVector(property) : new Vector4(c.r, c.g, c.b, c.a);
                        result = new Vector4(x ? value.x : own.x, y ? value.y : own.y, z ? value.z : own.z, w ? value.w : own.w);
                    }
                    block.SetVector(property, result);
                }
                target.SetPropertyBlock(block, slots[i]);
            }
        }
    }
}
