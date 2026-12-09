// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    internal static class SourceParticleEmitters
    {
        public static void Register(Dictionary<string, Func<SourceEmitterFunction>> r)
        {
            r["emit_continuously"] = () => new EmitContinuously();
            r["emit_instantaneously"] = () => new EmitInstantaneously();
            r["emit noise"] = () => new EmitNoise();
            r["emit to maintain count"] = () => new EmitMaintainCount();
            r["emit_to_maintain_count"] = () => new EmitMaintainCount();
        }

        /// <summary>C_OP_ContinuousEmitter.</summary>
        private sealed class EmitContinuously : SourceEmitterFunction
        {
            private float rate;
            private float startTime;
            private float duration;
            private float scaleToControlPoints;
            private bool scaleByParentParticles;
            private float accumulated;
            private float timeOrigin;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                rate = f.GetFloat("emission_rate", 100f);
                startTime = f.GetFloat("emission_start_time", 0f);
                duration = f.GetFloat("emission_duration", 0f);
                scaleToControlPoints = f.GetFloat("scale emission to used control points", 0f);
                scaleByParentParticles = f.GetBool("use parent particles for emission scaling", false);
            }

            public override void Restart(SourceParticleCollection c)
            {
                accumulated = 0f;
                timeOrigin = c.CurTime;
            }

            public override bool MayCreateMoreParticles(SourceParticleCollection c)
            {
                if (c.EmissionStopped || rate <= 0f) return false;
                if (duration <= 0f) return true;
                return c.CurTime - timeOrigin < startTime + duration;
            }

            public override void Emit(SourceParticleCollection c, float strength)
            {
                if (c.EmissionStopped) return;
                float emissionRate = rate * strength;
                if (scaleToControlPoints > 0f) emissionRate *= scaleToControlPoints * Mathf.Max(1, c.HighestControlPoint);
                if (scaleByParentParticles) emissionRate *= c.Parent != null ? c.Parent.Count : 0;
                if (emissionRate <= 0f) return;

                float now = c.CurTime - timeOrigin;
                float previous = now - c.Dt;
                float end = duration > 0f ? startTime + duration : float.MaxValue;
                if (now <= startTime || previous >= end) return;
                float from = Mathf.Max(previous, startTime);
                float to = Mathf.Min(now, end);
                accumulated += emissionRate * (to - from);
                int count = (int)accumulated;
                if (count <= 0) return;
                accumulated -= count;
                CreateParticles(c, count, from + timeOrigin, to + timeOrigin);
            }
        }

        /// <summary>C_OP_InstantaneousEmitter.</summary>
        private sealed class EmitInstantaneously : SourceEmitterFunction
        {
            private int number;
            private int numberMinimum;
            private float startTime;
            private float startTimeMax;
            private int maxPerFrame;
            private int scaleCp;
            private int scaleCpField;
            private float actualStart;
            private int remaining;
            private bool done;
            private float timeOrigin;
            private int restarts;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                number = f.GetInt("num_to_emit", 100);
                numberMinimum = f.GetInt("num_to_emit_minimum", -1);
                startTime = f.GetFloat("emission_start_time", 0f);
                startTimeMax = f.GetFloat("emission_start_time max", -1f);
                maxPerFrame = f.GetInt("maximum emission per frame", -1);
                scaleCp = f.GetInt("emission count scale control point", -1);
                scaleCpField = f.GetInt("emission count scale control point field", 0);
                ResetState(c);
            }

            private void ResetState(SourceParticleCollection c)
            {
                actualStart = startTimeMax >= 0f && startTimeMax > startTime
                    ? SourceParticleMath.HashRange(c.Seed, Salt, 101 + restarts, startTime, startTimeMax)
                    : startTime;
                remaining = -1;
                done = false;
            }

            public override void Restart(SourceParticleCollection c)
            {
                restarts++;
                timeOrigin = c.CurTime;
                ResetState(c);
            }

            public override bool MayCreateMoreParticles(SourceParticleCollection c) { return !done && !c.EmissionStopped; }

            public override void Emit(SourceParticleCollection c, float strength)
            {
                if (done || c.EmissionStopped) return;
                float now = c.CurTime - timeOrigin;
                if (now < actualStart) return;
                if (remaining < 0)
                {
                    int count = number;
                    if (numberMinimum >= 0 && numberMinimum != number)
                        count = c.RandomInt(Mathf.Min(numberMinimum, number), Mathf.Max(numberMinimum, number));
                    if (scaleCp >= 0)
                    {
                        Vector3 p = c.GetControlPoint(ClampCp(scaleCp)).position;
                        float scale = scaleCpField == 1 ? p.y : scaleCpField == 2 ? p.z : p.x;
                        count = Mathf.RoundToInt(count * Mathf.Max(0f, scale));
                    }
                    remaining = Mathf.Max(0, Mathf.RoundToInt(count * Mathf.Clamp01(strength)));
                }

                int thisFrame = remaining;
                if (maxPerFrame > 0) thisFrame = Mathf.Min(thisFrame, maxPerFrame);
                if (thisFrame > 0)
                {
                    float stamp = Mathf.Clamp(actualStart + timeOrigin, c.CurTime - c.Dt, c.CurTime);
                    CreateParticles(c, thisFrame, stamp, stamp);
                    remaining -= thisFrame;
                }
                if (remaining <= 0) done = true;
            }
        }

        /// <summary>C_OP_NoiseEmitter.</summary>
        private sealed class EmitNoise : SourceEmitterFunction
        {
            private float startTime;
            private float duration;
            private float scaleToControlPoints;
            private float noiseScale;
            private float offset;
            private bool absolute;
            private bool invertAbsolute;
            private float outputMin;
            private float outputMax;
            private float worldNoiseScale;
            private bool useWorldLocation;
            private float worldTimeScale;
            private float accumulated;
            private float timeOrigin;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                startTime = f.GetFloat("emission_start_time", 0f);
                duration = f.GetFloat("emission_duration", 0f);
                scaleToControlPoints = f.GetFloat("scale emission to used control points", 0f);
                noiseScale = f.GetFloat("time noise coordinate scale", 0.1f);
                offset = f.GetFloat("time coordinate offset", 0f);
                absolute = f.GetBool("absolute value", false);
                invertAbsolute = f.GetBool("invert absolute value", false);
                outputMin = f.GetFloat("emission minimum", 0f);
                outputMax = f.GetFloat("emission maximum", 100f);
                worldNoiseScale = f.GetFloat("world noise scale", 0f);
                useWorldLocation = f.GetBool("use world location", false);
                worldTimeScale = f.GetFloat("world time noise coordinate scale", 0f);
            }

            public override void Restart(SourceParticleCollection c)
            {
                accumulated = 0f;
                timeOrigin = c.CurTime;
            }

            public override bool MayCreateMoreParticles(SourceParticleCollection c)
            {
                if (c.EmissionStopped) return false;
                return duration <= 0f || c.CurTime - timeOrigin < startTime + duration;
            }

            public override void Emit(SourceParticleCollection c, float strength)
            {
                if (c.EmissionStopped) return;
                float now = c.CurTime - timeOrigin;
                float previous = now - c.Dt;
                float end = duration > 0f ? startTime + duration : float.MaxValue;
                if (now <= startTime || previous >= end) return;

                float t = c.CurTime * noiseScale + offset + c.CurTime * worldTimeScale;
                Vector3 coord = new Vector3(t, t * 1.13f + 3.7f, t * 0.87f + 11.3f);
                if (useWorldLocation) coord += c.GetControlPoint(0).position * worldNoiseScale;
                float n = SourceParticleMath.NoiseTo01(SourceParticleMath.Noise(coord), absolute, invertAbsolute);
                float emissionRate = Mathf.Lerp(outputMin, outputMax, n) * strength;
                if (scaleToControlPoints > 0f) emissionRate *= scaleToControlPoints * Mathf.Max(1, c.HighestControlPoint);
                if (emissionRate <= 0f) return;

                float from = Mathf.Max(previous, startTime);
                float to = Mathf.Min(now, end);
                accumulated += emissionRate * (to - from);
                int count = (int)accumulated;
                if (count <= 0) return;
                accumulated -= count;
                CreateParticles(c, count, from + timeOrigin, to + timeOrigin);
            }
        }

        /// <summary>C_OP_MaintainEmitter.</summary>
        private sealed class EmitMaintainCount : SourceEmitterFunction
        {
            private int target;
            private float startTime;
            private int scaleCp;
            private int scaleCpField;
            private float timeOrigin;

            protected override void Configure(SourceParticleCollection c, SourcePcfFunction f)
            {
                target = f.GetInt("count to maintain", 100);
                startTime = f.GetFloat("emission_start_time", 0f);
                scaleCp = f.GetInt("maintain count scale control point", -1);
                scaleCpField = f.GetInt("maintain count scale control point field", 0);
            }

            public override void Restart(SourceParticleCollection c) { timeOrigin = c.CurTime; }
            public override bool MayCreateMoreParticles(SourceParticleCollection c) { return !c.EmissionStopped; }

            public override void Emit(SourceParticleCollection c, float strength)
            {
                if (c.EmissionStopped || c.CurTime - timeOrigin < startTime) return;
                int wanted = target;
                if (scaleCp >= 0)
                {
                    Vector3 p = c.GetControlPoint(ClampCp(scaleCp)).position;
                    float scale = scaleCpField == 1 ? p.y : scaleCpField == 2 ? p.z : p.x;
                    wanted = Mathf.RoundToInt(wanted * Mathf.Max(0f, scale));
                }
                wanted = Mathf.RoundToInt(wanted * Mathf.Clamp01(strength));
                int missing = wanted - c.Count;
                if (missing > 0) CreateParticles(c, missing, c.CurTime - c.Dt, c.CurTime);
            }
        }
    }
}
