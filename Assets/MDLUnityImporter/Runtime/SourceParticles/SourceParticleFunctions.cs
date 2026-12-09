// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>
    /// Shared state of every Source particle function: the operator fade window, time offset/scale,
    /// strength randomisation, end-cap state, and enable flag (CParticleOperatorInstance).
    /// </summary>
    internal abstract class SourceParticleFunction
    {
        public SourcePcfFunction Data;
        public int Salt;
        public bool Supported = true;

        private float opStartFadeIn;
        private float opEndFadeIn;
        private float opStartFadeOut;
        private float opEndFadeOut;
        private float opFadeOscillate;
        private float timeOffset;
        private float timeScale = 1f;
        private float strengthScale = 1f;
        private int endCapState = -1;
        private bool enabled = true;

        public string FunctionName { get { return Data != null ? Data.functionName : GetType().Name; } }

        public void Setup(SourceParticleCollection c, SourcePcfFunction data, int salt)
        {
            Data = data ?? new SourcePcfFunction();
            Salt = salt;
            SourcePcfFunction f = Data;
            opStartFadeIn = f.GetFloat("operator start fadein", 0f);
            opEndFadeIn = f.GetFloat("operator end fadein", 0f);
            opStartFadeOut = f.GetFloat("operator start fadeout", 0f);
            opEndFadeOut = f.GetFloat("operator end fadeout", 0f);
            opFadeOscillate = f.GetFloat("operator fade oscillate", 0f);
            endCapState = f.GetInt("operator end cap state", -1);
            enabled = f.GetBool("operator enabled", true);

            float offsetMin = f.GetFloat("operator time offset min", 0f);
            float offsetMax = f.GetFloat("operator time offset max", 0f);
            float scaleMin = f.GetFloat("operator time scale min", 1f);
            float scaleMax = f.GetFloat("operator time scale max", 1f);
            float strengthMin = f.GetFloat("operator strength random scale min", 1f);
            float strengthMax = f.GetFloat("operator strength random scale max", 1f);
            int offsetSeed = f.GetInt("operator time offset seed", 0);
            int scaleSeed = f.GetInt("operator time scale seed", 0);
            int strengthSeed = f.GetInt("operator strength scale seed", 0);

            timeOffset = offsetMin != offsetMax ? SeededRange(c, offsetSeed, 11, offsetMin, offsetMax) : offsetMin;
            timeScale = scaleMin != scaleMax ? SeededRange(c, scaleSeed, 13, scaleMin, scaleMax) : scaleMin;
            strengthScale = strengthMin != strengthMax ? SeededRange(c, strengthSeed, 17, strengthMin, strengthMax) : strengthMin;
            if (timeScale == 0f) timeScale = 1f;

            Configure(c, f);
        }

        private float SeededRange(SourceParticleCollection c, int seed, int salt, float min, float max)
        {
            // A non-zero seed gives every instance of the effect the same value, like Source.
            uint baseSeed = seed != 0 ? (uint)seed : c.Seed;
            return SourceParticleMath.HashRange(baseSeed, Salt, salt, min, max);
        }

        protected abstract void Configure(SourceParticleCollection c, SourcePcfFunction f);

        /// <summary>CParticleCollection::CheckIfOperatorShouldRun.</summary>
        public bool ShouldRun(SourceParticleCollection c, out float strength)
        {
            strength = 0f;
            if (!enabled || !Supported) return false;
            if (endCapState != -1 && c.InEndCap != (endCapState == 1)) return false;
            float time = c.CurTime * timeScale + timeOffset;
            if (opFadeOscillate > 0f) time = Mathf.Repeat(c.CurTime / opFadeOscillate, 1f);
            strength = SourceParticleMath.FadeInOut(opStartFadeIn, opEndFadeIn, opStartFadeOut, opEndFadeOut, time);
            strength *= strengthScale;
            return strength > 0f;
        }

        protected static int ClampCp(int cp) { return Mathf.Clamp(cp, 0, SourceParticleCollection.MaxControlPoints - 1); }
    }

    internal abstract class SourceEmitterFunction : SourceParticleFunction
    {
        public abstract void Emit(SourceParticleCollection c, float strength);
        public virtual void Restart(SourceParticleCollection c) { }
        public virtual bool MayCreateMoreParticles(SourceParticleCollection c) { return false; }

        /// <summary>Creates particles with evenly spread sub-step creation times, then runs initializers.</summary>
        protected static int CreateParticles(SourceParticleCollection c, int count, float fromTime, float toTime)
        {
            if (count <= 0) return 0;
            int start;
            int created = c.AddParticles(count, out start);
            if (created <= 0) return 0;
            float step = (toTime - fromTime) / created;
            float t = fromTime + step;
            for (int i = start; i < start + created; i++)
            {
                c.CreationTime[i] = Mathf.Min(t, toTime);
                t += step;
            }
            c.InitializeNewParticles(start, created);
            return created;
        }
    }

    internal abstract class SourceInitializerFunction : SourceParticleFunction
    {
        /// <summary>Bit mask (1 &lt;&lt; Source attribute) of attributes this initializer writes.</summary>
        public uint WrittenAttributes;
        /// <summary>InitMultipleOverride: modifiers run after all first-tier initializers.</summary>
        public bool IsModifier;
        public abstract void InitNewParticles(SourceParticleCollection c, int start, int count, uint attributesLeft);

        protected static bool Writes(uint mask, int attribute) { return (mask & SourceParticleMath.Mask(attribute)) != 0; }
    }

    internal abstract class SourceOperatorFunction : SourceParticleFunction
    {
        public abstract void Operate(SourceParticleCollection c, float strength);
    }

    internal abstract class SourceForceFunction : SourceParticleFunction
    {
        /// <summary>Adds an acceleration (Source units / s^2) per particle.</summary>
        public abstract void AddForces(SourceParticleCollection c, Vector3[] accumulator, float strength);
    }

    internal abstract class SourceConstraintFunction : SourceParticleFunction
    {
        public abstract void Apply(SourceParticleCollection c, float strength);
    }

    /// <summary>Per-camera render inputs.</summary>
    internal sealed class SourceRenderContext
    {
        public Vector3 cameraPositionSource;
        public Vector3 cameraPositionUnity;
        public Vector3 cameraForwardUnity;
        public Vector3 cameraRightUnity;
        public Vector3 cameraUpUnity;
        public Camera camera;
        public float interpolation;
        public bool interpolate;
    }

    internal abstract class SourceRendererFunction : SourceParticleFunction
    {
        // CBaseRendererSource1 visibility proxy inputs.
        protected int visibilityCp = -1;
        protected float visibilityProxyRadius = 1f;
        protected float visibilityInputMin;
        protected float visibilityInputMax = 1f;
        protected float visibilityAlphaMin;
        protected float visibilityAlphaMax = 1f;
        protected float visibilityRadiusMin = 1f;
        protected float visibilityRadiusMax = 1f;
        protected float visibilityDistanceMin;
        protected float visibilityDistanceMax;

        protected void ConfigureVisibility(SourcePcfFunction f)
        {
            visibilityCp = f.GetInt("Visibility Proxy Input Control Point Number", -1);
            visibilityProxyRadius = f.GetFloat("Visibility Proxy Radius", 1f);
            visibilityInputMin = f.GetFloat("Visibility input minimum", 0f);
            visibilityInputMax = f.GetFloat("Visibility input maximum", 1f);
            visibilityAlphaMin = f.GetFloat("Visibility Alpha Scale minimum", 0f);
            visibilityAlphaMax = f.GetFloat("Visibility Alpha Scale maximum", 1f);
            visibilityRadiusMin = f.GetFloat("Visibility Radius Scale minimum", 1f);
            visibilityRadiusMax = f.GetFloat("Visibility Radius Scale maximum", 1f);
            visibilityDistanceMin = f.GetFloat("Visibility input distance minimum", 0f);
            visibilityDistanceMax = f.GetFloat("Visibility input distance maximum", 0f);
        }

        /// <summary>
        /// Approximates Source's pixel-visibility proxy: a fully visible proxy gives 1, one hidden behind a
        /// Unity collider gives 0. Optional camera-distance input is applied on top.
        /// </summary>
        protected void ComputeVisibility(SourceParticleCollection c, SourceRenderContext ctx, out float alphaScale, out float radiusScale)
        {
            alphaScale = 1f;
            radiusScale = 1f;
            if (visibilityCp < 0) return;
            Vector3 cpSource = c.GetControlPoint(ClampCp(visibilityCp)).position;
            float visibility = 1f;
            if (c.Space.enableCollision && ctx.camera != null)
            {
                Vector3 cpUnity = c.Space.ToUnity(cpSource);
                Vector3 toCp = cpUnity - ctx.cameraPositionUnity;
                float distance = toCp.magnitude;
                float proxy = visibilityProxyRadius * c.Space.unitScale;
                if (distance > proxy + 0.0001f &&
                    Physics.Raycast(ctx.cameraPositionUnity, toCp / distance, distance - proxy, c.Space.collisionMask, QueryTriggerInteraction.Ignore))
                    visibility = 0f;
            }
            if (c.Space.useDistanceCulling && visibilityDistanceMin != visibilityDistanceMax)
            {
                float distanceSource = (cpSource - ctx.cameraPositionSource).magnitude;
                visibility *= SourceParticleMath.RemapValClamped(distanceSource, visibilityDistanceMin, visibilityDistanceMax, 0f, 1f);
            }
            alphaScale = SourceParticleMath.RemapValClamped(visibility, visibilityInputMin, visibilityInputMax, visibilityAlphaMin, visibilityAlphaMax);
            radiusScale = SourceParticleMath.RemapValClamped(visibility, visibilityInputMin, visibilityInputMax, visibilityRadiusMin, visibilityRadiusMax);
        }

        public abstract void Render(SourceParticleCollection c, SourceParticleMeshBuilder builder, SourceRenderContext ctx, float strength);
    }

    // ----------------------------------------------------------------------------------------------
    // Placeholders for functions that have no Unity equivalent. They keep list order intact.
    // ----------------------------------------------------------------------------------------------

    internal sealed class SourceUnsupportedEmitter : SourceEmitterFunction
    {
        protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { Supported = false; }
        public override void Emit(SourceParticleCollection c, float strength) { }
    }

    internal sealed class SourceUnsupportedInitializer : SourceInitializerFunction
    {
        protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { Supported = false; IsModifier = true; }
        public override void InitNewParticles(SourceParticleCollection c, int start, int count, uint attributesLeft) { }
    }

    internal sealed class SourceUnsupportedOperator : SourceOperatorFunction
    {
        protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { Supported = false; }
        public override void Operate(SourceParticleCollection c, float strength) { }
    }

    internal sealed class SourceUnsupportedForce : SourceForceFunction
    {
        protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { Supported = false; }
        public override void AddForces(SourceParticleCollection c, Vector3[] accumulator, float strength) { }
    }

    internal sealed class SourceUnsupportedConstraint : SourceConstraintFunction
    {
        protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { Supported = false; }
        public override void Apply(SourceParticleCollection c, float strength) { }
    }

    internal sealed class SourceUnsupportedRenderer : SourceRendererFunction
    {
        protected override void Configure(SourceParticleCollection c, SourcePcfFunction f) { Supported = false; }
        public override void Render(SourceParticleCollection c, SourceParticleMeshBuilder builder, SourceRenderContext ctx, float strength) { }
    }

    /// <summary>Maps Source function names (case-insensitive, as stored in "functionName") to implementations.</summary>
    public static class SourceParticleFunctionFactory
    {
        private static Dictionary<string, Func<SourceEmitterFunction>> emitters;
        private static Dictionary<string, Func<SourceInitializerFunction>> initializers;
        private static Dictionary<string, Func<SourceOperatorFunction>> operators;
        private static Dictionary<string, Func<SourceForceFunction>> forces;
        private static Dictionary<string, Func<SourceConstraintFunction>> constraints;
        private static Dictionary<string, Func<SourceRendererFunction>> renderers;

        private static void EnsureRegistered()
        {
            if (emitters != null) return;
            StringComparer cmp = StringComparer.OrdinalIgnoreCase;
            emitters = new Dictionary<string, Func<SourceEmitterFunction>>(cmp);
            initializers = new Dictionary<string, Func<SourceInitializerFunction>>(cmp);
            operators = new Dictionary<string, Func<SourceOperatorFunction>>(cmp);
            forces = new Dictionary<string, Func<SourceForceFunction>>(cmp);
            constraints = new Dictionary<string, Func<SourceConstraintFunction>>(cmp);
            renderers = new Dictionary<string, Func<SourceRendererFunction>>(cmp);
            SourceParticleEmitters.Register(emitters);
            SourceParticleInitializers.Register(initializers);
            SourceParticleOperators.Register(operators);
            SourceParticleForces.Register(forces, constraints);
            SourceParticleRenderers.Register(renderers);
        }

        /// <summary>All function names this runtime implements for a category (for "Add function" menus).</summary>
        public static string[] GetFunctionNames(SourcePcfFunctionCategory category)
        {
            EnsureRegistered();
            IEnumerable<string> keys;
            switch (category)
            {
                case SourcePcfFunctionCategory.Emitter: keys = emitters.Keys; break;
                case SourcePcfFunctionCategory.Initializer: keys = initializers.Keys; break;
                case SourcePcfFunctionCategory.Operator: keys = operators.Keys; break;
                case SourcePcfFunctionCategory.Force: keys = forces.Keys; break;
                case SourcePcfFunctionCategory.Constraint: keys = constraints.Keys; break;
                default: keys = renderers.Keys; break;
            }
            List<string> list = new List<string>(keys);
            list.Sort(StringComparer.OrdinalIgnoreCase);
            return list.ToArray();
        }

        private static readonly Dictionary<string, SourcePcfParam[]> describeCache = new Dictionary<string, SourcePcfParam[]>(StringComparer.OrdinalIgnoreCase);

        /// <summary>
        /// Every setting a function reads, with its Source default, discovered by configuring a throw-away
        /// instance. Settings stored in the PCF override these defaults.
        /// </summary>
        public static SourcePcfParam[] DescribeFunction(SourcePcfFunctionCategory category, string functionName)
        {
            string key = category + "/" + functionName;
            SourcePcfParam[] cached;
            if (describeCache.TryGetValue(key, out cached)) return cached;
            SourcePcfFunction function = new SourcePcfFunction { functionName = functionName, name = functionName, category = category };
            SourcePcfDefinition definition = new SourcePcfDefinition { name = "describe" };
            SourcePcfFunction[] list = { function };
            switch (category)
            {
                case SourcePcfFunctionCategory.Emitter: definition.emitters = list; break;
                case SourcePcfFunctionCategory.Initializer: definition.initializers = list; break;
                case SourcePcfFunctionCategory.Operator: definition.operators = list; break;
                case SourcePcfFunctionCategory.Force: definition.forces = list; break;
                case SourcePcfFunctionCategory.Constraint: definition.constraints = list; break;
                default: definition.renderers = list; break;
            }
            SourcePcfParam[] result = Capture(definition, function);
            describeCache[key] = result;
            return result;
        }

        private static SourcePcfParam[] systemCache;

        /// <summary>Every system-level property (max particles, default radius/color, time step...) with its default.</summary>
        public static SourcePcfParam[] DescribeSystem()
        {
            if (systemCache != null) return systemCache;
            SourcePcfDefinition definition = new SourcePcfDefinition { name = "describe" };
            systemCache = Capture(definition, definition);
            return systemCache;
        }

        private static SourcePcfParam[] Capture(SourcePcfDefinition definition, SourcePcfParamSet target)
        {
            List<SourcePcfParam> found = new List<SourcePcfParam>();
            HashSet<string> names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            SourcePcfAsset temp = ScriptableObject.CreateInstance<SourcePcfAsset>();
            temp.hideFlags = HideFlags.HideAndDontSave;
            temp.definitions = new[] { definition };
            Action<SourcePcfParamSet, SourcePcfParam> previous = SourcePcfParamSet.Recorder;
            SourcePcfParamSet.Recorder = (set, param) =>
            {
                if (set == target && names.Add(param.name)) found.Add(param);
            };
            try
            {
                new SourceParticleCollection(temp, 0, new SourceParticleSpace(), 1u);
            }
            catch (Exception)
            {
            }
            finally
            {
                SourcePcfParamSet.Recorder = previous;
                UnityEngine.Object.DestroyImmediate(temp);
            }
            return found.ToArray();
        }

        public static bool IsSupported(SourcePcfFunctionCategory category, string functionName)
        {
            EnsureRegistered();
            if (string.IsNullOrEmpty(functionName)) return false;
            string key = functionName.Trim();
            switch (category)
            {
                case SourcePcfFunctionCategory.Emitter: return emitters.ContainsKey(key);
                case SourcePcfFunctionCategory.Initializer: return initializers.ContainsKey(key);
                case SourcePcfFunctionCategory.Operator: return operators.ContainsKey(key);
                case SourcePcfFunctionCategory.Force: return forces.ContainsKey(key);
                case SourcePcfFunctionCategory.Constraint: return constraints.ContainsKey(key);
                case SourcePcfFunctionCategory.Renderer: return renderers.ContainsKey(key);
            }
            return false;
        }

        private static T[] Create<T>(SourceParticleCollection c, SourcePcfFunction[] data,
            Dictionary<string, Func<T>> registry, Func<T> fallback, int saltBase) where T : SourceParticleFunction
        {
            if (data == null || data.Length == 0) return Array.Empty<T>();
            T[] result = new T[data.Length];
            for (int i = 0; i < data.Length; i++)
            {
                SourcePcfFunction f = data[i] ?? new SourcePcfFunction();
                string key = (f.functionName ?? f.name ?? string.Empty).Trim();
                Func<T> creator;
                T instance;
                if (registry.TryGetValue(key, out creator)) instance = creator();
                else
                {
                    instance = fallback();
                    c.Unsupported.Add(f.category + " '" + key + "'");
                }
                instance.Setup(c, f, saltBase + i * 31 + 7);
                if (!instance.Supported && registry.ContainsKey(key))
                    c.Unsupported.Add(f.category + " '" + key + "' (needs data Unity cannot provide)");
                result[i] = instance;
            }
            return result;
        }

        internal static SourceEmitterFunction[] CreateEmitters(SourceParticleCollection c, SourcePcfFunction[] data)
        {
            EnsureRegistered();
            return Create(c, data, emitters, () => new SourceUnsupportedEmitter(), 1000);
        }

        internal static SourceInitializerFunction[] CreateInitializers(SourceParticleCollection c, SourcePcfFunction[] data)
        {
            EnsureRegistered();
            return Create(c, data, initializers, () => new SourceUnsupportedInitializer(), 2000);
        }

        internal static SourceOperatorFunction[] CreateOperators(SourceParticleCollection c, SourcePcfFunction[] data)
        {
            EnsureRegistered();
            return Create(c, data, operators, () => new SourceUnsupportedOperator(), 3000);
        }

        internal static SourceForceFunction[] CreateForces(SourceParticleCollection c, SourcePcfFunction[] data)
        {
            EnsureRegistered();
            return Create(c, data, forces, () => new SourceUnsupportedForce(), 4000);
        }

        internal static SourceConstraintFunction[] CreateConstraints(SourceParticleCollection c, SourcePcfFunction[] data)
        {
            EnsureRegistered();
            return Create(c, data, constraints, () => new SourceUnsupportedConstraint(), 5000);
        }

        internal static SourceRendererFunction[] CreateRenderers(SourceParticleCollection c, SourcePcfFunction[] data)
        {
            EnsureRegistered();
            return Create(c, data, renderers, () => new SourceUnsupportedRenderer(), 6000);
        }
    }
}
