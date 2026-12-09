using System;
using System.Collections.Generic;
using ColossalFramework;
using PolyDistrict.Geometry;
using UnityEngine;

namespace PolyDistrict.Tools
{
    public enum SnapKind
    {
        None = 0,
        CloseLoop = 1,
        PolygonVertex = 2,
        PolygonEdge = 3,
        RoadNode = 4,
        RoadSegment = 5,
        Grid8m = 6,
        Angle = 7
    }

    public struct SnapResult
    {
        public Vec2 Position;
        public SnapKind Kind;
        public string Label;
    }

    /// <summary>
    /// Computes prioritized snap targets (close-loop, custom zone vertices/edges, road nodes/centerlines, 8m grid).
    /// </summary>
    public static class SnapEngine
    {
        private const float RoadGridOffset = 8640f; // 270 * 64 / 2

        public static SnapResult ComputeSnap(
            Vec2 rawPos,
            IList<Vec2> draftVertices,
            CustomZoneData[] existingZones,
            bool allowCloseLoop,
            bool bypassAlt)
        {
            ModSettings settings = ModSettings.Current;
            float radius = settings.SnapRadius;

            // 1. Close-loop snap to vertex 0 of active draft (always allowed, even when Snap is off)
            if (allowCloseLoop && draftVertices != null && draftVertices.Count >= 3)
            {
                Vec2 first = draftVertices[0];
                float closeR = Mathf.Max(10f, radius) * 1.15f;
                if (Vec2.DistanceSquared(rawPos, first) <= closeR * closeR)
                {
                    return new SnapResult { Position = first, Kind = SnapKind.CloseLoop, Label = "Close Polygon" };
                }
            }

            if (bypassAlt || !settings.EnableSnapping)
            {
                return new SnapResult { Position = rawPos, Kind = SnapKind.None, Label = string.Empty };
            }

            // 2. Existing custom zone vertices and edges
            if (settings.SnapToPolygons && existingZones != null && existingZones.Length > 0)
            {
                if (TrySnapToPolygons(rawPos, existingZones, radius, out SnapResult polySnap))
                {
                    return polySnap;
                }
            }

            // 3. Road nodes and segment centerlines
            if (settings.SnapToRoads && Singleton<NetManager>.exists)
            {
                if (TrySnapToRoads(rawPos, radius, out SnapResult roadSnap))
                {
                    return roadSnap;
                }
            }

            // 4. Optional 8m zoning grid
            if (settings.SnapToGrid)
            {
                float gx = Mathf.Round(rawPos.X / 8f) * 8f;
                float gz = Mathf.Round(rawPos.Z / 8f) * 8f;
                return new SnapResult { Position = new Vec2(gx, gz), Kind = SnapKind.Grid8m, Label = "Grid 8m" };
            }

            return new SnapResult { Position = rawPos, Kind = SnapKind.None, Label = string.Empty };
        }

        private static bool TrySnapToPolygons(Vec2 rawPos, CustomZoneData[] zones, float radius, out SnapResult result)
        {
            result = default(SnapResult);
            float bestVertexSq = radius * radius;
            Vec2 bestVertex = default(Vec2);
            bool foundVertex = false;

            float edgeRadius = radius * 0.85f;
            float bestEdgeSq = edgeRadius * edgeRadius;
            Vec2 bestEdge = default(Vec2);
            bool foundEdge = false;

            for (int r = 0; r < zones.Length; r++)
            {
                CustomZoneData zone = zones[r];
                if (!zone.Visible) continue;
                Polygon2D poly = zone.Polygon;
                if (rawPos.X < poly.MinX - radius || rawPos.X > poly.MaxX + radius ||
                    rawPos.Z < poly.MinZ - radius || rawPos.Z > poly.MaxZ + radius)
                {
                    continue;
                }

                Vec2[] verts = poly.Vertices;
                int n = verts.Length;
                for (int i = 0; i < n; i++)
                {
                    float dSq = Vec2.DistanceSquared(rawPos, verts[i]);
                    if (dSq < bestVertexSq)
                    {
                        bestVertexSq = dSq;
                        bestVertex = verts[i];
                        foundVertex = true;
                    }

                    if (!foundVertex)
                    {
                        Vec2 a = verts[i];
                        Vec2 b = verts[(i + 1) % n];
                        Vec2 proj = Vec2.ProjectPointOnSegment(rawPos, a, b, out _);
                        float eSq = Vec2.DistanceSquared(rawPos, proj);
                        if (eSq < bestEdgeSq)
                        {
                            bestEdgeSq = eSq;
                            bestEdge = proj;
                            foundEdge = true;
                        }
                    }
                }
            }

            if (foundVertex)
            {
                result = new SnapResult { Position = bestVertex, Kind = SnapKind.PolygonVertex, Label = "Zone Vertex" };
                return true;
            }
            if (foundEdge)
            {
                result = new SnapResult { Position = bestEdge, Kind = SnapKind.PolygonEdge, Label = "Zone Edge" };
                return true;
            }
            return false;
        }

