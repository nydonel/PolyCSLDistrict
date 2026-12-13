using System;
using System.Collections.Generic;
using System.IO;
using PolyDistrict.Geometry;

namespace PolyDistrict.Serialization
{
    /// <summary>
    /// Versioned, engine-independent binary codec for standalone CustomZoneData lists.
    /// Backward-compatible with v1 (basic zones), v2 (+district type), v3 (+outline style),
    /// v4 (+policies), and v5 (+district specializations).
    /// </summary>
    public static class CustomZoneCodec
    {
        public const uint Magic = 0x4E5A4C50; // "PLZN"
        public const ushort FormatVersion = 5;
        private const int MaxZoneCount = 4096;
        private const int MaxVertexCount = 4096;

        public sealed class Payload
        {
            public readonly List<CustomZoneData> Zones = new List<CustomZoneData>();
            public int NextId = 1;
        }

        public static byte[] Encode(IList<CustomZoneData> zones, int nextId)
        {
            using (var ms = new MemoryStream())
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(Magic);
                bw.Write(FormatVersion);
                bw.Write(nextId);

                int count = zones != null ? zones.Count : 0;
                bw.Write(count);

                for (int i = 0; i < count; i++)
                {
                    CustomZoneData z = zones[i];
                    bw.Write(z.Id);
                    bw.Write(z.Name ?? string.Empty);
                    bw.Write((byte)z.DistrictType);
                    bw.Write(z.R);
                    bw.Write(z.G);
                    bw.Write(z.B);
                    bw.Write(z.A);
                    bw.Write(z.Visible);

                    // v3 outline properties
                    bw.Write(z.ShowOutline);
                    bw.Write(z.OutlineR);
                    bw.Write(z.OutlineG);
                    bw.Write(z.OutlineB);
                    bw.Write(z.OutlineA);
                    bw.Write(z.OutlineThickness);
                    bw.Write(z.OutlineDash);

                    // v4 policy bitmasks + v5 specialization bitmask
                    bw.Write(z.Policies.Services);
                    bw.Write(z.Policies.Taxation);
                    bw.Write(z.Policies.CityPlanning);
                    bw.Write(z.Policies.Park);
                    bw.Write(z.Policies.Specialization);

                    Vec2[] verts = z.Polygon.Vertices;
                    bw.Write(verts.Length);
                    for (int v = 0; v < verts.Length; v++)
                    {
                        bw.Write(verts[v].X);
                        bw.Write(verts[v].Z);
                    }
                }

                bw.Flush();
                return ms.ToArray();
            }
        }

        public static bool TryDecode(byte[] data, out Payload payload)
        {
            payload = new Payload();
            if (data == null || data.Length < 14) return false;

            try
            {
                using (var ms = new MemoryStream(data))
                using (var br = new BinaryReader(ms))
                {
                    uint magic = br.ReadUInt32();
                    if (magic != Magic) return false;

                    ushort version = br.ReadUInt16();
                    if (version < 1 || version > FormatVersion) return false;

                    int nextId = br.ReadInt32();
                    int count = br.ReadInt32();
                    if (count < 0 || count > MaxZoneCount) return false;

                    int maxSeenId = 0;
                    for (int i = 0; i < count; i++)
                    {
                        int id = br.ReadInt32();
                        string name = br.ReadString();
                        CustomDistrictType districtType = CustomDistrictType.SuburbsNeighbourhoods;
                        if (version >= 2)
                        {
                            byte rawType = br.ReadByte();
                            if (rawType < CustomDistrictTypeInfo.AllTypes.Length)
                            {
                                districtType = (CustomDistrictType)rawType;
                            }
                        }

                        byte r = br.ReadByte();
                        byte g = br.ReadByte();
                        byte b = br.ReadByte();
                        byte a = br.ReadByte();
                        bool visible = br.ReadBoolean();

                        bool showOutline = true;
                        byte oR = CustomZoneData.BrightenChannel(r);
                        byte oG = CustomZoneData.BrightenChannel(g);
                        byte oB = CustomZoneData.BrightenChannel(b);
                        byte oA = 235;
                        float oThick = CustomZoneData.DefaultOutlineThickness;
                        float oDash = CustomZoneData.DefaultOutlineDash;

                        if (version >= 3)
                        {
                            showOutline = br.ReadBoolean();
                            oR = br.ReadByte();
                            oG = br.ReadByte();
                            oB = br.ReadByte();
                            oA = br.ReadByte();
                            oThick = br.ReadSingle();
                            oDash = br.ReadSingle();
                        }

                        PolicySet policies = PolicySet.Empty;
                        if (version >= 4)
                        {
                            uint srv = br.ReadUInt32();
                            uint tax = br.ReadUInt32();
                            uint cp = br.ReadUInt32();
                            uint park = br.ReadUInt32();
                            uint spec = version >= 5 ? br.ReadUInt32() : 0u;
                            policies = new PolicySet(srv, tax, cp, park, spec);
                        }

                        int vCount = br.ReadInt32();
                        if (vCount < 3 || vCount > MaxVertexCount) return false;

                        Vec2[] verts = new Vec2[vCount];
                        for (int v = 0; v < vCount; v++)
                        {
                            float x = br.ReadSingle();
                            float z = br.ReadSingle();
                            if (float.IsNaN(x) || float.IsInfinity(x) || float.IsNaN(z) || float.IsInfinity(z))
                            {
                                return false;
                            }
                            verts[v] = new Vec2(x, z);
                        }

                        if (id > maxSeenId) maxSeenId = id;
                        if (Polygon2D.IsSimple(verts))
                        {
                            payload.Zones.Add(new CustomZoneData(
                                id, name, new Polygon2D(verts), r, g, b, a, visible, districtType,
                                showOutline, oR, oG, oB, oA, oThick, oDash, policies));
                        }
                    }

                    payload.NextId = Math.Max(nextId, maxSeenId + 1);
                    if (payload.NextId < 1) payload.NextId = 1;
                    return true;
                }
            }
            catch
            {
                payload = new Payload();
                return false;
            }
        }
    }
}
