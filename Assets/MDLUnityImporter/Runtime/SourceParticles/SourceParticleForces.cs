// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;
using M = MdlUnityImporter.SourceParticleMath;

namespace MdlUnityImporter
{
    internal static class SourceParticleForces
    {
        public static void Register(Dictionary<string, Func<SourceForceFunction>> forces, Dictionary<string, Func<SourceConstraintFunction>> constraints)
        {
            forces["random force"] = () => new RandomForce();
            forces["Pull towards control point"] = () => new PullTowardsControlPoint();
            forces["twist around axis"] = () => new TwistAroundAxis();
            forces["Force based on distance from plane"] = () => new ForceFromPlane();
            forces["time varying force"] = () => new TimeVaryingForce();
            forces["turbulent force"] = () => new TurbulentForce();

            constraints["Constrain distance to control point"] = () => new ConstrainDistance();
            constraints["Constrain distance to path between two control points"] = () => new ConstrainToPath();
            constraints["Prevent passing through a plane"] = () => new PlanarConstraint();
            constraints["Constrain particles to a box"] = () => new BoxConstraint();
            constraints["Collision via traces"] = () => new TraceCollision();
            constraints["Prevent passing through static part of world"] = () => new TraceCollision();
        }

        /// <summary>C_OP_RandomForce: fresh random acceleration every step.</summary>
        private sealed class RandomForce : SourceForceFunction
        {
            private Vector3 min, max;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                min = f.GetVector("min force", Vector3.zero);
                max = f.GetVector("max force", Vector3.zero);
            }

            public override void AddForces(SourceParticleCollection c, Vector3[] acc, float strength)
            {
                for (int i = 0; i < c.Count; i++) acc[i] += c.RandomVector(min, max) * strength;
            }
        }

        /// <summary>
        /// C_OP_AttractToControlPoint. Source converts the falloff to a fixed-point exponent
        /// (int(-4 * falloff) / 4), so powers under 0.25 have no distance falloff at all.
        /// </summary>
        private sealed class PullTowardsControlPoint : SourceForceFunction
        {
            private Vector3 componentScale;
            private float amount;
            private float exponent;
            private int cp;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                componentScale = f.GetVector("component scale", Vector3.one);
                amount = f.GetFloat("amount of force", 0f);
                float falloff = f.GetFloat("falloff power", 2f);
                exponent = (int)(-4f * falloff) / 4f;
                cp = ClampCp(f.GetInt("control point number", 0));
            }

