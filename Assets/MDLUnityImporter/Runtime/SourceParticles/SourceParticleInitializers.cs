// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;
using M = MdlUnityImporter.SourceParticleMath;

namespace MdlUnityImporter
{
    /// <summary>CPathParameters plus CParticleCollection::CalculatePathValues.</summary>
    internal struct SourcePathParameters
    {
        public int startCp;
        public int endCp;
        public int bulgeControl;
        public float bulge;
        public float midPoint;

        public static SourcePathParameters Read(SourcePcfFunction f)
        {
            return new SourcePathParameters
            {
                startCp = f.GetInt("start control point number", 0),
                endCp = f.GetInt("end control point number", 0),
                bulgeControl = f.GetInt("bulge control 0=random 1=orientation of start pnt 2=orientation of end point", 0),
                bulge = f.GetFloat("bulge", 0f),
                midPoint = f.GetFloat("mid point position", 0.5f)
            };
        }

        public void Calculate(SourceParticleCollection c, float time, out Vector3 start, out Vector3 mid, out Vector3 end)
        {
            int s = Mathf.Clamp(startCp, 0, SourceParticleCollection.MaxControlPoints - 1);
            int e = Mathf.Clamp(endCp, 0, SourceParticleCollection.MaxControlPoints - 1);
            start = c.GetControlPointAtTime(s, time);
            end = c.GetControlPointAtTime(e, time);
            mid = Vector3.LerpUnclamped(start, end, midPoint);
            if (bulge != 0f)
            {
                Vector3 direction;
                switch (bulgeControl)
                {
                    case 1: direction = c.GetControlPoint(s).forward; break;
                    case 2: direction = c.GetControlPoint(e).forward; break;
                    default:
                        direction = c.RandomVector(-1f, 1f);
                        if (direction.sqrMagnitude > 1e-8f) direction.Normalize();
                        break;
                }
                float length = (end - start).magnitude;
                mid += direction * (bulge * length);
            }
        }

        /// <summary>Quadratic bezier used by all Source path functions.</summary>
        public static Vector3 Evaluate(Vector3 start, Vector3 mid, Vector3 end, float t)
        {
            Vector3 l0 = start + (mid - start) * t;
            Vector3 l1 = mid + (end - mid) * t;
            return l0 + (l1 - l0) * t;
        }
    }

    internal static class SourceParticleInitializers
    {
        public static void Register(Dictionary<string, Func<SourceInitializerFunction>> r)
        {
            r["Position Within Sphere Random"] = () => new PositionWithinSphere();
            r["Position Within Box Random"] = () => new PositionWithinBox();
            r["Position Modify Offset Random"] = () => new PositionOffset();
            r["Position Modify Warp Random"] = () => new PositionWarp();
            r["Position Along Path Random"] = () => new PositionAlongPathRandom();
            r["Position Along Path Sequential"] = () => new PositionAlongPathSequential();
            r["Position Along Ring"] = () => new PositionAlongRing();
            r["Position From Parent Particles"] = () => new PositionFromParent();
            r["Position from Parent Cache"] = () => new PositionFromParentCache();
            r["Position on Model Random"] = () => new PositionOnModel();
            r["Position In CP Hierarchy"] = () => new PositionInCpHierarchy();
            r["Position Place On Ground"] = () => new PositionPlaceOnGround();
            r["Lifetime Random"] = () => new LifetimeRandom();
            r["Lifetime From Sequence"] = () => new LifetimeFromSequence();
            r["Lifetime Pre-Age Noise"] = () => new LifetimePreAgeNoise();
            r["Radius Random"] = () => new RadiusRandom();
            r["Color Random"] = () => new ColorRandom();
            r["Alpha Random"] = () => new AlphaRandom();
            r["Rotation Random"] = () => new RotationRandom(M.AttrRotation, "rotation_initial", "rotation_offset_min", "rotation_offset_max", "rotation_random_exponent", false);
            r["Rotation Yaw Random"] = () => new RotationRandom(M.AttrYaw, "yaw_initial", "yaw_offset_min", "yaw_offset_max", "yaw_random_exponent", false);
            r["Rotation Speed Random"] = () => new RotationRandom(M.AttrRotationSpeed, "rotation_speed_constant", "rotation_speed_random_min", "rotation_speed_random_max", "rotation_speed_random_exponent", true);
            r["Rotation Yaw Flip Random"] = () => new RotationYawFlip();
            r["Sequence Random"] = () => new SequenceRandom(M.AttrSequence);
            r["Sequence Two Random"] = () => new SequenceRandom(M.AttrSequence1);
            r["Trail Length Random"] = () => new TrailLengthRandom();
            r["Velocity Random"] = () => new VelocityRandom();
            r["Velocity Noise"] = () => new VelocityNoise();
            r["Velocity Inherit from Control Point"] = () => new VelocityInherit();
            r["Remap Initial Scalar"] = () => new RemapInitialScalar();
            r["Remap Initial Distance to Control Point to Scalar"] = () => new RemapInitialDistance();
            r["Remap Noise to Scalar"] = () => new RemapNoiseToScalar();
            r["Remap Control Point to Scalar"] = () => new RemapControlPointToScalarInit();
            r["Remap Control Point to Vector"] = () => new RemapControlPointToVectorInit();
            r["Scalar Random"] = () => new ScalarRandom();
            r["Vector Random"] = () => new VectorRandom();
            r["Inherit Initial Value From Parent Particle"] = () => new InheritFromParent();
        }

