// SFM Studio - Copyright (c) 2026 SteelixxUNITY. All rights reserved.
// Licensed, not sold: use is subject to the SFM Studio Terms of Use (TERMS.md).
// Do not redistribute, resell, share keys, or crack / bypass the key check.

using UnityEngine;

namespace MdlUnityImporter
{
    /// <summary>Deterministic random stream (xorshift128+) so Timeline scrubbing reproduces the same particles.</summary>
    internal struct SourceRandom
    {
        private ulong s0;
        private ulong s1;

        public SourceRandom(uint seed)
        {
            ulong z = seed * 0x9E3779B97F4A7C15UL + 0x632BE59BD9B4E019UL;
            s0 = SplitMix(ref z);
            s1 = SplitMix(ref z);
            if (s0 == 0 && s1 == 0) s1 = 1;
        }

        private static ulong SplitMix(ref ulong x)
        {
            x += 0x9E3779B97F4A7C15UL;
            ulong z = x;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        public uint NextUInt()
        {
            ulong x = s0;
            ulong y = s1;
            s0 = y;
            x ^= x << 23;
            s1 = x ^ y ^ (x >> 17) ^ (y >> 26);
            return (uint)((s1 + y) >> 32);
        }

        /// <summary>Uniform float in [0, 1).</summary>
        public float Float01() { return (NextUInt() >> 8) * (1f / 16777216f); }

        public float Range(float min, float max) { return min + (max - min) * Float01(); }

        /// <summary>Source RandomFloatExp: min + (max - min) * pow(random, exponent).</summary>
        public float RangeExp(float min, float max, float exponent)
        {
            float r = Float01();
            if (exponent != 1f) r = Mathf.Pow(r, exponent);
            return min + (max - min) * r;
        }

        /// <summary>Source RandomInt is inclusive on both ends.</summary>
        public int RangeInt(int min, int max)
        {
            if (max <= min) return min;
            return min + (int)(NextUInt() % (uint)(max - min + 1));
        }

        public Vector3 Vector(Vector3 min, Vector3 max)
        {
            return new Vector3(Range(min.x, max.x), Range(min.y, max.y), Range(min.z, max.z));
        }

        public Vector3 Vector(float min, float max)
        {
            return new Vector3(Range(min, max), Range(min, max), Range(min, max));
        }

        /// <summary>Source RandomVectorInUnitSphere (Graphics Gems III warp). Returns the sample radius.</summary>
        public float VectorInUnitSphere(out Vector3 v)
        {
            float u = Range(0.0001f, 1f);
            float w = Range(0.0001f, 1f);
            float r3 = Range(0.0001f, 1f);
            float phi = Mathf.Acos(1f - 2f * u);
            float theta = 2f * Mathf.PI * w;
            float radius = Mathf.Pow(r3, 1f / 3f);
            float sinPhi = Mathf.Sin(phi);
            v = new Vector3(radius * sinPhi * Mathf.Cos(theta), radius * sinPhi * Mathf.Sin(theta), radius * Mathf.Cos(phi));
            return radius;
        }
    }

    /// <summary>Math helpers matching Source's mathlib and particle helpers.</summary>
    internal static class SourceParticleMath
    {
        // Source particle attribute indices (particles.h).
        public const int AttrXyz = 0;
        public const int AttrLifeDuration = 1;
        public const int AttrPrevXyz = 2;
        public const int AttrRadius = 3;
        public const int AttrRotation = 4;
        public const int AttrRotationSpeed = 5;
        public const int AttrTint = 6;
        public const int AttrAlpha = 7;
        public const int AttrCreationTime = 8;
        public const int AttrSequence = 9;
        public const int AttrTrailLength = 10;
        public const int AttrParticleId = 11;
        public const int AttrYaw = 12;
        public const int AttrSequence1 = 13;
        public const int AttrHitboxIndex = 14;
        public const int AttrHitboxXyz = 15;
        public const int AttrAlpha2 = 16;
        public const int AttrScratchVec = 17;
        public const int AttrScratchFloat = 18;
        public const int AttrUnused = 19;
        public const int AttrPitch = 20;
        public const int AttrNormal = 21;
        public const int AttrGlowRgb = 22;
        public const int AttrGlowAlpha = 23;
        public const int AttrCount = 24;

        public static uint Mask(int attribute) { return attribute >= 0 && attribute < 32 ? 1u << attribute : 0u; }

