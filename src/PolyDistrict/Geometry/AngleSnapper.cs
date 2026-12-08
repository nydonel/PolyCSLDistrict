using System;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Snaps a dragged or drawn segment to 5-degree intervals and exact 90-degree increments
    /// (both relative to a reference edge and along world cardinal axes).
    /// </summary>
    public static class AngleSnapper
    {
        public const float StepDegrees = 5f;
        private const float RightAngleMagnetDegrees = 2.6f;

        /// <summary>
        /// Snaps rawPos around anchor to 5-degree increments (and exact 90-degree turns relative to
        /// referenceDirection if provided, as well as world 0/90/180/270-degree axes).
        /// </summary>
        public static Vec2 SnapAngle(
            Vec2 anchor,
            Vec2 rawPos,
            bool hasReferenceDirection,
            Vec2 referenceDirection,
            out float snappedAngleDegrees,
            out bool isRightAngle)
        {
            Vec2 delta = rawPos - anchor;
            float dist = delta.Length;
            if (dist < 1e-4f)
            {
                snappedAngleDegrees = 0f;
                isRightAngle = false;
                return rawPos;
            }

            double rawRad = Math.Atan2(delta.Z, delta.X);
            double rawDeg = NormalizeDegrees(rawRad * (180.0 / Math.PI));

            double targetDeg;
            isRightAngle = false;

            if (hasReferenceDirection && referenceDirection.LengthSquared > 1e-6f)
            {
                double refDeg = NormalizeDegrees(Math.Atan2(referenceDirection.Z, referenceDirection.X) * (180.0 / Math.PI));
                double relDeg = NormalizeDegrees(rawDeg - refDeg);

                // Check magnetic snap to exact relative 90-degree multiples (0, 90, 180, 270)
                double nearestRel90 = Math.Round(relDeg / 90.0) * 90.0;
                if (Math.Abs(AngularDifference(relDeg, nearestRel90)) <= RightAngleMagnetDegrees)
                {
                    targetDeg = NormalizeDegrees(refDeg + nearestRel90);
                    double normalizedRel90 = NormalizeDegrees(nearestRel90);
                    snappedAngleDegrees = (float)normalizedRel90;
                    isRightAngle = Math.Abs(normalizedRel90 - 90.0) < 0.01 || Math.Abs(normalizedRel90 - 270.0) < 0.01;
                }
                else
                {
                    // Check magnetic snap to exact world 90-degree cardinal axes
                    double nearestWorld90 = Math.Round(rawDeg / 90.0) * 90.0;
                    if (Math.Abs(AngularDifference(rawDeg, nearestWorld90)) <= RightAngleMagnetDegrees)
                    {
                        targetDeg = NormalizeDegrees(nearestWorld90);
                        snappedAngleDegrees = (float)targetDeg;
                        isRightAngle = true;
                    }
                    else
                    {
                        // Snap to 5-degree increments relative to the previous edge
                        double snappedRel = Math.Round(relDeg / StepDegrees) * StepDegrees;
                        targetDeg = NormalizeDegrees(refDeg + snappedRel);
                        snappedAngleDegrees = (float)NormalizeDegrees(snappedRel);
                    }
                }
            }
            else
            {
                // No reference edge: snap to world 5-degree increments (includes 0, 90, 180, 270)
                double snappedWorld = NormalizeDegrees(Math.Round(rawDeg / StepDegrees) * StepDegrees);
                targetDeg = snappedWorld;
                snappedAngleDegrees = (float)snappedWorld;
                isRightAngle = Math.Abs(snappedWorld % 90.0) < 0.01;
            }

            double finalRad = targetDeg * (Math.PI / 180.0);
            return new Vec2(
                anchor.X + (float)(Math.Cos(finalRad) * dist),
                anchor.Z + (float)(Math.Sin(finalRad) * dist));
        }

        private static double NormalizeDegrees(double deg)
        {
            double r = deg % 360.0;
            if (r < 0.0) r += 360.0;
            if (Math.Abs(r - 360.0) < 1e-5) r = 0.0;
            return r;
        }

        private static double AngularDifference(double a, double b)
        {
            double diff = (a - b + 180.0) % 360.0;
            if (diff < 0.0) diff += 360.0;
            return diff - 180.0;
        }
    }
}
