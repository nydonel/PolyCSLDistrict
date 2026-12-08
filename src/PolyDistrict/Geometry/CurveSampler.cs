using System;
using System.Collections.Generic;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Adaptive Quadratic Bezier curve sampler and self-intersection validator for curved polygon edges.
    /// </summary>
    public static class CurveSampler
    {
        public static Vec2 EvaluateQuadratic(Vec2 p0, Vec2 p1, Vec2 p2, float t)
        {
            float u = 1f - t;
            float b0 = u * u;
            float b1 = 2f * u * t;
            float b2 = t * t;
            return new Vec2(
                b0 * p0.X + b1 * p1.X + b2 * p2.X,
                b0 * p0.Z + b1 * p1.Z + b2 * p2.Z);
        }

        public static Vec2[] SampleQuadraticBezier(
            Vec2 p0,
            Vec2 p1,
            Vec2 p2,
            int minSegments = 4,
            int maxSegments = 16,
            float minStepMeters = 2.0f)
        {
            if (minSegments < 2) minSegments = 2;
            if (maxSegments < minSegments) maxSegments = minSegments;
            if (minStepMeters < 0.25f) minStepMeters = 0.25f;

            float chordLen = Vec2.Distance(p0, p2);
            float ctrlLen = Vec2.Distance(p0, p1) + Vec2.Distance(p1, p2);
            if (ctrlLen < 0.1f && chordLen < 0.1f)
            {
                return new[] { p2 };
            }

            // Detect nearly straight colinear curve and keep just the endpoint
            Vec2 chord = p2 - p0;
            Vec2 d1 = p1 - p0;
            float cross = Math.Abs(Vec2.Cross(chord, d1));
            if (chordLen >= 1f && cross <= chordLen * 0.25f)
            {
                return new[] { p2 };
            }

            int segments = (int)Math.Ceiling(ctrlLen / 16f);
            if (segments < minSegments) segments = minSegments;
            if (segments > maxSegments) segments = maxSegments;

            float minStepSq = minStepMeters * minStepMeters;
            var points = new List<Vec2>(segments);
            Vec2 prev = p0;

            for (int i = 1; i <= segments; i++)
            {
                float t = i / (float)segments;
                Vec2 pt = i == segments ? p2 : EvaluateQuadratic(p0, p1, p2, t);
                if (i < segments)
                {
                    if (Vec2.DistanceSquared(prev, pt) < minStepSq)
                    {
                        continue;
                    }
                    points.Add(pt);
                    prev = pt;
                }
                else
                {
                    if (points.Count > 0 && Vec2.DistanceSquared(points[points.Count - 1], p2) < 0.25f)
                    {
                        points[points.Count - 1] = p2;
                    }
                    else if (Vec2.DistanceSquared(p0, p2) >= 0.01f || points.Count == 0)
                    {
                        points.Add(p2);
                    }
                }
            }

            if (points.Count == 0)
            {
                points.Add(p2);
            }

            return points.ToArray();
        }

        public static bool WouldCurveSelfIntersect(IList<Vec2> existingDraft, Vec2[] curvePoints, bool closingToFirst)
        {
            if (existingDraft == null || existingDraft.Count == 0 || curvePoints == null || curvePoints.Length == 0)
            {
                return false;
            }

            int appendCount = closingToFirst ? curvePoints.Length - 1 : curvePoints.Length;
            if (closingToFirst)
            {
                if (appendCount < 0) appendCount = 0;
                int total = existingDraft.Count + appendCount;
                if (total < 3) return true;

                var closedVerts = new Vec2[total];
                for (int i = 0; i < existingDraft.Count; i++) closedVerts[i] = existingDraft[i];
                for (int i = 0; i < appendCount; i++) closedVerts[existingDraft.Count + i] = curvePoints[i];
                return !Polygon2D.IsSimple(closedVerts);
            }

            var probe = new List<Vec2>(existingDraft.Count + curvePoints.Length);
            for (int i = 0; i < existingDraft.Count; i++) probe.Add(existingDraft[i]);

            for (int i = 0; i < curvePoints.Length; i++)
            {
                Vec2 candidate = curvePoints[i];
                if (PolygonOperations.WouldDraftSelfIntersect(probe, candidate))
                {
                    return true;
                }
                probe.Add(candidate);
            }

            return false;
        }
    }
}