        /// <summary>ATTRIBUTES_WHICH_ARE_ANGLES: values entered in degrees are converted to radians.</summary>
        public static bool IsAngleAttribute(int attribute)
        {
            return attribute == AttrRotation || attribute == AttrYaw || attribute == AttrRotationSpeed || attribute == AttrPitch;
        }

        /// <summary>ATTRIBUTES_WHICH_ARE_0_TO_1.</summary>
        public static bool IsUnitAttribute(int attribute)
        {
            return attribute == AttrAlpha || attribute == AttrAlpha2 || attribute == AttrGlowAlpha;
        }

        public static bool IsVectorAttribute(int attribute)
        {
            return attribute == AttrXyz || attribute == AttrPrevXyz || attribute == AttrTint ||
                   attribute == AttrHitboxXyz || attribute == AttrScratchVec || attribute == AttrNormal || attribute == AttrGlowRgb;
        }

        public static float RemapVal(float value, float a, float b, float c, float d)
        {
            if (a == b) return value >= b ? d : c;
            return c + (d - c) * (value - a) / (b - a);
        }

        public static float RemapValClamped(float value, float a, float b, float c, float d)
        {
            if (a == b) return value >= b ? d : c;
            float t = Mathf.Clamp01((value - a) / (b - a));
            return c + (d - c) * t;
        }

        /// <summary>Hermite 3t^2 - 2t^3 (Source SimpleSpline).</summary>
        public static float SimpleSpline(float value)
        {
            float sq = value * value;
            return 3f * sq - 2f * sq * value;
        }

        /// <summary>Source mathlib Bias: pow(x, log(bias) / log(0.5)).</summary>
        public static float Bias(float x, float amount)
        {
            if (amount <= 0f) return 0f;
            if (amount == 0.5f) return x;
            float exponent = Mathf.Log(amount) * -1.4427f;
            return Mathf.Pow(Mathf.Max(0f, x), exponent);
        }

        /// <summary>The SIMD bias used by C_OP_InterpolateRadius: x / ((1/bias - 2) * (1 - x) + 1).</summary>
        public static float BiasRational(float x, float amount)
        {
            if (amount <= 0f) return 0f;
            float k = 1f / amount - 2f;
            float denom = k * (1f - x) + 1f;
            return Mathf.Abs(denom) < 1e-6f ? x : x / denom;
        }

        /// <summary>Operator fade window (particles.cpp FadeInOut).</summary>
        public static float FadeInOut(float fadeInStart, float fadeInEnd, float fadeOutStart, float fadeOutEnd, float time)
        {
            if (fadeInStart > time) return 0f;
            if (fadeOutEnd > 0f && fadeOutEnd < time) return 0f;
            fadeInEnd = Mathf.Max(fadeInEnd, fadeInStart);
            fadeOutStart = Mathf.Max(fadeOutStart, fadeInEnd);
            fadeOutEnd = Mathf.Max(fadeOutEnd, fadeOutStart);
            float strength = 1f;
            if (fadeInEnd > time && fadeInEnd > fadeInStart)
                strength = Mathf.Min(strength, Mathf.InverseLerp(fadeInStart, fadeInEnd, time));
            if (time > fadeOutStart && fadeOutEnd > fadeOutStart)
                strength = Mathf.Min(strength, Mathf.InverseLerp(fadeOutEnd, fadeOutStart, time));
            return strength;
        }

        /// <summary>Stable per-particle random value keyed by particle id, an operator salt, and the system seed.</summary>
        public static float HashFloat01(uint seed, int particleId, int salt)
        {
            uint h = seed ^ 0x9E3779B9u;
            h ^= (uint)particleId * 0x85EBCA6Bu;
            h = (h << 13) | (h >> 19);
            h ^= (uint)salt * 0xC2B2AE35u;
            h ^= h >> 16;
            h *= 0x7FEB352Du;
            h ^= h >> 15;
            h *= 0x846CA68Bu;
            h ^= h >> 16;
            return (h >> 8) * (1f / 16777216f);
        }

        public static float HashRange(uint seed, int particleId, int salt, float min, float max)
        {
            return min + (max - min) * HashFloat01(seed, particleId, salt);
        }

        public static float HashRangeExp(uint seed, int particleId, int salt, float min, float max, float exponent)
        {
            float r = HashFloat01(seed, particleId, salt);
            if (exponent != 1f) r = Mathf.Pow(r, exponent);
            return min + (max - min) * r;
        }

        // ---------------------------------------------------------------------------------
        // Improved Perlin noise. Source's NoiseSIMD is a 3D gradient noise in roughly -1..1.
        // ---------------------------------------------------------------------------------
        private static readonly int[] Perm = BuildPermutation();

