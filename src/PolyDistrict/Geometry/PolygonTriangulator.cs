using System;
using System.Collections.Generic;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Pure C# ear-clipping triangulator for arbitrary simple CCW polygons (convex or concave).
    /// </summary>
    public static class PolygonTriangulator
    {
        private const float ConvexEpsilon = 1e-6f;
        private const float InsideEpsilon = 1e-5f;

        public static Triangle2D[] Triangulate(Polygon2D polygon)
        {
            if (polygon == null) throw new ArgumentNullException(nameof(polygon));
            return Triangulate(polygon.Vertices);
        }

        public static Triangle2D[] Triangulate(Vec2[] ccwVertices)
        {
            if (ccwVertices == null || ccwVertices.Length < 3)
            {
                return new Triangle2D[0];
            }

            if (ccwVertices.Length == 3)
            {
                return new[] { new Triangle2D(ccwVertices[0], ccwVertices[1], ccwVertices[2]) };
            }

            var indices = new List<int>(ccwVertices.Length);
            for (int i = 0; i < ccwVertices.Length; i++)
            {
                indices.Add(i);
            }

            var triangles = new List<Triangle2D>(ccwVertices.Length - 2);
            int maxIterations = ccwVertices.Length * ccwVertices.Length + 16;
            int guard = 0;

            while (indices.Count > 3 && guard++ < maxIterations)
            {
                int count = indices.Count;
                bool clipped = false;

                for (int i = 0; i < count; i++)
                {
                    int prevIdx = indices[(i + count - 1) % count];
                    int currIdx = indices[i];
                    int nextIdx = indices[(i + 1) % count];

                    Vec2 a = ccwVertices[prevIdx];
                    Vec2 b = ccwVertices[currIdx];
                    Vec2 c = ccwVertices[nextIdx];

                    float cross = Vec2.Cross(b - a, c - b);
                    if (cross <= ConvexEpsilon)
                    {
                        continue;
                    }

                    bool containsOther = false;
                    for (int j = 0; j < count; j++)
                    {
                        int testIdx = indices[j];
                        if (testIdx == prevIdx || testIdx == currIdx || testIdx == nextIdx) continue;
                        if (PointInOrOnTriangle(ccwVertices[testIdx], a, b, c))
                        {
                            containsOther = true;
                            break;
                        }
                    }

                    if (containsOther) continue;

                    triangles.Add(new Triangle2D(a, b, c));
                    indices.RemoveAt(i);
                    clipped = true;
                    break;
                }

                if (!clipped)
                {
                    // Remove near-collinear vertex if present to unblock triangulation
                    bool removedCollinear = false;
                    for (int i = 0; i < count; i++)
                    {
                        Vec2 a = ccwVertices[indices[(i + count - 1) % count]];
                        Vec2 b = ccwVertices[indices[i]];
                        Vec2 c = ccwVertices[indices[(i + 1) % count]];
                        if (Math.Abs(Vec2.Cross(b - a, c - b)) <= ConvexEpsilon)
                        {
                            indices.RemoveAt(i);
                            removedCollinear = true;
                            break;
                        }
                    }

                    if (!removedCollinear)
                    {
                        break;
                    }
                }
            }

            if (indices.Count == 3)
            {
                Vec2 a = ccwVertices[indices[0]];
                Vec2 b = ccwVertices[indices[1]];
                Vec2 c = ccwVertices[indices[2]];
                if (Math.Abs(Vec2.Cross(b - a, c - b)) > ConvexEpsilon)
                {
                    triangles.Add(new Triangle2D(a, b, c));
                }
            }

            return triangles.ToArray();
        }

        private static bool PointInOrOnTriangle(Vec2 p, Vec2 a, Vec2 b, Vec2 c)
        {
            float c1 = Vec2.Cross(b - a, p - a);
            float c2 = Vec2.Cross(c - b, p - b);
            float c3 = Vec2.Cross(a - c, p - c);
            return c1 >= -InsideEpsilon && c2 >= -InsideEpsilon && c3 >= -InsideEpsilon;
        }
    }
}
