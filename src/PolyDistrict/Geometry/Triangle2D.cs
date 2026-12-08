namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Immutable 2D triangle on the horizontal map plane (X, Z).
    /// </summary>
    public struct Triangle2D
    {
        public readonly Vec2 A;
        public readonly Vec2 B;
        public readonly Vec2 C;

        public Triangle2D(Vec2 a, Vec2 b, Vec2 c)
        {
            A = a;
            B = b;
            C = c;
        }

        public float SignedArea => 0.5f * ((B.X - A.X) * (C.Z - A.Z) - (B.Z - A.Z) * (C.X - A.X));

        public Vec2 Centroid => new Vec2((A.X + B.X + C.X) / 3f, (A.Z + B.Z + C.Z) / 3f);
    }
}