        private static int[] BuildPermutation()
        {
            int[] p =
            {
                151,160,137,91,90,15,131,13,201,95,96,53,194,233,7,225,140,36,103,30,69,142,8,99,37,240,21,10,23,
                190,6,148,247,120,234,75,0,26,197,62,94,252,219,203,117,35,11,32,57,177,33,88,237,149,56,87,174,20,125,136,171,168,68,175,
                74,165,71,134,139,48,27,166,77,146,158,231,83,111,229,122,60,211,133,230,220,105,92,41,55,46,245,40,244,102,143,54,65,25,63,161,
                1,216,80,73,209,76,132,187,208,89,18,169,200,196,135,130,116,188,159,86,164,100,109,198,173,186,3,64,52,217,226,250,124,123,
                5,202,38,147,118,126,255,82,85,212,207,206,59,227,47,16,58,17,182,189,28,42,223,183,170,213,119,248,152,2,44,154,163,70,221,
                153,101,155,167,43,172,9,129,22,39,253,19,98,108,110,79,113,224,232,178,185,112,104,218,246,97,228,251,34,242,193,238,210,144,12,
                191,179,162,241,81,51,145,235,249,14,239,107,49,192,214,31,181,199,106,157,184,84,204,176,115,121,50,45,127,4,150,254,138,236,205,
                93,222,114,67,29,24,72,243,141,128,195,78,66,215,61,156,180
            };
            int[] result = new int[512];
            for (int i = 0; i < 512; i++) result[i] = p[i & 255];
            return result;
        }

        private static float Fade(float t) { return t * t * t * (t * (t * 6f - 15f) + 10f); }

        private static float Grad(int hash, float x, float y, float z)
        {
            int h = hash & 15;
            float u = h < 8 ? x : y;
            float v = h < 4 ? y : (h == 12 || h == 14 ? x : z);
            return ((h & 1) == 0 ? u : -u) + ((h & 2) == 0 ? v : -v);
        }

        /// <summary>3D gradient noise in approximately -1..1.</summary>
        public static float Noise(float x, float y, float z)
        {
            float fx = Mathf.Floor(x);
            float fy = Mathf.Floor(y);
            float fz = Mathf.Floor(z);
            int X = (int)fx & 255;
            int Y = (int)fy & 255;
            int Z = (int)fz & 255;
            x -= fx;
            y -= fy;
            z -= fz;
            float u = Fade(x);
            float v = Fade(y);
            float w = Fade(z);
            int A = Perm[X] + Y, AA = Perm[A] + Z, AB = Perm[A + 1] + Z;
            int B = Perm[X + 1] + Y, BA = Perm[B] + Z, BB = Perm[B + 1] + Z;
            float result = Mathf.Lerp(
                Mathf.Lerp(Mathf.Lerp(Grad(Perm[AA], x, y, z), Grad(Perm[BA], x - 1, y, z), u),
                           Mathf.Lerp(Grad(Perm[AB], x, y - 1, z), Grad(Perm[BB], x - 1, y - 1, z), u), v),
                Mathf.Lerp(Mathf.Lerp(Grad(Perm[AA + 1], x, y, z - 1), Grad(Perm[BA + 1], x - 1, y, z - 1), u),
                           Mathf.Lerp(Grad(Perm[AB + 1], x, y - 1, z - 1), Grad(Perm[BB + 1], x - 1, y - 1, z - 1), u), v), w);
            return Mathf.Clamp(result, -1f, 1f);
        }

        public static float Noise(Vector3 p) { return Noise(p.x, p.y, p.z); }

        /// <summary>Maps raw -1..1 noise to 0..1 with Source's absolute-value options.</summary>
        public static float NoiseTo01(float noise, bool absolute, bool invertAbsolute)
        {
            if (absolute)
            {
                float a = Mathf.Abs(noise);
                return invertAbsolute ? 1f - a : a;
            }
            return noise * 0.5f + 0.5f;
        }

        // ---------------------------------------------------------------------------------
        // Coordinate conversion. Source is X forward, Y left, Z up (inches/units).
        // Unity is Z forward, X right, Y up (meters).
        // ---------------------------------------------------------------------------------
        public static Vector3 SourceToUnityDir(Vector3 s) { return new Vector3(-s.y, s.z, s.x); }
        public static Vector3 UnityToSourceDir(Vector3 u) { return new Vector3(u.z, -u.x, u.y); }
    }
}
