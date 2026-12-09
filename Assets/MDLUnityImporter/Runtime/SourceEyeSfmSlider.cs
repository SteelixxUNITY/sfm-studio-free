// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    [DisallowMultipleComponent]
    [ExecuteAlways]
    public sealed class SourceEyeSfmSlider : MonoBehaviour
    {
        [SerializeField] private SourceEyeSfmControlAxis axis;
        [SerializeField] private Vector3 restLocalPosition;
        [SerializeField] private float minValue = -1f;
        [SerializeField] private float maxValue = 1f;
        [SerializeField] private float minCoordinate = -0.2f;
        [SerializeField] private float maxCoordinate = 0.2f;

        public SourceEyeSfmControlAxis Axis { get { return axis; } }

        public float Value
        {
            get
            {
                float coordinate = axis == SourceEyeSfmControlAxis.Vertical
                    ? transform.localPosition.y
                    : transform.localPosition.x;
                float min = axis == SourceEyeSfmControlAxis.Vertical ? restLocalPosition.y + minCoordinate : restLocalPosition.x + minCoordinate;
                float max = axis == SourceEyeSfmControlAxis.Vertical ? restLocalPosition.y + maxCoordinate : restLocalPosition.x + maxCoordinate;
                return Mathf.Lerp(minValue, maxValue, Mathf.InverseLerp(min, max, coordinate));
            }
        }

        public void Configure(SourceEyeSfmControlAxis controlAxis, Vector3 restPosition,
            float valueMin, float valueMax, float coordinateMin, float coordinateMax)
        {
            axis = controlAxis;
            restLocalPosition = restPosition;
            minValue = valueMin;
            maxValue = valueMax;
            minCoordinate = coordinateMin;
            maxCoordinate = coordinateMax;
        }

        public void SetValue(float value)
        {
            float t = Mathf.InverseLerp(minValue, maxValue, value);
            float coordinate = Mathf.Lerp(minCoordinate, maxCoordinate, t);
            Vector3 pos = transform.localPosition;
            if (axis == SourceEyeSfmControlAxis.Vertical)
                pos.y = restLocalPosition.y + coordinate;
            else
                pos.x = restLocalPosition.x + coordinate;
            transform.localPosition = pos;
        }

        private void OnDrawGizmos()
        {
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireSphere(Vector3.zero, 0.018f);
            Vector3 a = axis == SourceEyeSfmControlAxis.Vertical ? Vector3.up : Vector3.right;
            Gizmos.DrawLine(a * minCoordinate, a * maxCoordinate);
        }
    }
}
