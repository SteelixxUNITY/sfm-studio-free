// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

namespace MdlUnityImporter
{
    /// <summary>Source force, drag, and control-point behavior for live editor previews and play mode.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [AddComponentMenu("Source PCF/Particle Forces")]
    public sealed class SourceParticleBehavior : MonoBehaviour
    {
        public enum ForceKind { PullToControlPoint, Random, TwistAroundControlPoint }

        [Serializable]
        public sealed class Force
        {
            public ForceKind kind;
            public int controlPoint;
            public float amount;
            public float falloff;
            public Vector3 minimum;
            public Vector3 maximum;
        }

        public ParticleSystem targetParticleSystem;
        public SourceParticleControlPointRig controlPointRig;
        [Tooltip("Source operator Movement Lock to Control Point. Set to -1 when unused.")]
        public int lockToControlPoint = -1;
        [Tooltip("Keep particle orientation aligned with the locked control point.")]
        public bool lockRotationToControlPoint;
        [Min(0f)] public float dragPerSecond;
        public Force[] forces = Array.Empty<Force>();

        private ParticleSystem.Particle[] particles = Array.Empty<ParticleSystem.Particle>();
        private readonly Dictionary<uint, BoundParticle> boundParticles = new Dictionary<uint, BoundParticle>();
        private double lastEditorUpdateTime;
        private float forceClock;

        private struct BoundParticle
        {
            public Vector3 positionInControlPoint;
            public Vector3 velocityInControlPoint;
            public Quaternion rotationInControlPoint;
        }

        private void OnEnable()
        {
            BindReferences();
            lastEditorUpdateTime = 0d;
#if UNITY_EDITOR
            EditorApplication.update -= OnEditorUpdate;
            EditorApplication.update += OnEditorUpdate;
#endif
        }

        private void OnDisable()
        {
#if UNITY_EDITOR
            EditorApplication.update -= OnEditorUpdate;
#endif
            boundParticles.Clear();
        }

        private void OnValidate()
        {
            lockToControlPoint = Mathf.Clamp(lockToControlPoint, -1, 63);
            BindReferences();
        }

        private void BindReferences()
        {
            if (targetParticleSystem == null) targetParticleSystem = GetComponent<ParticleSystem>();
            if (controlPointRig == null) controlPointRig = GetComponentInParent<SourceParticleControlPointRig>();
        }

        private void LateUpdate()
        {
            Tick();
        }

#if UNITY_EDITOR
        private void OnEditorUpdate()
        {
            if (this == null || !isActiveAndEnabled || Application.isPlaying || EditorApplication.isPlayingOrWillChangePlaymode) return;
            // ExecuteAlways callbacks can be sparse while the Scene view is repainting. An
            // editor update keeps Source CP operators following a dragged point immediately.
            Tick();
        }
#endif

        private void Tick()
        {
            BindReferences();
            if (targetParticleSystem == null) return;
            float deltaTime = GetFrameDeltaTime();

            int alive = targetParticleSystem.particleCount;
            if (alive == 0)
            {
                boundParticles.Clear();
                return;
            }
            if (particles.Length < alive) Array.Resize(ref particles, Mathf.Max(alive, particles.Length * 2, 64));

            int count = targetParticleSystem.GetParticles(particles);
            if (deltaTime > 0f) forceClock += deltaTime;
            if (lockToControlPoint < 0 || controlPointRig == null) boundParticles.Clear();
            else PruneBoundParticles(count);

            for (int i = 0; i < count; i++)
            {
                ParticleSystem.Particle particle = particles[i];
                Vector3 position = particle.position;
                Vector3 velocity = particle.velocity;
                ApplyControlPointLock(ref particle, ref position, ref velocity);
                if (forces != null)
                {
                    for (int forceIndex = 0; forceIndex < forces.Length; forceIndex++)
                    {
                        Force force = forces[forceIndex];
                        if (force == null || force.amount == 0f || deltaTime <= 0f) continue;
                        switch (force.kind)
                        {
                            case ForceKind.PullToControlPoint:
                                ApplyPull(force, position, ref velocity, deltaTime);
                                break;
                            case ForceKind.Random:
                                ApplyRandom(force, particle.randomSeed, forceClock, ref velocity, deltaTime);
                                break;
                            case ForceKind.TwistAroundControlPoint:
                                ApplyTwist(force, position, ref velocity, deltaTime);
                                break;
                        }
                    }
                }

                if (dragPerSecond > 0f && deltaTime > 0f)
                    velocity *= Mathf.Exp(-dragPerSecond * deltaTime);
                particle.position = position;
                particle.velocity = velocity;
                particles[i] = particle;
            }
            targetParticleSystem.SetParticles(particles, count);
        }

