// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeMaterialControl : MonoBehaviour
    {
        [SerializeField] private int eyeIndex = -1;
        [SerializeField] private Vector3 restLocalPosition;
        [SerializeField] private Quaternion restLocalRotation = Quaternion.identity;
        [SerializeField] private Vector3 restLocalScale = Vector3.one;
        [SerializeField, Min(0.01f)] private float positionToUv = 4f;
        [SerializeField, Range(0.05f, 0.25f)] private float minimumSize = 0.05f;
        [SerializeField, Range(1f, 8f)] private float maximumSize = 8.0f;

        public int EyeIndex { get { return eyeIndex; } }
        public float PositionToUv { get { return positionToUv; } set { positionToUv = Mathf.Max(0.01f, value); } }

        public Vector2 UvOffset
        {
            get
            {
                Vector3 delta = transform.localPosition - restLocalPosition;
                Vector3 right = restLocalRotation * Vector3.right;
                Vector3 up = restLocalRotation * Vector3.up;
                return new Vector2(Vector3.Dot(delta, right), Vector3.Dot(delta, up)) * positionToUv;
            }
        }

        public float Size
        {
            get
            {
                float restX = Mathf.Max(0.0001f, Mathf.Abs(restLocalScale.x));
                float restY = Mathf.Max(0.0001f, Mathf.Abs(restLocalScale.y));
                float currentX = Mathf.Abs(transform.localScale.x) / restX;
                float currentY = Mathf.Abs(transform.localScale.y) / restY;
                return Mathf.Clamp((currentX + currentY) * 0.5f, minimumSize, maximumSize);
            }
        }

        public float RotationDegrees
        {
            get { return Mathf.DeltaAngle(restLocalRotation.eulerAngles.z, transform.localRotation.eulerAngles.z); }
        }

        public void Configure(int index, Vector3 restPosition, Quaternion restRotation, Vector3 restScale, float uvMultiplier)
        {
            eyeIndex = index;
            restLocalPosition = restPosition;
            restLocalRotation = restRotation;
            restLocalScale = restScale == Vector3.zero ? Vector3.one : restScale;
            positionToUv = Mathf.Clamp(uvMultiplier, 4f, 80f);
        }
    }
}
