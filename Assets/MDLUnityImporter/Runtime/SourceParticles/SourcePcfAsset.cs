// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using System;
using System.Collections.Generic;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>Type tag for a stored PCF attribute value.</summary>
    public enum SourcePcfParamType : byte
    {
        Int = 0,
        Float = 1,
        Bool = 2,
        String = 3,
        Color = 4,
        Vector2 = 5,
        Vector3 = 6,
        Vector4 = 7,
        QAngle = 8,
        Time = 9,
        Element = 10,
        Other = 11
    }

    /// <summary>One attribute of a particle function or definition exactly as authored in the PCF.</summary>
    [Serializable]
    public struct SourcePcfParam
    {
        public string name;
        public SourcePcfParamType type;
        /// <summary>Scalars live in x. Colors keep their 0-255 byte range.</summary>
        public Vector4 value;
        public string text;
    }

    /// <summary>
    /// A set of PCF attributes. Only attributes that the particle editor stored are present;
    /// every reader supplies the Source engine default for attributes that are missing.
    /// </summary>
    [Serializable]
    public class SourcePcfParamSet
    {
        public SourcePcfParam[] parameters = Array.Empty<SourcePcfParam>();

        [NonSerialized] private Dictionary<string, int> lookup;

        public bool TryGet(string key, out SourcePcfParam param)
        {
            if (lookup == null)
            {
                lookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                if (parameters != null)
                    for (int i = 0; i < parameters.Length; i++)
                        if (!string.IsNullOrEmpty(parameters[i].name) && !lookup.ContainsKey(parameters[i].name))
                            lookup.Add(parameters[i].name, i);
            }
            int index;
            if (lookup.TryGetValue(key, out index))
            {
                param = parameters[index];
                return true;
            }
            param = default(SourcePcfParam);
            return false;
        }

        public bool Has(string key)
        {
            SourcePcfParam unused;
            return TryGet(key, out unused);
        }

        public float GetFloat(string key, float fallback)
        {
            Record(key, SourcePcfParamType.Float, new Vector4(fallback, 0f, 0f, 0f), null);
            SourcePcfParam p;
            if (!TryGet(key, out p)) return fallback;
            return p.type == SourcePcfParamType.String ? ParseFloat(p.text, fallback) : p.value.x;
        }

        public int GetInt(string key, int fallback)
        {
            Record(key, SourcePcfParamType.Int, new Vector4(fallback, 0f, 0f, 0f), null);
            SourcePcfParam p;
            if (!TryGet(key, out p)) return fallback;
            if (p.type == SourcePcfParamType.String) return Mathf.RoundToInt(ParseFloat(p.text, fallback));
            return Mathf.RoundToInt(p.value.x);
        }

        public bool GetBool(string key, bool fallback)
        {
            Record(key, SourcePcfParamType.Bool, new Vector4(fallback ? 1f : 0f, 0f, 0f, 0f), null);
            SourcePcfParam p;
            if (!TryGet(key, out p)) return fallback;
            if (p.type == SourcePcfParamType.String)
            {
                bool parsed;
                if (bool.TryParse(p.text, out parsed)) return parsed;
                return ParseFloat(p.text, fallback ? 1f : 0f) != 0f;
            }
            return p.value.x != 0f;
        }

        public Vector3 GetVector(string key, Vector3 fallback)
        {
            Record(key, SourcePcfParamType.Vector3, fallback, null);
            SourcePcfParam p;
            if (!TryGet(key, out p)) return fallback;
            return new Vector3(p.value.x, p.value.y, p.value.z);
        }

        public Vector4 GetVector4(string key, Vector4 fallback)
        {
            Record(key, SourcePcfParamType.Vector4, fallback, null);
            SourcePcfParam p;
            return TryGet(key, out p) ? p.value : fallback;
        }

        /// <summary>Returns a color in the 0..1 range. The fallback is given in 0-255 bytes like the Source defaults.</summary>
        public Color GetColor(string key, Color32 fallback)
        {
            Record(key, SourcePcfParamType.Color, new Vector4(fallback.r, fallback.g, fallback.b, fallback.a), null);
            SourcePcfParam p;
            if (!TryGet(key, out p)) return fallback;
            return new Color(p.value.x / 255f, p.value.y / 255f, p.value.z / 255f, p.value.w / 255f);
        }

        public string GetString(string key, string fallback)
        {
            Record(key, SourcePcfParamType.String, Vector4.zero, fallback);
            SourcePcfParam p;
            if (!TryGet(key, out p)) return fallback;
            return p.text ?? fallback;
        }

        public void InvalidateLookup() { lookup = null; }

        /// <summary>
        /// When set, every typed read reports its key, type and Source default. The editor uses this to list
        /// all settings of a function, including the ones the PCF does not store.
        /// </summary>
        public static Action<SourcePcfParamSet, SourcePcfParam> Recorder;

        private void Record(string key, SourcePcfParamType type, Vector4 fallback, string text)
        {
            if (Recorder != null) Recorder(this, new SourcePcfParam { name = key, type = type, value = fallback, text = text });
        }

        /// <summary>Sets (or adds) a stored attribute.</summary>
        public void Set(SourcePcfParam param)
        {
            if (parameters == null) parameters = Array.Empty<SourcePcfParam>();
            for (int i = 0; i < parameters.Length; i++)
            {
                if (!string.Equals(parameters[i].name, param.name, StringComparison.OrdinalIgnoreCase)) continue;
                parameters[i] = param;
                lookup = null;
                return;
            }
            Array.Resize(ref parameters, parameters.Length + 1);
            parameters[parameters.Length - 1] = param;
            lookup = null;
        }

        /// <summary>Removes a stored attribute so the Source default applies again.</summary>
        public bool Remove(string key)
        {
            if (parameters == null) return false;
            int index = Array.FindIndex(parameters, p => string.Equals(p.name, key, StringComparison.OrdinalIgnoreCase));
            if (index < 0) return false;
            List<SourcePcfParam> list = new List<SourcePcfParam>(parameters);
            list.RemoveAt(index);
            parameters = list.ToArray();
            lookup = null;
            return true;
        }

        private static float ParseFloat(string text, float fallback)
        {
            float value;
            return float.TryParse(text, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out value) ? value : fallback;
        }
    }

    public enum SourcePcfFunctionCategory
    {
        Renderer = 0,
        Operator = 1,
        Initializer = 2,
        Emitter = 3,
        Force = 4,
        Constraint = 5
    }

    /// <summary>A DmeParticleOperator: one renderer, operator, initializer, emitter, force, or constraint.</summary>
    [Serializable]
    public sealed class SourcePcfFunction : SourcePcfParamSet
    {
        public string functionName;
        public string name;
        public SourcePcfFunctionCategory category;
    }

    /// <summary>A DmeParticleChild link.</summary>
    [Serializable]
    public sealed class SourcePcfChild
    {
        public int definition = -1;
        public string name;
        public float delay;
        public bool endCap;
    }

    /// <summary>A DmeParticleSystemDefinition.</summary>
    [Serializable]
    public sealed class SourcePcfDefinition : SourcePcfParamSet
    {
        public string name;
        public int materialIndex = -1;
        public SourcePcfFunction[] renderers = Array.Empty<SourcePcfFunction>();
        public SourcePcfFunction[] operators = Array.Empty<SourcePcfFunction>();
        public SourcePcfFunction[] initializers = Array.Empty<SourcePcfFunction>();
        public SourcePcfFunction[] emitters = Array.Empty<SourcePcfFunction>();
        public SourcePcfFunction[] forces = Array.Empty<SourcePcfFunction>();
        public SourcePcfFunction[] constraints = Array.Empty<SourcePcfFunction>();
        public SourcePcfChild[] children = Array.Empty<SourcePcfChild>();
    }

    /// <summary>One frame of a Source sprite sheet (.sht data stored inside the VTF).</summary>
    [Serializable]
    public struct SourceSheetFrame
    {
        public float duration;
        /// <summary>Unity UV rectangle: (uMin, vMin, uMax, vMax) with v measured from the bottom.</summary>
        public Vector4 rect;
    }

    [Serializable]
    public sealed class SourceSheetSequence
    {
        public int number;
        public bool clamp;
        public float totalTime;
        public SourceSheetFrame[] frames = Array.Empty<SourceSheetFrame>();
    }

    /// <summary>
    /// Source sprite sheet. Sampling reproduces CSheet: each sequence is resampled into 512 steps,
    /// and every step stores the current frame, the next frame, and their blend factor.
    /// </summary>
    [Serializable]
    public sealed class SourceSheet
    {
        public const int SampleCount = 512;
        public SourceSheetSequence[] sequences = Array.Empty<SourceSheetSequence>();

        public bool IsValid { get { return sequences != null && sequences.Length > 0; } }

        public SourceSheetSequence GetSequence(int sequence)
        {
            if (!IsValid) return null;
            if (sequence < 0) sequence = 0;
            // Source wraps sequence numbers into the available range.
            for (int i = 0; i < sequences.Length; i++)
                if (sequences[i] != null && sequences[i].number == sequence) return sequences[i];
            return sequences[sequence % sequences.Length];
        }

        public int GetFrameCount(int sequence)
        {
            SourceSheetSequence seq = GetSequence(sequence);
            return seq == null || seq.frames == null ? 0 : seq.frames.Length;
        }

        /// <summary>
        /// Length of a sequence in sheet frames, counting how long each picture is held ("frame x.tga 5" holds it
        /// for 5 frames). Source times "Lifetime From Sequence" and "use animation rate as FPS" with this, so a
        /// 15-picture fluid explosion held for 314 frames lasts 314 / fps seconds, not 15 / fps.
        /// </summary>
        public float GetSequenceFrames(int sequence)
        {
            SourceSheetSequence seq = GetSequence(sequence);
            if (seq == null || seq.frames == null || seq.frames.Length == 0) return 0f;
            int count = seq.frames.Length;
            return seq.totalTime > count ? seq.totalTime : count;
        }

        /// <summary>Samples a sequence. cycle is the playback position in complete sequence cycles.</summary>
        public void Sample(int sequence, float cycle, out Vector4 rectA, out Vector4 rectB, out float blend)
        {
            rectA = rectB = new Vector4(0f, 0f, 1f, 1f);
            blend = 0f;
            SourceSheetSequence seq = GetSequence(sequence);
            if (seq == null || seq.frames == null || seq.frames.Length == 0) return;
            int frameCount = seq.frames.Length;
            if (frameCount == 1)
            {
                rectA = rectB = seq.frames[0].rect;
                return;
            }

            // CSheet::GetSampleForSequence: integer sample index, clamped or wrapped.
            float scaled = cycle * SampleCount;
            int sample;
            if (float.IsNaN(scaled) || scaled < 0f) sample = 0;
            else if (scaled > int.MaxValue / 2) sample = seq.clamp ? SampleCount - 1 : 0;
            else sample = (int)scaled;
            if (seq.clamp) sample = Mathf.Min(sample, SampleCount - 1);
            else sample &= SampleCount - 1;

            float total = seq.totalTime > 0f ? seq.totalTime : frameCount;
            float time = sample * total / SampleCount;
            float start = 0f;
            int frame = frameCount - 1;
            for (int i = 0; i < frameCount; i++)
            {
                float duration = Mathf.Max(0.0001f, seq.frames[i].duration);
                if (time < start + duration)
                {
                    frame = i;
                    blend = Mathf.Clamp01((time - start) / duration);
                    break;
                }
                start += duration;
            }

            int next = frame + 1;
            if (next >= frameCount)
            {
                if (seq.clamp)
                {
                    next = frame;
                    blend = 0f;
                }
                else next = 0;
            }
            rectA = seq.frames[frame].rect;
            rectB = seq.frames[next].rect;
        }
    }

    /// <summary>Particle material plus the VMT data the simulation/renderer needs on the CPU.</summary>
    [Serializable]
    public sealed class SourcePcfMaterial
    {
        public string sourceName;
        public Material material;
        public SourceSheet sheet = new SourceSheet();
        public bool missing;
        public bool additive;
        public bool refract;
        public bool dualSequence;
        public bool blendFrames = true;
        public float zoomAnimateSeq2 = 1f;
        public float alphaTrailFade = 1f;
        public float radiusTrailFade = 1f;
        public int textureWidth = 256;
        public int textureHeight = 256;
        public bool ignoreZ;
    }

    /// <summary>
    /// A converted Source PCF. Stores every particle definition with its operators and authored
    /// attributes so the runtime can simulate the effect with the original Source semantics.
    /// </summary>
    public sealed class SourcePcfAsset : ScriptableObject
    {
        public string sourceFile;
        public string encoding;
        public int encodingVersion;
        public int formatVersion;
        public SourcePcfDefinition[] definitions = Array.Empty<SourcePcfDefinition>();
        public SourcePcfMaterial[] materials = Array.Empty<SourcePcfMaterial>();

        [NonSerialized] private Dictionary<string, int> nameLookup;

        public int FindDefinition(string definitionName)
        {
            if (string.IsNullOrEmpty(definitionName) || definitions == null) return -1;
            if (nameLookup == null)
            {
                nameLookup = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < definitions.Length; i++)
                    if (definitions[i] != null && !string.IsNullOrEmpty(definitions[i].name) && !nameLookup.ContainsKey(definitions[i].name))
                        nameLookup.Add(definitions[i].name, i);
            }
            int index;
            return nameLookup.TryGetValue(definitionName, out index) ? index : -1;
        }

        public SourcePcfDefinition GetDefinition(int index)
        {
            return definitions != null && index >= 0 && index < definitions.Length ? definitions[index] : null;
        }

        public SourcePcfMaterial GetMaterial(int index)
        {
            return materials != null && index >= 0 && index < materials.Length ? materials[index] : null;
        }

        private void OnValidate() { nameLookup = null; }
    }
}
