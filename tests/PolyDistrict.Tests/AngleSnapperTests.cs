using System;
using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class AngleSnapperTests
    {
        [Theory]
        [InlineData(2.1, 0.0, true)]
        [InlineData(7.2, 5.0, false)]
        [InlineData(13.8, 15.0, false)]
        [InlineData(44.2, 45.0, false)]
        [InlineData(88.6, 90.0, true)]
        [InlineData(181.2, 180.0, true)]
        [InlineData(271.5, 270.0, true)]
        public void WorldAngleSnap_QuantizesTo5DegreeIntervalsAnd90Degrees(double rawDeg, double expectedDeg, bool expectedRight)
        {
            Vec2 anchor = new Vec2(10f, 20f);
            float dist = 100f;
            double rad = rawDeg * Math.PI / 180.0;
            Vec2 rawPos = new Vec2(anchor.X + (float)(Math.Cos(rad) * dist), anchor.Z + (float)(Math.Sin(rad) * dist));

            Vec2 snapped = AngleSnapper.SnapAngle(anchor, rawPos, false, default(Vec2), out float deg, out bool isRight);

            Assert.Equal((float)expectedDeg, deg, 2);
            Assert.Equal(expectedRight, isRight);
            Assert.Equal(dist, Vec2.Distance(anchor, snapped), 2);
        }

        [Fact]
        public void RelativeToDiagonalEdge_SnapsCleanlyToExact90DegreeTurn_And5DegreeSteps()
        {
            // Previous edge at 23 degrees
            double refRad = 23.0 * Math.PI / 180.0;
            Vec2 refDir = new Vec2((float)Math.Cos(refRad), (float)Math.Sin(refRad));
            Vec2 anchor = new Vec2(50f, 50f);
            float dist = 80f;

            // Cursor near 23 + 90 = 113 degrees (e.g., 114.5 degrees) -> snaps to exact 90 deg turn
            double nearRightRad = 114.5 * Math.PI / 180.0;
            Vec2 nearRight = new Vec2(anchor.X + (float)(Math.Cos(nearRightRad) * dist), anchor.Z + (float)(Math.Sin(nearRightRad) * dist));

            Vec2 snapped90 = AngleSnapper.SnapAngle(anchor, nearRight, true, refDir, out float deg90, out bool isRight90);
            Assert.True(isRight90);
            Assert.Equal(90f, deg90, 2);
            // Dot product with refDir must be ~0 (perpendicular!)
            Vec2 snappedVec = snapped90 - anchor;
            Assert.True(Math.Abs(Vec2.Dot(snappedVec, refDir)) < 1e-2f);

            // Cursor near 23 + 36 = 59 degrees -> snaps to relative 35 degrees (world 58 degrees)
            double near35Rad = 59.0 * Math.PI / 180.0;
            Vec2 near35 = new Vec2(anchor.X + (float)(Math.Cos(near35Rad) * dist), anchor.Z + (float)(Math.Sin(near35Rad) * dist));

            AngleSnapper.SnapAngle(anchor, near35, true, refDir, out float deg35, out bool isRight35);
            Assert.False(isRight35);
            Assert.Equal(35f, deg35, 2);
        }
    }
}
