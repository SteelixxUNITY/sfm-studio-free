// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;
using M = MdlUnityImporter.SourceParticleMath;

namespace MdlUnityImporter
{
    internal static class SourceParticleOperators
    {
        public static void Register(Dictionary<string, Func<SourceOperatorFunction>> r)
        {
            r["Lifespan Decay"] = () => new LifespanDecay();
            r["Movement Basic"] = () => new MovementBasic();
            r["Alpha Fade In Random"] = () => new FadeInRandom();
            r["Alpha Fade Out Random"] = () => new FadeOutRandom();
            r["Alpha Fade In Simple"] = () => new FadeInSimple();
            r["Alpha Fade Out Simple"] = () => new FadeOutSimple();
            r["Alpha Fade and Decay"] = () => new FadeAndKill();
            r["Color Fade"] = () => new ColorFade();
            r["Radius Scale"] = () => new RadiusScale();
            r["Rotation Basic"] = () => new RotationBasic();
            r["Rotation Spin Roll"] = () => new Spin(M.AttrRotation, "spin_rate_degrees", "spin_stop_time", "spin_rate_min");
            r["Rotation Spin Yaw"] = () => new Spin(M.AttrYaw, "yaw_rate_degrees", "yaw_stop_time", "yaw_rate_min");
            r["Rotation Spin Pitch"] = () => new Spin(M.AttrPitch, "pitch_rate_degrees", "pitch_stop_time", "pitch_rate_min");
            r["Oscillate Scalar"] = () => new OscillateScalar();
            r["Oscillate Vector"] = () => new OscillateVector();
            r["Oscillate Scalar Simple"] = () => new OscillateScalarSimple();
            r["Movement Lock to Control Point"] = () => new PositionLock(false);
            r["Movement Lock to Bone"] = () => new PositionLock(true);
            r["Movement Dampen Relative to Control Point"] = () => new DampenToCp();
            r["Movement Max Velocity"] = () => new MaxVelocity();
            r["Movement Match Particle Velocities"] = () => new MatchVelocities();
            r["Movement Rotate Particle Around Axis"] = () => new RotateAroundAxis();
            r["Movement Maintain Position Along Path"] = () => new MaintainPath();
            r["Movement Lock to Saved Position Along Path"] = () => new LockToSavedPath();
            r["Rotation Orient Relative to CP"] = () => new OrientRelativeToCp();
            r["Rotation Orient to 2D Direction"] = () => new OrientTo2DDirection();
            r["Rotation from CP forward orientation"] = () => new RotationFromCpForward();
            r["Color Light from Control Point"] = () => new ControlPointLight();
            r["Remap Distance to Control Point to Scalar"] = () => new RemapDistanceToCp();
            r["Remap Control Point to Scalar"] = () => new RemapCpToScalar();
            r["Remap Distance Between Two Control Points to Scalar"] = () => new RemapDistanceBetweenCps();
            r["Remap Scalar"] = () => new RemapScalar();
            r["Remap Speed to Scalar"] = () => new RemapSpeed();
            r["Remap Average Scalar Value to CP"] = () => new RemapAverageToCp();
            r["Set Control Point Positions"] = () => new SetControlPointPositions();
            r["Set Control Point To Particles' Center"] = () => new SetCpToCenter();
            r["Set Control Point To Player"] = () => new SetCpToPlayer();
            r["Set child control points from particle positions"] = () => new SetChildControlPoints();
            r["Set Control Point Rotation"] = () => new SetCpRotation();
            r["Cull Random"] = () => new CullRandom();
            r["Cull when crossing plane"] = () => new CullPlane();
            r["Noise Scalar"] = () => new NoiseScalar();
            r["Noise Vector"] = () => new NoiseVector();
            r["Ramp Scalar Linear Random"] = () => new RampScalar(false, true);
            r["Ramp Scalar Linear Simple"] = () => new RampScalar(false, false);
            r["Ramp Scalar Spline Random"] = () => new RampScalar(true, true);
            r["Ramp Scalar Spline Simple"] = () => new RampScalar(true, false);
            r["Restart Effect after Duration"] = () => new RestartAfterDuration();
            r["Stop Effect after Duration"] = () => new StopAfterDuration();
            r["Lerp Initial Scalar"] = () => new LerpInitialScalar();
            r["Clamp Scalar"] = () => new ClampScalar();
            r["Clamp Vector"] = () => new ClampVector();
        }

        // ------------------------------------------------------------------------------------------

        /// <summary>C_OP_Decay.</summary>
        private sealed class LifespanDecay : SourceOperatorFunction
        {
            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                    if (c.CurTime - c.CreationTime[i] >= c.Life[i]) c.KillParticle(i);
            }
        }

        /// <summary>
        /// C_OP_BasicMovement: Verlet integration with drag, gravity, the force generators, and the
        /// constraint passes. Without this operator Source particles do not move.
        /// </summary>
        private sealed class MovementBasic : SourceOperatorFunction
        {
            private Vector3 gravity;
            private float drag;
            private int maxPasses;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                gravity = f.GetVector("gravity", Vector3.zero);
                drag = f.GetFloat("drag", 0f);
                maxPasses = f.GetInt("max constraint passes", 3);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                int n = c.Count;
                if (n == 0) return;
                float dt = c.Dt;
                float prevDt = c.PrevDt > 0f ? c.PrevDt : dt;
                float adjust = (1f - drag) * (dt / prevDt);
                Vector3[] acc = c.ForceAccumulator;
                Vector3 g = gravity * strength;
                for (int i = 0; i < n; i++) acc[i] = g;

                float forceStrength;
                for (int f = 0; f < c.Forces.Length; f++)
                    if (c.Forces[f].ShouldRun(c, out forceStrength))
                        c.Forces[f].AddForces(c, acc, forceStrength);

                float dt2 = dt * dt;
                for (int i = 0; i < n; i++)
                {
                    Vector3 x = c.Xyz[i];
                    Vector3 v = (x - c.PrevXyz[i]) * adjust;
                    c.PrevXyz[i] = x;
                    c.Xyz[i] = x + v + acc[i] * dt2;
                }