        // --------------------------------------------------------------------------------------
        // Position
        // --------------------------------------------------------------------------------------

        /// <summary>C_INIT_CreateWithinSphere.</summary>
        private sealed class PositionWithinSphere : SourceInitializerFunction
        {
            private int cp;
            private float radiusMin, radiusMax;
            private Vector3 bias, biasAbs;
            private bool hasBias, hasAbs, localCoords;
            private float speedMin, speedMax, speedExponent;
            private Vector3 localSpeedMin, localSpeedMax;
            private bool distributeToHighest;
            private int createInModel;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                cp = ClampCp(f.GetInt("control_point_number", 0));
                radiusMin = f.GetFloat("distance_min", 0f);
                radiusMax = f.GetFloat("distance_max", 0f);
                bias = f.GetVector("distance_bias", Vector3.one);
                biasAbs = f.GetVector("distance_bias_absolute_value", Vector3.zero);
                localCoords = f.GetBool("bias in local system", false);
                hasBias = bias != Vector3.one;
                hasAbs = biasAbs != Vector3.zero;
                speedMin = f.GetFloat("speed_min", 0f);
                speedMax = f.GetFloat("speed_max", 0f);
                speedExponent = f.GetFloat("speed_random_exponent", 1f);
                localSpeedMin = f.GetVector("speed_in_local_coordinate_system_min", Vector3.zero);
                localSpeedMax = f.GetVector("speed_in_local_coordinate_system_max", Vector3.zero);
                distributeToHighest = f.GetBool("randomly distribute to highest supplied Control Point", false);
                createInModel = f.GetInt("create in model", 0);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                bool writePrev = Writes(left, M.AttrPrevXyz);
                for (int i = start; i < start + count; i++)
                {
                    float ct = c.CreationTime[i];
                    int cpIndex = distributeToHighest ? c.RandomInt(cp, Mathf.Max(cp, c.HighestControlPoint)) : cp;
                    Vector3 randpos;
                    float length = c.RandomVectorInUnitSphere(out randpos);
                    if (hasAbs)
                    {
                        if (biasAbs.x != 0f) randpos.x = Mathf.Abs(randpos.x);
                        if (biasAbs.y != 0f) randpos.y = Mathf.Abs(randpos.y);
                        if (biasAbs.z != 0f) randpos.z = Mathf.Abs(randpos.z);
                    }
                    randpos = Vector3.Scale(randpos, bias);
                    if (randpos.sqrMagnitude > 1e-12f) randpos.Normalize();
                    Vector3 direction = randpos;
                    randpos *= Mathf.LerpUnclamped(radiusMin, radiusMax, length);

                    if (!hasBias || !localCoords) randpos += c.GetControlPointAtTime(cpIndex, ct);
                    else randpos = c.GetControlPointTransformAtTime(cpIndex, ct).Transform(randpos);

                    if (createInModel != 0)
                    {
                        Vector3 modelPoint;
                        if (SourceParticleModelSampler.TrySample(c, cpIndex, ref c.Rng, out modelPoint)) randpos = modelPoint;
                    }

                    c.Xyz[i] = randpos;
                    if (!writePrev) continue;
                    Vector3 offset = Vector3.zero;
                    if (speedMax > 0f) offset -= c.RandomFloatExp(speedMin, speedMax, speedExponent) * direction;
                    Vector3 fwd, lft, up;
                    c.GetControlPointOrientationAtTime(cpIndex, ct, out fwd, out lft, out up);
                    offset -= c.RandomFloat(localSpeedMin.x, localSpeedMax.x) * fwd;
                    offset -= c.RandomFloat(localSpeedMin.y, localSpeedMax.y) * lft;
                    offset -= c.RandomFloat(localSpeedMin.z, localSpeedMax.z) * up;
                    c.PrevXyz[i] = randpos + offset * c.PrevDt;
                }
            }
        }