        private static bool TrySnapToRoads(Vec2 rawPos, float radius, out SnapResult result)
        {
            result = default(SnapResult);
            NetManager nm = Singleton<NetManager>.instance;
            if (nm.m_nodeGrid == null || nm.m_segmentGrid == null) return false;

            int gridRes = NetManager.NODEGRID_RESOLUTION;
            float cellSize = NetManager.NODEGRID_CELL_SIZE;
            int cx = Mathf.Clamp(Mathf.FloorToInt((rawPos.X + RoadGridOffset) / cellSize), 0, gridRes - 1);
            int cz = Mathf.Clamp(Mathf.FloorToInt((rawPos.Z + RoadGridOffset) / cellSize), 0, gridRes - 1);

            float bestNodeSq = radius * radius;
            Vec2 bestNodePos = default(Vec2);
            bool foundNode = false;

            for (int gz = Math.Max(0, cz - 1); gz <= Math.Min(gridRes - 1, cz + 1); gz++)
            {
                for (int gx = Math.Max(0, cx - 1); gx <= Math.Min(gridRes - 1, cx + 1); gx++)
                {
                    ushort nodeId = nm.m_nodeGrid[gz * gridRes + gx];
                    int guard = 0;
                    while (nodeId != 0 && guard++ < 512)
                    {
                        NetNode node = nm.m_nodes.m_buffer[nodeId];
                        if ((node.m_flags & NetNode.Flags.Created) != 0 &&
                            (node.m_flags & NetNode.Flags.Deleted) == 0 &&
                            node.Info != null &&
                            node.Info.m_class.m_service == ItemClass.Service.Road)
                        {
                            Vec2 np = new Vec2(node.m_position.x, node.m_position.z);
                            float dSq = Vec2.DistanceSquared(rawPos, np);
                            if (dSq < bestNodeSq)
                            {
                                bestNodeSq = dSq;
                                bestNodePos = np;
                                foundNode = true;
                            }
                        }
                        nodeId = node.m_nextGridNode;
                    }
                }
            }

            if (foundNode)
            {
                result = new SnapResult { Position = bestNodePos, Kind = SnapKind.RoadNode, Label = "Road Node" };
                return true;
            }

            float segRadius = radius * 0.9f;
            float bestSegSq = segRadius * segRadius;
            Vec2 bestSegPos = default(Vec2);
            bool foundSeg = false;
            Vector3 probe = new Vector3(rawPos.X, 0f, rawPos.Z);

            for (int gz = Math.Max(0, cz - 1); gz <= Math.Min(gridRes - 1, cz + 1); gz++)
            {
                for (int gx = Math.Max(0, cx - 1); gx <= Math.Min(gridRes - 1, cx + 1); gx++)
                {
                    ushort segId = nm.m_segmentGrid[gz * gridRes + gx];
                    int guard = 0;
                    while (segId != 0 && guard++ < 512)
                    {
                        NetSegment seg = nm.m_segments.m_buffer[segId];
                        if ((seg.m_flags & NetSegment.Flags.Created) != 0 &&
                            (seg.m_flags & NetSegment.Flags.Deleted) == 0 &&
                            seg.Info != null &&
                            seg.Info.m_class.m_service == ItemClass.Service.Road)
                        {
                            seg.GetClosestPositionAndDirection(probe, out Vector3 closest, out _);
                            Vec2 sp = new Vec2(closest.x, closest.z);
                            float dSq = Vec2.DistanceSquared(rawPos, sp);
                            if (dSq < bestSegSq)
                            {
                                bestSegSq = dSq;
                                bestSegPos = sp;
                                foundSeg = true;
                            }
                        }
                        segId = seg.m_nextGridSegment;
                    }
                }
            }

            if (foundSeg)
            {
                result = new SnapResult { Position = bestSegPos, Kind = SnapKind.RoadSegment, Label = "Road Centerline" };
                return true;
            }

            return false;
        }
    }
}