                if (c.Constraints.Length == 0) return;
                float constraintStrength;
                for (int pass = 0; pass < maxPasses; pass++)
                {
                    c.ConstraintPass = pass;
                    for (int k = 0; k < c.Constraints.Length; k++)
                        if (c.Constraints[k].ShouldRun(c, out constraintStrength))
                            c.Constraints[k].Apply(c, constraintStrength);
                }
                c.ConstraintPass = 0;
            }
        }

        /// <summary>C_OP_FadeIn.</summary>
        private sealed class FadeInRandom : SourceOperatorFunction
        {
            private float min, max, exponent;
            private bool proportional;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                min = f.GetFloat("fade in time min", 0.25f);
                max = f.GetFloat("fade in time max", 0.25f);
                exponent = f.GetFloat("fade in time exponent", 1f);
                proportional = f.GetBool("proportional 0/1", true);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    float fadeTime = M.HashRangeExp(c.Seed, c.ParticleId[i], Salt, min, max, exponent);
                    if (fadeTime <= 0f) continue;
                    float age = c.CurTime - c.CreationTime[i];
                    if (proportional) age = c.Life[i] > 0f ? age / c.Life[i] : 1f;
                    if (age < fadeTime) c.Alpha[i] = c.InitialAlpha[i] * M.SimpleSpline(Mathf.Clamp01(age / fadeTime));
                }
            }
        }

        /// <summary>C_OP_FadeOut.</summary>
        private sealed class FadeOutRandom : SourceOperatorFunction
        {
            private float min, max, exponent, bias;
            private bool proportional, ease;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                min = f.GetFloat("fade out time min", 0.25f);
                max = f.GetFloat("fade out time max", 0.25f);
                exponent = f.GetFloat("fade out time exponent", 1f);
                proportional = f.GetBool("proportional 0/1", true);
                ease = f.GetBool("ease in and out", true);
                bias = f.GetFloat("fade bias", 0.5f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    float fadeTime = M.HashRangeExp(c.Seed, c.ParticleId[i], Salt, min, max, exponent);
                    if (fadeTime <= 0f) continue;
                    float life = c.Life[i];
                    float age = c.CurTime - c.CreationTime[i];
                    float t;
                    if (proportional)
                    {
                        float normalized = life > 0f ? age / life : 1f;
                        float startFade = 1f - fadeTime;
                        if (normalized <= startFade) continue;
                        t = (normalized - startFade) / fadeTime;
                    }
                    else
                    {
                        float startFade = life - fadeTime;
                        if (age <= startFade) continue;
                        t = (age - startFade) / fadeTime;
                    }
                    t = Mathf.Clamp01(t);
                    float k = ease ? M.SimpleSpline(1f - t) : M.BiasRational(1f - t, bias);
                    c.Alpha[i] = c.InitialAlpha[i] * k;
                }
            }
        }

        /// <summary>C_OP_FadeInSimple.</summary>
        private sealed class FadeInSimple : SourceOperatorFunction
        {
            private float fade;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                fade = f.GetFloat("proportional fade in time", 0.25f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (fade <= 0f) return;
                for (int i = 0; i < c.Count; i++)
                {
                    float t = c.NormalizedAge(i);
                    if (t < fade) c.Alpha[i] = c.InitialAlpha[i] * M.SimpleSpline(Mathf.Clamp01(t / fade));
                }
            }
        }

        /// <summary>C_OP_FadeOutSimple.</summary>
        private sealed class FadeOutSimple : SourceOperatorFunction
        {
            private float fade;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                fade = f.GetFloat("proportional fade out time", 0.25f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (fade <= 0f) return;
                float start = 1f - fade;
                for (int i = 0; i < c.Count; i++)
                {
                    float t = c.NormalizedAge(i);
                    if (t > start) c.Alpha[i] = c.InitialAlpha[i] * M.SimpleSpline(Mathf.Clamp01(1f - (t - start) / fade));
                }
            }
        }

        /// <summary>C_OP_FadeAndKill.</summary>
        private sealed class FadeAndKill : SourceOperatorFunction
        {
            private float startAlpha, endAlpha, startIn, endIn, startOut, endOut;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                startAlpha = f.GetFloat("start_alpha", 1f);
                endAlpha = f.GetFloat("end_alpha", 0f);
                startIn = f.GetFloat("start_fade_in_time", 0f);
                endIn = f.GetFloat("end_fade_in_time", 0.5f);
                startOut = f.GetFloat("start_fade_out_time", 0.5f);
                endOut = f.GetFloat("end_fade_out_time", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    float t = c.NormalizedAge(i);
                    if (t >= 1f)
                    {
                        c.KillParticle(i);
                        continue;
                    }
                    float initial = c.InitialAlpha[i];
                    if (t >= startIn && t < endIn && endIn > startIn)
                        c.Alpha[i] = Mathf.Lerp(startAlpha * initial, initial, (t - startIn) / (endIn - startIn));
                    else if (t >= startOut && t < endOut && endOut > startOut)
                        c.Alpha[i] = Mathf.Lerp(initial, endAlpha * initial, (t - startOut) / (endOut - startOut));
                }
            }
        }

        /// <summary>C_OP_ColorInterpolate.</summary>
        private sealed class ColorFade : SourceOperatorFunction
        {
            private Vector3 fadeColor;
            private float start, end;
            private bool ease;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                Color color = f.GetColor("color_fade", new Color32(255, 255, 255, 255));
                fadeColor = new Vector3(color.r, color.g, color.b);
                start = f.GetFloat("fade_start_time", 0f);
                end = f.GetFloat("fade_end_time", 1f);
                ease = f.GetBool("ease_in_and_out", true);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (end <= start) return;
                float width = end - start;
                for (int i = 0; i < c.Count; i++)
                {
                    if (c.Life[i] <= 0f) continue;
                    float t = c.NormalizedAge(i);
                    if (t < start || t >= end) continue;
                    float frac = (t - start) / width;
                    if (ease) frac = M.SimpleSpline(frac);
                    c.Tint[i] = Vector3.LerpUnclamped(c.InitialTint[i], fadeColor, frac * strength);
                }
            }
        }

        /// <summary>C_OP_InterpolateRadius.</summary>
        private sealed class RadiusScale : SourceOperatorFunction
        {
            private float start, end, startScale, endScale, bias;
            private bool ease;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                start = f.GetFloat("start_time", 0f);
                end = f.GetFloat("end_time", 1f);
                startScale = f.GetFloat("radius_start_scale", 1f);
                endScale = f.GetFloat("radius_end_scale", 1f);
                ease = f.GetBool("ease_in_and_out", false);
                bias = f.GetFloat("scale_bias", 0.5f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (end <= start) return;
                float width = end - start;
                for (int i = 0; i < c.Count; i++)
                {
                    if (c.Life[i] <= 0f) continue;
                    float t = c.NormalizedAge(i);
                    if (t < start || t >= end) continue;
                    float frac = (t - start) / width;
                    if (ease) frac = M.SimpleSpline(frac);
                    else if (bias != 0.5f) frac = M.BiasRational(frac, bias);
                    c.Radius[i] = c.InitialRadius[i] * Mathf.LerpUnclamped(startScale, endScale, frac);
                }
            }
        }

        /// <summary>C_OP_SpinUpdate.</summary>
        private sealed class RotationBasic : SourceOperatorFunction
        {
            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float dt = c.Dt * strength;
                for (int i = 0; i < c.Count; i++) c.Rotation[i] += c.RotationSpeed[i] * dt;
            }
        }

        /// <summary>CGeneralSpin (C_OP_Spin / C_OP_SpinYaw).</summary>
        private sealed class Spin : SourceOperatorFunction
        {
            private readonly int attribute;
            private readonly string rateKey, stopKey, minKey;
            private float rate, stop, minRate;

            public Spin(int attribute, string rateKey, string stopKey, string minKey)
            {
                this.attribute = attribute;
                this.rateKey = rateKey;
                this.stopKey = stopKey;
                this.minKey = minKey;
            }

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                rate = f.GetFloat(rateKey, 0f) * Mathf.Deg2Rad;
                stop = f.GetFloat(stopKey, 0f);
                minRate = f.GetFloat(minKey, 0f) * Mathf.Deg2Rad;
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float current = rate * strength;
                float minimum = minRate * strength;
                if (current == 0f) return;
                float dt = c.Dt;
                for (int i = 0; i < c.Count; i++)
                {
                    float r = current;
                    if (stop > 0f)
                    {
                        float age = c.CurTime - c.CreationTime[i];
                        r = age < stop ? Mathf.Lerp(current, minimum, age / stop) : minimum;
                    }
                    c.SetScalar(attribute, i, c.GetScalar(attribute, i) + r * dt);
                }
            }
        }

        /// <summary>C_OP_OscillateScalar.</summary>
        private sealed class OscillateScalar : SourceOperatorFunction
        {
            private int field;
            private float rateMin, rateMax, freqMin, freqMax, startMin, startMax, endMin, endMax, multiplier, phase;
            private bool proportional, proportionalWindow;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("oscillation field", M.AttrAlpha);
                rateMin = f.GetFloat("oscillation rate min", 0f);
                rateMax = f.GetFloat("oscillation rate max", 0f);
                if (M.IsAngleAttribute(field))
                {
                    rateMin *= Mathf.Deg2Rad;
                    rateMax *= Mathf.Deg2Rad;
                }
                freqMin = f.GetFloat("oscillation frequency min", 1f);
                freqMax = f.GetFloat("oscillation frequency max", 1f);
                proportional = f.GetBool("proportional 0/1", true);
                startMin = f.GetFloat("start time min", 0f);
                startMax = f.GetFloat("start time max", 0f);
                endMin = f.GetFloat("end time min", 1f);
                endMax = f.GetFloat("end time max", 1f);
                proportionalWindow = f.GetBool("start/end proportional", true);
                multiplier = f.GetFloat("oscillation multiplier", 2f);
                phase = f.GetFloat("oscillation start phase", 0.5f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float scale = strength * c.Dt;
                for (int i = 0; i < c.Count; i++)
                {
                    int id = c.ParticleId[i];
                    float age = c.CurTime - c.CreationTime[i];
                    float normalized = c.Life[i] > 0f ? age / c.Life[i] : 1f;
                    float windowTime = proportionalWindow ? normalized : age;
                    float start = M.HashRange(c.Seed, id, Salt + 1, startMin, startMax);
                    float end = M.HashRange(c.Seed, id, Salt + 2, endMin, endMax);
                    if (windowTime < start || windowTime >= end) continue;
                    float frequency = M.HashRange(c.Seed, id, Salt + 3, freqMin, freqMax);
                    float rate = M.HashRange(c.Seed, id, Salt + 4, rateMin, rateMax);
                    float cycleTime = proportional ? normalized : age;
                    float wave = Mathf.Sin((multiplier * cycleTime * frequency + phase) * Mathf.PI * 2f);
                    float value = c.GetScalar(field, i) + rate * scale * wave;
                    if (M.IsUnitAttribute(field)) value = Mathf.Clamp01(value);
                    c.SetScalar(field, i, value);
                }
            }
        }

        /// <summary>C_OP_OscillateVector.</summary>
        private sealed class OscillateVector : SourceOperatorFunction
        {
            private int field;
            private Vector3 rateMin, rateMax, freqMin, freqMax;
            private float startMin, startMax, endMin, endMax, multiplier, phase;
            private bool proportional, proportionalWindow;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("oscillation field", M.AttrXyz);
                rateMin = f.GetVector("oscillation rate min", Vector3.zero);
                rateMax = f.GetVector("oscillation rate max", Vector3.zero);
                freqMin = f.GetVector("oscillation frequency min", Vector3.one);
                freqMax = f.GetVector("oscillation frequency max", Vector3.one);
                proportional = f.GetBool("proportional 0/1", true);
                startMin = f.GetFloat("start time min", 0f);
                startMax = f.GetFloat("start time max", 0f);
                endMin = f.GetFloat("end time min", 1f);
                endMax = f.GetFloat("end time max", 1f);
                proportionalWindow = f.GetBool("start/end proportional", true);
                multiplier = f.GetFloat("oscillation multiplier", 2f);
                phase = f.GetFloat("oscillation start phase", 0.5f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float scale = strength * c.Dt;
                for (int i = 0; i < c.Count; i++)
                {
                    int id = c.ParticleId[i];
                    float age = c.CurTime - c.CreationTime[i];
                    float normalized = c.Life[i] > 0f ? age / c.Life[i] : 1f;
                    float windowTime = proportionalWindow ? normalized : age;
                    float start = M.HashRange(c.Seed, id, Salt + 1, startMin, startMax);
                    float end = M.HashRange(c.Seed, id, Salt + 2, endMin, endMax);
                    if (windowTime < start || windowTime >= end) continue;
                    float cycleTime = proportional ? normalized : age;
                    Vector3 delta;
                    delta.x = Wave(c, id, 10, rateMin.x, rateMax.x, freqMin.x, freqMax.x, cycleTime);
                    delta.y = Wave(c, id, 20, rateMin.y, rateMax.y, freqMin.y, freqMax.y, cycleTime);
                    delta.z = Wave(c, id, 30, rateMin.z, rateMax.z, freqMin.z, freqMax.z, cycleTime);
                    c.SetVector(field, i, c.GetVector(field, i) + delta * scale);
                }
            }

            private float Wave(SourceParticleCollection c, int id, int axis, float rMin, float rMax, float fMin, float fMax, float t)
            {
                float frequency = M.HashRange(c.Seed, id, Salt + axis, fMin, fMax);
                float rate = M.HashRange(c.Seed, id, Salt + axis + 1, rMin, rMax);
                return rate * Mathf.Sin((multiplier * t * frequency + phase) * Mathf.PI * 2f);
            }
        }

        /// <summary>C_OP_OscillateScalarSimple.</summary>
        private sealed class OscillateScalarSimple : SourceOperatorFunction
        {
            private int field;
            private float rate, frequency, multiplier, phase;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("oscillation field", M.AttrAlpha);
                rate = f.GetFloat("oscillation rate", 0f);
                if (M.IsAngleAttribute(field)) rate *= Mathf.Deg2Rad;
                frequency = f.GetFloat("oscillation frequency", 1f);
                multiplier = f.GetFloat("oscillation multiplier", 2f);
                phase = f.GetFloat("oscillation start phase", 0.5f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float scale = rate * strength * c.Dt;
                for (int i = 0; i < c.Count; i++)
                {
                    float age = c.CurTime - c.CreationTime[i];
                    float value = c.GetScalar(field, i) + scale * Mathf.Sin((multiplier * age * frequency + phase) * Mathf.PI * 2f);
                    if (M.IsUnitAttribute(field)) value = Mathf.Clamp01(value);
                    c.SetScalar(field, i, value);
                }
            }
        }

        /// <summary>C_OP_PositionLock (also used to approximate Movement Lock to Bone).</summary>
        private sealed class PositionLock : SourceOperatorFunction
        {
            private readonly bool bone;
            private int cp;
            private float startMin, startMax, startExp, endMin, endMax, endExp, range;
            private bool lockRotation;

            public PositionLock(bool bone) { this.bone = bone; }

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("control_point_number", 0));
                if (bone)
                {
                    float fadeStart = f.GetFloat("lifetime fade start", 0f);
                    float fadeEnd = f.GetFloat("lifetime fade end", 0f);
                    bool hasFade = fadeEnd > fadeStart;
                    startMin = startMax = hasFade ? fadeStart : 1f;
                    endMin = endMax = hasFade ? fadeEnd : 1f;
                    startExp = endExp = 1f;
                    lockRotation = true;
                    range = 0f;
                    return;
                }
                startMin = f.GetFloat("start_fadeout_min", 1f);
                startMax = f.GetFloat("start_fadeout_max", 1f);
                startExp = f.GetFloat("start_fadeout_exponent", 1f);
                endMin = f.GetFloat("end_fadeout_min", 1f);
                endMax = f.GetFloat("end_fadeout_max", 1f);
                endExp = f.GetFloat("end_fadeout_exponent", 1f);
                range = f.GetFloat("distance fade range", 0f);
                lockRotation = f.GetBool("lock rotation", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (c.Space.ignorePositionLock) return;
                SourceControlPoint p = c.GetControlPoint(cp);
                Vector3 delta = p.position - p.prevPosition;
                bool rotated = lockRotation && (p.forward != p.prevForward || p.left != p.prevLeft || p.up != p.prevUp);
                if (delta.sqrMagnitude == 0f && !rotated) return;

                for (int i = 0; i < c.Count; i++)
                {
                    int id = c.ParticleId[i];
                    float t = c.NormalizedAge(i);
                    float weight = strength;
                    float startFade = M.HashRangeExp(c.Seed, id, Salt + 1, startMin, startMax, startExp);
                    if (t > startFade)
                    {
                        float endFade = M.HashRangeExp(c.Seed, id, Salt + 2, endMin, endMax, endExp);
                        weight *= endFade > startFade ? 1f - Mathf.Clamp01((t - startFade) / (endFade - startFade)) : 0f;
                    }
                    if (range > 0f) weight *= 1f - Mathf.Clamp01((c.Xyz[i] - p.position).magnitude / range);
                    if (weight <= 0f) continue;

                    if (rotated)
                    {
                        Vector3 x = c.Xyz[i] - p.prevPosition;
                        Vector3 px = c.PrevXyz[i] - p.prevPosition;
                        Vector3 lx = new Vector3(Vector3.Dot(x, p.prevForward), Vector3.Dot(x, p.prevLeft), Vector3.Dot(x, p.prevUp));
                        Vector3 lp = new Vector3(Vector3.Dot(px, p.prevForward), Vector3.Dot(px, p.prevLeft), Vector3.Dot(px, p.prevUp));
                        Vector3 nx = p.position + p.forward * lx.x + p.left * lx.y + p.up * lx.z;
                        Vector3 np = p.position + p.forward * lp.x + p.left * lp.y + p.up * lp.z;
                        c.Xyz[i] = Vector3.LerpUnclamped(c.Xyz[i], nx, weight);
                        c.PrevXyz[i] = Vector3.LerpUnclamped(c.PrevXyz[i], np, weight);
                    }
                    else
                    {
                        c.Xyz[i] += delta * weight;
                        c.PrevXyz[i] += delta * weight;
                    }
                }
            }
        }

        /// <summary>C_OP_DampenToCP.</summary>
        private sealed class DampenToCp : SourceOperatorFunction
        {
            private int cp;
            private float range, scale;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("control_point_number", 0));
                range = f.GetFloat("falloff range", 100f);
                scale = f.GetFloat("dampen scale", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (range <= 0f) return;
                Vector3 center = c.GetControlPoint(cp).position;
                for (int i = 0; i < c.Count; i++)
                {
                    float distance = (c.Xyz[i] - center).magnitude;
                    if (distance > range) continue;
                    float amount = Mathf.Pow(distance / range, scale);
                    amount = Mathf.Lerp(1f, amount, strength);
                    Vector3 velocity = (c.Xyz[i] - c.PrevXyz[i]) * amount;
                    c.PrevXyz[i] = c.Xyz[i] - velocity;
                }
            }
        }

        /// <summary>C_OP_MaxVelocity.</summary>
        private sealed class MaxVelocity : SourceOperatorFunction
        {
            private float maximum;
            private int overrideCp, overrideField;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                maximum = f.GetFloat("Maximum Velocity", 0f);
                overrideCp = f.GetInt("Override Max Velocity from this CP", -1);
                overrideField = f.GetInt("Override CP field", 0);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float max = maximum;
                if (overrideCp >= 0) max = c.GetControlPoint(ClampCp(overrideCp)).position[Mathf.Clamp(overrideField, 0, 2)];
                if (max <= 0f || c.Dt <= 0f) return;
                float maxDisplacement = max * c.Dt;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 d = c.Xyz[i] - c.PrevXyz[i];
                    float length = d.magnitude;
                    if (length > maxDisplacement) c.PrevXyz[i] = c.Xyz[i] - d * (maxDisplacement / length);
                }
            }
        }

        /// <summary>C_OP_VelocityMatchingForce.</summary>
        private sealed class MatchVelocities : SourceOperatorFunction
        {
            private float directionStrength, speedStrength;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                directionStrength = f.GetFloat("Direction Matching Strength", 0.25f);
                speedStrength = f.GetFloat("Speed Matching Strength", 0.25f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                int n = c.Count;
                if (n < 2) return;
                Vector3 sum = Vector3.zero;
                float speedSum = 0f;
                for (int i = 0; i < n; i++)
                {
                    Vector3 v = c.Xyz[i] - c.PrevXyz[i];
                    sum += v;
                    speedSum += v.magnitude;
                }
                Vector3 averageDirection = sum.sqrMagnitude > 1e-12f ? sum.normalized : Vector3.zero;
                float averageSpeed = speedSum / n;
                for (int i = 0; i < n; i++)
                {
                    Vector3 v = c.Xyz[i] - c.PrevXyz[i];
                    float speed = v.magnitude;
                    Vector3 direction = speed > 1e-8f ? v / speed : averageDirection;
                    direction = Vector3.Lerp(direction, averageDirection, directionStrength * strength);
                    if (direction.sqrMagnitude > 1e-12f) direction.Normalize();
                    speed = Mathf.Lerp(speed, averageSpeed, speedStrength * strength);
                    c.PrevXyz[i] = c.Xyz[i] - direction * speed;
                }
            }
        }

        /// <summary>C_OP_MovementRotateParticleAroundAxis.</summary>
        private sealed class RotateAroundAxis : SourceOperatorFunction
        {
            private Vector3 axis;
            private float rate;
            private int cp;
            private bool local;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                axis = f.GetVector("Rotation Axis", new Vector3(0f, 0f, 1f));
                rate = f.GetFloat("Rotation Rate", 180f);
                cp = ClampCp(f.GetInt("Control Point", 0));
                local = f.GetBool("Use Local Space", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                SourceControlPoint p = c.GetControlPoint(cp);
                Vector3 a = local ? p.Rotate(axis) : axis;
                if (a.sqrMagnitude < 1e-12f) return;
                Quaternion q = Quaternion.AngleAxis(rate * strength * c.Dt, a.normalized);
                for (int i = 0; i < c.Count; i++)
                {
                    c.Xyz[i] = p.position + q * (c.Xyz[i] - p.position);
                    c.PrevXyz[i] = p.position + q * (c.PrevXyz[i] - p.position);
                }
            }
        }

        /// <summary>C_OP_MaintainSequentialPath.</summary>
        private sealed class MaintainPath : SourceOperatorFunction
        {
            private SourcePathParameters path;
            private float maxDistance, numToAssign, cohesion;
            private bool loop;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                path = SourcePathParameters.Read(f);
                maxDistance = f.GetFloat("maximum distance", 0f);
                numToAssign = f.GetFloat("particles to map from start to end", 100f);
                loop = f.GetBool("restart behavior (0 = bounce, 1 = loop )", true);
                cohesion = f.GetFloat("cohesion strength", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                Vector3 s, m, e;
                path.Calculate(c, c.CurTime, out s, out m, out e);
                int n = Mathf.Max(1, Mathf.RoundToInt(numToAssign));
                float weight = Mathf.Clamp01(cohesion) * strength;
                for (int i = 0; i < c.Count; i++)
                {
                    int id = c.ParticleId[i];
                    float index = id % n;
                    if (!loop && ((id / n) & 1) == 1) index = n - 1 - index;
                    float t = n > 1 ? index / (n - 1f) : 0f;
                    Vector3 target = SourcePathParameters.Evaluate(s, m, e, t);
                    if (maxDistance > 0f) target += c.RandomVector(-maxDistance, maxDistance);
                    Vector3 delta = (target - c.Xyz[i]) * weight;
                    c.Xyz[i] += delta;
                    c.PrevXyz[i] += delta;
                    c.PathT[i] = t;
                }
            }
        }

        /// <summary>C_OP_LockToSavedSequentialPath. Uses the saved path position and offset.</summary>
        private sealed class LockToSavedPath : SourceOperatorFunction
        {
            private SourcePathParameters path;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                path = SourcePathParameters.Read(f);
                // The operator usually leaves its CP fields at defaults and relies on the path
                // that created the particles; borrow that path definition when present.
                if (!f.Has("start control point number") && !f.Has("end control point number") && c.Definition.initializers != null)
                {
                    for (int i = 0; i < c.Definition.initializers.Length; i++)
                    {
                        SourcePcfFunction init = c.Definition.initializers[i];
                        if (init != null && string.Equals(init.functionName, "Position Along Path Sequential", StringComparison.OrdinalIgnoreCase))
                        {
                            path = SourcePathParameters.Read(init);
                            break;
                        }
                    }
                }
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                Vector3 s, m, e;
                path.Calculate(c, c.CurTime, out s, out m, out e);
                for (int i = 0; i < c.Count; i++)
                {
                    if (c.PathT[i] < 0f) continue;
                    Vector3 target = SourcePathParameters.Evaluate(s, m, e, c.PathT[i]) + c.HitboxXyz[i];
                    Vector3 delta = (target - c.Xyz[i]) * strength;
                    c.Xyz[i] += delta;
                    c.PrevXyz[i] += delta;
                }
            }
        }

        /// <summary>C_OP_Orient2DRelToCP.</summary>
        private sealed class OrientRelativeToCp : SourceOperatorFunction
        {
            private float offset, spinStrength;
            private int cp, field;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                offset = f.GetFloat("Rotation Offset", 0f) * Mathf.Deg2Rad;
                spinStrength = f.GetFloat("Spin Strength", 1f);
                cp = ClampCp(f.GetInt("Control Point", 0));
                field = f.GetInt("Rotation Field", M.AttrRotation);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                Vector3 center = c.GetControlPoint(cp).position;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 d = c.Xyz[i] - center;
                    float target = Mathf.Atan2(d.y, d.x) + offset;
                    float current = c.GetScalar(field, i);
                    c.SetScalar(field, i, Mathf.LerpAngle(current * Mathf.Rad2Deg, target * Mathf.Rad2Deg, spinStrength * strength) * Mathf.Deg2Rad);
                }
            }
        }

        /// <summary>C_OP_OrientTo2dDirection.</summary>
        private sealed class OrientTo2DDirection : SourceOperatorFunction
        {
            private float offset, spinStrength;
            private int field;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                offset = f.GetFloat("Rotation Offset", 0f) * Mathf.Deg2Rad;
                spinStrength = f.GetFloat("Spin Strength", 1f);
                field = f.GetInt("Rotation Field", M.AttrRotation);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 v = c.Xyz[i] - c.PrevXyz[i];
                    if (v.x * v.x + v.y * v.y < 1e-10f) continue;
                    float target = Mathf.Atan2(v.y, v.x) + offset;
                    float current = c.GetScalar(field, i);
                    c.SetScalar(field, i, Mathf.LerpAngle(current * Mathf.Rad2Deg, target * Mathf.Rad2Deg, spinStrength * strength) * Mathf.Deg2Rad);
                }
            }
        }

        private sealed class RotationFromCpForward : SourceOperatorFunction
        {
            private int cp, field;
            private float offset;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("Control Point Number", 0));
                field = f.GetInt("Rotation Field", M.AttrRotation);
                offset = f.GetFloat("Rotation Offset", 0f) * Mathf.Deg2Rad;
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                Vector3 fwd = c.GetControlPoint(cp).forward;
                float angle = Mathf.Atan2(fwd.y, fwd.x) + offset;
                for (int i = 0; i < c.Count; i++) c.SetScalar(field, i, angle);
            }
        }

        /// <summary>C_OP_ControlpointLight (point lights only).</summary>
        private sealed class ControlPointLight : SourceOperatorFunction
        {
            private struct LightData
            {
                public int cp;
                public Vector3 offset;
                public Vector3 color;
                public float half;
                public float zero;
            }

            private readonly List<LightData> lights = new List<LightData>();
            private float colorBias;
            private bool clampMin, clampMax;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                for (int k = 1; k <= 4; k++)
                {
                    string prefix = "Light " + k + " ";
                    Color color = f.GetColor(prefix + "Color", new Color32(0, 0, 0, 255));
                    if (color.r <= 0f && color.g <= 0f && color.b <= 0f) continue;
                    lights.Add(new LightData
                    {
                        cp = ClampCp(f.GetInt(prefix + "Control Point", 0)),
                        offset = f.GetVector(prefix + "Control Point Offset", Vector3.zero),
                        color = new Vector3(color.r, color.g, color.b),
                        half = Mathf.Max(0.001f, f.GetFloat(prefix + "50% Distance", 50f)),
                        zero = Mathf.Max(0.002f, f.GetFloat(prefix + "0% Distance", 100f))
                    });
                }
                colorBias = f.GetFloat("Initial Color Bias", 0f);
                clampMin = f.GetBool("Clamp Minimum Light Value to Initial Color", false);
                clampMax = f.GetBool("Clamp Maximum Light Value to Initial Color", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (lights.Count == 0) return;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 light = Vector3.one * colorBias;
                    for (int k = 0; k < lights.Count; k++)
                    {
                        LightData l = lights[k];
                        float d = (c.Xyz[i] - (c.GetControlPoint(l.cp).position + l.offset)).magnitude;
                        float falloff = d <= l.half
                            ? Mathf.Lerp(1f, 0.5f, d / l.half)
                            : Mathf.Lerp(0.5f, 0f, Mathf.Clamp01((d - l.half) / Mathf.Max(0.001f, l.zero - l.half)));
                        light += l.color * falloff;
                    }
                    Vector3 initial = c.InitialTint[i];
                    Vector3 lit = Vector3.Scale(initial, light);
                    if (clampMin) lit = Vector3.Max(lit, initial);
                    if (clampMax) lit = Vector3.Min(lit, initial);
                    c.Tint[i] = Vector3.Lerp(c.Tint[i], lit, strength);
                }
            }
        }

        private static void WriteRemap(SourceParticleCollection c, int field, int i, float value, bool scaleInitial)
        {
            if (field == M.AttrTint)
            {
                c.Tint[i] = scaleInitial ? c.InitialTint[i] * value : new Vector3(value, value, value);
                return;
            }
            if (scaleInitial) value *= c.GetInitialScalar(field, i);
            else if (M.IsAngleAttribute(field)) value *= Mathf.Deg2Rad;
            if (M.IsUnitAttribute(field)) value = Mathf.Clamp01(value);
            c.SetScalar(field, i, value);
        }

        /// <summary>C_OP_DistanceToCP.</summary>
        private sealed class RemapDistanceToCp : SourceOperatorFunction
        {
            private int cp, output;
            private float inMin, inMax, outMin, outMax;
            private bool scaleInitial, activeRange;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("control point", 0));
                output = f.GetInt("output field", M.AttrRadius);
                inMin = f.GetFloat("distance minimum", 0f);
                inMax = f.GetFloat("distance maximum", 128f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                scaleInitial = f.GetBool("output is scalar of initial random range", true);
                activeRange = f.GetBool("only active within specified distance", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                Vector3 center = c.GetControlPoint(cp).position;
                for (int i = 0; i < c.Count; i++)
                {
                    float d = (c.Xyz[i] - center).magnitude;
                    if (activeRange && (d < inMin || d > inMax)) continue;
                    WriteRemap(c, output, i, M.RemapValClamped(d, inMin, inMax, outMin, outMax), scaleInitial);
                }
            }
        }

        /// <summary>C_OP_RemapCPtoScalar.</summary>
        private sealed class RemapCpToScalar : SourceOperatorFunction
        {
            private int cp, component, output;
            private float inMin, inMax, outMin, outMax;
            private bool scaleInitial;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("input control point number", 0));
                component = Mathf.Clamp(f.GetInt("input field 0-2 X/Y/Z", 0), 0, 2);
                output = f.GetInt("output field", M.AttrRadius);
                inMin = f.GetFloat("input minimum", 0f);
                inMax = f.GetFloat("input maximum", 1f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                scaleInitial = f.GetBool("output is scalar of initial random range", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float value = M.RemapValClamped(c.GetControlPoint(cp).position[component], inMin, inMax, outMin, outMax);
                for (int i = 0; i < c.Count; i++) WriteRemap(c, output, i, value, scaleInitial);
            }
        }

        /// <summary>C_OP_DistanceBetweenCPs.</summary>
        private sealed class RemapDistanceBetweenCps : SourceOperatorFunction
        {
            private int startCp, endCp, output;
            private float inMin, inMax, outMin, outMax;
            private bool scaleInitial;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                startCp = ClampCp(f.GetInt("starting control point", 0));
                endCp = ClampCp(f.GetInt("ending control point", 1));
                output = f.GetInt("output field", M.AttrRadius);
                inMin = f.GetFloat("distance minimum", 0f);
                inMax = f.GetFloat("distance maximum", 128f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                scaleInitial = f.GetBool("output is scalar of initial random range", true);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float d = (c.GetControlPoint(startCp).position - c.GetControlPoint(endCp).position).magnitude;
                float value = M.RemapValClamped(d, inMin, inMax, outMin, outMax);
                for (int i = 0; i < c.Count; i++) WriteRemap(c, output, i, value, scaleInitial);
            }
        }

        /// <summary>C_OP_RemapScalar.</summary>
        private sealed class RemapScalar : SourceOperatorFunction
        {
            private int input, output;
            private float inMin, inMax, outMin, outMax;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                input = f.GetInt("input field", M.AttrCreationTime);
                output = f.GetInt("output field", M.AttrRadius);
                inMin = f.GetFloat("input minimum", 0f);
                inMax = f.GetFloat("input maximum", 1f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                    WriteRemap(c, output, i, M.RemapValClamped(c.GetScalar(input, i), inMin, inMax, outMin, outMax), false);
            }
        }

        /// <summary>C_OP_RemapSpeed.</summary>
        private sealed class RemapSpeed : SourceOperatorFunction
        {
            private int output;
            private float inMin, inMax, outMin, outMax;
            private bool scaleInitial;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                output = f.GetInt("output field", M.AttrRadius);
                inMin = f.GetFloat("input minimum", 0f);
                inMax = f.GetFloat("input maximum", 128f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
                scaleInitial = f.GetBool("output is scalar of current value", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (c.Dt <= 0f) return;
                for (int i = 0; i < c.Count; i++)
                {
                    float speed = (c.Xyz[i] - c.PrevXyz[i]).magnitude / c.Dt;
                    WriteRemap(c, output, i, M.RemapValClamped(speed, inMin, inMax, outMin, outMax), scaleInitial);
                }
            }
        }

        /// <summary>C_OP_RemapAverageScalarValuetoCP.</summary>
        private sealed class RemapAverageToCp : SourceOperatorFunction
        {
            private int field, outputCp, component;
            private float inMin, inMax, outMin, outMax;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("Scalar field", M.AttrRadius);
                outputCp = ClampCp(f.GetInt("output control point", 1));
                component = Mathf.Clamp(f.GetInt("output vector field 0-2", 0), 0, 2);
                inMin = f.GetFloat("input volume minimum", 0f);
                inMax = f.GetFloat("input volume maximum", 1f);
                outMin = f.GetFloat("output minimum", 0f);
                outMax = f.GetFloat("output maximum", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (c.Count == 0) return;
                float sum = 0f;
                for (int i = 0; i < c.Count; i++) sum += c.GetScalar(field, i);
                Vector3 p = c.GetControlPoint(outputCp).position;
                p[component] = M.RemapValClamped(sum / c.Count, inMin, inMax, outMin, outMax);
                c.SetControlPointPosition(outputCp, p);
            }
        }

        /// <summary>C_OP_SetControlPointPositions.</summary>
        private sealed class SetControlPointPositions : SourceOperatorFunction
        {
            private readonly int[] cps = new int[4];
            private readonly Vector3[] locations = new Vector3[4];
            private bool world;
            private int head;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                string[] names = { "First", "Second", "Third", "Fourth" };
                Vector3[] defaults = { new Vector3(128f, 0f, 0f), new Vector3(0f, 128f, 0f), new Vector3(-128f, 0f, 0f), new Vector3(0f, -128f, 0f) };
                for (int k = 0; k < 4; k++)
                {
                    cps[k] = f.GetInt(names[k] + " Control Point Number", k + 1);
                    locations[k] = f.GetVector(names[k] + " Control Point Location", defaults[k]);
                }
                world = f.GetBool("Set positions in world space", false);
                head = ClampCp(f.GetInt("Control Point to offset positions from", 0));
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                SourceControlPoint h = c.GetControlPoint(head);
                for (int k = 0; k < 4; k++)
                {
                    int cp = cps[k];
                    if (cp < 0 || cp >= SourceParticleCollection.MaxControlPoints || cp == head) continue;
                    Vector3 p = world ? locations[k] : h.Transform(locations[k]);
                    c.SetControlPoint(cp, p, h.forward, h.left, h.up, c.ControlPointObjects[cp]);
                }
            }
        }

        private sealed class SetCpToCenter : SourceOperatorFunction
        {
            private int cp;
            private Vector3 offset;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("Control Point Number to Set", 1));
                offset = f.GetVector("Center Offset", Vector3.zero);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (c.Count == 0) return;
                Vector3 sum = Vector3.zero;
                for (int i = 0; i < c.Count; i++) sum += c.Xyz[i];
                c.SetControlPointPosition(cp, sum / c.Count + offset);
            }
        }

        /// <summary>C_OP_SetControlPointToPlayer: the active camera stands in for the player.</summary>
        private sealed class SetCpToPlayer : SourceOperatorFunction
        {
            private int cp;
            private Vector3 offset;
            private bool eyeOrientation;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("Control Point Number", 1));
                offset = f.GetVector("Control Point Offset", Vector3.zero);
                eyeOrientation = f.GetBool("Use Eye Orientation", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (!c.Space.hasCamera) return;
                Vector3 position = c.Space.CameraPositionSource + offset;
                if (eyeOrientation)
                {
                    Vector3 fwd = M.UnityToSourceDir(c.Space.cameraForwardUnity).normalized;
                    Vector3 up = new Vector3(0f, 0f, 1f);
                    Vector3 left = Vector3.Cross(up, fwd).normalized;
                    up = Vector3.Cross(fwd, left).normalized;
                    c.SetControlPoint(cp, position, fwd, left, up, null);
                }
                else c.SetControlPointPosition(cp, position);
            }
        }

        /// <summary>C_OP_SetChildControlPoints.</summary>
        private sealed class SetChildControlPoints : SourceOperatorFunction
        {
            private int group, first, count, firstParticle;
            private bool setOrientation;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                group = f.GetInt("Group ID to affect", 0);
                first = f.GetInt("First control point to set", 0);
                count = f.GetInt("# of control points to set", 1);
                firstParticle = f.GetInt("first particle to copy", 0);
                setOrientation = f.GetBool("set orientation", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int k = 0; k < c.Children.Count; k++)
                {
                    SourceParticleCollection child = c.Children[k];
                    if (child.GroupId != group) continue;
                    for (int n = 0; n < count; n++)
                    {
                        int p = firstParticle + n;
                        int cp = first + n;
                        if (p >= c.Count || cp >= SourceParticleCollection.MaxControlPoints) break;
                        SourceControlPoint current = child.GetControlPoint(cp);
                        Vector3 fwd = current.forward, left = current.left, up = current.up;
                        if (setOrientation)
                        {
                            Vector3 v = c.Xyz[p] - c.PrevXyz[p];
                            if (v.sqrMagnitude > 1e-10f)
                            {
                                fwd = v.normalized;
                                Vector3 worldUp = Mathf.Abs(fwd.z) > 0.99f ? new Vector3(1f, 0f, 0f) : new Vector3(0f, 0f, 1f);
                                left = Vector3.Cross(worldUp, fwd).normalized;
                                up = Vector3.Cross(fwd, left).normalized;
                            }
                        }
                        child.SetControlPoint(cp, c.Xyz[p], fwd, left, up, null);
                    }
                }
            }
        }

        /// <summary>C_OP_SetControlPointRotation.</summary>
        private sealed class SetCpRotation : SourceOperatorFunction
        {
            private Vector3 axis;
            private float rate;
            private int cp, localCp;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                axis = f.GetVector("Rotation Axis", new Vector3(0f, 0f, 1f));
                rate = f.GetFloat("Rotation Rate", 180f);
                cp = ClampCp(f.GetInt("Control Point", 0));
                localCp = f.GetInt("Local Space Control Point", -1);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                Vector3 a = localCp >= 0 ? c.GetControlPoint(ClampCp(localCp)).Rotate(axis) : axis;
                if (a.sqrMagnitude < 1e-12f) return;
                Quaternion q = Quaternion.AngleAxis(rate * strength * c.Dt, a.normalized);
                SourceControlPoint p = c.GetControlPoint(cp);
                c.SetControlPoint(cp, p.position, q * p.forward, q * p.left, q * p.up, c.ControlPointObjects[cp]);
            }
        }

        /// <summary>C_OP_Cull.</summary>
        private sealed class CullRandom : SourceOperatorFunction
        {
            private float percentage, start, end, exponent;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                percentage = f.GetFloat("Cull Percentage", 0.5f);
                start = f.GetFloat("Cull Start Time", 0f);
                end = f.GetFloat("Cull End Time", 1f);
                exponent = f.GetFloat("Cull Time Exponent", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    int id = c.ParticleId[i];
                    if (M.HashFloat01(c.Seed, id, Salt) >= percentage * strength) continue;
                    float cullTime = M.HashRangeExp(c.Seed, id, Salt + 1, start, end, exponent);
                    if (c.NormalizedAge(i) >= cullTime) c.KillParticle(i);
                }
            }
        }

        private sealed class CullPlane : SourceOperatorFunction
        {
            private int cp;
            private float offset;
            private Vector3 normal;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                cp = ClampCp(f.GetInt("Control Point for point on plane", 0));
                offset = f.GetFloat("Cull plane offset", 0f);
                normal = f.GetVector("Plane Normal", new Vector3(0f, 0f, 1f));
                if (normal.sqrMagnitude > 1e-12f) normal.Normalize();
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                Vector3 origin = c.GetControlPoint(cp).position + normal * offset;
                for (int i = 0; i < c.Count; i++)
                    if (Vector3.Dot(c.Xyz[i] - origin, normal) < 0f) c.KillParticle(i);
            }
        }

        /// <summary>C_OP_Noise.</summary>
        private sealed class NoiseScalar : SourceOperatorFunction
        {
            private int field;
            private float min, max, scale, animScale;
            private bool additive;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("output field", M.AttrRadius);
                min = f.GetFloat("output minimum", 0f);
                max = f.GetFloat("output maximum", 1f);
                if (M.IsAngleAttribute(field))
                {
                    min *= Mathf.Deg2Rad;
                    max *= Mathf.Deg2Rad;
                }
                scale = f.GetFloat("noise coordinate scale", 0.1f);
                animScale = f.GetFloat("Noise animation time scale", 0f);
                additive = f.GetBool("additive", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float time = c.CurTime * animScale;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 coord = c.Xyz[i] * scale + new Vector3(time, time, time);
                    float value = Mathf.Lerp(min, max, M.NoiseTo01(M.Noise(coord), false, false));
                    if (additive) value += c.GetInitialScalar(field, i);
                    if (M.IsUnitAttribute(field)) value = Mathf.Clamp01(value);
                    c.SetScalar(field, i, Mathf.Lerp(c.GetScalar(field, i), value, strength));
                }
            }
        }

        /// <summary>C_OP_VectorNoise.</summary>
        private sealed class NoiseVector : SourceOperatorFunction
        {
            private int field;
            private Vector3 min, max;
            private float scale, animScale;
            private bool additive;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("output field", M.AttrTint);
                min = f.GetVector("output minimum", Vector3.zero);
                max = f.GetVector("output maximum", Vector3.one);
                scale = f.GetFloat("noise coordinate scale", 0.1f);
                animScale = f.GetFloat("Noise animation time scale", 0f);
                additive = f.GetBool("additive", false);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                float time = c.CurTime * animScale;
                for (int i = 0; i < c.Count; i++)
                {
                    Vector3 coord = c.Xyz[i] * scale + new Vector3(time, time, time);
                    Vector3 value = new Vector3(
                        Mathf.Lerp(min.x, max.x, M.NoiseTo01(M.Noise(coord), false, false)),
                        Mathf.Lerp(min.y, max.y, M.NoiseTo01(M.Noise(coord + new Vector3(31.4f, 7.1f, -12.9f)), false, false)),
                        Mathf.Lerp(min.z, max.z, M.NoiseTo01(M.Noise(coord + new Vector3(-21.7f, 41.3f, 5.3f)), false, false)));
                    if (additive) value += c.GetInitialVector(field, i);
                    c.SetVector(field, i, Vector3.Lerp(c.GetVector(field, i), value, strength));
                }
            }
        }

        /// <summary>C_OP_RampScalarLinear / Spline (random and simple variants).</summary>
        private sealed class RampScalar : SourceOperatorFunction
        {
            private readonly bool spline;
            private readonly bool random;
            private int field;
            private float rateMin, rateMax, startMin, startMax, endMin, endMax, bias;
            private bool proportional, easeOut;

            public RampScalar(bool spline, bool random)
            {
                this.spline = spline;
                this.random = random;
            }

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("ramp field", M.AttrRadius);
                if (random)
                {
                    rateMin = f.GetFloat("ramp rate min", 0f);
                    rateMax = f.GetFloat("ramp rate max", 0f);
                    startMin = f.GetFloat("start time min", 0f);
                    startMax = f.GetFloat("start time max", 0f);
                    endMin = f.GetFloat("end time min", 1f);
                    endMax = f.GetFloat("end time max", 1f);
                    proportional = f.GetBool("start/end proportional", true);
                }
                else
                {
                    rateMin = rateMax = f.GetFloat("ramp rate", 0f);
                    startMin = startMax = f.GetFloat("start time", 0f);
                    endMin = endMax = f.GetFloat("end time", 1f);
                    proportional = true;
                }
                if (M.IsAngleAttribute(field))
                {
                    rateMin *= Mathf.Deg2Rad;
                    rateMax *= Mathf.Deg2Rad;
                }
                easeOut = f.GetBool("ease out", false);
                bias = f.GetFloat("bias", 0.5f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++)
                {
                    int id = c.ParticleId[i];
                    float t = proportional ? c.NormalizedAge(i) : c.CurTime - c.CreationTime[i];
                    float start = M.HashRange(c.Seed, id, Salt + 1, startMin, startMax);
                    float end = M.HashRange(c.Seed, id, Salt + 2, endMin, endMax);
                    if (t < start || t >= end) continue;
                    float rate = M.HashRange(c.Seed, id, Salt + 3, rateMin, rateMax);
                    if (spline && end > start)
                    {
                        float frac = (t - start) / (end - start);
                        if (bias != 0.5f) frac = M.Bias(frac, bias);
                        float weight = 6f * frac * (1f - frac);
                        if (easeOut) weight = 2f * (1f - frac);
                        rate *= weight;
                    }
                    float value = c.GetScalar(field, i) + rate * c.Dt * strength;
                    if (M.IsUnitAttribute(field)) value = Mathf.Clamp01(value);
                    c.SetScalar(field, i, value);
                }
            }
        }

        /// <summary>C_OP_RestartAfterDuration.</summary>
        private sealed class RestartAfterDuration : SourceOperatorFunction
        {
            private float min, max;
            private int scaleCp, scaleField, childGroup;
            private bool onlyChildren;
            private float next = -1f;
            private int restarts;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                min = f.GetFloat("Minimum Restart Time", 0f);
                max = f.GetFloat("Maximum Restart Time", 1f);
                scaleCp = f.GetInt("Control Point to Scale Duration", -1);
                scaleField = Mathf.Clamp(f.GetInt("Control Point field X/Y/Z", 0), 0, 2);
                onlyChildren = f.GetBool("Only Restart Children", false);
                childGroup = f.GetInt("Child Group ID", 0);
            }

            private float Duration(SourceParticleCollection c)
            {
                float d = M.HashRange(c.Seed, restarts, Salt, min, max);
                if (scaleCp >= 0) d *= c.GetControlPoint(ClampCp(scaleCp)).position[scaleField];
                return d;
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (next < 0f) next = c.CurTime + Duration(c);
                if (c.CurTime < next) return;
                restarts++;
                if (onlyChildren)
                {
                    for (int i = 0; i < c.Children.Count; i++)
                        if (c.Children[i].GroupId == childGroup) c.Children[i].Restart();
                }
                else c.Restart();
                next = c.CurTime + Mathf.Max(0.0001f, Duration(c));
            }
        }

        /// <summary>C_OP_StopAfterCPDuration.</summary>
        private sealed class StopAfterDuration : SourceOperatorFunction
        {
            private float duration;
            private int scaleCp, scaleField;
            private bool destroy, endCap;
            private bool stopped;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                duration = f.GetFloat("Duration at which to stop", 1f);
                scaleCp = f.GetInt("Control Point to Scale Duration", -1);
                scaleField = Mathf.Clamp(f.GetInt("Control Point field X/Y/Z", 0), 0, 2);
                destroy = f.GetBool("Destroy All Particles Immediately", false);
                endCap = f.GetBool("Play End Cap Effect", true);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (stopped) return;
                float d = duration;
                if (scaleCp >= 0) d *= c.GetControlPoint(ClampCp(scaleCp)).position[scaleField];
                if (c.CurTime < d) return;
                stopped = true;
                c.StopEmission(endCap, destroy);
            }
        }

        private sealed class LerpInitialScalar : SourceOperatorFunction
        {
            private int field;
            private float target, start, end;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("Output Field", M.AttrRadius);
                target = f.GetFloat("Value to lerp to", 1f);
                if (M.IsAngleAttribute(field)) target *= Mathf.Deg2Rad;
                start = f.GetFloat("Start Time", 0f);
                end = f.GetFloat("End Time", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                if (end <= start) return;
                for (int i = 0; i < c.Count; i++)
                {
                    float t = c.NormalizedAge(i);
                    if (t < start) continue;
                    float frac = Mathf.Clamp01((t - start) / (end - start));
                    c.SetScalar(field, i, Mathf.Lerp(c.GetInitialScalar(field, i), target, frac * strength));
                }
            }
        }

        private sealed class ClampScalar : SourceOperatorFunction
        {
            private int field;
            private float min, max;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("output field", M.AttrRadius);
                min = f.GetFloat("output minimum", 0f);
                max = f.GetFloat("output maximum", 1f);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++) c.SetScalar(field, i, Mathf.Clamp(c.GetScalar(field, i), min, max));
            }
        }

        private sealed class ClampVector : SourceOperatorFunction
        {
            private int field;
            private Vector3 min, max;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                field = f.GetInt("output field", M.AttrTint);
                min = f.GetVector("output minimum", Vector3.zero);
                max = f.GetVector("output maximum", Vector3.one);
            }

            public override void Operate(SourceParticleCollection c, float strength)
            {
                for (int i = 0; i < c.Count; i++) c.SetVector(field, i, Vector3.Max(min, Vector3.Min(max, c.GetVector(field, i))));
            }
        }
    }
}