            public override void AddForces(SourceParticleCollection c, Vector3[] acc, float strength)
            {
                Vector3 center = c.GetControlPoint(cp).position;
                float force = amount * strength;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 offset = Vector3.Scale(center - c.Xyz[i], componentScale);
                    float length = offset.magnitude;
                    if (length < 1e-6f) continue;
                    float scale = force / length;
                    if (exponent != 0f) scale *= Mathf.Pow(length, exponent);
                    acc[i] += offset * scale;
                }
            }
        }

        /// <summary>C_OP_TwistAroundAxis: constant-magnitude tangential force.</summary>
        private sealed class TwistAroundAxis : SourceForceFunction
        {
            private float amount;
            private Vector3 axis;
            private bool local;
            private int cp;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                amount = f.GetFloat("amount of force", 0f);
                axis = f.GetVector("twist axis", new Vector3(0f, 0f, 1f));
                local = f.GetBool("object local space axis 0/1", false);
                cp = ClampCp(f.GetInt("control point", f.GetInt("control point number", 0)));
            }

            public override void AddForces(SourceParticleCollection c, Vector3[] acc, float strength)
            {
                SourceControlPoint p = c.GetControlPoint(cp);
                Vector3 a = local ? p.Rotate(axis) : axis;
                if (a.sqrMagnitude < 1e-12f) return;
                a.Normalize();
                float force = amount * strength;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 radial = c.Xyz[i] - p.position;
                    radial -= a * Vector3.Dot(radial, a);
                    if (radial.sqrMagnitude < 1e-10f) continue;
                    Vector3 tangent = Vector3.Cross(a, radial.normalized);
                    acc[i] += tangent * force;
                }
            }
        }

        /// <summary>C_OP_ForceBasedOnDistanceToPlane.</summary>
        private sealed class ForceFromPlane : SourceForceFunction
        {
            private float minDistance, maxDistance, exponent;
            private Vector3 minForce, maxForce, normal;
            private int cp;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                minDistance = f.GetFloat("Min distance from plane", 0f);
                minForce = f.GetVector("Force at Min distance", Vector3.zero);
                maxDistance = f.GetFloat("Max Distance from plane", 1f);
                maxForce = f.GetVector("Force at Max distance", Vector3.zero);
                normal = f.GetVector("Plane Normal", new Vector3(0f, 0f, 1f));
                if (normal.sqrMagnitude > 1e-12f) normal.Normalize();
                cp = ClampCp(f.GetInt("Control point number", 0));
                exponent = f.GetFloat("Exponent", 1f);
            }

            public override void AddForces(SourceParticleCollection c, Vector3[] acc, float strength)
            {
                Vector3 origin = c.GetControlPoint(cp).position;
                for (int i = 0; i < c.Count; i++)
                {
                    float distance = Vector3.Dot(c.Xyz[i] - origin, normal);
                    float t = Mathf.Clamp01(M.RemapVal(distance, minDistance, maxDistance, 0f, 1f));
                    if (exponent != 1f) t = Mathf.Pow(t, exponent);
                    acc[i] += Vector3.Lerp(minForce, maxForce, t) * strength;
                }
            }
        }

        /// <summary>C_OP_TimeVaryingForce.</summary>
        private sealed class TimeVaryingForce : SourceForceFunction
        {
            private float startTime, endTime;
            private Vector3 startForce, endForce;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                startTime = f.GetFloat("time to start transition", 0f);
                startForce = f.GetVector("starting force", Vector3.zero);
                endTime = f.GetFloat("time to end transition", 10f);
                endForce = f.GetVector("ending force", Vector3.zero);
            }

            public override void AddForces(SourceParticleCollection c, Vector3[] acc, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    float age = c.CurTime - c.CreationTime[i];
                    float t = Mathf.Clamp01(M.RemapVal(age, startTime, endTime, 0f, 1f));
                    acc[i] += Vector3.Lerp(startForce, endForce, t) * strength;
                }
            }
        }

        /// <summary>C_OP_TurbulenceForce: four octaves of vector noise.</summary>
        private sealed class TurbulentForce : SourceForceFunction
        {
            private readonly float[] scales = new float[4];
            private readonly Vector3[] amounts = new Vector3[4];

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                float[] defaultScales = { 1f, 0.5f, 0.25f, 0.125f };
                for (int k = 0; k < 4; k++)
                {
                    scales[k] = f.GetFloat("Noise scale " + k, defaultScales[k]);
                    amounts[k] = f.GetVector("Noise amount " + k, Vector3.one * (k == 0 ? 1f : 0.5f / k));
                }
            }

            public override void AddForces(SourceParticleCollection c, Vector3[] acc, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 sum = Vector3.zero;
                    for (int k = 0; k < 4; k++)
                    {
                        if (amounts[k] == Vector3.zero) continue;
                        Vector3 p = c.Xyz[i] * scales[k];
                        sum += Vector3.Scale(amounts[k], new Vector3(
                            M.Noise(p),
                            M.Noise(p + new Vector3(19.1f, 33.4f, 47.7f)),
                            M.Noise(p + new Vector3(74.2f, -124.5f, 99.4f))));
                    }
                    acc[i] += sum * strength;
                }
            }
        }

        // ------------------------------------------------------------------------------------------
        // Constraints
        // ------------------------------------------------------------------------------------------

        /// <summary>C_OP_ConstrainDistance.</summary>
        private sealed class ConstrainDistance : SourceConstraintFunction
        {
            private float minDistance, maxDistance;
            private Vector3 offset;
            private int cp;
            private bool global;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                minDistance = f.GetFloat("minimum distance", 0f);
                maxDistance = f.GetFloat("maximum distance", 100f);
                offset = f.GetVector("offset of center", Vector3.zero);
                cp = ClampCp(f.GetInt("control point number", 0));
                global = f.GetBool("global center point", false);
            }

            public override void Apply(SourceParticleCollection c, float strength)
            {
                SourceControlPoint p = c.GetControlPoint(cp);
                Vector3 center = p.position + (global ? offset : p.Rotate(offset));
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 d = c.Xyz[i] - center;
                    float length = d.magnitude;
                    if (length < 1e-6f) continue;
                    if (length > maxDistance) c.Xyz[i] = center + d * (maxDistance / length);
                    else if (length < minDistance) c.Xyz[i] = center + d * (minDistance / length);
                }
            }
        }

        /// <summary>C_OP_ConstrainDistanceToPath.</summary>
        private sealed class ConstrainToPath : SourceConstraintFunction
        {
            private SourcePathParameters path;
            private float minDistance, maxDistance, maxMid, maxEnd, travelTime;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                path = SourcePathParameters.Read(f);
                minDistance = f.GetFloat("minimum distance", 0f);
                maxDistance = f.GetFloat("maximum distance", 100f);
                maxMid = f.GetFloat("maximum distance middle", -1f);
                maxEnd = f.GetFloat("maximum distance end", -1f);
                travelTime = f.GetFloat("travel time", 10f);
            }

            public override void Apply(SourceParticleCollection c, float strength)
            {
                Vector3 s, m, e;
                path.Calculate(c, c.CurTime, out s, out m, out e);
                Vector3 line = e - s;
                float lineSq = Mathf.Max(1e-6f, line.sqrMagnitude);
                for (int i = 0; i < c.Count; i++)
                {
                    float t = Mathf.Clamp01(Vector3.Dot(c.Xyz[i] - s, line) / lineSq);
                    if (travelTime > 0f) t = Mathf.Min(t, Mathf.Clamp01((c.CurTime - c.CreationTime[i]) / travelTime));
                    Vector3 center = SourcePathParameters.Evaluate(s, m, e, t);
                    float limit = maxDistance;
                    if (maxMid >= 0f || maxEnd >= 0f)
                    {
                        float mid = maxMid >= 0f ? maxMid : maxDistance;
                        float end = maxEnd >= 0f ? maxEnd : maxDistance;
                        limit = t < 0.5f ? Mathf.Lerp(maxDistance, mid, t * 2f) : Mathf.Lerp(mid, end, (t - 0.5f) * 2f);
                    }
                    Vector3 d = c.Xyz[i] - center;
                    float length = d.magnitude;
                    if (length < 1e-6f) continue;
                    if (length > limit) c.Xyz[i] = center + d * (limit / length);
                    else if (length < minDistance) c.Xyz[i] = center + d * (minDistance / length);
                }
            }
        }

        /// <summary>C_OP_PlanarConstraint.</summary>
        private sealed class PlanarConstraint : SourceConstraintFunction
        {
            private Vector3 point, normal;
            private int cp;
            private bool globalOrigin, globalNormal;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                point = f.GetVector("plane point", Vector3.zero);
                normal = f.GetVector("plane normal", new Vector3(0f, 0f, 1f));
                cp = ClampCp(f.GetInt("control point number", 0));
                globalOrigin = f.GetBool("global origin", false);
                globalNormal = f.GetBool("global normal", false);
            }

            public override void Apply(SourceParticleCollection c, float strength)
            {
                SourceControlPoint p = c.GetControlPoint(cp);
                Vector3 origin = globalOrigin ? point : p.Transform(point);
                Vector3 n = globalNormal ? normal : p.Rotate(normal);
                if (n.sqrMagnitude < 1e-12f) return;
                n.Normalize();
                for (int i = 0; i < c.Count; i++)
                {
                    float d = Vector3.Dot(c.Xyz[i] - origin, n);
                    if (d < 0f) c.Xyz[i] -= n * d;
                }
            }
        }

        /// <summary>Box constraint; coordinates are relative to control point 0.</summary>
        private sealed class BoxConstraint : SourceConstraintFunction
        {
            private Vector3 min, max;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                min = f.GetVector("min coords", Vector3.zero);
                max = f.GetVector("max coords", Vector3.zero);
            }

            public override void Apply(SourceParticleCollection c, float strength)
            {
                Vector3 origin = c.GetControlPoint(0).position;
                Vector3 lo = origin + Vector3.Min(min, max);
                Vector3 hi = origin + Vector3.Max(min, max);
                for (int i = 0; i < c.Count; i++) c.Xyz[i] = Vector3.Max(lo, Vector3.Min(hi, c.Xyz[i]));
            }
        }

        /// <summary>
        /// C_OP_WorldTraceConstraint / C_OP_WorldCollideConstraint against Unity colliders,
        /// with Source's bounce, slide, radius scale, and kill-on-collision options.
        /// </summary>
        private sealed class TraceCollision : SourceConstraintFunction
        {
            private float radiusScale, bounce, slide;
            private bool kill;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                radiusScale = f.GetFloat("radius scale", 1f);
                bounce = f.GetFloat("amount of bounce", 0f);
                slide = f.GetFloat("amount of slide", 0f);
                kill = f.GetBool("kill particle on collision", false);
            }

            public override void Apply(SourceParticleCollection c, float strength)
            {
                SourceParticleSpace space = c.Space;
                if (!space.enableCollision || c.ConstraintPass != 0) return;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 from = space.ToUnity(c.PrevXyz[i]);
                    Vector3 to = space.ToUnity(c.Xyz[i]);
                    Vector3 delta = to - from;
                    float distance = delta.magnitude;
                    if (distance < 1e-6f) continue;
                    float radius = c.Radius[i] * radiusScale * space.unitScale;
                    RaycastHit hit;
                    bool hitSomething = radius > 0f
                        ? Physics.SphereCast(from, radius, delta / distance, out hit, distance, space.collisionMask, QueryTriggerInteraction.Ignore)
                        : Physics.Raycast(from, delta / distance, out hit, distance, space.collisionMask, QueryTriggerInteraction.Ignore);
                    if (!hitSomething) continue;
                    if (kill)
                    {
                        c.KillParticle(i);
                        continue;
                    }
                    Vector3 normal = M.UnityToSourceDir(hit.normal).normalized;
                    Vector3 contact = space.ToSource(from + delta / distance * hit.distance);
                    Vector3 velocity = c.Xyz[i] - c.PrevXyz[i];
                    Vector3 normalPart = normal * Vector3.Dot(velocity, normal);
                    Vector3 tangentPart = velocity - normalPart;
                    Vector3 newVelocity = tangentPart * slide - normalPart * bounce;
                    c.Xyz[i] = contact + normal * 0.01f;
                    c.PrevXyz[i] = c.Xyz[i] - newVelocity;
                }
            }
        }
    }
}
