using System.Collections.Generic;
using System.IO;
using PolyDistrict.Geometry;
using PolyDistrict.Serialization;
using Xunit;

namespace PolyDistrict.Tests
{
    public class CustomZoneCodecTests
    {
        [Fact]
        public void RoundTrip_EmptyZones_Succeeds()
        {
            byte[] data = CustomZoneCodec.Encode(new List<CustomZoneData>(), 1);
            Assert.True(CustomZoneCodec.TryDecode(data, out CustomZoneCodec.Payload decoded));
            Assert.Empty(decoded.Zones);
            Assert.Equal(1, decoded.NextId);
        }

        [Fact]
        public void RoundTrip_AllSevenDistrictTypes_PreservesTypesNamesColorsAndVertices()
        {
            var zones = new List<CustomZoneData>();
            int id = 1;
            foreach (CustomDistrictType dt in CustomDistrictTypeInfo.AllTypes)
            {
                CustomDistrictTypeInfo.GetDefaultColor(dt, out byte r, out byte g, out byte b);
                zones.Add(new CustomZoneData(
                    id,
                    CustomDistrictTypeInfo.GetDisplayName(dt) + " #" + id,
                    new Polygon2D(new[]
                    {
                        new Vec2(0f, 0f),
                        new Vec2(200f, 0f),
                        new Vec2(200f, 50f),
                        new Vec2(50f, 50f),
                        new Vec2(50f, 200f),
                        new Vec2(0f, 200f)
                    }),
                    r, g, b, (byte)(80 + id * 10),
                    id % 2 == 1,
                    dt,
                    showOutline: id % 3 != 0,
                    outlineR: 250,
                    outlineG: (byte)(id * 30),
                    outlineB: 40,
                    outlineA: 235,
                    outlineThickness: 2.5f + id * 0.5f,
                    outlineDash: id % 2 == 0 ? 12f : 0f));
                id++;
            }

            byte[] data = CustomZoneCodec.Encode(zones, id);
            Assert.True(CustomZoneCodec.TryDecode(data, out CustomZoneCodec.Payload decoded));

            Assert.Equal(id, decoded.NextId);
            Assert.Equal(7, decoded.Zones.Count);

            for (int i = 0; i < 7; i++)
            {
                Assert.Equal(CustomDistrictTypeInfo.AllTypes[i], decoded.Zones[i].DistrictType);
                Assert.Equal(zones[i].Name, decoded.Zones[i].Name);
                Assert.Equal(zones[i].R, decoded.Zones[i].R);
                Assert.Equal(zones[i].G, decoded.Zones[i].G);
                Assert.Equal(zones[i].B, decoded.Zones[i].B);
                Assert.Equal(zones[i].A, decoded.Zones[i].A);
                Assert.Equal(zones[i].Visible, decoded.Zones[i].Visible);
                Assert.Equal(zones[i].ShowOutline, decoded.Zones[i].ShowOutline);
                Assert.Equal(zones[i].OutlineR, decoded.Zones[i].OutlineR);
                Assert.Equal(zones[i].OutlineG, decoded.Zones[i].OutlineG);
                Assert.Equal(zones[i].OutlineB, decoded.Zones[i].OutlineB);
                Assert.Equal(zones[i].OutlineThickness, decoded.Zones[i].OutlineThickness, 2);
                Assert.Equal(zones[i].OutlineDash, decoded.Zones[i].OutlineDash, 2);
                Assert.Equal(4, decoded.Zones[i].Triangles.Length);
            }
        }

        [Fact]
        public void LegacyV1Payload_DecodesCleanlyAsSuburbsNeighbourhoods()
        {
            byte[] v1Bytes;
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(CustomZoneCodec.Magic);
                bw.Write((ushort)1); // Version 1 (no DistrictType byte)
                bw.Write(2);         // NextId
                bw.Write(1);         // 1 zone
                bw.Write(1);         // Id
                bw.Write("Legacy Zone");
                bw.Write((byte)42);
                bw.Write((byte)195);
                bw.Write((byte)240);
                bw.Write((byte)100);
                bw.Write(true);
                bw.Write(4);
                bw.Write(0f); bw.Write(0f);
                bw.Write(100f); bw.Write(0f);
                bw.Write(100f); bw.Write(100f);
                bw.Write(0f); bw.Write(100f);
                v1Bytes = ms.ToArray();
            }

            Assert.True(CustomZoneCodec.TryDecode(v1Bytes, out CustomZoneCodec.Payload decoded));
            Assert.Single(decoded.Zones);
            Assert.Equal("Legacy Zone", decoded.Zones[0].Name);
            Assert.Equal(CustomDistrictType.SuburbsNeighbourhoods, decoded.Zones[0].DistrictType);
        }

        [Fact]
        public void CorruptOrInvalidHeader_ReturnsFalse()
        {
            Assert.False(CustomZoneCodec.TryDecode(null, out _));
            Assert.False(CustomZoneCodec.TryDecode(new byte[] { 1, 2, 3, 4 }, out _));

            byte[] encoded = CustomZoneCodec.Encode(new List<CustomZoneData>(), 1);
            encoded[0] ^= 0xFF;
            Assert.False(CustomZoneCodec.TryDecode(encoded, out _));
        }
    }
}
