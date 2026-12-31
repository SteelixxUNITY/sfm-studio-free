// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor.AssetImporters;
using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>A Source texture transform (2 x 2 matrix + offset, in Source's top-down texture space).</summary>
    internal struct SourceVmtTransform
    {
        public float A, B, C, D, X, Y;

        public static SourceVmtTransform Identity { get { return new SourceVmtTransform { A = 1f, D = 1f }; } }

        /// <summary>"center .5 .5 scale 1 1 rotate 0 translate 0 0", or a matrix written as "[a b c d ...]".</summary>
        public static SourceVmtTransform Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Identity;
            string[] tokens = text.Trim().Trim('"').ToLowerInvariant().Split(new[] { ' ', '\t', '\r', '\n', '[', ']', ',', '"' }, StringSplitOptions.RemoveEmptyEntries);
            Vector2 center = new Vector2(0.5f, 0.5f), scale = Vector2.one, translate = Vector2.zero;
            float rotate = 0f;
            for (int i = 0; i < tokens.Length; i++)
            {
                if (tokens[i] == "center") { center.x = Number(tokens, i + 1, center.x); center.y = Number(tokens, i + 2, center.y); i += 2; }
                else if (tokens[i] == "scale") { scale.x = Number(tokens, i + 1, scale.x); scale.y = Number(tokens, i + 2, scale.y); i += 2; }
                else if (tokens[i] == "rotate") { rotate = Number(tokens, i + 1, rotate); i++; }
                else if (tokens[i] == "translate") { translate.x = Number(tokens, i + 1, translate.x); translate.y = Number(tokens, i + 2, translate.y); i += 2; }
            }
            return Build(center, scale, rotate, translate);
        }

        private static float Number(string[] tokens, int index, float fallback)
        {
            float value;
            return index < tokens.Length && float.TryParse(tokens[index], NumberStyles.Float, CultureInfo.InvariantCulture, out value) ? value : fallback;
        }

        /// <summary>Like Source's TextureTransform: scale, then rotate, both around the centre, then move.</summary>
        public static SourceVmtTransform Build(Vector2 center, Vector2 scale, float degrees, Vector2 translate)
        {
            float s = Mathf.Sin(degrees * Mathf.Deg2Rad), c = Mathf.Cos(degrees * Mathf.Deg2Rad);
            SourceVmtTransform t = new SourceVmtTransform { A = c * scale.x, B = -s * scale.y, C = s * scale.x, D = c * scale.y };
            t.X = center.x + translate.x - (t.A * center.x + t.B * center.y);
            t.Y = center.y + translate.y - (t.C * center.x + t.D * center.y);
            return t;
        }

        /// <summary>Extra tiling applied to the texture before the transform ($detailscale: it does not scale the movement).</summary>
        public SourceVmtTransform Tiled(float x, float y)
        {
            SourceVmtTransform t = this;
            t.A *= x; t.C *= x; t.B *= y; t.D *= y;
            return t;
        }

        /// <summary>The same transform for Unity's bottom-up texture space: u' = row0 . (u, v, 1), v' = row1 . (u, v, 1).</summary>
        public void ToUnity(out Vector3 row0, out Vector3 row1)
        {
            row0 = new Vector3(A, -B, B + X);
            row1 = new Vector3(-C, D, 1f - D - Y);
        }
    }

    /// <summary>
    /// Runs a VMT's material proxies: the little programs that make Source materials move, pulse, rotate, flicker and
    /// change colour. What never changes is written back into the VMT values; a plain scroll becomes the shader's scroll
    /// speed; everything else is played ahead and saved as a small table (time across, settings down) which the Source
    /// shaders read. No script is needed, so it also works in edit mode and in VRChat.
    /// </summary>
    internal sealed class SourceVmtMotion
    {
        internal const int RowCount = 16;
        private const int BaseRow = 0, BumpRow = 2, DetailRow = 4, SecondRow = 6, ColorRow = 8, Color2Row = 9, IllumRow = 10, EnvRow = 11,
            EmissiveRow = 12, FrameRow = 13, RefractRow = 14;
        private const float LongestLoop = 40f;

        private sealed class Value
        {
            public float[] V;
            public SourceVmtTransform? T;
        }

        private struct Scroll { public string Target; public Vector2 Velocity; }

        private readonly SourceVmtData source;
        private readonly Dictionary<string, Value> initial = new Dictionary<string, Value>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, Value> values = new Dictionary<string, Value>(StringComparer.OrdinalIgnoreCase);
        private readonly List<Scroll> scrolls = new List<Scroll>();
        private readonly HashSet<SourceVmtProxy> handled = new HashSet<SourceVmtProxy>();
        private System.Random random = new System.Random(7);
        private bool linearEnvTint;
        private Vector4[][] table;
        private float period;
        private readonly bool[] moves = new bool[RowCount];

        private SourceVmtMotion(SourceVmtData data) { source = data; }

        internal bool IsAnimated { get { return table != null; } }
        internal bool FadesOut { get; private set; }

        private static bool Same(string a, string b) { return string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

        /// <summary>Works the proxies out and writes their starting values into the VMT data. Null when there are none.</summary>
        internal static SourceVmtMotion Prepare(SourceVmtData source)
        {
            if (source == null || source.Proxies.Count == 0) return null;
            SourceVmtMotion motion = new SourceVmtMotion(source);
            // VertexLitGeneric's skin path uses $envmaptint as it is; everything else converts it from gamma.
            motion.linearEnvTint = On(source.Get("$phong")) && (!string.IsNullOrWhiteSpace(source.Get("$bumpmap")) ||
                !string.IsNullOrWhiteSpace(source.Get("$lightwarptexture")) || On(source.Get("$basemapalphaphongmask")));
            motion.FindSimpleScrolls();
            motion.Run(0f);
            motion.Bake();
            motion.Run(0f);
            motion.WriteBack();
            return motion;
        }

        private static bool On(string value)
        {
            float number;
            return !string.IsNullOrWhiteSpace(value) && float.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number) && number != 0f;
        }

        // ------------------------------------------------------------------ variables

        private static float[] Numbers(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string value = text.Trim().Trim('"').Trim();
            bool bytes = value.StartsWith("{");
            string[] tokens = value.Trim('[', ']', '{', '}', '(', ')').Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries);
            if (tokens.Length == 0) return null;
            float[] result = new float[tokens.Length];
            for (int i = 0; i < tokens.Length; i++)
            {
                if (!float.TryParse(tokens[i], NumberStyles.Float, CultureInfo.InvariantCulture, out result[i])) return null;
                if (bytes) result[i] /= 255f;
            }
            return result;
        }

        private static bool IsTransformName(string name) { return name.EndsWith("transform", StringComparison.OrdinalIgnoreCase); }

        private static float[] DefaultOf(string name)
        {
            switch (name.ToLowerInvariant())
            {
                case "$color": case "$color2": case "$selfillumtint": case "$envmaptint": case "$phongtint": case "$refracttint":
                case "$emissiveblendtint": case "$envmapsaturation": return new[] { 1f, 1f, 1f };
                case "$alpha": case "$detailblendfactor": case "$detailscale": case "$phongboost": case "$emissiveblendstrength": return new[] { 1f };
            }
            return new[] { 0f };
        }

        private static string BaseName(string spec, out int component)
        {
            component = -1;
            string name = spec.Trim().Trim('"');
            int bracket = name.IndexOf('[');
            if (bracket > 0)
            {
                int close = name.IndexOf(']', bracket);
                if (close > bracket) int.TryParse(name.Substring(bracket + 1, close - bracket - 1), out component);
                name = name.Substring(0, bracket);
            }
            return name;
        }

        private Value Initial(string name)
        {
            Value value;
            if (initial.TryGetValue(name, out value)) return value;
            string text = source.Get(name);
            value = new Value();
            if (IsTransformName(name) || (!string.IsNullOrWhiteSpace(text) && text.TrimStart(' ', '"').StartsWith("center", StringComparison.OrdinalIgnoreCase)))
                value.T = SourceVmtTransform.Parse(text);
            else
            {
                value.V = Numbers(text) ?? DefaultOf(name);
                // "$color2" "1" is the same as "[1 1 1]" once something writes one channel of it.
                float[] full = DefaultOf(name);
                if (value.V.Length == 1 && full.Length == 3) value.V = new[] { value.V[0], value.V[0], value.V[0] };
            }
            initial[name] = value;
            return value;
        }

        private Value Get(string name)
        {
            Value value;
            return values.TryGetValue(name, out value) ? value : Initial(name);
        }

        /// <summary>A proxy setting: a number, a "[vector]", or a $variable (with an optional [component]).</summary>
        private float[] Operand(string text, float[] fallback)
        {
            if (string.IsNullOrWhiteSpace(text)) return fallback;
            string trimmed = text.Trim().Trim('"');
            if (!trimmed.StartsWith("$")) return Numbers(trimmed) ?? fallback;
            int component;
            Value value = Get(BaseName(trimmed, out component));
            if (value.V == null) return fallback;
            return component >= 0 ? new[] { component < value.V.Length ? value.V[component] : 0f } : value.V;
        }

        private float Scalar(SourceVmtProxy proxy, string key, float fallback)
        {
            float[] v = Operand(proxy.Get(key), null);
            return v == null || v.Length == 0 ? fallback : v[0];
        }

        private void Set(string spec, float[] result)
        {
            if (string.IsNullOrWhiteSpace(spec) || result == null) return;
            int component;
            string name = BaseName(spec, out component);
            if (!name.StartsWith("$")) return;
            Value old = Get(name);
            float[] v;
            if (component >= 0)
            {
                v = old.V != null ? (float[])old.V.Clone() : new float[3];
                if (component >= v.Length) Array.Resize(ref v, component + 1);
                v[component] = result[0];
            }
            else if (result.Length == 1 && old.V != null && old.V.Length > 1)
            {
                // Source writes a single number into every channel of a vector.
                v = new float[old.V.Length];
                for (int i = 0; i < v.Length; i++) v[i] = result[0];
            }
            else v = (float[])result.Clone();
            for (int i = 0; i < v.Length; i++) if (float.IsNaN(v[i]) || float.IsInfinity(v[i])) v[i] = 0f;
            values[name] = new Value { V = v };
        }

        private static float[] Map(float[] a, float[] b, Func<float, float, float> op)
        {
            if (a == null || b == null) return null;
            float[] r = new float[Mathf.Max(a.Length, b.Length)];
            for (int i = 0; i < r.Length; i++) r[i] = op(a[Mathf.Min(i, a.Length - 1)], b[Mathf.Min(i, b.Length - 1)]);
            return r;
        }

        // ------------------------------------------------------------------ proxies

        private void Run(float time)
        {
            values.Clear();
            foreach (SourceVmtProxy proxy in source.Proxies)
            {
                float[] a = Operand(proxy.Get("srcvar1"), null), b = Operand(proxy.Get("srcvar2"), null), result = null;
                string target = proxy.Get("resultvar");
                switch (proxy.Name.Trim().ToLowerInvariant())
                {
                    case "currenttime": result = new[] { time }; break;
                    case "sine":
                    {
                        float length = Scalar(proxy, "sineperiod", 1f), low = Scalar(proxy, "sinemin", -1f), high = Scalar(proxy, "sinemax", 1f);
                        if (length == 0f) length = 1f;
                        double wave = Math.Sin(2.0 * Math.PI * (time - Scalar(proxy, "timeoffset", 0f)) / length);
                        result = new[] { (float)(low + (high - low) * (wave * 0.5 + 0.5)) };
                        break;
                    }
                    case "linearramp": result = new[] { Scalar(proxy, "initialvalue", 0f) + Scalar(proxy, "rate", 1f) * time }; break;
                    case "uniformnoise":
                    {
                        float low = Scalar(proxy, "minval", 0f), high = Scalar(proxy, "maxval", 1f);
                        result = new[] { low + (high - low) * (float)random.NextDouble() };
                        break;
                    }
                    case "gaussiannoise":
                    {
                        float low = Scalar(proxy, "minval", -float.MaxValue), high = Scalar(proxy, "maxval", float.MaxValue);
                        double u = Math.Max(1e-9, random.NextDouble()), w = random.NextDouble();
                        float normal = (float)(Math.Sqrt(-2.0 * Math.Log(u)) * Math.Cos(2.0 * Math.PI * w));
                        result = new[] { Mathf.Clamp(Scalar(proxy, "mean", 0f) + Scalar(proxy, "halfwidth", 1f) * normal, low, high) };
                        break;
                    }
                    case "equals": result = a; break;
                    case "abs": result = Map(a, new[] { 0f }, (x, y) => Mathf.Abs(x)); break;
                    case "add": result = Map(a, b, (x, y) => x + y); break;
                    case "subtract": result = Map(a, b, (x, y) => x - y); break;
                    case "multiply": result = Map(a, b, (x, y) => x * y); break;
                    case "divide": result = Map(a, b, (x, y) => y == 0f ? x : x / y); break;
                    case "int": result = Map(a, new[] { 0f }, (x, y) => (float)Math.Truncate(x)); break;
                    case "frac": result = Map(a, new[] { 0f }, (x, y) => x - (float)Math.Truncate(x)); break;
                    case "clamp":
                    {
                        float low = Scalar(proxy, "min", 0f), high = Scalar(proxy, "max", 1f);
                        if (low > high) { float swap = low; low = high; high = swap; }
                        result = Map(a, new[] { 0f }, (x, y) => Mathf.Clamp(x, low, high));
                        break;
                    }
                    case "wrapminmax":
                    {
                        float low = Scalar(proxy, "minval", 0f), high = Scalar(proxy, "maxval", 1f);
                        result = Map(a, new[] { 0f }, (x, y) => high <= low ? low : low + Mathf.Repeat(x - low, high - low));
                        break;
                    }
                    case "exponential":
                    {
                        float low = Scalar(proxy, "minval", -float.MaxValue), high = Scalar(proxy, "maxval", float.MaxValue);
                        float scale = Scalar(proxy, "scale", 1f), offset = Scalar(proxy, "offset", 0f);
                        result = Map(a, new[] { 0f }, (x, y) => Mathf.Clamp(scale * Mathf.Exp(Mathf.Min(x + offset, 80f)), low, high));
                        break;
                    }
                    case "lessorequal":
                        if (a != null && b != null) result = Operand(proxy.Get(a[0] <= b[0] ? "lessequalvar" : "greatervar"), null);
                        break;
                    case "selectfirstifnonzero":
                    {
                        bool set = false;
                        if (a != null) for (int i = 0; i < a.Length; i++) set |= a[i] != 0f;
                        result = set ? a : b;
                        break;
                    }
                    // What SFM gives a model that is not on fire, not wet, not a player...
                    case "yellowlevel": case "modelglowcolor": case "invulnlevel": result = new[] { 1f, 1f, 1f }; break;
                    case "burnlevel": case "itemtintcolor": result = new[] { 0f, 0f, 0f }; break;
                    case "entityrandom": result = new[] { 0.5f * Scalar(proxy, "scale", 1f) }; break;
                    case "texturescroll":
                    {
                        string variable = proxy.Get("texturescrollvar").Trim().Trim('"');
                        if (!variable.StartsWith("$")) break;
                        float rate = Scalar(proxy, "texturescrollrate", 1f), angle = Scalar(proxy, "texturescrollangle", 0f) * Mathf.Deg2Rad, scale = Scalar(proxy, "texturescale", 1f);
                        float clock = handled.Contains(proxy) ? 0f : time; // a plain scroll is done by the shader
                        float u = Mathf.Repeat(Mathf.Cos(angle) * rate * clock, 1f), v = Mathf.Repeat(Mathf.Sin(angle) * rate * clock, 1f);
                        if (IsTransformName(variable)) values[variable] = new Value { T = new SourceVmtTransform { A = scale, D = scale, X = u, Y = v } };
                        else values[variable] = new Value { V = new[] { u, v, 0f } };
                        break;
                    }
                    case "texturetransform":
                    {
                        if (string.IsNullOrWhiteSpace(target)) break;
                        float[] c = Operand(proxy.Get("centervar"), new[] { 0.5f, 0.5f }), s = Operand(proxy.Get("scalevar"), new[] { 1f }), m = Operand(proxy.Get("translatevar"), new[] { 0f, 0f });
                        int unused;
                        values[BaseName(target, out unused)] = new Value
                        {
                            T = SourceVmtTransform.Build(new Vector2(c[0], c.Length > 1 ? c[1] : c[0]), new Vector2(s[0], s.Length > 1 ? s[1] : s[0]),
                                Scalar(proxy, "rotatevar", 0f), new Vector2(m[0], m.Length > 1 ? m[1] : m[0]))
                        };
                        break;
                    }
                }
                if (result != null) Set(target, result);
            }
        }

        /// <summary>Scrolls that need nothing but a constant speed: the shader does those exactly, at any length.</summary>
        private void FindSimpleScrolls()
        {
            HashSet<string> written = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (SourceVmtProxy proxy in source.Proxies)
            {
                int unused;
                string result = proxy.Get("resultvar");
                if (!string.IsNullOrWhiteSpace(result)) written.Add(BaseName(result, out unused));
            }
            Dictionary<string, SourceVmtProxy> last = new Dictionary<string, SourceVmtProxy>(StringComparer.OrdinalIgnoreCase);
            foreach (SourceVmtProxy proxy in source.Proxies)
                if (Same(proxy.Name.Trim(), "TextureScroll")) last[proxy.Get("texturescrollvar").Trim().Trim('"')] = proxy; // a later one replaces the matrix
            foreach (KeyValuePair<string, SourceVmtProxy> pair in last)
            {
                if (!IsTransformName(pair.Key) || written.Contains(pair.Key)) continue;
                bool constant = true;
                foreach (string key in new[] { "texturescrollrate", "texturescrollangle", "texturescale" })
                {
                    int unused;
                    string text = pair.Value.Get(key).Trim().Trim('"');
                    if (text.StartsWith("$") && written.Contains(BaseName(text, out unused))) constant = false;
                }
                if (!constant) continue;
                float rate = Scalar(pair.Value, "texturescrollrate", 1f), angle = Scalar(pair.Value, "texturescrollangle", 0f) * Mathf.Deg2Rad;
                handled.Add(pair.Value);
                scrolls.Add(new Scroll { Target = pair.Key.TrimStart('$').ToLowerInvariant(), Velocity = new Vector2(Mathf.Cos(angle) * rate, -Mathf.Sin(angle) * rate) });
            }
        }

        // ------------------------------------------------------------------ what the shader needs

        private SourceVmtTransform Transform(params string[] names)
        {
            foreach (string name in names)
            {
                Value value = values.ContainsKey(name) || !string.IsNullOrWhiteSpace(source.Get(name)) ? Get(name) : null;
                if (value != null && value.T.HasValue) return value.T.Value;
            }
            return SourceVmtTransform.Identity;
        }

        private float Single(string name, float fallback)
        {
            if (!values.ContainsKey(name) && string.IsNullOrWhiteSpace(source.Get(name))) return fallback;
            float[] v = Get(name).V;
            return v != null && v.Length > 0 ? v[0] : fallback;
        }

        private Vector4 Rgb(string name, bool gamma, float w)
        {
            float[] v = values.ContainsKey(name) || !string.IsNullOrWhiteSpace(source.Get(name)) ? Get(name).V : null;
            if (v == null || v.Length == 0) return new Vector4(1f, 1f, 1f, w);
            float r = v[0], g = v.Length > 2 ? v[1] : v[0], b = v.Length > 2 ? v[2] : v[0];
            return gamma ? new Vector4(SourceVmtImporter.LinearChannel(r), SourceVmtImporter.LinearChannel(g), SourceVmtImporter.LinearChannel(b), w) : new Vector4(r, g, b, w);
        }

        private static void Put(Vector4[] rows, int row, SourceVmtTransform transform)
        {
            Vector3 a, b;
            transform.ToUnity(out a, out b);
            // the texture repeats, so whole steps do not matter (and small numbers keep their precision)
            rows[row] = new Vector4(a.x, a.y, Mathf.Repeat(a.z, 1f), 0f);
            rows[row + 1] = new Vector4(b.x, b.y, Mathf.Repeat(b.z, 1f), 0f);
        }

        private Vector4[] State(float time)
        {
            Run(time);
            Vector4[] rows = new Vector4[RowCount];
            float detail = Single("$detailscale", 4f);
            Put(rows, BaseRow, Transform("$basetexturetransform"));
            Put(rows, BumpRow, Transform("$bumptransform", "$bumpmaptransform"));
            Put(rows, DetailRow, Transform("$detailtexturetransform", "$detailtransform").Tiled(detail, detail));
            Put(rows, SecondRow, Transform("$texture2transform", "$basetexture2transform"));
            rows[ColorRow] = Rgb("$color", true, Mathf.Clamp01(Single("$alpha", 1f)));
            rows[Color2Row] = Rgb("$color2", true, Single("$detailblendfactor", 1f));
            rows[IllumRow] = Rgb("$selfillumtint", false, 1f);
            rows[EnvRow] = Rgb("$envmaptint", !linearEnvTint, Single("$phongboost", 1f));
            rows[EmissiveRow] = Rgb("$emissiveblendtint", false, Mathf.Clamp01(Single("$emissiveblendstrength", 1f)));
            rows[FrameRow] = new Vector4(Single("$frame", 0f), Single("$bumpframe", 0f), Single("$detailframe", 0f), 0f);
            rows[RefractRow] = Rgb("$refracttint", true, Single("$refractamount", 0f));
            return rows;
        }

        private static float Difference(Vector4[] a, Vector4[] b, int row)
        {
            Vector4 d = a[row] - b[row];
            if (row < ColorRow) d.z -= Mathf.Round(d.z); // texture offsets wrap around
            return Mathf.Max(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)), Mathf.Max(Mathf.Abs(d.z), Mathf.Abs(d.w)));
        }

        private bool Uses(params string[] names)
        {
            foreach (SourceVmtProxy proxy in source.Proxies)
                foreach (string name in names) if (Same(proxy.Name.Trim(), name)) return true;
            return false;
        }

        private void Bake()
        {
            if (!Uses("Sine", "LinearRamp", "CurrentTime", "TextureScroll", "UniformNoise", "GaussianNoise")) return;
            // Which settings change at all? Uneven steps, so nothing that repeats can hide between them.
            Vector4[] first = State(0f);
            bool any = false;
            float lowestAlpha = first[ColorRow].w;
            for (int i = 1; i <= 160; i++)
            {
                Vector4[] now = State(i * 0.0379f + i * i * 0.00071f);
                lowestAlpha = Mathf.Min(lowestAlpha, now[ColorRow].w);
                for (int row = 0; row < RowCount; row++) if (Difference(first, now, row) > 0.0005f) { moves[row] = true; any = true; }
            }
            if (!any) return;
            for (int row = 0; row < ColorRow; row += 2) moves[row] = moves[row + 1] = moves[row] || moves[row + 1];
            FadesOut = lowestAlpha < 0.999f;

            bool noise = Uses("UniformNoise", "GaussianNoise");
            period = noise ? 17f : FindLoop();
            int width = Mathf.Clamp(Mathf.RoundToInt(period * (noise ? 30f : 60f)), 32, 2048);
            random = new System.Random(7);
            table = new Vector4[width][];
            for (int i = 0; i < width; i++) table[i] = State(period * i / width);
        }

        /// <summary>The time after which everything is back where it started (or the closest there is within 40 seconds).</summary>
        private float FindLoop()
        {
            const float step = 1f / 120f;
            int count = Mathf.RoundToInt(LongestLoop / step);
            const int probes = 48;
            Vector4[][] states = new Vector4[count + probes * 5 + 1][];
            for (int i = 0; i < states.Length; i++) states[i] = State(i * step);
            float best = float.MaxValue;
            int bestIndex = count;
            for (int k = 6; k <= count; k++)
            {
                float worst = 0f;
                for (int p = 0; p < probes && worst < best; p++)
                    for (int row = 0; row < RowCount; row++)
                        if (moves[row]) worst = Mathf.Max(worst, Difference(states[p * 5], states[p * 5 + k], row));
                if (worst < best - 0.002f) { best = worst; bestIndex = k; }
                if (best < 0.004f) break;
            }
            return bestIndex * step;
        }

        /// <summary>Starting values go back into the VMT, so every other part of the importer sees them.</summary>
        private void WriteBack()
        {
            foreach (KeyValuePair<string, Value> pair in values)
            {
                if (pair.Value.T.HasValue) { source.Transforms[pair.Key] = pair.Value.T.Value; continue; }
                float[] v = pair.Value.V;
                if (v == null || v.Length == 0) continue;
                string[] parts = new string[v.Length];
                for (int i = 0; i < v.Length; i++) parts[i] = v[i].ToString("0.######", CultureInfo.InvariantCulture);
                source.Set(pair.Key, parts.Length == 1 ? parts[0] : "[" + string.Join(" ", parts) + "]");
            }
        }

        // ------------------------------------------------------------------ into the material

        private static readonly Dictionary<string, string> ScrollProperties = new Dictionary<string, string>
        {
            { "basetexturetransform", "_BaseScrollVector" }, { "detailtexturetransform", "_DetailScrollVector" }, { "detailtransform", "_DetailScrollVector" },
            { "bumptransform", "_BumpScrollVector" }, { "bumpmaptransform", "_BumpScrollVector" }, { "bumptransform2", "_DetailNormalScrollVector" },
            { "bumpmaptransform2", "_DetailNormalScrollVector" }, { "refracttinttexturetransform", "_RefractTintScrollVector" }, { "refracttinttransform", "_RefractTintScrollVector" },
            { "emissiveblendtexturetransform", "_EmissiveBlendTextureScrollVector" }, { "texture2transform", "_Texture2ScrollVector" }, { "basetexture2transform", "_Texture2ScrollVector" }
        };

        internal void Apply(AssetImportContext context, Material material)
        {
            foreach (Scroll scroll in scrolls)
            {
                string property;
                if (ScrollProperties.TryGetValue(scroll.Target, out property) && material.HasProperty(property))
                    material.SetVector(property, new Vector4(scroll.Velocity.x, scroll.Velocity.y, 0f, 0f));
            }
            if (table == null || !material.HasProperty("_ProxyTex")) return;

            int width = table.Length;
            float[] frames = { Frames(material, "_BaseAnimation"), Frames(material, "_BumpAnimation"), Frames(material, "_DetailAnimation") };
            Color[] pixels = new Color[width * RowCount];
            for (int x = 0; x < width; x++)
                for (int row = 0; row < RowCount; row++)
                {
                    Vector4 v = table[x][row];
                    if (row == FrameRow) for (int i = 0; i < 3; i++) v[i] = Mathf.Repeat(Mathf.Floor(v[i]), frames[i]);
                    pixels[row * width + x] = new Color(v.x, v.y, v.z, v.w);
                }
            Texture2D texture = new Texture2D(width, RowCount, TextureFormat.RGBAFloat, false, true)
            {
                name = "VMT Animation", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideInHierarchy
            };
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            context.AddObjectToAsset("vmt_animation", texture);
            material.SetTexture("_ProxyTex", texture);
            material.SetFloat("_ProxyOn", 1f);
            material.SetFloat("_ProxyPeriod", period);
            material.SetFloat("_ProxySpeed", 1f);
            material.SetVector("_ProxyUseA", new Vector4(Bit(BaseRow), Bit(BumpRow), Bit(DetailRow), Bit(SecondRow)));
            // UnlitGeneric keeps $color x $color2 in one setting: when one of them moves, both come from the table.
            bool one = !material.HasProperty("_Color2") && (moves[ColorRow] || moves[Color2Row]);
            material.SetVector("_ProxyUseB", new Vector4(one ? 1f : Bit(ColorRow), one ? 1f : Bit(Color2Row), Bit(IllumRow), Bit(EnvRow)));
            material.SetVector("_ProxyUseC", new Vector4(Bit(EmissiveRow), Bit(FrameRow), Bit(RefractRow), 0f));
            if (moves[FrameRow] && material.HasProperty("_FlipbookEnabled")) material.SetFloat("_FlipbookEnabled", 1f);
        }

        private float Bit(int row) { return moves[row] ? 1f : 0f; }

        private static float Frames(Material material, string property)
        {
            return material.HasProperty(property) ? Mathf.Max(1f, material.GetVector(property).x) : 1f;
        }
    }
}
