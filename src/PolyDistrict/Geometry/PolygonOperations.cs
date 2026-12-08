using System;
using System.Collections.Generic;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Pure helper operations for interactive vertex/edge editing and draft validation.
    /// </summary>
    public static class PolygonOperations
    {
        public static int FindNearestVertex(Polygon2D polygon, Vec2 point, float maxRadius, out float distSq)
        {
            float bestSq = maxRadius * maxRadius;
            int bestIdx = -1;
            Vec2[] verts = polygon.Vertices;
            for (int i = 0; i < verts.Length; i++)
            {
                float d = Vec2.DistanceSquared(verts[i], point);
                if (d < bestSq)
                {
                    bestSq = d;
                    bestIdx = i;
                }
            }
            distSq = bestSq;
            return bestIdx;
        }

        /// <summary>
        /// Finds the nearest edge insertion point (after vertex index edgeStartIndex) within maxRadius.
        /// </summary>
        public static int FindNearestEdge(Polygon2D polygon, Vec2 point, float maxRadius, out Vec2 projectedPoint, out float distSq)
        {
            float bestSq = maxRadius * maxRadius;
            int bestEdge = -1;
            Vec2 bestProj = default(Vec2);

            Vec2[] verts = polygon.Vertices;
            int n = verts.Length;
            for (int i = 0; i < n; i++)
            {
                Vec2 a = verts[i];
                Vec2 b = verts[(i + 1) % n];
                Vec2 proj = Vec2.ProjectPointOnSegment(point, a, b, out _);
                float d = Vec2.DistanceSquared(point, proj);
                if (d < bestSq)
                {
                    bestSq = d;
                    bestEdge = i;
                    bestProj = proj;
                }
            }

            projectedPoint = bestProj;
            distSq = bestSq;
            return bestEdge;
        }

        public static bool TryMoveVertex(Polygon2D polygon, int vertexIndex, Vec2 newPos, out Polygon2D updated)
        {
            updated = null;
            if (vertexIndex < 0 || vertexIndex >= polygon.Vertices.Length) return false;

            Vec2[] verts = new Vec2[polygon.Vertices.Length];
            Array.Copy(polygon.Vertices, verts, verts.Length);
            verts[vertexIndex] = newPos;

            if (!Polygon2D.IsSimple(verts)) return false;
            updated = new Polygon2D(verts);
            return true;
        }

        public static bool TryInsertVertex(Polygon2D polygon, int afterEdgeIndex, Vec2 newPos, out Polygon2D updated)
        {
            updated = null;
            int n = polygon.Vertices.Length;
            if (afterEdgeIndex < 0 || afterEdgeIndex >= n) return false;

            Vec2[] verts = new Vec2[n + 1];
            for (int i = 0; i <= afterEdgeIndex; i++)
            {
                verts[i] = polygon.Vertices[i];
            }
            verts[afterEdgeIndex + 1] = newPos;
            for (int i = afterEdgeIndex + 1; i < n; i++)
            {
                verts[i + 1] = polygon.Vertices[i];
            }

            if (!Polygon2D.IsSimple(verts)) return false;
            updated = new Polygon2D(verts);
            return true;
        }

        public static bool TryDeleteVertex(Polygon2D polygon, int vertexIndex, out Polygon2D updated)
        {
            updated = null;
            int n = polygon.Vertices.Length;
            if (n <= 3 || vertexIndex < 0 || vertexIndex >= n) return false;

            Vec2[] verts = new Vec2[n - 1];
            int w = 0;
            for (int i = 0; i < n; i++)
            {
                if (i == vertexIndex) continue;
                verts[w++] = polygon.Vertices[i];
            }

            if (!Polygon2D.IsSimple(verts)) return false;
            updated = new Polygon2D(verts);
            return true;
        }

        /// <summary>
        /// Checks whether adding candidateVertex to an open draft polyline would self-intersect
        /// against any existing draft edge.
        /// </summary>
        public static bool WouldDraftSelfIntersect(IList<Vec2> draft, Vec2 candidateVertex)
        {
            int n = draft.Count;
            if (n < 2) return false;

            Vec2 last = draft[n - 1];
            if (Vec2.DistanceSquared(last, candidateVertex) < 1e-4f) return true;

            for (int i = 0; i < n - 2; i++)
            {
                if (Polygon2D.SegmentsIntersect(draft[i], draft[i + 1], last, candidateVertex))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
