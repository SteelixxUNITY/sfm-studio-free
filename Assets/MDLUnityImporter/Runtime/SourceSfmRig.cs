// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// The rigs of an imported SFM session (IK arms and legs, handles). The importer already baked them into the animation,
    /// so nothing has to run for playback. Switch <see cref="live"/> on to use the handles in Unity: move or animate a
    /// handle and the limb follows, solved exactly like Source Filmmaker does it.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(9000)]
    [AddComponentMenu("SFM Studio/SFM Rig")]
    public sealed class SourceSfmRig : MonoBehaviour
    {
        public enum Kind { IK, Orient, Point, Parent, Aim, Follow }

        [Serializable]
        public sealed class Constraint
        {
            public string name;
            public Kind kind;
            public bool enabled = true;
            public Transform[] targets = new Transform[0];
            public float[] weights = new float[0];
            [Tooltip("What moves: the hand or foot of an IK limb, otherwise the bone.")]
            public Transform slave;
            public Transform start, middle, pole;
            [Tooltip("Bend direction when there is no pole object, in session space.")]
            public Vector3 poleDirection = Vector3.forward;
            // SFM's stored offsets, in Source axes
            public Quaternion startOffset = Quaternion.identity, middleOffset = Quaternion.identity;
            public Vector3[] positionOffsets = new Vector3[0];
            public Quaternion[] rotationOffsets = new Quaternion[0];
            public Vector3 aimAxis = Vector3.forward;
            // Follow: takes only the position and / or rotation of its target ("override parent" in SFM)
            public bool followPosition, followRotation;
            public float positionScale = 1f;
        }

        [Tooltip("Off: the limbs play the baked animation. On: they follow the SFM handles, also when you move those yourself.")]
        public bool live;
        public List<Constraint> constraints = new List<Constraint>();

        private void LateUpdate()
        {
            if (!live) return;
            for (int i = 0; i < constraints.Count; i++)
                if (constraints[i] != null && constraints[i].enabled && constraints[i].kind != Kind.Follow) Solve(constraints[i], transform);
        }

        // Unity (x, y, z) = Source (-y, z, x)
        private static Vector3 ToSource(Vector3 v) { return new Vector3(v.z, -v.x, v.y); }
        private static Vector3 ToUnity(Vector3 v) { return new Vector3(-v.y, v.z, v.x); }

        public static bool IsUsable(Constraint c)
        {
            if (c == null || c.slave == null || c.targets == null || c.targets.Length == 0 || c.weights == null || c.weights.Length != c.targets.Length) return false;
            foreach (Transform target in c.targets) if (target == null) return false;
            return c.kind != Kind.IK || (c.start != null && c.middle != null);
        }

        private static Vector3 Goal(Constraint c)
        {
            Vector3 sum = Vector3.zero;
            float total = 0f;
            for (int i = 0; i < c.targets.Length; i++) { sum += c.targets[i].position * c.weights[i]; total += c.weights[i]; }
            return sum / Mathf.Max(total, 1e-6f);
        }

        /// <summary>Puts the constrained bones where Source Filmmaker puts them. root: the session (its axes are SFM's world).</summary>
        public static void Solve(Constraint c, Transform root)
        {
            if (!IsUsable(c)) return;
            switch (c.kind)
            {
                case Kind.IK: SolveIk(c, root); return;
                case Kind.Point:
                case Kind.Parent:
                case Kind.Orient:
                {
                    Vector3 position = Vector3.zero;
                    Quaternion rotation = Quaternion.identity;
                    float total = 0f;
                    for (int i = 0; i < c.targets.Length; i++)
                    {
                        Transform target = c.targets[i];
                        Vector3 offset = i < c.positionOffsets.Length ? c.positionOffsets[i] : Vector3.zero;
                        Quaternion turn = i < c.rotationOffsets.Length ? c.rotationOffsets[i] : Quaternion.identity;
                        position += (target.position + (c.kind == Kind.Parent ? target.rotation * offset : root.rotation * offset)) * c.weights[i];
                        total += c.weights[i];
                        rotation = i == 0 ? target.rotation * turn : Quaternion.Slerp(rotation, target.rotation * turn, c.weights[i] / Mathf.Max(total, 1e-6f));
                    }
                    if (c.kind != Kind.Orient) c.slave.position = position / Mathf.Max(total, 1e-6f);
                    if (c.kind != Kind.Point) c.slave.rotation = rotation;
                    return;
                }
                case Kind.Aim:
                {
                    Vector3 now = c.slave.rotation * c.aimAxis, wanted = Goal(c) - c.slave.position;
                    if (now.sqrMagnitude > 1e-12f && wanted.sqrMagnitude > 1e-12f) c.slave.rotation = Quaternion.FromToRotation(now, wanted) * c.slave.rotation;
                    return;
                }
                case Kind.Follow:
                {
                    // The keys on this object count from its "override parent", not from where it hangs in the hierarchy.
                    Vector3 position = c.slave.localPosition * c.positionScale;
                    Quaternion rotation = c.slave.localRotation;
                    if (c.followPosition) c.slave.position = c.targets[0].TransformPoint(position);
                    if (c.followRotation) c.slave.rotation = c.targets[0].rotation * rotation;
                    return;
                }
            }
        }

        /// <summary>
        /// SFM's two-bone IK (DmeRigIKConstraintOperator): the limb bends in the plane of the goal and the pole handle, and
        /// each bone is turned by its stored offset from that plane. Checked against the solved poses saved in SFM sessions.
        /// </summary>
        private static void SolveIk(Constraint c, Transform root)
        {
            Quaternion fromWorld = Quaternion.Inverse(root.rotation);
            Vector3 a = c.start.position, goal = Goal(c);
            float upper = Vector3.Distance(a, c.middle.position), lower = Vector3.Distance(c.middle.position, c.slave.position);
            Vector3 along = goal - a;
            float reach = along.magnitude;
            if (upper < 1e-7f || lower < 1e-7f || reach < 1e-7f) return;
            along /= reach;
            Vector3 towards = c.pole != null ? c.pole.position - a : root.rotation * c.poleDirection;
            Vector3 normal = Vector3.Cross(along, towards);
            if (normal.sqrMagnitude < 1e-12f * Mathf.Max(towards.sqrMagnitude, 1e-12f)) normal = Vector3.Cross(along, c.middle.position - a);
            if (normal.sqrMagnitude < 1e-14f) normal = Vector3.Cross(along, Mathf.Abs(along.y) < 0.9f ? Vector3.up : Vector3.right);
            normal.Normalize();

            float span = Mathf.Clamp(reach, Mathf.Abs(upper - lower), upper + lower);
            float cos = Mathf.Clamp((upper * upper + span * span - lower * lower) / (2f * upper * Mathf.Max(span, 1e-7f)), -1f, 1f);
            Vector3 side = Vector3.Cross(normal, along); // towards the pole
            Vector3 elbow = a + (along * cos + side * Mathf.Sqrt(1f - cos * cos)) * upper, end = a + along * span;

            c.start.rotation = root.rotation * Joint(fromWorld * (elbow - a), fromWorld * normal, c.startOffset);
            c.middle.rotation = root.rotation * Joint(fromWorld * (end - elbow), fromWorld * normal, c.middleOffset);
        }

        /// <summary>SFM's joint axes: x along the bone, y across the bend plane, then the stored offset. Session space, Unity axes.</summary>
        private static Quaternion Joint(Vector3 along, Vector3 normal, Quaternion offset)
        {
            // Mirroring the axes turns a cross product around, so Unity's plane normal is minus Source's.
            Vector3 x = ToSource(along).normalized, y = ToSource(normal).normalized, z = Vector3.Cross(x, y);
            Matrix4x4 o = Matrix4x4.Rotate(offset); // plain quaternion maths: the same in both systems
            Vector3 forward = x * o.m00 + y * o.m10 + z * o.m20, up = x * o.m02 + y * o.m12 + z * o.m22;
            return Quaternion.LookRotation(ToUnity(forward), ToUnity(up));
        }
    }
}
