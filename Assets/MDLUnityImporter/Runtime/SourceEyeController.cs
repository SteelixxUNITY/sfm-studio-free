// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Stores Source eye definitions and controls the EyeRefract shader's camera-gaze fallback.
    /// The editable Eye Controls empties are handled by SourceEyeRig.
    /// </summary>
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeController : MonoBehaviour
    {
        [SerializeField] private bool lookAtCamera = true;
        [SerializeField] private SourceEyeDefinition[] eyes = new SourceEyeDefinition[0];

        public SourceEyeDefinition[] Eyes { get { return eyes; } }
        public bool LookAtCamera
        {
            get { return lookAtCamera; }
            set { lookAtCamera = value; Apply(); }
        }

        public void Configure(SourceEyeDefinition[] definitions, bool useCamera)
        {
            eyes = definitions ?? new SourceEyeDefinition[0];
            lookAtCamera = useCamera;
            Apply();
        }

        private void OnEnable() { Apply(); }
        private void OnValidate() { Apply(); }

        private void Apply()
        {
            SourceEyeRenderer[] markers = GetComponentsInChildren<SourceEyeRenderer>(true);
            for (int i = 0; i < markers.Length; i++)
            {
                Renderer renderer = markers[i].GetComponent<Renderer>();
                if (renderer == null)
                    continue;

                MaterialPropertyBlock block = new MaterialPropertyBlock();
                renderer.GetPropertyBlock(block);
                block.SetFloat("_EyeLookAtCamera", lookAtCamera ? 1f : 0f);
                renderer.SetPropertyBlock(block);
            }
        }
    }
}
