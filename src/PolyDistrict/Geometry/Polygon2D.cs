using System;
using System.Collections.Generic;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Immutable, CCW-normalized simple 2D polygon on the X/Z terrain plane.
    /// </summary>
    public sealed class Polygon2D
    {
        private const float DuplicateEpsilonSq = 1e-4f;
        private const float MinAreaSqMeters = 0.25f;
        private const float OrientEpsilon = 1e-5f;

        public readonly Vec2[] Vertices;
        public readonly float MinX;
        public readonly float MinZ;
        public readonly float MaxX;
        public readonly float MaxZ;
        public readonly float SignedArea;
        public readonly float Area;

        public Polygon2D(Vec2[] vertices)
        {
            if (vertices == null) throw new ArgumentNullException(nameof(vertices));
            if (vertices.Length < 3) throw new ArgumentException("Polygon requires at least 3 vertices.", nameof(vertices));

            float signedArea = ComputeSignedArea(vertices);
            Vec2[] copy = new Vec2[vertices.Length];
            if (signedArea < 0f)
            {
                for (int i = 0; i < vertices.Length; i++)
                {
                    copy[i] = vertices[vertices.Length - 1 - i];
                }
                signedArea = -signedArea;
            }
            else
            {
                Array.Copy(vertices, copy, vertices.Length);
            }

            Vertices = copy;
            SignedArea = signedArea;
            Area = Math.Abs(signedArea);

            float minX = copy[0].X;
            float minZ = copy[0].Z;
            float maxX = copy[0].X;
            float maxZ = copy[0].Z;
            for (int i = 1; i < copy.Length; i++)
            {
                Vec2 v = copy[i];
                if (v.X < minX) minX = v.X;
                if (v.Z < minZ) minZ = v.Z;
                if (v.X > maxX) maxX = v.X;
                if (v.Z > maxZ) maxZ = v.Z;
            }

            MinX = minX;
            MinZ = minZ;
            MaxX = maxX;
            MaxZ = maxZ;
        }

        public static float ComputeSignedArea(Vec2[] vertices)
        {
            if (vertices == null || vertices.Length < 3) return 0f;
            double sum = 0.0;
            for (int i = 0, j = vertices.Length - 1; i < vertices.Length; j = i++)
            {
                sum += (double)vertices[j].X * vertices[i].Z - (double)vertices[i].X * vertices[j].Z;
            }
            return (float)(sum * 0.5);
        }

        /// <summary>
        /// Validates that the polygon has at least 3 non-degenerate vertices, non-trivial area,
        /// and no self-intersecting or overlapping edges.
        /// </summary>
        public static bool IsSimple(Vec2[] vertices)
        {
            if (vertices == null || vertices.Length < 3) return false;

            int n = vertices.Length;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = vertices[i];
                Vec2 b = vertices[(i + 1) % n];
                if (Vec2.DistanceSquared(a, b) < DuplicateEpsilonSq)
                {
                    return false;
                }
            }

            if (Math.Abs(ComputeSignedArea(vertices)) < MinAreaSqMeters)
            {
                return false;
            }

            for (int i = 0; i < n; i++)
            {
                Vec2 a1 = vertices[i];
                Vec2 a2 = vertices[(i + 1) % n];

                for (int j = i + 1; j < n; j++)
                {
                    Vec2 b1 = vertices[j];
                    Vec2 b2 = vertices[(j + 1) % n];

                    bool adjacent = (j == i + 1) || (i == 0 && j == n - 1);
                    if (adjacent)
                    {
                        // Check 180-degree colinear foldback where adjacent segments overlap
                        Vec2 shared = (j == i + 1) ? a2 : a1;
                        Vec2 otherA = (j == i + 1) ? a1 : a2;
                        Vec2 otherB = (j == i + 1) ? b2 : b1;
                        Vec2 d1 = otherA - shared;
                        Vec2 d2 = otherB - shared;
                        float cross = Vec2.Cross(d1, d2);
                        if (Math.Abs(cross) <= OrientEpsilon * (d1.Length + d2.Length) && Vec2.Dot(d1, d2) > 0f)
                        {
                            return false;
                        }
                        continue;
                    }

                    if (SegmentsIntersect(a1, a2, b1, b2))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        public static bool SegmentsIntersect(Vec2 a1, Vec2 a2, Vec2 b1, Vec2 b2)
        {
            // Fast AABB rejection
            if (Math.Max(a1.X, a2.X) < Math.Min(b1.X, b2.X) ||
                Math.Max(b1.X, b2.X) < Math.Min(a1.X, a2.X) ||
                Math.Max(a1.Z, a2.Z) < Math.Min(b1.Z, b2.Z) ||
                Math.Max(b1.Z, b2.Z) < Math.Min(a1.Z, a2.Z))
            {
                return false;
            }

            float o1 = Orient(a1, a2, b1);
            float o2 = Orient(a1, a2, b2);
            float o3 = Orient(b1, b2, a1);
            float o4 = Orient(b1, b2, a2);

            int s1 = Sign(o1);
            int s2 = Sign(o2);
            int s3 = Sign(o3);
            int s4 = Sign(o4);

            if (s1 != s2 && s3 != s4) return true;
            if (s1 == 0 && OnSegment(a1, b1, a2)) return true;
            if (s2 == 0 && OnSegment(a1, b2, a2)) return true;
            if (s3 == 0 && OnSegment(b1, a1, b2)) return true;
            if (s4 == 0 && OnSegment(b1, a2, b2)) return true;

            return false;
        }

        private static float Orient(Vec2 a, Vec2 b, Vec2 c)
        {
            return (b.X - a.X) * (c.Z - a.Z) - (b.Z - a.Z) * (c.X - a.X);
        }

        private static int Sign(float v)
        {
            if (v > OrientEpsilon) return 1;
            if (v < -OrientEpsilon) return -1;
            return 0;
        }

        private static bool OnSegment(Vec2 p, Vec2 q, Vec2 r)
        {
            return q.X <= Math.Max(p.X, r.X) + OrientEpsilon &&
                   q.X >= Math.Min(p.X, r.X) - OrientEpsilon &&
                   q.Z <= Math.Max(p.Z, r.Z) + OrientEpsilon &&
                   q.Z >= Math.Min(p.Z, r.Z) - OrientEpsilon;
        }

        /// <summary>
        /// Zero-allocation ray-casting point-in-polygon check with AABB early out.
        /// </summary>
        public bool Contains(float x, float z)
        {
            if (x < MinX || x > MaxX || z < MinZ || z > MaxZ)
            {
                return false;
            }

            bool inside = false;
            Vec2[] verts = Vertices;
            int n = verts.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                Vec2 vi = verts[i];
                Vec2 vj = verts[j];
                if ((vi.Z > z) != (vj.Z > z))
                {
                    float intersectX = (vj.X - vi.X) * (z - vi.Z) / (vj.Z - vi.Z) + vi.X;
                    if (x < intersectX)
                    {
                        inside = !inside;
                    }
                }
            }
            return inside;
        }

        public float DistanceToBoundary(float x, float z)
        {
            Vec2 p = new Vec2(x, z);
            float minDistSq = float.MaxValue;
            Vec2[] verts = Vertices;
            int n = verts.Length;
            for (int i = 0, j = n - 1; i < n; j = i++)
            {
                float dSq = Vec2.DistanceToSegmentSquared(p, verts[j], verts[i]);
                if (dSq < minDistSq) minDistSq = dSq;
            }
            return (float)Math.Sqrt(minDistSq);
        }

        public float SignedDistance(float x, float z)
        {
            float d = DistanceToBoundary(x, z);
            return Contains(x, z) ? d : -d;
        }

        private struct AnchorCell
        {
            public float X;
            public float Z;
            public float HalfSize;
            public float Dist;
            public float MaxDist;
        }

        /// <summary>
        /// Computes an interior visual label center (pole of inaccessibility) over the given
        /// bounding box and arbitrary membership/distance delegates.
        /// </summary>
        public static Vec2 ComputeLabelAnchor(
            float minX,
            float minZ,
            float maxX,
            float maxZ,
            Func<float, float, bool> isInside,
            Func<float, float, float> signedDistance)
        {
            float width = maxX - minX;
            float height = maxZ - minZ;
            float cellSize = Math.Min(width, height);
            if (cellSize <= 0.01f)
            {
                return new Vec2((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f);
            }

            float initialCell = Math.Max(width, height) / 8f;
            float h = initialCell * 0.5f;
            const float sqrt2 = 1.41421356f;

            var candidates = new List<AnchorCell>(64);
            for (float x = minX + h; x < maxX + 1e-4f; x += initialCell)
            {
                for (float z = minZ + h; z < maxZ + 1e-4f; z += initialCell)
                {
                    float d = signedDistance(x, z);
                    candidates.Add(new AnchorCell
                    {
                        X = x,
                        Z = z,
                        HalfSize = h,
                        Dist = d,
                        MaxDist = d + h * sqrt2
                    });
                }
            }

            AnchorCell best = new AnchorCell
            {
                X = (minX + maxX) * 0.5f,
                Z = (minZ + maxZ) * 0.5f,
                HalfSize = 0f,
                Dist = signedDistance((minX + maxX) * 0.5f, (minZ + maxZ) * 0.5f)
            };

            for (int i = 0; i < candidates.Count; i++)
            {
                if (candidates[i].Dist > best.Dist && isInside(candidates[i].X, candidates[i].Z))
                {
                    best = candidates[i];
                }
            }

            float precision = Math.Max(0.5f, Math.Min(width, height) * 0.01f);
            int maxIterations = 256;
            while (candidates.Count > 0 && maxIterations-- > 0)
            {
                int bestIdx = 0;
                for (int i = 1; i < candidates.Count; i++)
                {
                    if (candidates[i].MaxDist > candidates[bestIdx].MaxDist)
                    {
                        bestIdx = i;
                    }
                }

                AnchorCell cell = candidates[bestIdx];
                candidates.RemoveAt(bestIdx);

                if (cell.MaxDist - best.Dist <= precision)
                {
                    break;
                }

                if (cell.HalfSize <= precision)
                {
                    continue;
                }

                float childHalf = cell.HalfSize * 0.5f;
                for (int dx = -1; dx <= 1; dx += 2)
                {
                    for (int dz = -1; dz <= 1; dz += 2)
                    {
                        float cx = cell.X + dx * childHalf;
                        float cz = cell.Z + dz * childHalf;
                        float d = signedDistance(cx, cz);
                        if (d > best.Dist && isInside(cx, cz))
                        {
                            best = new AnchorCell
                            {
                                X = cx,
                                Z = cz,
                                HalfSize = childHalf,
                                Dist = d,
                                MaxDist = d + childHalf * sqrt2
                            };
                        }

                        float maxD = d + childHalf * sqrt2;
                        if (maxD > best.Dist + precision)
                        {
                            candidates.Add(new AnchorCell
                            {
                                X = cx,
                                Z = cz,
                                HalfSize = childHalf,
                                Dist = d,
                                MaxDist = maxD
                            });
                        }
                    }
                }

                // Keep candidate list bounded
                if (candidates.Count > 128)
                {
                    candidates.Sort((a, b) => b.MaxDist.CompareTo(a.MaxDist));
                    candidates.RemoveRange(64, candidates.Count - 64);
                }
            }

            return new Vec2(best.X, best.Z);
        }
    }
}
