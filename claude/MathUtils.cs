using System;
using OpenTK.Mathematics;

namespace EarthBound.World
{
    public static class MathUtils
    {
        public static float Min(float a, float b) => a < b ? a : b;
        public static float Max(float a, float b) => a > b ? a : b;
        public static float Min(float a, float b, float c, float d) => Min(Min(a, b), Min(c, d));
        public static float Max(float a, float b, float c, float d) => Max(Max(a, b), Max(c, d));

        public static float Abs(float f) => Math.Abs(f);
        public static float Sin(float f) => (float)Math.Sin(f);
        public static int Floor(float f) => (int)Math.Floor(f);
        public static int Ceiling(float f) => (int)Math.Ceiling(f);

        public static float Clamp(float v, float min, float max) => v < min ? min : (v > max ? max : v);
        public static int Clamp(int v, int min, int max) => v < min ? min : (v > max ? max : v);

        public static float Saturate(float v) => Clamp(v, 0f, 1f);

        public static float Lerp(float v1, float v2, float f) => v1 + (v2 - v1) * f;

        public static float SmoothStep(float v1, float v2, float f)
        {
            f = Saturate(f);
            f = f * f * (3f - 2f * f);
            return v1 + (v2 - v1) * f;
        }

        public static float PowSign(float x, float y)
        {
            return Math.Sign(x) * (float)Math.Pow(Math.Abs(x), y);
        }

        public static float Squish(float v, float zero, float one)
        {
            return Saturate((v - zero) / (one - zero));
        }
    }
}