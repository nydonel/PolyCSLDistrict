using System;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Engine-independent 2D point/vector on the horizontal map plane (X, Z).
    /// </summary>
    public struct Vec2 : IEquatable<Vec2>
    {
        public readonly float X;
        public readonly float Z;

        public Vec2(float x, float z)
        {
            X = x;
            Z = z;
        }

        public float LengthSquared => X * X + Z * Z;
        public float Length => (float)Math.Sqrt(X * X + Z * Z);

        public static Vec2 operator +(Vec2 a, Vec2 b) => new Vec2(a.X + b.X, a.Z + b.Z);
        public static Vec2 operator -(Vec2 a, Vec2 b) => new Vec2(a.X - b.X, a.Z - b.Z);
        public static Vec2 operator *(Vec2 a, float s) => new Vec2(a.X * s, a.Z * s);
        public static Vec2 operator *(float s, Vec2 a) => new Vec2(a.X * s, a.Z * s);
        public static Vec2 operator /(Vec2 a, float s) => new Vec2(a.X / s, a.Z / s);

        public static float Dot(Vec2 a, Vec2 b) => a.X * b.X + a.Z * b.Z;
        public static float Cross(Vec2 a, Vec2 b) => a.X * b.Z - a.Z * b.X;

        public static float DistanceSquared(Vec2 a, Vec2 b)
        {
            float dx = a.X - b.X;
            float dz = a.Z - b.Z;
            return dx * dx + dz * dz;
        }

        public static float Distance(Vec2 a, Vec2 b) => (float)Math.Sqrt(DistanceSquared(a, b));

        public static Vec2 ProjectPointOnSegment(Vec2 p, Vec2 a, Vec2 b, out float t)
        {
            float dx = b.X - a.X;
            float dz = b.Z - a.Z;
            float lenSq = dx * dx + dz * dz;
            if (lenSq <= 1e-8f)
            {
                t = 0f;
                return a;
            }

            t = ((p.X - a.X) * dx + (p.Z - a.Z) * dz) / lenSq;
            if (t < 0f) t = 0f;
            else if (t > 1f) t = 1f;

            return new Vec2(a.X + t * dx, a.Z + t * dz);
        }

        public static float DistanceToSegmentSquared(Vec2 p, Vec2 a, Vec2 b)
        {
            Vec2 proj = ProjectPointOnSegment(p, a, b, out _);
            return DistanceSquared(p, proj);
        }

        public bool Equals(Vec2 other) => X == other.X && Z == other.Z;
        public override bool Equals(object obj) => obj is Vec2 other && Equals(other);
        public override int GetHashCode() => (X.GetHashCode() * 397) ^ Z.GetHashCode();
        public override string ToString() => "(" + X.ToString("F2") + ", " + Z.ToString("F2") + ")";
    }
}
