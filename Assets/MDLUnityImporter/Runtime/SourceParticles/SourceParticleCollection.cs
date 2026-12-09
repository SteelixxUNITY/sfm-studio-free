// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>A Source control point in Source space (X forward, Y left, Z up, Source units).</summary>
    public struct SourceControlPoint
    {
        public Vector3 position;
        public Vector3 prevPosition;
        public Vector3 forward;
        public Vector3 left;
        public Vector3 up;
        public Vector3 prevForward;
        public Vector3 prevLeft;
        public Vector3 prevUp;
        public bool assigned;

        public static SourceControlPoint Identity
        {
            get
            {
                SourceControlPoint cp = new SourceControlPoint
                {
                    forward = new Vector3(1f, 0f, 0f),
                    left = new Vector3(0f, 1f, 0f),
                    up = new Vector3(0f, 0f, 1f)
                };
                cp.prevForward = cp.forward;
                cp.prevLeft = cp.left;
                cp.prevUp = cp.up;
                return cp;
            }
        }

        /// <summary>Rotates a Source local vector (x forward, y left, z up) into Source world space.</summary>
        public Vector3 Rotate(Vector3 local)
        {
            return forward * local.x + left * local.y + up * local.z;
        }

        public Vector3 Transform(Vector3 local) { return position + Rotate(local); }

        public Vector3 InverseRotate(Vector3 world)
        {
            return new Vector3(Vector3.Dot(world, forward), Vector3.Dot(world, left), Vector3.Dot(world, up));
        }
    }

    /// <summary>Maps between Unity world space and the Source space the simulation runs in.</summary>
    public sealed class SourceParticleSpace
    {
        /// <summary>Unity meters per Source unit.</summary>
        public float unitScale = 0.01f;
        public Vector3 cameraPositionUnity;
        public Vector3 cameraForwardUnity = Vector3.forward;
        public bool hasCamera;
        public bool enableCollision = true;
        public LayerMask collisionMask = ~0;
        /// <summary>When true, "Movement Lock to Control Point" is skipped so particles stay where they were emitted.</summary>
        public bool ignorePositionLock;
        /// <summary>When true, PCF draw-distance culling and visibility distance fades are applied.</summary>
        public bool useDistanceCulling;

        public Vector3 ToSource(Vector3 unityWorld)
        {
            float inv = 1f / Mathf.Max(1e-8f, unitScale);
            return new Vector3(unityWorld.z, -unityWorld.x, unityWorld.y) * inv;
        }

        public Vector3 ToUnity(Vector3 source)
        {
            return new Vector3(-source.y, source.z, source.x) * unitScale;
        }

        public Vector3 CameraPositionSource { get { return ToSource(cameraPositionUnity); } }
    }

    /// <summary>
    /// Runtime equivalent of Source's CParticleCollection. Particle data is stored structure-of-arrays
    /// with the same attributes as Source and functions run in the same order and tiers.
    /// </summary>
    public sealed class SourceParticleCollection
    {
        public const int MaxControlPoints = 64;
        public const int HardParticleLimit = 65535;

        public readonly SourcePcfAsset Asset;
        public readonly SourcePcfDefinition Definition;
        public readonly int DefinitionIndex;
        public readonly SourcePcfMaterial MaterialInfo;
        public readonly SourceParticleCollection Parent;
        public readonly List<SourceParticleCollection> Children = new List<SourceParticleCollection>();
        public readonly float StartDelay;
        public readonly bool IsEndCapChild;
        public readonly int GroupId;
        public readonly SourceParticleSpace Space;
        public readonly List<string> Unsupported = new List<string>();

        // Particle attributes.
        public int Count;
        public readonly int MaxParticles;
        public Vector3[] Xyz, PrevXyz, RenderPrevXyz, Tint, InitialTint, HitboxXyz, ScratchVec, Normal, GlowRgb;
        public float[] Life, Radius, Rotation, RotationSpeed, Alpha, Alpha2, CreationTime, Sequence, Sequence1, TrailLength, Yaw, Pitch, Scratch, PathT, GlowAlpha, HitboxIndex;
        public float[] InitialLife, InitialRadius, InitialRotation, InitialRotationSpeed, InitialAlpha, InitialAlpha2, InitialSequence, InitialSequence1, InitialTrailLength, InitialYaw, InitialPitch, InitialScratch;
        public int[] ParticleId;
        public int NextParticleId;

        public readonly SourceControlPoint[] ControlPoints = new SourceControlPoint[MaxControlPoints];
        public readonly Transform[] ControlPointObjects = new Transform[MaxControlPoints];
        public int HighestControlPoint;

        public float CurTime;
        public float Dt;
        public float PrevDt = 0.05f;
        public bool EmissionStopped;
        public bool InEndCap;
        public bool EndCapActive;
        public readonly uint Seed;
        internal SourceRandom Rng;

        // Definition constants.
        public readonly float ConstantRadius;
        public readonly Color ConstantColor;
        public readonly float ConstantRotation;
        public readonly float ConstantRotationSpeed;
        public readonly int ConstantSequence;
        public readonly int ConstantSequence1;
        public readonly float ConstantLifetime;
        public readonly float MaximumTimeStep;
        public readonly float MinimumTimeStep;
        public readonly bool SortParticles;
        public readonly float MaximumDrawDistance;
        private float timeAccumulator;

        internal SourceEmitterFunction[] Emitters;
        internal SourceInitializerFunction[] Initializers;
        internal SourceOperatorFunction[] Operators;
        internal SourceForceFunction[] Forces;
        internal SourceConstraintFunction[] Constraints;
        internal SourceRendererFunction[] Renderers;

        /// <summary>Index of the constraint pass Movement Basic is running (traces only run on pass 0).</summary>
        public int ConstraintPass;

        private readonly List<int> killList = new List<int>();
        private bool[] killFlags;
        internal Vector3[] ForceAccumulator;
        private bool initialParticlesEmitted;

        public SourceParticleCollection(SourcePcfAsset asset, int definitionIndex, SourceParticleSpace space, uint seed)
            : this(asset, definitionIndex, space, seed, null, 0f, false, new HashSet<int>(), 0)
        {
        }

        private SourceParticleCollection(SourcePcfAsset asset, int definitionIndex, SourceParticleSpace space, uint seed,
            SourceParticleCollection parent, float delay, bool endCap, HashSet<int> ancestry, int depth)
        {
            Asset = asset;
            DefinitionIndex = definitionIndex;
            Definition = asset.GetDefinition(definitionIndex) ?? new SourcePcfDefinition { name = "missing" };
            MaterialInfo = asset.GetMaterial(Definition.materialIndex);
            Parent = parent;
            StartDelay = Mathf.Max(0f, delay);
            IsEndCapChild = endCap;
            Space = space;
            Seed = seed;
            Rng = new SourceRandom(seed);

            SourcePcfDefinition d = Definition;
            int max = d.GetInt("max_particles", 1000);
            MaxParticles = Mathf.Clamp(max <= 0 ? 1000 : max, 1, HardParticleLimit);
            ConstantRadius = d.GetFloat("radius", 5f);
            ConstantColor = d.GetColor("color", new Color32(255, 255, 255, 255));
            ConstantRotation = d.GetFloat("rotation", 0f) * Mathf.Deg2Rad;
            ConstantRotationSpeed = d.GetFloat("rotation_speed", 0f) * Mathf.Deg2Rad;
            ConstantSequence = d.GetInt("sequence_number", 0);
            ConstantSequence1 = d.GetInt("sequence_number 1", 0);
            ConstantLifetime = d.GetFloat("lifetime", 1f);
            GroupId = d.GetInt("group id", 0);
            float maxStep = d.GetFloat("maximum time step", 0.1f);
            MaximumTimeStep = maxStep > 0f ? maxStep : 0.1f;
            MinimumTimeStep = Mathf.Max(0f, d.GetFloat("minimum simulation time step", 0f));
            SortParticles = d.GetBool("Sort particles", true);
            MaximumDrawDistance = d.GetFloat("maximum draw distance", 100000f);

            for (int i = 0; i < MaxControlPoints; i++) ControlPoints[i] = SourceControlPoint.Identity;
            Allocate(MaxParticles);
            CurTime = -StartDelay;

            Emitters = SourceParticleFunctionFactory.CreateEmitters(this, d.emitters);
            Initializers = SourceParticleFunctionFactory.CreateInitializers(this, d.initializers);
            Operators = SourceParticleFunctionFactory.CreateOperators(this, d.operators);
            Forces = SourceParticleFunctionFactory.CreateForces(this, d.forces);
            Constraints = SourceParticleFunctionFactory.CreateConstraints(this, d.constraints);
            Renderers = SourceParticleFunctionFactory.CreateRenderers(this, d.renderers);

            if (d.children != null && depth < 16)
            {
                for (int i = 0; i < d.children.Length; i++)
                {
                    SourcePcfChild link = d.children[i];
                    if (link == null || link.definition < 0 || asset.GetDefinition(link.definition) == null) continue;
                    if (ancestry.Contains(link.definition) || link.definition == definitionIndex)
                    {
                        Unsupported.Add("Cyclic child reference to " + link.name + " was skipped.");
                        continue;
                    }
                    ancestry.Add(definitionIndex);
                    uint childSeed = Hash(seed, (uint)(i + 1) * 7919u + (uint)link.definition);
                    SourceParticleCollection child = new SourceParticleCollection(asset, link.definition, space, childSeed,
                        this, link.delay, link.endCap, ancestry, depth + 1);
                    ancestry.Remove(definitionIndex);
                    Children.Add(child);
                }
            }
        }

        private static uint Hash(uint a, uint b)
        {
            uint h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u + (a << 6) + (a >> 2));
            h ^= h >> 15;
            h *= 0x2C1B3C6Du;
            h ^= h >> 12;
            return h;
        }

        private void Allocate(int capacity)
        {
            Xyz = new Vector3[capacity];
            PrevXyz = new Vector3[capacity];
            RenderPrevXyz = new Vector3[capacity];
            Tint = new Vector3[capacity];
            InitialTint = new Vector3[capacity];
            HitboxXyz = new Vector3[capacity];
            ScratchVec = new Vector3[capacity];
            Normal = new Vector3[capacity];
            GlowRgb = new Vector3[capacity];
            Life = new float[capacity];
            Radius = new float[capacity];
            Rotation = new float[capacity];
            RotationSpeed = new float[capacity];
            Alpha = new float[capacity];
            Alpha2 = new float[capacity];
            CreationTime = new float[capacity];
            Sequence = new float[capacity];
            Sequence1 = new float[capacity];
            TrailLength = new float[capacity];
            Yaw = new float[capacity];
            Pitch = new float[capacity];
            Scratch = new float[capacity];
            PathT = new float[capacity];
            GlowAlpha = new float[capacity];
            HitboxIndex = new float[capacity];
            InitialLife = new float[capacity];
            InitialRadius = new float[capacity];
            InitialRotation = new float[capacity];
            InitialRotationSpeed = new float[capacity];
            InitialAlpha = new float[capacity];
            InitialAlpha2 = new float[capacity];
            InitialSequence = new float[capacity];
            InitialSequence1 = new float[capacity];
            InitialTrailLength = new float[capacity];
            InitialYaw = new float[capacity];
            InitialPitch = new float[capacity];
            InitialScratch = new float[capacity];
            ParticleId = new int[capacity];
            killFlags = new bool[capacity];
            ForceAccumulator = new Vector3[capacity];
        }

        // ------------------------------------------------------------------------------------------
        // Control points
        // ------------------------------------------------------------------------------------------

        /// <summary>Sets a control point (Source space) on this collection and all of its children.</summary>
        public void SetControlPoint(int index, Vector3 position, Vector3 forward, Vector3 left, Vector3 up, Transform owner)
        {
            if (index < 0 || index >= MaxControlPoints) return;
            SourceControlPoint cp = ControlPoints[index];
            if (!cp.assigned)
            {
                cp.prevPosition = position;
                cp.prevForward = forward;
                cp.prevLeft = left;
                cp.prevUp = up;
            }
            cp.position = position;
            cp.forward = forward;
            cp.left = left;
            cp.up = up;
            cp.assigned = true;
            ControlPoints[index] = cp;
            ControlPointObjects[index] = owner;
            if (index > HighestControlPoint) HighestControlPoint = index;
            for (int i = 0; i < Children.Count; i++) Children[i].SetControlPoint(index, position, forward, left, up, owner);
        }

        /// <summary>Gives an undriven control point a starting pose without counting it as supplied.</summary>
        public void InitControlPoint(int index, Vector3 position, Vector3 forward, Vector3 left, Vector3 up)
        {
            if (index < 0 || index >= MaxControlPoints) return;
            SourceControlPoint cp = ControlPoints[index];
            cp.position = cp.prevPosition = position;
            cp.forward = cp.prevForward = forward;
            cp.left = cp.prevLeft = left;
            cp.up = cp.prevUp = up;
            ControlPoints[index] = cp;
            for (int i = 0; i < Children.Count; i++) Children[i].InitControlPoint(index, position, forward, left, up);
        }

        public void SetControlPointPosition(int index, Vector3 position)
        {
            if (index < 0 || index >= MaxControlPoints) return;
            SourceControlPoint cp = ControlPoints[index];
            SetControlPoint(index, position, cp.forward, cp.left, cp.up, ControlPointObjects[index]);
        }

        /// <summary>Snaps previous control point positions to the current ones (used after teleports/restarts).</summary>
        public void ResetControlPointHistory()
        {
            for (int i = 0; i < MaxControlPoints; i++)
            {
                SourceControlPoint cp = ControlPoints[i];
                cp.prevPosition = cp.position;
                cp.prevForward = cp.forward;
                cp.prevLeft = cp.left;
                cp.prevUp = cp.up;
                ControlPoints[i] = cp;
            }
            for (int i = 0; i < Children.Count; i++) Children[i].ResetControlPointHistory();
        }

        /// <summary>Source GetControlPointAtTime: interpolates within the current step by sub-frame time.</summary>
        public Vector3 GetControlPointAtTime(int index, float time)
        {
            if (index < 0 || index >= MaxControlPoints) index = 0;
            SourceControlPoint cp = ControlPoints[index];
            if (Dt <= 0f) return cp.position;
            float t = Mathf.Clamp01((time - (CurTime - Dt)) / Dt);
            return Vector3.LerpUnclamped(cp.prevPosition, cp.position, t);
        }

        public void GetControlPointOrientationAtTime(int index, float time, out Vector3 forward, out Vector3 left, out Vector3 up)
        {
            if (index < 0 || index >= MaxControlPoints) index = 0;
            SourceControlPoint cp = ControlPoints[index];
            if (Dt <= 0f)
            {
                forward = cp.forward;
                left = cp.left;
                up = cp.up;
                return;
            }
            float t = Mathf.Clamp01((time - (CurTime - Dt)) / Dt);
            forward = Vector3.Slerp(cp.prevForward, cp.forward, t);
            left = Vector3.Slerp(cp.prevLeft, cp.left, t);
            up = Vector3.Slerp(cp.prevUp, cp.up, t);
        }

        /// <summary>Control point transform at a sub-frame time, as a value usable with Rotate/Transform.</summary>
        public SourceControlPoint GetControlPointTransformAtTime(int index, float time)
        {
            if (index < 0 || index >= MaxControlPoints) index = 0;
            SourceControlPoint result = ControlPoints[index];
            result.position = GetControlPointAtTime(index, time);
            GetControlPointOrientationAtTime(index, time, out result.forward, out result.left, out result.up);
            return result;
        }

        public SourceControlPoint GetControlPoint(int index)
        {
            if (index < 0 || index >= MaxControlPoints) index = 0;
            return ControlPoints[index];
        }

        private void UpdatePrevControlPoints()
        {
            for (int i = 0; i < MaxControlPoints; i++)
            {
                SourceControlPoint cp = ControlPoints[i];
                cp.prevPosition = cp.position;
                cp.prevForward = cp.forward;
                cp.prevLeft = cp.left;
                cp.prevUp = cp.up;
                ControlPoints[i] = cp;
            }
        }

        // ------------------------------------------------------------------------------------------
        // Simulation
        // ------------------------------------------------------------------------------------------

        /// <summary>Advances this collection and its children by dt seconds (CParticleCollection::Simulate).</summary>
        public void Simulate(float dt)
        {
            if (dt <= 0f) return;
            if (IsEndCapChild && !EndCapActive)
            {
                SimulateChildren(dt);
                return;
            }

            if (MinimumTimeStep > 0f)
            {
                // "minimum simulation time step": the effect only updates in coarse steps,
                // which authors use for stylised low-frame-rate fire and smoke.
                timeAccumulator += dt;
                if (timeAccumulator < MinimumTimeStep)
                {
                    SimulateChildren(dt);
                    return;
                }
                dt = timeAccumulator;
                timeAccumulator = 0f;
            }

            float remaining = dt;
            while (remaining > 1e-7f)
            {
                float step = Mathf.Min(remaining, MaximumTimeStep);
                remaining -= step;
                Step(step);
            }
            SimulateChildren(dt);
        }

        private void SimulateChildren(float dt)
        {
            for (int i = 0; i < Children.Count; i++) Children[i].Simulate(dt);
        }

        private void Step(float step)
        {
            Dt = step;
            CurTime += step;
            if (Count > 0) Array.Copy(Xyz, RenderPrevXyz, Count);

            if (!initialParticlesEmitted && CurTime >= 0f)
            {
                initialParticlesEmitted = true;
                int initial = Definition.GetInt("initial_particles", 0);
                if (initial > 0)
                {
                    int start;
                    int created = AddParticles(initial, out start);
                    for (int i = start; i < start + created; i++) CreationTime[i] = CurTime - step;
                    if (created > 0) InitializeNewParticles(start, created);
                }
            }

            float strength;
            for (int i = 0; i < Emitters.Length; i++)
                if (Emitters[i].ShouldRun(this, out strength))
                    Emitters[i].Emit(this, strength);

            for (int i = 0; i < Operators.Length; i++)
                if (Operators[i].ShouldRun(this, out strength))
                    Operators[i].Operate(this, strength);

            ApplyKillList();
            PrevDt = step;
            UpdatePrevControlPoints();
        }

        /// <summary>Restarts emission (CParticleCollection::Restart). Existing particles stay alive.</summary>
        public void Restart()
        {
            EmissionStopped = false;
            InEndCap = false;
            for (int i = 0; i < Emitters.Length; i++) Emitters[i].Restart(this);
            for (int i = 0; i < Children.Count; i++)
            {
                if (Children[i].IsEndCapChild) Children[i].EndCapActive = false;
                Children[i].Restart();
            }
        }

        public void StopEmission(bool playEndCap, bool killExisting)
        {
            EmissionStopped = true;
            if (playEndCap) InEndCap = true;
            if (killExisting)
            {
                Count = 0;
                killList.Clear();
            }
            for (int i = 0; i < Children.Count; i++)
            {
                SourceParticleCollection child = Children[i];
                if (child.IsEndCapChild)
                {
                    if (playEndCap && !child.EndCapActive)
                    {
                        child.EndCapActive = true;
                        child.CurTime = -child.StartDelay;
                        child.ResetControlPointHistory();
                    }
                    continue;
                }
                child.StopEmission(playEndCap, killExisting);
            }
        }

        public void StartEmission()
        {
            EmissionStopped = false;
            InEndCap = false;
            for (int i = 0; i < Children.Count; i++) Children[i].StartEmission();
        }

        /// <summary>True when no particles are alive and no emitter will create more.</summary>
        public bool IsFinished()
        {
            if (Count > 0) return false;
            if (IsEndCapChild && !EndCapActive) { }
            else if (!EmissionStopped)
            {
                if (CurTime < 0f) return false;
                for (int i = 0; i < Emitters.Length; i++)
                    if (Emitters[i].MayCreateMoreParticles(this)) return false;
            }
            for (int i = 0; i < Children.Count; i++)
                if (!Children[i].IsFinished()) return false;
            return true;
        }

        public int TotalParticleCount()
        {
            int total = Count;
            for (int i = 0; i < Children.Count; i++) total += Children[i].TotalParticleCount();
            return total;
        }

        public void ForEach(Action<SourceParticleCollection> action)
        {
            action(this);
            for (int i = 0; i < Children.Count; i++) Children[i].ForEach(action);
        }

        // ------------------------------------------------------------------------------------------
        // Particle creation / destruction
        // ------------------------------------------------------------------------------------------

        /// <summary>Reserves up to count new particles and writes Source defaults. Returns the number created.</summary>
        public int AddParticles(int count, out int start)
        {
            start = Count;
            int room = MaxParticles - Count;
            if (count > room) count = room;
            if (count <= 0) return 0;

            SourceControlPoint cp0 = ControlPoints[0];
            for (int i = start; i < start + count; i++)
            {
                ParticleId[i] = NextParticleId++;
                Xyz[i] = cp0.position;
                PrevXyz[i] = cp0.position;
                RenderPrevXyz[i] = cp0.position;
                CreationTime[i] = CurTime;
                Life[i] = ConstantLifetime;
                Radius[i] = ConstantRadius;
                Rotation[i] = ConstantRotation;
                RotationSpeed[i] = ConstantRotationSpeed;
                Tint[i] = new Vector3(ConstantColor.r, ConstantColor.g, ConstantColor.b);
                Alpha[i] = ConstantColor.a;
                Alpha2[i] = 1f;
                Sequence[i] = ConstantSequence;
                Sequence1[i] = ConstantSequence1;
                TrailLength[i] = 0.1f;
                Yaw[i] = 0f;
                Pitch[i] = 0f;
                Scratch[i] = 0f;
                PathT[i] = -1f;
                HitboxIndex[i] = -1f;
                HitboxXyz[i] = Vector3.zero;
                ScratchVec[i] = Vector3.zero;
                Normal[i] = new Vector3(0f, 0f, 1f);
                GlowRgb[i] = Vector3.one;
                GlowAlpha[i] = 1f;
                killFlags[i] = false;
            }
            Count += count;
            return count;
        }

        /// <summary>
        /// CParticleCollection::InitializeNewParticles. First-tier initializers only run when they write an
        /// attribute nobody has written yet; modifier initializers always run afterwards in list order.
        /// </summary>
        public void InitializeNewParticles(int start, int count)
        {
            if (count <= 0) return;
            uint left = 0xFFFFFFFFu;
            float strength;
            for (int i = 0; i < Initializers.Length; i++)
            {
                SourceInitializerFunction init = Initializers[i];
                if (init.IsModifier) continue;
                if ((init.WrittenAttributes & left) == 0) continue;
                if (!init.ShouldRun(this, out strength)) continue;
                init.InitNewParticles(this, start, count, left);
                left &= ~init.WrittenAttributes;
            }
            for (int i = 0; i < Initializers.Length; i++)
            {
                SourceInitializerFunction init = Initializers[i];
                if (!init.IsModifier) continue;
                if (!init.ShouldRun(this, out strength)) continue;
                init.InitNewParticles(this, start, count, left);
                left &= ~init.WrittenAttributes;
            }

            bool prevWritten = (left & SourceParticleMath.Mask(SourceParticleMath.AttrPrevXyz)) == 0;
            for (int i = start; i < start + count; i++)
            {
                if (!prevWritten) PrevXyz[i] = Xyz[i];
                RenderPrevXyz[i] = Xyz[i];
                InitialLife[i] = Life[i];
                InitialRadius[i] = Radius[i];
                InitialRotation[i] = Rotation[i];
                InitialRotationSpeed[i] = RotationSpeed[i];
                InitialAlpha[i] = Alpha[i];
                InitialAlpha2[i] = Alpha2[i];
                InitialSequence[i] = Sequence[i];
                InitialSequence1[i] = Sequence1[i];
                InitialTrailLength[i] = TrailLength[i];
                InitialYaw[i] = Yaw[i];
                InitialPitch[i] = Pitch[i];
                InitialScratch[i] = Scratch[i];
                InitialTint[i] = Tint[i];
            }
        }

        public void KillParticle(int index)
        {
            if (index < 0 || index >= Count || killFlags[index]) return;
            killFlags[index] = true;
            killList.Add(index);
        }

        public bool IsKilled(int index) { return index >= 0 && index < Count && killFlags[index]; }

        /// <summary>Removes killed particles by moving the last live particle into each hole, like Source.</summary>
        private void ApplyKillList()
        {
            if (killList.Count == 0) return;
            killList.Sort();
            for (int k = killList.Count - 1; k >= 0; k--)
            {
                int index = killList[k];
                if (index >= Count) continue;
                int last = Count - 1;
                if (index != last) MoveParticle(last, index);
                killFlags[last] = false;
                Count--;
            }
            killList.Clear();
            for (int i = 0; i < Count; i++) killFlags[i] = false;
        }

        private void MoveParticle(int from, int to)
        {
            Xyz[to] = Xyz[from];
            PrevXyz[to] = PrevXyz[from];
            RenderPrevXyz[to] = RenderPrevXyz[from];
            Tint[to] = Tint[from];
            InitialTint[to] = InitialTint[from];
            HitboxXyz[to] = HitboxXyz[from];
            ScratchVec[to] = ScratchVec[from];
            Normal[to] = Normal[from];
            GlowRgb[to] = GlowRgb[from];
            Life[to] = Life[from];
            Radius[to] = Radius[from];
            Rotation[to] = Rotation[from];
            RotationSpeed[to] = RotationSpeed[from];
            Alpha[to] = Alpha[from];
            Alpha2[to] = Alpha2[from];
            CreationTime[to] = CreationTime[from];
            Sequence[to] = Sequence[from];
            Sequence1[to] = Sequence1[from];
            TrailLength[to] = TrailLength[from];
            Yaw[to] = Yaw[from];
            Pitch[to] = Pitch[from];
            Scratch[to] = Scratch[from];
            PathT[to] = PathT[from];
            GlowAlpha[to] = GlowAlpha[from];
            HitboxIndex[to] = HitboxIndex[from];
            InitialLife[to] = InitialLife[from];
            InitialRadius[to] = InitialRadius[from];
            InitialRotation[to] = InitialRotation[from];
            InitialRotationSpeed[to] = InitialRotationSpeed[from];
            InitialAlpha[to] = InitialAlpha[from];
            InitialAlpha2[to] = InitialAlpha2[from];
            InitialSequence[to] = InitialSequence[from];
            InitialSequence1[to] = InitialSequence1[from];
            InitialTrailLength[to] = InitialTrailLength[from];
            InitialYaw[to] = InitialYaw[from];
            InitialPitch[to] = InitialPitch[from];
            InitialScratch[to] = InitialScratch[from];
            ParticleId[to] = ParticleId[from];
            killFlags[to] = killFlags[from];
        }

        // ------------------------------------------------------------------------------------------
        // Generic attribute access by Source attribute index (used by remap/oscillate/noise functions).
        // ------------------------------------------------------------------------------------------

        public float GetScalar(int attribute, int i)
        {
            switch (attribute)
            {
                case SourceParticleMath.AttrLifeDuration: return Life[i];
                case SourceParticleMath.AttrRadius: return Radius[i];
                case SourceParticleMath.AttrRotation: return Rotation[i];
                case SourceParticleMath.AttrRotationSpeed: return RotationSpeed[i];
                case SourceParticleMath.AttrAlpha: return Alpha[i];
                case SourceParticleMath.AttrCreationTime: return CreationTime[i];
                case SourceParticleMath.AttrSequence: return Sequence[i];
                case SourceParticleMath.AttrTrailLength: return TrailLength[i];
                case SourceParticleMath.AttrParticleId: return ParticleId[i];
                case SourceParticleMath.AttrYaw: return Yaw[i];
                case SourceParticleMath.AttrSequence1: return Sequence1[i];
                case SourceParticleMath.AttrHitboxIndex: return HitboxIndex[i];
                case SourceParticleMath.AttrAlpha2: return Alpha2[i];
                case SourceParticleMath.AttrScratchFloat: return Scratch[i];
                case SourceParticleMath.AttrPitch: return Pitch[i];
                case SourceParticleMath.AttrGlowAlpha: return GlowAlpha[i];
                case SourceParticleMath.AttrXyz: return Xyz[i].x;
                case SourceParticleMath.AttrPrevXyz: return PrevXyz[i].x;
                case SourceParticleMath.AttrTint: return Tint[i].x;
                default: return 0f;
            }
        }

        public void SetScalar(int attribute, int i, float value)
        {
            switch (attribute)
            {
                case SourceParticleMath.AttrLifeDuration: Life[i] = value; break;
                case SourceParticleMath.AttrRadius: Radius[i] = value; break;
                case SourceParticleMath.AttrRotation: Rotation[i] = value; break;
                case SourceParticleMath.AttrRotationSpeed: RotationSpeed[i] = value; break;
                case SourceParticleMath.AttrAlpha: Alpha[i] = value; break;
                case SourceParticleMath.AttrCreationTime: CreationTime[i] = value; break;
                case SourceParticleMath.AttrSequence: Sequence[i] = value; break;
                case SourceParticleMath.AttrTrailLength: TrailLength[i] = value; break;
                case SourceParticleMath.AttrYaw: Yaw[i] = value; break;
                case SourceParticleMath.AttrSequence1: Sequence1[i] = value; break;
                case SourceParticleMath.AttrHitboxIndex: HitboxIndex[i] = value; break;
                case SourceParticleMath.AttrAlpha2: Alpha2[i] = value; break;
                case SourceParticleMath.AttrScratchFloat: Scratch[i] = value; break;
                case SourceParticleMath.AttrPitch: Pitch[i] = value; break;
                case SourceParticleMath.AttrGlowAlpha: GlowAlpha[i] = value; break;
                case SourceParticleMath.AttrTint: Tint[i] = new Vector3(value, value, value); break;
            }
        }

        public float GetInitialScalar(int attribute, int i)
        {
            switch (attribute)
            {
                case SourceParticleMath.AttrLifeDuration: return InitialLife[i];
                case SourceParticleMath.AttrRadius: return InitialRadius[i];
                case SourceParticleMath.AttrRotation: return InitialRotation[i];
                case SourceParticleMath.AttrRotationSpeed: return InitialRotationSpeed[i];
                case SourceParticleMath.AttrAlpha: return InitialAlpha[i];
                case SourceParticleMath.AttrSequence: return InitialSequence[i];
                case SourceParticleMath.AttrTrailLength: return InitialTrailLength[i];
                case SourceParticleMath.AttrYaw: return InitialYaw[i];
                case SourceParticleMath.AttrSequence1: return InitialSequence1[i];
                case SourceParticleMath.AttrAlpha2: return InitialAlpha2[i];
                case SourceParticleMath.AttrScratchFloat: return InitialScratch[i];
                case SourceParticleMath.AttrPitch: return InitialPitch[i];
                default: return GetScalar(attribute, i);
            }
        }

        public Vector3 GetVector(int attribute, int i)
        {
            switch (attribute)
            {
                case SourceParticleMath.AttrXyz: return Xyz[i];
                case SourceParticleMath.AttrPrevXyz: return PrevXyz[i];
                case SourceParticleMath.AttrTint: return Tint[i];
                case SourceParticleMath.AttrHitboxXyz: return HitboxXyz[i];
                case SourceParticleMath.AttrScratchVec: return ScratchVec[i];
                case SourceParticleMath.AttrNormal: return Normal[i];
                case SourceParticleMath.AttrGlowRgb: return GlowRgb[i];
                default:
                    float s = GetScalar(attribute, i);
                    return new Vector3(s, s, s);
            }
        }

        public Vector3 GetInitialVector(int attribute, int i)
        {
            return attribute == SourceParticleMath.AttrTint ? InitialTint[i] : GetVector(attribute, i);
        }

        public void SetVector(int attribute, int i, Vector3 value)
        {
            switch (attribute)
            {
                case SourceParticleMath.AttrXyz: Xyz[i] = value; break;
                case SourceParticleMath.AttrPrevXyz: PrevXyz[i] = value; break;
                case SourceParticleMath.AttrTint: Tint[i] = value; break;
                case SourceParticleMath.AttrHitboxXyz: HitboxXyz[i] = value; break;
                case SourceParticleMath.AttrScratchVec: ScratchVec[i] = value; break;
                case SourceParticleMath.AttrNormal: Normal[i] = value; break;
                case SourceParticleMath.AttrGlowRgb: GlowRgb[i] = value; break;
                default: SetScalar(attribute, i, value.x); break;
            }
        }

        public float Age(int i) { return CurTime - CreationTime[i]; }

        /// <summary>Normalized age (0..1) the way Source operators compute it.</summary>
        public float NormalizedAge(int i)
        {
            float life = Life[i];
            return life > 0f ? (CurTime - CreationTime[i]) / life : 1f;
        }

        // Random helpers mirroring CParticleCollection.
        public float RandomFloat(float min, float max) { return Rng.Range(min, max); }
        public float RandomFloatExp(float min, float max, float exponent) { return Rng.RangeExp(min, max, exponent); }
        public int RandomInt(int min, int max) { return Rng.RangeInt(min, max); }
        public Vector3 RandomVector(Vector3 min, Vector3 max) { return Rng.Vector(min, max); }
        public Vector3 RandomVector(float min, float max) { return Rng.Vector(min, max); }
        public float RandomVectorInUnitSphere(out Vector3 v) { return Rng.VectorInUnitSphere(out v); }
    }
}
