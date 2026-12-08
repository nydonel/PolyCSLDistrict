using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class PolygonMaskGeneratorTests
    {
        [Fact]
        public void SquarePolygon_MaskHasTransparentBorder_AndSolidInterior()
        {
            var square = new Polygon2D(new[]
            {
                new Vec2(0f, 0f),
                new Vec2(100f, 0f),
                new Vec2(100f, 100f),
                new Vec2(0f, 100f)
            });

            const int size = 128;
            byte[] mask = PolygonMaskGenerator.RasterizeAlphaMask(
                square, size, size, out float minX, out float minZ, out float maxX, out float maxZ);

            Assert.Equal(size * size, mask.Length);
            Assert.True(minX < 0f && maxX > 100f && minZ < 0f && maxZ > 100f);

            // Outer padding ring must be 100% transparent so Clamp never bleeds
            for (int i = 0; i < size; i++)
            {
                Assert.Equal(0, mask[i]); // bottom row y=0
                Assert.Equal(0, mask[(size - 1) * size + i]); // top row y=size-1
                Assert.Equal(0, mask[i * size]); // left col x=0
                Assert.Equal(0, mask[i * size + (size - 1)]); // right col x=size-1
            }

            // Center must be 100% solid (255)
            Assert.Equal(255, mask[(size / 2) * size + (size / 2)]);
        }

        [Fact]
        public void ConcaveLShape_MaskFillsArms_AndLeavesConcaveNotchEmpty()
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

            const int size = 128;
            byte[] mask = PolygonMaskGenerator.RasterizeAlphaMask(
                lShape, size, size, out float minX, out float minZ, out float maxX, out float maxZ);

            byte SampleAt(float wx, float wz)
            {
                int px = (int)((wx - minX) / (maxX - minX) * size);
                int py = (int)((wz - minZ) / (maxZ - minZ) * size);
                return mask[py * size + px];
            }

            Assert.Equal(255, SampleAt(25f, 25f));   // corner
            Assert.Equal(255, SampleAt(150f, 25f));  // horizontal arm
            Assert.Equal(255, SampleAt(25f, 150f));  // vertical arm
            Assert.Equal(0, SampleAt(140f, 140f));   // concave cutout must be completely transparent
        }

        [Fact]
        public void SingleLineOutlineAndAnchorsMask_DrawsEdgesAndVertices_LeavesInteriorEmpty()
        {
            var rect = new Polygon2D(new[]
            {
                new Vec2(0f, 0f),
                new Vec2(200f, 0f),
                new Vec2(200f, 100f),
                new Vec2(0f, 100f)
            });

            const int size = 256;
            PolygonMaskGenerator.ComputePaddedBounds(rect, size, 8f, out float minX, out float minZ, out float maxX, out float maxZ);

            byte[] solidMask = PolygonMaskGenerator.RasterizeOutlineAndAnchorsMask(
                rect, size, size, minX, minZ, maxX, maxZ, 4f, 0f);

            byte Sample(byte[] m, float wx, float wz)
            {
                int px = (int)((wx - minX) / (maxX - minX) * size);
                int py = (int)((wz - minZ) / (maxZ - minZ) * size);
                return m[py * size + px];
            }

            // Vertex anchors must be solid
            Assert.Equal(255, Sample(solidMask, 0f, 0f));
            Assert.Equal(255, Sample(solidMask, 200f, 0f));
            Assert.Equal(255, Sample(solidMask, 200f, 100f));
            Assert.Equal(255, Sample(solidMask, 0f, 100f));

            // Midpoint of edge must be solid
            Assert.Equal(255, Sample(solidMask, 100f, 0f));

            // Center interior must be completely empty (0)
            Assert.Equal(0, Sample(solidMask, 100f, 50f));

            // Dashed outline should have empty gaps along the edge while keeping vertex anchors solid
            byte[] dashedMask = PolygonMaskGenerator.RasterizeOutlineAndAnchorsMask(
                rect, size, size, minX, minZ, maxX, maxZ, 4f, 16f);

            Assert.Equal(255, Sample(dashedMask, 0f, 0f));
            Assert.Equal(0, Sample(dashedMask, 24f, 0f));  // inside gap [16..32]
            Assert.Equal(255, Sample(dashedMask, 40f, 0f)); // inside next dash [32..48]
        }
    }
}
