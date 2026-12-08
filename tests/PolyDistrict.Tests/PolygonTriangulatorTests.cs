using System;
using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class PolygonTriangulatorTests
    {
        [Fact]
        public void ConvexSquare_ProducesTwoTriangles_WithExactArea()
        {
            var square = new Polygon2D(new[]
            {
                new Vec2(0f, 0f),
                new Vec2(100f, 0f),
                new Vec2(100f, 100f),
                new Vec2(0f, 100f)
            });

            Triangle2D[] tris = PolygonTriangulator.Triangulate(square);
            Assert.Equal(2, tris.Length);

            float totalArea = 0f;
            foreach (Triangle2D tri in tris)
            {
                Assert.True(tri.SignedArea > 0f);
                totalArea += tri.SignedArea;
                Vec2 c = tri.Centroid;
                Assert.True(square.Contains(c.X, c.Z));
            }
            Assert.Equal(square.Area, totalArea, 2);
        }

        [Fact]
        public void ConcaveLShape_ProducesNMinus2Triangles_InsidePolygon()
        {
            var lShape = new Polygon2D(new[]
            {
                new Vec2(0f, 0f),
                new Vec2(200f, 0f),
                new Vec2(200f, 50f),
                new Vec2(50f, 50f),
                new Vec2(50f, 200f),
                new Vec2(0f, 200f)
            });

            Triangle2D[] tris = PolygonTriangulator.Triangulate(lShape);
            Assert.Equal(lShape.Vertices.Length - 2, tris.Length);

            float totalArea = 0f;
            foreach (Triangle2D tri in tris)
            {
                Assert.True(tri.SignedArea > 0f);
                totalArea += tri.SignedArea;
                Vec2 c = tri.Centroid;
                Assert.True(lShape.Contains(c.X, c.Z), $"Triangle centroid {c} fell outside L-shape");
            }
            Assert.Equal(lShape.Area, totalArea, 1);
        }

        [Fact]
        public void ConcaveUShape_AndStarPolygon_ConserveExactArea()
        {
            var uShape = new Polygon2D(new[]
            {
                new Vec2(0f, 0f),
                new Vec2(300f, 0f),
                new Vec2(300f, 200f),
                new Vec2(240f, 200f),
                new Vec2(240f, 60f),
                new Vec2(60f, 60f),
                new Vec2(60f, 200f),
                new Vec2(0f, 200f)
            });

            Triangle2D[] uTris = PolygonTriangulator.Triangulate(uShape);
            Assert.Equal(uShape.Vertices.Length - 2, uTris.Length);

            float uArea = 0f;
            foreach (Triangle2D tri in uTris)
            {
                Assert.True(tri.SignedArea > 0f);
                uArea += tri.SignedArea;
                Vec2 c = tri.Centroid;
                Assert.True(uShape.Contains(c.X, c.Z));
            }
            Assert.Equal(uShape.Area, uArea, 1);

            // 10-vertex 5-pointed star polygon
            var starVerts = new Vec2[10];
            for (int i = 0; i < 10; i++)
            {
                double angle = i * Math.PI / 5.0;
                float r = (i % 2 == 0) ? 120f : 48f;
                starVerts[i] = new Vec2((float)(r * Math.Cos(angle)), (float)(r * Math.Sin(angle)));
            }
            var star = new Polygon2D(starVerts);
            Triangle2D[] starTris = PolygonTriangulator.Triangulate(star);
            Assert.Equal(8, starTris.Length);

            float starArea = 0f;
            foreach (Triangle2D tri in starTris)
            {
                Assert.True(tri.SignedArea > 0f);
                starArea += tri.SignedArea;
                Vec2 c = tri.Centroid;
                Assert.True(star.Contains(c.X, c.Z));
            }
            Assert.Equal(star.Area, starArea, 1);
        }
    }
}
