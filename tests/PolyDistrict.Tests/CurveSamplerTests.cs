using System.Collections.Generic;
using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class CurveSamplerTests
    {
        [Fact]
        public void SampleQuadraticBezier_BentControlPoint_ProducesSmoothArcEndingAtP2()
        {
            var p0 = new Vec2(0f, 0f);
            var p1 = new Vec2(50f, 80f);
            var p2 = new Vec2(100f, 0f);

            Vec2[] pts = CurveSampler.SampleQuadraticBezier(p0, p1, p2);

            Assert.True(pts.Length >= 4);
            Assert.Equal(p2, pts[pts.Length - 1]);

            // Interior points curve upward (+Z > 0) and respect spacing
            bool hasPositiveZ = false;
            for (int i = 0; i < pts.Length - 1; i++)
            {
                if (pts[i].Z > 10f) hasPositiveZ = true;
            }
            Assert.True(hasPositiveZ);
        }

        [Fact]
        public void SampleQuadraticBezier_StraightCollinearControlPoint_CollapsesToEndpoint()
        {
            var p0 = new Vec2(0f, 0f);
            var p1 = new Vec2(50f, 0f);
            var p2 = new Vec2(100f, 0f);

            Vec2[] pts = CurveSampler.SampleQuadraticBezier(p0, p1, p2);

            Assert.Single(pts);
            Assert.Equal(p2, pts[0]);
        }

        [Fact]
        public void WouldCurveSelfIntersect_DetectsValidVsIntersectingCurvesAndClosingLoop()
        {
            // Open draft along bottom & right: (0,0) -> (100,0) -> (100,100)
            var draft = new List<Vec2>
            {
                new Vec2(0f, 0f),
                new Vec2(100f, 0f),
                new Vec2(100f, 100f)
            };

            // Valid closing arc back to (0,0) curving outward to (0,120)
            Vec2[] validClosing = CurveSampler.SampleQuadraticBezier(
                new Vec2(100f, 100f),
                new Vec2(20f, 130f),
                new Vec2(0f, 0f));
            Assert.False(CurveSampler.WouldCurveSelfIntersect(draft, validClosing, closingToFirst: true));

            // Invalid open curve crossing bottom edge (0,0)-(100,0)
            Vec2[] crossingArc = CurveSampler.SampleQuadraticBezier(
                new Vec2(100f, 100f),
                new Vec2(50f, -60f),
                new Vec2(20f, -80f));
            Assert.True(CurveSampler.WouldCurveSelfIntersect(draft, crossingArc, closingToFirst: false));
        }
    }
}
