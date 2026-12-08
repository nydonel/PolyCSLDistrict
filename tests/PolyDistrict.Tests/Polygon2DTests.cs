using System;
using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class Polygon2DTests
    {
        [Fact]
        public void ConvexSquare_NormalizesToCCW_AndContainsPointsCorrectly()
        {
            // Clockwise input
            var cw = new[]
            {
                new Vec2(0f, 0f),
                new Vec2(0f, 100f),
                new Vec2(100f, 100f),
                new Vec2(100f, 0f)
            };

            Assert.True(Polygon2D.IsSimple(cw));
            var poly = new Polygon2D(cw);

            Assert.True(poly.SignedArea > 0f);
            Assert.Equal(10000f, poly.Area, 2);
            Assert.True(poly.Contains(50f, 50f));
            Assert.True(poly.Contains(1f, 99f));
            Assert.False(poly.Contains(-1f, 50f));
            Assert.False(poly.Contains(101f, 50f));
            Assert.False(poly.Contains(50f, -1f));
        }

        [Fact]
        public void ConcaveLShape_ContainsInsideArms_ExcludesNotch_AndPlacesLabelInside()
        {
            var lShape = new[]
            {
                new Vec2(0f, 0f),
                new Vec2(200f, 0f),
                new Vec2(200f, 50f),
                new Vec2(50f, 50f),
                new Vec2(50f, 200f),
                new Vec2(0f, 200f)
            };

            Assert.True(Polygon2D.IsSimple(lShape));
            var poly = new Polygon2D(lShape);

            Assert.True(poly.Contains(25f, 25f));
            Assert.True(poly.Contains(150f, 25f));
            Assert.True(poly.Contains(25f, 150f));
            Assert.False(poly.Contains(120f, 120f)); // inside concave cutout

            Vec2 anchor = Polygon2D.ComputeLabelAnchor(
                poly.MinX, poly.MinZ, poly.MaxX, poly.MaxZ,
                poly.Contains,
                poly.SignedDistance);

            Assert.True(poly.Contains(anchor.X, anchor.Z), $"Anchor {anchor} was outside L-shape");
            Assert.True(poly.DistanceToBoundary(anchor.X, anchor.Z) > 15f);
        }

        [Fact]
        public void ConcaveUShape_PlacesLabelInsidePolygon()
        {
            var uShape = new[]
            {
                new Vec2(0f, 0f),
                new Vec2(300f, 0f),
                new Vec2(300f, 200f),
                new Vec2(240f, 200f),
                new Vec2(240f, 60f),
                new Vec2(60f, 60f),
                new Vec2(60f, 200f),
                new Vec2(0f, 200f)
            };

            Assert.True(Polygon2D.IsSimple(uShape));
            var poly = new Polygon2D(uShape);

            // Bounding box center (150, 100) is OUTSIDE the U-shape!
            Assert.False(poly.Contains(150f, 100f));

            Vec2 anchor = Polygon2D.ComputeLabelAnchor(
                poly.MinX, poly.MinZ, poly.MaxX, poly.MaxZ,
                poly.Contains,
                poly.SignedDistance);

            Assert.True(poly.Contains(anchor.X, anchor.Z), $"Anchor {anchor} landed outside U-shape");
        }

        [Fact]
        public void SelfIntersectingBowtie_IsRejected()
        {
            var bowtie = new[]
            {
                new Vec2(0f, 0f),
                new Vec2(100f, 100f),
                new Vec2(100f, 0f),
                new Vec2(0f, 100f)
            };

            Assert.False(Polygon2D.IsSimple(bowtie));
        }

        [Fact]
        public void DegenerateOrFoldbackPolygon_IsRejected()
        {
            var tooFew = new[] { new Vec2(0f, 0f), new Vec2(10f, 0f) };
            Assert.False(Polygon2D.IsSimple(tooFew));

            var duplicateVert = new[]
            {
                new Vec2(0f, 0f),
                new Vec2(50f, 0f),
                new Vec2(50f, 0f),
                new Vec2(0f, 50f)
            };
            Assert.False(Polygon2D.IsSimple(duplicateVert));

            var foldback = new[]
            {
                new Vec2(0f, 0f),
                new Vec2(100f, 0f),
                new Vec2(50f, 0f),
                new Vec2(0f, 50f)
            };
            Assert.False(Polygon2D.IsSimple(foldback));
        }
    }
}
