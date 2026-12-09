// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Editable Source 1 control points for imported particle prefabs.
    /// Move or animate the child transforms to drive particle systems bound to those points.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Source PCF/Control Point Rig")]
    public sealed class SourceParticleControlPointRig : MonoBehaviour
    {
        [Serializable]
        public sealed class ControlPoint
        {
            public int index;
            public Transform transform;
        }

        [SerializeField] private List<ControlPoint> controlPoints = new List<ControlPoint>();

        private void OnEnable() { RefreshControlPointReferences(); }
        private void OnValidate() { RefreshControlPointReferences(); }

        public IReadOnlyList<ControlPoint> ControlPoints { get { return controlPoints; } }

        public Transform GetControlPointTransform(int index)
        {
            Transform point;
            return TryGetControlPointTransform(index, out point) ? point : transform;
        }

        public bool TryGetControlPointTransform(int index, out Transform point)
        {
            if (controlPoints != null)
            {
                for (int i = 0; i < controlPoints.Count; i++)
                {
                    ControlPoint entry = controlPoints[i];
                    if (entry != null && entry.index == index && entry.transform != null)
                    {
                        point = entry.transform;
                        return true;
                    }
                }
            }

            // Repair stale or missing serialized links after users reorganize the hierarchy.
            RefreshControlPointReferences();
            if (controlPoints != null)
            {
                for (int i = 0; i < controlPoints.Count; i++)
                {
                    ControlPoint entry = controlPoints[i];
                    if (entry != null && entry.index == index && entry.transform != null)
                    {
                        point = entry.transform;
                        return true;
                    }
                }
            }
            point = null;
            return false;
        }

        public void RefreshControlPointReferences()
        {
            Transform[] descendants = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < descendants.Length; i++)
            {
                Transform child = descendants[i];
                const string prefix = "controlPoint";
                if (child == transform || !child.name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                int index;
                if (!int.TryParse(child.name.Substring(prefix.Length), out index) || index < 0 || index > 63) continue;
                RegisterControlPoint(index, child);
            }
        }

        public void RegisterControlPoint(int index, Transform point)
        {
            if (point == null) return;
            if (controlPoints == null) controlPoints = new List<ControlPoint>();
            for (int i = 0; i < controlPoints.Count; i++)
            {
                if (controlPoints[i] == null || controlPoints[i].index != index) continue;
                controlPoints[i].transform = point;
                return;
            }
            controlPoints.Add(new ControlPoint { index = index, transform = point });
        }

        public Vector3 GetControlPointPosition(int index)
        {
            return GetControlPointTransform(index).position;
        }

        public Quaternion GetControlPointRotation(int index)
        {
            return GetControlPointTransform(index).rotation;
        }

        public void SetControlPointPosition(int index, Vector3 worldPosition)
        {
            GetControlPointTransform(index).position = worldPosition;
        }

        public void SetControlPointRotation(int index, Quaternion worldRotation)
        {
            GetControlPointTransform(index).rotation = worldRotation;
        }

        public void SetControlPointPose(int index, Vector3 worldPosition, Quaternion worldRotation)
        {
            Transform point = GetControlPointTransform(index);
            point.SetPositionAndRotation(worldPosition, worldRotation);
        }

        public Vector3 GetControlPointLocalPosition(int index)
        {
            return GetControlPointTransform(index).localPosition;
        }

        public Quaternion GetControlPointLocalRotation(int index)
        {
            return GetControlPointTransform(index).localRotation;
        }

        public void SetControlPointLocalPose(int index, Vector3 localPosition, Quaternion localRotation)
        {
            Transform point = GetControlPointTransform(index);
            point.localPosition = localPosition;
            point.localRotation = localRotation;
        }

        /// <summary>Converts Source's X-forward, Y-left, Z-up vector into Unity's Z-forward, X-right, Y-up coordinates.</summary>
        public static Vector3 SourceVectorToUnity(Vector3 sourceVector, float sourceUnitsToMeters = 0.01f)
        {
            return new Vector3(-sourceVector.y, sourceVector.z, sourceVector.x) * sourceUnitsToMeters;
        }

        /// <summary>Converts a Source Z-up control-point rotation to Unity's Y-up coordinates.</summary>
        public static Quaternion SourceRotationToUnity(Quaternion sourceRotation)
        {
            Vector3 forward = SourceVectorToUnity(sourceRotation * Vector3.right, 1f);
            Vector3 up = SourceVectorToUnity(sourceRotation * Vector3.forward, 1f);
            return Quaternion.LookRotation(forward, up);
        }
    }
}