        private void ApplyControlPointLock(ref ParticleSystem.Particle particle, ref Vector3 position, ref Vector3 velocity)
        {
            if (lockToControlPoint < 0 || controlPointRig == null) return;
            Transform point;
            if (!controlPointRig.TryGetControlPointTransform(lockToControlPoint, out point)) return;

            uint seed = particle.randomSeed;
            BoundParticle binding;
            if (!boundParticles.TryGetValue(seed, out binding))
            {
                Vector3 worldPosition = targetParticleSystem.transform.TransformPoint(position);
                Quaternion pointRotation = point.rotation;
                binding.positionInControlPoint = point.InverseTransformPoint(worldPosition);
                binding.velocityInControlPoint = Quaternion.Inverse(pointRotation) *
                    targetParticleSystem.transform.TransformDirection(velocity);
                Quaternion particleWorldRotation = targetParticleSystem.transform.rotation * Quaternion.Euler(particle.rotation3D);
                binding.rotationInControlPoint = Quaternion.Inverse(pointRotation) * particleWorldRotation;
                boundParticles[seed] = binding;
            }

            Vector3 lockedWorldPosition = point.TransformPoint(binding.positionInControlPoint);
            position = targetParticleSystem.transform.InverseTransformPoint(lockedWorldPosition);
            if (lockRotationToControlPoint)
            {
                Quaternion lockedWorldRotation = point.rotation * binding.rotationInControlPoint;
                particle.rotation3D = (Quaternion.Inverse(targetParticleSystem.transform.rotation) * lockedWorldRotation).eulerAngles;
            }

            Vector3 worldVelocity = point.rotation * binding.velocityInControlPoint;
            velocity = targetParticleSystem.transform.InverseTransformDirection(worldVelocity);
        }

        private void PruneBoundParticles(int aliveCount)
        {
            if (boundParticles.Count <= aliveCount + 16) return;
            HashSet<uint> aliveSeeds = new HashSet<uint>();
            int count = targetParticleSystem.GetParticles(particles);
            for (int i = 0; i < count; i++) aliveSeeds.Add(particles[i].randomSeed);
            List<uint> staleSeeds = new List<uint>();
            foreach (KeyValuePair<uint, BoundParticle> entry in boundParticles)
                if (!aliveSeeds.Contains(entry.Key)) staleSeeds.Add(entry.Key);
            for (int i = 0; i < staleSeeds.Count; i++) boundParticles.Remove(staleSeeds[i]);
        }

        private float GetFrameDeltaTime()
        {
            if (Application.isPlaying)
            {
                lastEditorUpdateTime = 0d;
                return Time.deltaTime;
            }

            // ExecuteAlways makes control-point forces respond during the editor's live
            // particle preview too. Time.deltaTime is not reliable in edit mode.
            double now = Time.realtimeSinceStartupAsDouble;
            if (lastEditorUpdateTime <= 0d)
            {
                lastEditorUpdateTime = now;
                return 0f;
            }
            float elapsed = Mathf.Clamp((float)(now - lastEditorUpdateTime), 0f, 0.05f);
            lastEditorUpdateTime = now;
            return elapsed;
        }

        private void ApplyPull(Force force, Vector3 particlePosition, ref Vector3 velocity, float deltaTime)
        {
            Vector3 target;
            if (!TryGetControlPointPosition(force.controlPoint, out target)) return;
            Vector3 offset = target - particlePosition;
            float distance = offset.magnitude;
            if (distance < 0.0001f) return;
            float attenuation = force.falloff > 0f ? Mathf.Exp(-force.falloff * distance) : 1f;
            velocity += offset / distance * force.amount * attenuation * deltaTime;
        }

        private void ApplyTwist(Force force, Vector3 particlePosition, ref Vector3 velocity, float deltaTime)
        {
            Transform point;
            if (controlPointRig == null || !controlPointRig.TryGetControlPointTransform(force.controlPoint, out point)) return;
            Vector3 center = targetParticleSystem.transform.InverseTransformPoint(point.position);
            Vector3 axis = targetParticleSystem.transform.InverseTransformDirection(point.up).normalized;
            Vector3 radial = particlePosition - center;
            Vector3 tangent = Vector3.Cross(axis, radial);
            float tangentLength = tangent.magnitude;
            if (tangentLength < 0.0001f) return;
            float attenuation = force.falloff > 0f ? Mathf.Exp(-force.falloff * radial.magnitude) : 1f;
            velocity += tangent / tangentLength * force.amount * attenuation * deltaTime;
        }

        private void ApplyRandom(Force force, uint seed, float forceClock, ref Vector3 velocity, float deltaTime)
        {
            float time = forceClock * 1.73f;
            float particleSeed = (seed & 0x00ffffffu) * 0.000137f;
            Vector3 sample = new Vector3(
                Mathf.PerlinNoise(particleSeed + 11.3f, time + 2.1f),
                Mathf.PerlinNoise(particleSeed + 37.7f, time + 19.4f),
                Mathf.PerlinNoise(particleSeed + 83.1f, time + 41.8f));
            Vector3 direction = new Vector3(
                Mathf.Lerp(force.minimum.x, force.maximum.x, sample.x),
                Mathf.Lerp(force.minimum.y, force.maximum.y, sample.y),
                Mathf.Lerp(force.minimum.z, force.maximum.z, sample.z));
            if (direction.sqrMagnitude < 0.000001f) direction = Vector3.up;
            Transform point;
            if (controlPointRig != null && controlPointRig.TryGetControlPointTransform(force.controlPoint, out point))
            {
                Vector3 worldDirection = point.TransformDirection(direction);
                direction = targetParticleSystem.transform.InverseTransformDirection(worldDirection);
            }
            velocity += direction * force.amount * deltaTime;
        }

        private bool TryGetControlPointPosition(int index, out Vector3 position)
        {
            Transform point;
            if (controlPointRig != null && controlPointRig.TryGetControlPointTransform(index, out point))
            {
                position = targetParticleSystem.transform.InverseTransformPoint(point.position);
                return true;
            }
            position = Vector3.zero;
            return false;
        }
    }
}