        /// <summary>C_INIT_CreateWithinBox.</summary>
        private sealed class PositionWithinBox : SourceInitializerFunction
        {
            private Vector3 min, max;
            private int cp;
            private bool local;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                min = f.GetVector("min", Vector3.zero);
                max = f.GetVector("max", Vector3.zero);
                cp = ClampCp(f.GetInt("control point number", 0));
                local = f.GetBool("use local space", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 randpos = c.RandomVector(min, max);
                    Vector3 p = local
                        ? c.GetControlPointTransformAtTime(cp, c.CreationTime[i]).Transform(randpos)
                        : c.GetControlPointAtTime(cp, c.CreationTime[i]) + randpos;
                    c.Xyz[i] = p;
                    c.PrevXyz[i] = p;
                }
            }
        }

        /// <summary>C_INIT_PositionOffset (modifier).</summary>
        private sealed class PositionOffset : SourceInitializerFunction
        {
            private Vector3 min, max;
            private int cp;
            private bool local, proportional;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                IsModifier = true;
                min = f.GetVector("offset min", Vector3.zero);
                max = f.GetVector("offset max", Vector3.zero);
                cp = ClampCp(f.GetInt("control_point_number", 0));
                local = f.GetBool("offset in local space 0/1", false);
                proportional = f.GetBool("offset proportional to radius 0/1", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 offset = c.RandomVector(min, max);
                    if (proportional) offset *= c.Radius[i];
                    if (local) offset = c.GetControlPointTransformAtTime(cp, c.CreationTime[i]).Rotate(offset);
                    c.Xyz[i] += offset;
                    c.PrevXyz[i] += offset;
                }
            }
        }

        /// <summary>C_INIT_PositionWarp (modifier).</summary>
        private sealed class PositionWarp : SourceInitializerFunction
        {
            private Vector3 warpMin, warpMax;
            private int cp;
            private float transitionTime, transitionStart;
            private bool reverse;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                IsModifier = true;
                warpMin = f.GetVector("warp min", Vector3.one);
                warpMax = f.GetVector("warp max", Vector3.one);
                cp = ClampCp(f.GetInt("control point number", 0));
                transitionTime = f.GetFloat("warp transition time (treats min/max as start/end sizes)", 0f);
                transitionStart = f.GetFloat("warp transition start time", 0f);
                reverse = f.GetBool("reverse warp (0/1)", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 scale;
                    if (transitionTime > 0f)
                    {
                        float t = Mathf.Clamp01((c.CreationTime[i] - transitionStart) / transitionTime);
                        if (reverse) t = 1f - t;
                        scale = Vector3.Lerp(warpMin, warpMax, t);
                    }
                    else scale = c.RandomVector(warpMin, warpMax);
                    Vector3 center = c.GetControlPointAtTime(cp, c.CreationTime[i]);
                    c.Xyz[i] = center + Vector3.Scale(c.Xyz[i] - center, scale);
                    c.PrevXyz[i] = center + Vector3.Scale(c.PrevXyz[i] - center, scale);
                }
            }
        }

        /// <summary>C_INIT_CreateAlongPath.</summary>
        private sealed class PositionAlongPathRandom : SourceInitializerFunction
        {
            private SourcePathParameters path;
            private float maxDistance;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                path = SourcePathParameters.Read(f);
                maxDistance = f.GetFloat("maximum distance", 0f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 s, m, e;
                    path.Calculate(c, c.CreationTime[i], out s, out m, out e);
                    float t = c.RandomFloat(0f, 1f);
                    Vector3 p = SourcePathParameters.Evaluate(s, m, e, t) + c.RandomVector(-maxDistance, maxDistance);
                    c.Xyz[i] = p;
                    c.PrevXyz[i] = p;
                    c.PathT[i] = t;
                }
            }
        }

        /// <summary>C_INIT_CreateSequentialPath.</summary>
        private sealed class PositionAlongPathSequential : SourceInitializerFunction
        {
            private SourcePathParameters path;
            private float maxDistance;
            private float numToAssign;
            private bool loop;
            private bool saveOffset;
            private float position;
            private float stepSize;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                path = SourcePathParameters.Read(f);
                maxDistance = f.GetFloat("maximum distance", 0f);
                numToAssign = f.GetFloat("particles to map from start to end", 100f);
                loop = f.GetBool("restart behavior (0 = bounce, 1 = loop )", true);
                saveOffset = f.GetBool("Save Offset", false);
                stepSize = numToAssign > 1f ? 1f / (numToAssign - 1f) : 0f;
                position = 0f;
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 s, m, e;
                    path.Calculate(c, c.CreationTime[i], out s, out m, out e);
                    float t = Mathf.Clamp01(position);
                    Vector3 random = c.RandomVector(-maxDistance, maxDistance);
                    Vector3 p = SourcePathParameters.Evaluate(s, m, e, t) + random;
                    c.Xyz[i] = p;
                    c.PrevXyz[i] = p;
                    c.PathT[i] = t;
                    if (saveOffset) c.HitboxXyz[i] = random;

                    position += stepSize;
                    if (position > 1.0001f || position < -0.0001f)
                    {
                        if (loop) position = 0f;
                        else
                        {
                            stepSize = -stepSize;
                            position = Mathf.Clamp01(position) + stepSize * 2f;
                            position = Mathf.Clamp01(position);
                        }
                    }
                }
            }
        }

        /// <summary>C_INIT_RingWave.</summary>
        private sealed class PositionAlongRing : SourceInitializerFunction
        {
            private int cp;
            private float radius, thickness, speedMin, speedMax;
            private Quaternion rotation;
            private bool even, xyOnly;
            private float perOrbit;
            private int counter;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                cp = ClampCp(f.GetInt("control point number", 0));
                radius = f.GetFloat("initial radius", 0f);
                thickness = f.GetFloat("thickness", 0f);
                speedMin = f.GetFloat("min initial speed", 0f);
                speedMax = f.GetFloat("max initial speed", 0f);
                float yaw = f.GetFloat("yaw", 0f), roll = f.GetFloat("roll", 0f), pitch = f.GetFloat("pitch", 0f);
                // Source QAngle(pitch, yaw, roll) about Y, Z, X.
                rotation = Quaternion.AngleAxis(yaw, Vector3.forward) * Quaternion.AngleAxis(pitch, Vector3.up) * Quaternion.AngleAxis(roll, Vector3.right);
                even = f.GetBool("even distribution", false);
                perOrbit = f.GetFloat("even distribution count", -1f);
                xyOnly = f.GetBool("XY velocity only", true);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float theta;
                    if (even)
                    {
                        float n = perOrbit > 0f ? perOrbit : count;
                        theta = (counter++ % Mathf.Max(1, Mathf.RoundToInt(n))) / Mathf.Max(1f, n) * Mathf.PI * 2f;
                    }
                    else theta = c.RandomFloat(0f, Mathf.PI * 2f);
                    float ring = radius + c.RandomFloat(0f, thickness);
                    Vector3 local = rotation * new Vector3(Mathf.Cos(theta) * ring, Mathf.Sin(theta) * ring, 0f);
                    SourceControlPoint t = c.GetControlPointTransformAtTime(cp, c.CreationTime[i]);
                    Vector3 offset = t.Rotate(local);
                    Vector3 p = t.position + offset;
                    Vector3 direction = offset;
                    if (xyOnly) direction.z = 0f;
                    if (direction.sqrMagnitude > 1e-8f) direction.Normalize();
                    float speed = c.RandomFloat(speedMin, speedMax);
                    c.Xyz[i] = p;
                    c.PrevXyz[i] = p - direction * speed * c.PrevDt;
                }
            }
        }

        /// <summary>C_INIT_CreateFromParentParticles.</summary>
        private sealed class PositionFromParent : SourceInitializerFunction
        {
            private float velocityScale;
            private bool randomDistribution;
            private int counter;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                velocityScale = f.GetFloat("Inherited Velocity Scale", 0f);
                randomDistribution = f.GetBool("Random Parent Particle Distribution", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                SourceParticleCollection parent = c.Parent;
                for (int i = start; i < start + count; i++)
                {
                    if (parent == null || parent.Count == 0)
                    {
                        c.KillParticle(i);
                        continue;
                    }
                    int p = randomDistribution ? c.RandomInt(0, parent.Count - 1) : counter++ % parent.Count;
                    Vector3 position = parent.Xyz[p];
                    Vector3 velocity = (parent.Xyz[p] - parent.PrevXyz[p]) * velocityScale;
                    c.Xyz[i] = position;
                    c.PrevXyz[i] = position - velocity;
                }
            }
        }

        /// <summary>C_INIT_CreateFromPlaneCache approximation: parent particle positions plus a local offset.</summary>
        private sealed class PositionFromParentCache : SourceInitializerFunction
        {
            private Vector3 min, max;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                min = f.GetVector("Local Offset Min", Vector3.zero);
                max = f.GetVector("Local Offset Max", Vector3.zero);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                SourceParticleCollection parent = c.Parent;
                for (int i = start; i < start + count; i++)
                {
                    Vector3 basePosition = parent != null && parent.Count > 0
                        ? parent.Xyz[c.RandomInt(0, parent.Count - 1)]
                        : c.GetControlPointAtTime(0, c.CreationTime[i]);
                    Vector3 p = basePosition + c.RandomVector(min, max);
                    c.Xyz[i] = p;
                    c.PrevXyz[i] = p;
                }
            }
        }

        /// <summary>C_INIT_CreateOnModel. Samples a Unity renderer under the control point when one exists.</summary>
        private sealed class PositionOnModel : SourceInitializerFunction
        {
            private int cp;
            private Vector3 directionBias;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz) | M.Mask(M.AttrHitboxXyz) | M.Mask(M.AttrHitboxIndex);
                cp = ClampCp(f.GetInt("control_point_number", 0));
                directionBias = f.GetVector("direction bias", Vector3.zero);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 p;
                    if (!SourceParticleModelSampler.TrySample(c, cp, ref c.Rng, out p))
                        p = c.GetControlPointAtTime(cp, c.CreationTime[i]);
                    p += directionBias * c.RandomFloat(0f, 1f);
                    c.Xyz[i] = p;
                    c.PrevXyz[i] = p;
                    SourceControlPoint t = c.GetControlPoint(cp);
                    c.HitboxXyz[i] = t.InverseRotate(p - t.position);
                    c.HitboxIndex[i] = 0f;
                }
            }
        }

        /// <summary>Approximates "Position In CP Hierarchy" with a random point on the CP path.</summary>
        private sealed class PositionInCpHierarchy : SourceInitializerFunction
        {
            private SourcePathParameters path;
            private float maxDistance;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                path = SourcePathParameters.Read(f);
                maxDistance = f.GetFloat("maximum distance", 0f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 s, m, e;
                    path.Calculate(c, c.CreationTime[i], out s, out m, out e);
                    Vector3 p = SourcePathParameters.Evaluate(s, m, e, c.RandomFloat(0f, 1f)) + c.RandomVector(-maxDistance, maxDistance);
                    c.Xyz[i] = p;
                    c.PrevXyz[i] = p;
                }
            }
        }

        /// <summary>C_INIT_PositionPlaceOnGround using Unity colliders.</summary>
        private sealed class PositionPlaceOnGround : SourceInitializerFunction
        {
            private float offset, maxTrace;
            private bool killOnMiss;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrXyz) | M.Mask(M.AttrPrevXyz);
                IsModifier = true;
                offset = f.GetFloat("offset", 0f);
                maxTrace = f.GetFloat("max trace length", 128f);
                killOnMiss = f.GetBool("kill on no collision", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                SourceParticleSpace space = c.Space;
                for (int i = start; i < start + count; i++)
                {
                    Vector3 origin = space.ToUnity(c.Xyz[i] + new Vector3(0f, 0f, maxTrace * 0.5f));
                    RaycastHit hit;
                    if (space.enableCollision && Physics.Raycast(origin, Vector3.down, out hit, maxTrace * space.unitScale, space.collisionMask, QueryTriggerInteraction.Ignore))
                    {
                        Vector3 p = space.ToSource(hit.point) + new Vector3(0f, 0f, offset);
                        Vector3 delta = p - c.Xyz[i];
                        c.Xyz[i] += delta;
                        c.PrevXyz[i] += delta;
                    }
                    else if (killOnMiss) c.KillParticle(i);
                }
            }
        }

        // --------------------------------------------------------------------------------------
        // Scalars
        // --------------------------------------------------------------------------------------

        private sealed class LifetimeRandom : SourceInitializerFunction
        {
            private float min, max, exponent;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrLifeDuration);
                min = f.GetFloat("lifetime_min", 0f);
                max = f.GetFloat("lifetime_max", 0f);
                exponent = f.GetFloat("lifetime_random_exponent", 1f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++) c.Life[i] = c.RandomFloatExp(min, max, exponent);
            }
        }

        /// <summary>C_INIT_SequenceLifeTime: lifetime = frames in the particle's sheet sequence / fps.</summary>
        private sealed class LifetimeFromSequence : SourceInitializerFunction
        {
            private float fps;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrLifeDuration);
                fps = f.GetFloat("Frames Per Second", 30f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                SourceSheet sheet = c.MaterialInfo != null ? c.MaterialInfo.sheet : null;
                // Without a sprite sheet (texture missing or sheet not found) a 1-frame lifetime would make the
                // particles vanish instantly; keep the existing lifetime instead.
                if (sheet == null || !sheet.IsValid || fps <= 0f) return;
                for (int i = start; i < start + count; i++)
                    c.Life[i] = Mathf.Max(1f, sheet.GetSequenceFrames((int)c.Sequence[i])) / fps;
            }
        }

        /// <summary>C_INIT_AgeNoise: pre-ages particles by a noise-driven fraction of their lifetime.</summary>
        private sealed class LifetimePreAgeNoise : SourceInitializerFunction
        {
            private float ageMin, ageMax, timeScale, spatialScale, timeOffset;
            private Vector3 spatialOffset;
            private bool absolute, invert;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrCreationTime);
                IsModifier = true;
                ageMin = f.GetFloat("start age minimum", 0f);
                ageMax = f.GetFloat("start age maximum", 1f);
                timeScale = f.GetFloat("time noise coordinate scale", 1f);
                spatialScale = f.GetFloat("spatial noise coordinate scale", 1f);
                timeOffset = f.GetFloat("time coordinate offset", 0f);
                spatialOffset = f.GetVector("spatial coordinate offset", Vector3.zero);
                absolute = f.GetBool("absolute value", false);
                invert = f.GetBool("invert absolute value", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float t = c.CreationTime[i] * timeScale + timeOffset;
                    Vector3 coord = c.Xyz[i] * spatialScale + spatialOffset + new Vector3(t, t, t);
                    float n = M.NoiseTo01(M.Noise(coord), absolute, invert);
                    c.CreationTime[i] -= Mathf.Lerp(ageMin, ageMax, n) * c.Life[i];
                }
            }
        }

        private sealed class RadiusRandom : SourceInitializerFunction
        {
            private float min, max, exponent;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrRadius);
                min = f.GetFloat("radius_min", 1f);
                max = f.GetFloat("radius_max", 1f);
                exponent = f.GetFloat("radius_random_exponent", 1f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++) c.Radius[i] = c.RandomFloatExp(min, max, exponent);
            }
        }

        /// <summary>C_INIT_RandomColor, including the lighting tint (sampled from Unity light probes).</summary>
        private sealed class ColorRandom : SourceInitializerFunction
        {
            private Color min, max, tintMin, tintMax;
            private float tintPercent;
            private int tintCp;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrTint);
                min = f.GetColor("color1", new Color32(255, 255, 255, 255));
                max = f.GetColor("color2", new Color32(255, 255, 255, 255));
                tintPercent = f.GetFloat("tint_perc", 0f);
                tintCp = ClampCp(f.GetInt("tint control point", 0));
                tintMin = f.GetColor("tint clamp min", new Color32(0, 0, 0, 0));
                tintMax = f.GetColor("tint clamp max", new Color32(255, 255, 255, 255));
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                Vector3 light = Vector3.one;
                if (tintPercent > 0f)
                {
                    Color sampled = SourceParticleModelSampler.SampleLighting(c.Space.ToUnity(c.GetControlPoint(tintCp).position));
                    light = new Vector3(Mathf.Clamp(sampled.r, tintMin.r, tintMax.r),
                        Mathf.Clamp(sampled.g, tintMin.g, tintMax.g),
                        Mathf.Clamp(sampled.b, tintMin.b, tintMax.b));
                }
                for (int i = start; i < start + count; i++)
                {
                    float t = c.RandomFloat(0f, 1f);
                    Vector3 color = new Vector3(Mathf.Lerp(min.r, max.r, t), Mathf.Lerp(min.g, max.g, t), Mathf.Lerp(min.b, max.b, t));
                    if (tintPercent > 0f) color = Vector3.Lerp(color, Vector3.Scale(color, light), tintPercent);
                    c.Tint[i] = color;
                }
            }
        }

        /// <summary>C_INIT_RandomAlpha. Values are 0-255 like the particle editor.</summary>
        private sealed class AlphaRandom : SourceInitializerFunction
        {
            private float min, max, exponent;
            private int field;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                min = f.GetFloat("alpha_min", 255f);
                max = f.GetFloat("alpha_max", 255f);
                exponent = f.GetFloat("alpha_random_exponent", 1f);
                field = f.GetInt("aplha field", f.GetInt("alpha field", M.AttrAlpha));
                WrittenAttributes = M.Mask(field);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                    c.SetScalar(field, i, c.RandomFloatExp(min, max, exponent) / 255f);
            }
        }

        /// <summary>CGeneralRandomRotation / CGeneralRandomRotationSpeed (values in degrees).</summary>
        private sealed class RotationRandom : SourceInitializerFunction
        {
            private readonly int attribute;
            private readonly string initialKey, minKey, maxKey, exponentKey;
            private readonly bool flipDefault;
            private float initial, min, max, exponent;
            private bool flip;

            public RotationRandom(int attribute, string initialKey, string minKey, string maxKey, string exponentKey, bool flipDefault)
            {
                this.attribute = attribute;
                this.initialKey = initialKey;
                this.minKey = minKey;
                this.maxKey = maxKey;
                this.exponentKey = exponentKey;
                this.flipDefault = flipDefault;
            }

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(attribute);
                initial = f.GetFloat(initialKey, 0f) * Mathf.Deg2Rad;
                min = f.GetFloat(minKey, 0f) * Mathf.Deg2Rad;
                max = f.GetFloat(maxKey, 360f) * Mathf.Deg2Rad;
                exponent = f.GetFloat(exponentKey, 1f);
                flip = f.GetBool("randomly_flip_direction", flipDefault);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float value = initial + c.RandomFloatExp(min, max, exponent);
                    if (flip && c.RandomFloat(0f, 1f) > 0.5f) value = -value;
                    c.SetScalar(attribute, i, value);
                }
            }
        }

        private sealed class RotationYawFlip : SourceInitializerFunction
        {
            private float percent;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrYaw);
                IsModifier = true;
                percent = f.GetFloat("Flip Percentage", 0.5f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                    if (c.RandomFloat(0f, 1f) < percent) c.Yaw[i] += Mathf.PI;
            }
        }

        private sealed class SequenceRandom : SourceInitializerFunction
        {
            private readonly int attribute;
            private int min, max;
            private bool shuffle;
            private int next;

            public SequenceRandom(int attribute) { this.attribute = attribute; }

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(attribute);
                min = f.GetInt("sequence_min", 0);
                max = f.GetInt("sequence_max", 0);
                shuffle = f.GetBool("shuffle", false);
                if (max < min) { int t = min; min = max; max = t; }
                next = min;
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    int value;
                    if (shuffle)
                    {
                        value = next++;
                        if (next > max) next = min;
                    }
                    else value = c.RandomInt(min, max);
                    c.SetScalar(attribute, i, value);
                }
            }
        }

        private sealed class TrailLengthRandom : SourceInitializerFunction
        {
            private float min, max, exponent;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrTrailLength);
                min = f.GetFloat("length_min", 0.1f);
                max = f.GetFloat("length_max", 0.1f);
                exponent = f.GetFloat("length_random_exponent", 1f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++) c.TrailLength[i] = c.RandomFloatExp(min, max, exponent);
            }
        }

        // --------------------------------------------------------------------------------------
        // Velocity (all encoded as previous position like Source's Verlet integrator)
        // --------------------------------------------------------------------------------------

        /// <summary>C_INIT_VelocityRandom (modifier).</summary>
        private sealed class VelocityRandom : SourceInitializerFunction
        {
            private int cp;
            private float speedMin, speedMax;
            private Vector3 localMin, localMax;
            private bool hasLocal;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrPrevXyz);
                IsModifier = true;
                cp = ClampCp(f.GetInt("control_point_number", 0));
                speedMin = f.GetFloat("random_speed_min", 0f);
                speedMax = f.GetFloat("random_speed_max", 0f);
                localMin = f.GetVector("speed_in_local_coordinate_system_min", Vector3.zero);
                localMax = f.GetVector("speed_in_local_coordinate_system_max", Vector3.zero);
                hasLocal = localMin != Vector3.zero || localMax != Vector3.zero;
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 velocity = Vector3.zero;
                    if (hasLocal)
                    {
                        Vector3 local = c.RandomVector(localMin, localMax);
                        Vector3 fwd, lft, up;
                        c.GetControlPointOrientationAtTime(cp, c.CreationTime[i], out fwd, out lft, out up);
                        velocity += fwd * local.x + lft * local.y + up * local.z;
                    }
                    if (speedMax > 0f) velocity += c.RandomVector(speedMin, speedMax);
                    c.PrevXyz[i] -= velocity * c.PrevDt;
                }
            }
        }

        /// <summary>C_INIT_InitialVelocityNoise (modifier).</summary>
        private sealed class VelocityNoise : SourceInitializerFunction
        {
            private int cp;
            private float timeScale, spatialScale, timeOffset;
            private Vector3 spatialOffset, absolute, invert, outMin, outMax;
            private bool local;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrPrevXyz);
                IsModifier = true;
                cp = ClampCp(f.GetInt("Control Point Number", 0));
                timeScale = f.GetFloat("Time Noise Coordinate Scale", 1f);
                spatialScale = f.GetFloat("Spatial Noise Coordinate Scale", 0.01f);
                timeOffset = f.GetFloat("Time Coordinate Offset", 0f);
                spatialOffset = f.GetVector("Spatial Coordinate Offset", Vector3.zero);
                absolute = f.GetVector("Absolute Value", Vector3.zero);
                invert = f.GetVector("Invert Abs Value", Vector3.zero);
                outMin = f.GetVector("output minimum", Vector3.zero);
                outMax = f.GetVector("output maximum", Vector3.one);
                local = f.GetBool("Apply Velocity in Local Space (0/1)", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float t = c.CreationTime[i] * timeScale + timeOffset;
                    Vector3 coord = c.Xyz[i] * spatialScale + spatialOffset + new Vector3(t, t, t);
                    float nx = M.NoiseTo01(M.Noise(coord), absolute.x != 0f, invert.x != 0f);
                    float ny = M.NoiseTo01(M.Noise(coord + new Vector3(17.3f, -5.1f, 3.7f)), absolute.y != 0f, invert.y != 0f);
                    float nz = M.NoiseTo01(M.Noise(coord + new Vector3(-9.7f, 23.1f, -13.3f)), absolute.z != 0f, invert.z != 0f);
                    Vector3 velocity = new Vector3(Mathf.Lerp(outMin.x, outMax.x, nx), Mathf.Lerp(outMin.y, outMax.y, ny), Mathf.Lerp(outMin.z, outMax.z, nz));
                    if (local) velocity = c.GetControlPointTransformAtTime(cp, c.CreationTime[i]).Rotate(velocity);
                    c.PrevXyz[i] -= velocity * c.PrevDt;
                }
            }
        }

        /// <summary>C_INIT_InheritVelocity (modifier).</summary>
        private sealed class VelocityInherit : SourceInitializerFunction
        {
            private int cp;
            private float scale;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                WrittenAttributes = M.Mask(M.AttrPrevXyz);
                IsModifier = true;
                cp = ClampCp(f.GetInt("control point number", 0));
                scale = f.GetFloat("velocity scale", 1f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                SourceControlPoint point = c.GetControlPoint(cp);
                Vector3 delta = point.position - point.prevPosition;
                float ratio = c.Dt > 0f ? c.PrevDt / c.Dt : 1f;
                for (int i = start; i < start + count; i++) c.PrevXyz[i] -= delta * scale * ratio;
            }
        }

        // --------------------------------------------------------------------------------------
        // Remaps
        // --------------------------------------------------------------------------------------

        internal static void WriteOutput(SourceParticleCollection c, int field, int i, float value, bool scaleInitial)
        {
            if (field == M.AttrTint)
            {
                c.Tint[i] = scaleInitial ? c.Tint[i] * value : new Vector3(value, value, value);
                return;
            }
            // Remapped angles are authored in degrees unless the output is a multiplier.
            if (scaleInitial) value *= c.GetScalar(field, i);
            else if (M.IsAngleAttribute(field)) value *= Mathf.Deg2Rad;
            if (M.IsUnitAttribute(field)) value = Mathf.Clamp01(value);
            c.SetScalar(field, i, value);
        }

        /// <summary>C_INIT_RemapScalar.</summary>
        private sealed class RemapInitialScalar : SourceInitializerFunction
        {
            private int input, output;
            private float inMin, inMax, outMin, outMax, startTime, endTime;
            private bool scaleInitial, activeRange;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                IsModifier = true;
                input = f.GetInt("input field", M.AttrCreationTime);
                output = f.GetInt("output field", M.AttrRadius);
                WrittenAttributes = M.Mask(output);
                inMin = f.GetFloat("input minimum", 0f);
                inMax = f.GetFloat("input maximum", 1f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                startTime = f.GetFloat("emitter lifetime start time (seconds)", -1f);
                endTime = f.GetFloat("emitter lifetime end time (seconds)", -1f);
                scaleInitial = f.GetBool("output is scalar of initial random range", false);
                activeRange = f.GetBool("only active within specified input range", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float ct = c.CreationTime[i];
                    if (startTime >= 0f && ct < startTime) continue;
                    if (endTime >= 0f && ct > endTime) continue;
                    float value = c.GetScalar(input, i);
                    if (activeRange && (value < Mathf.Min(inMin, inMax) || value > Mathf.Max(inMin, inMax))) continue;
                    WriteOutput(c, output, i, M.RemapValClamped(value, inMin, inMax, outMin, outMax), scaleInitial);
                }
            }
        }

        /// <summary>C_INIT_DistanceToCPInit.</summary>
        private sealed class RemapInitialDistance : SourceInitializerFunction
        {
            private int cp, output;
            private float inMin, inMax, outMin, outMax;
            private bool scaleInitial, activeRange;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                IsModifier = true;
                cp = ClampCp(f.GetInt("control point", 0));
                output = f.GetInt("output field", M.AttrRadius);
                WrittenAttributes = M.Mask(output);
                inMin = f.GetFloat("distance minimum", 0f);
                inMax = f.GetFloat("distance maximum", 128f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                scaleInitial = f.GetBool("output is scalar of initial random range", false);
                activeRange = f.GetBool("only active within specified distance", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float distance = (c.Xyz[i] - c.GetControlPointAtTime(cp, c.CreationTime[i])).magnitude;
                    if (activeRange && (distance < inMin || distance > inMax)) continue;
                    WriteOutput(c, output, i, M.RemapValClamped(distance, inMin, inMax, outMin, outMax), scaleInitial);
                }
            }
        }

        /// <summary>C_INIT_CreationNoise.</summary>
        private sealed class RemapNoiseToScalar : SourceInitializerFunction
        {
            private int output;
            private float outMin, outMax, timeScale, spatialScale, timeOffset, worldTimeScale;
            private Vector3 spatialOffset;
            private bool absolute, invert;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                IsModifier = true;
                output = f.GetInt("output field", M.AttrRadius);
                WrittenAttributes = M.Mask(output);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                timeScale = f.GetFloat("time noise coordinate scale", 0.1f);
                spatialScale = f.GetFloat("spatial noise coordinate scale", 0.001f);
                timeOffset = f.GetFloat("time coordinate offset", 0f);
                spatialOffset = f.GetVector("spatial coordinate offset", Vector3.zero);
                worldTimeScale = f.GetFloat("world time noise coordinate scale", 0f);
                absolute = f.GetBool("absolute value", false);
                invert = f.GetBool("invert absolute value", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float t = c.CreationTime[i] * timeScale + timeOffset + c.CurTime * worldTimeScale;
                    Vector3 coord = c.Xyz[i] * spatialScale + spatialOffset + new Vector3(t, t, t);
                    float n = M.NoiseTo01(M.Noise(coord), absolute, invert);
                    WriteOutput(c, output, i, Mathf.Lerp(outMin, outMax, n), false);
                }
            }
        }

        /// <summary>C_INIT_RemapCPtoScalar.</summary>
        private sealed class RemapControlPointToScalarInit : SourceInitializerFunction
        {
            private int cp, component, output;
            private float inMin, inMax, outMin, outMax, startTime, endTime;
            private bool scaleInitial;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                IsModifier = true;
                cp = ClampCp(f.GetInt("input control point number", 0));
                component = Mathf.Clamp(f.GetInt("input field 0-2 X/Y/Z", 0), 0, 2);
                output = f.GetInt("output field", M.AttrRadius);
                WrittenAttributes = M.Mask(output);
                inMin = f.GetFloat("input minimum", 0f);
                inMax = f.GetFloat("input maximum", 1f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                startTime = f.GetFloat("emitter lifetime start time (seconds)", -1f);
                endTime = f.GetFloat("emitter lifetime end time (seconds)", -1f);
                scaleInitial = f.GetBool("output is scalar of initial random range", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float ct = c.CreationTime[i];
                    if (startTime >= 0f && ct < startTime) continue;
                    if (endTime >= 0f && ct > endTime) continue;
                    float input = c.GetControlPointAtTime(cp, ct)[component];
                    WriteOutput(c, output, i, M.RemapValClamped(input, inMin, inMax, outMin, outMax), scaleInitial);
                }
            }
        }

        /// <summary>C_INIT_RemapCPtoVector.</summary>
        private sealed class RemapControlPointToVectorInit : SourceInitializerFunction
        {
            private int cp, output;
            private Vector3 inMin, inMax, outMin, outMax;
            private bool scaleInitial;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                IsModifier = true;
                cp = ClampCp(f.GetInt("input control point number", 0));
                output = f.GetInt("output field", M.AttrTint);
                WrittenAttributes = M.Mask(output);
                inMin = f.GetVector("input minimum", Vector3.zero);
                inMax = f.GetVector("input maximum", Vector3.one);
                outMin = f.GetVector("output minimum", Vector3.zero);
                outMax = f.GetVector("output maximum", Vector3.one);
                scaleInitial = f.GetBool("output is scalar of initial random range", false);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    Vector3 input = c.GetControlPointAtTime(cp, c.CreationTime[i]);
                    Vector3 value = new Vector3(
                        M.RemapValClamped(input.x, inMin.x, inMax.x, outMin.x, outMax.x),
                        M.RemapValClamped(input.y, inMin.y, inMax.y, outMin.y, outMax.y),
                        M.RemapValClamped(input.z, inMin.z, inMax.z, outMin.z, outMax.z));
                    if (scaleInitial) value = Vector3.Scale(value, c.GetVector(output, i));
                    c.SetVector(output, i, value);
                }
            }
        }

        private sealed class ScalarRandom : SourceInitializerFunction
        {
            private int output;
            private float min, max, exponent;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                output = f.GetInt("field_output", M.AttrRadius);
                WrittenAttributes = M.Mask(output);
                min = f.GetFloat("min", 0f);
                max = f.GetFloat("max", 1f);
                exponent = f.GetFloat("exponent", 1f);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++)
                {
                    float v = c.RandomFloatExp(min, max, exponent);
                    if (M.IsAngleAttribute(output)) v *= Mathf.Deg2Rad;
                    c.SetScalar(output, i, v);
                }
            }
        }

        private sealed class VectorRandom : SourceInitializerFunction
        {
            private int output;
            private Vector3 min, max;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                output = f.GetInt("field_output", M.AttrTint);
                WrittenAttributes = M.Mask(output);
                min = f.GetVector("min", Vector3.zero);
                max = f.GetVector("max", Vector3.one);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                for (int i = start; i < start + count; i++) c.SetVector(output, i, c.RandomVector(min, max));
            }
        }

        private sealed class InheritFromParent : SourceInitializerFunction
        {
            private int field;
            private float scale;
            private bool random;
            private int counter;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                IsModifier = true;
                field = f.GetInt("Inherited Field", M.AttrTint);
                scale = f.GetFloat("Scale", 1f);
                random = f.GetBool("Random Parent Particle Distribution", false);
                WrittenAttributes = M.Mask(field);
            }

            public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint left)
            {
                SourceParticleCollection parent = c.Parent;
                if (parent == null || parent.Count == 0) return;
                for (int i = start; i < start + count; i++)
                {
                    int p = random ? c.RandomInt(0, parent.Count - 1) : counter++ % parent.Count;
                    if (M.IsVectorAttribute(field)) c.SetVector(field, i, parent.GetVector(field, p) * scale);
                    else c.SetScalar(field, i, parent.GetScalar(field, p) * scale);
                }
            }
        }
    }
}
