using System.Collections.Generic;
using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class PolygonOperationsTests
    {
        [Fact]
        public void InsertMoveDeleteVertex_WorksOnValidEdits_AndRejectsSelfIntersection()
        {
            var square = new Polygon2D(new[]
            {
                new Vec2(0f, 0f),
                new Vec2(100f, 0f),
                new Vec2(100f, 100f),
                new Vec2(0f, 100f)
            });

            // Insert vertex on edge 0
            Assert.True(PolygonOperations.TryInsertVertex(square, 0, new Vec2(50f, -20f), out Polygon2D pentagon));
            Assert.Equal(5, pentagon.Vertices.Length);
            Assert.True(pentagon.Contains(50f, -10f));

            // Move that vertex outward
            int idx = PolygonOperations.FindNearestVertex(pentagon, new Vec2(50f, -20f), 1f, out _);
            Assert.True(idx >= 0);
            Assert.True(PolygonOperations.TryMoveVertex(pentagon, idx, new Vec2(50f, -40f), out Polygon2D stretched));
            Assert.True(stretched.Contains(50f, -30f));

            // Moving vertex across opposite edge causes self-intersection -> rejected
            Assert.False(PolygonOperations.TryMoveVertex(stretched, idx, new Vec2(50f, 150f), out _));

            // Delete back down to 4 vertices
            Assert.True(PolygonOperations.TryDeleteVertex(stretched, idx, out Polygon2D backToFour));
            Assert.Equal(4, backToFour.Vertices.Length);
        }

        [Fact]
        public void WouldDraftSelfIntersect_DetectsCrossingSegment()
        {
            var draft = new List<Vec2>
            {
                new Vec2(0f, 0f),
                new Vec2(100f, 0f),
                new Vec2(100f, 100f)
            };

            Assert.False(PolygonOperations.WouldDraftSelfIntersect(draft, new Vec2(0f, 100f)));
            Assert.True(PolygonOperations.WouldDraftSelfIntersect(draft, new Vec2(50f, -50f)));
        }
    }
}
