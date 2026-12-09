using System;
using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.Math;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using PolyDistrict.Tools;
using UnityEngine;

namespace PolyDistrict.Rendering
{
    /// <summary>
    /// Standalone IRenderableManager rendering:
    /// - Clean solid translucent polygon infill via transposed textured OverlayEffect.DrawQuad
    /// - Normal View Mode: crisp single-stroke outline (solid or dashed) + solid vertex anchor dots
    /// - Edit Mode (selected zone): clean infill + hollow capsule DrawSegment edit lines
    /// </summary>
    public sealed class CustomZoneRenderer : IRenderableManager
    {
        public static readonly CustomZoneRenderer Instance = new CustomZoneRenderer();

        private const float MinOverlayY = -500f;
        private const float MaxOverlayY = 2000f;

        private static bool _registered;

        private sealed class CachedZoneTextures
        {
            public Polygon2D SourcePolygon;
            public float PadMinX;
            public float PadMinZ;
            public float PadMaxX;
            public float PadMaxZ;
            public Quad3 WorldQuad;

            public Texture2D InfillTexture;

            public Texture2D OutlineTexture;
            public float CachedThickness;
            public float CachedDash;
        }

        private readonly Dictionary<int, CachedZoneTextures> _cache = new Dictionary<int, CachedZoneTextures>();
        private readonly List<int> _staleIds = new List<int>();

        public static bool LayerActiveFromTool { get; set; }

        private CustomZoneRenderer()
        {
        }

        public static void EnsureRegistered()
        {
            if (_registered) return;
            RenderManager.RegisterRenderableManager(Instance);
            _registered = true;
            Debug.Log("[PolyDistrict] CustomZoneRenderer registered.");
        }

        public void ClearTextureCache()
        {
            foreach (KeyValuePair<int, CachedZoneTextures> kv in _cache)
            {
                DestroyEntry(kv.Value);
            }
            _cache.Clear();
        }

        /// <summary>
        /// Builds a clean solid infill Texture2D and matching CCW Quad3 for OverlayEffect.DrawQuad(texture, ...).
        /// </summary>
        public static Texture2D BuildMaskTexture(Polygon2D polygon, int resolution, out Quad3 worldQuad, float extraWorldPad = 0f)
        {
            byte[] mask = PolygonMaskGenerator.RasterizeAlphaMask(
                polygon,
                resolution,
                resolution,
                out float minX,
                out float minZ,
                out float maxX,
                out float maxZ,
                extraWorldPad);

            worldQuad = MakeAlignedWorldQuad(minX, minZ, maxX, maxZ);
            return PackTransposedAlphaTexture(mask, resolution);
        }

        /// <summary>
        /// Creates a strictly CCW world Quad3 in XZ so OverlayEffect passes winding/backface checks.
        /// OverlayEffect maps a=(0,0), b=(0,1) [+V along +X], c=(1,1), d=(1,0) [+U along +Z].
        /// </summary>
        public static Quad3 MakeAlignedWorldQuad(float minX, float minZ, float maxX, float maxZ)
        {
            return new Quad3(
                new Vector3(minX, 0f, minZ),
                new Vector3(maxX, 0f, minZ),
                new Vector3(maxX, 0f, maxZ),
                new Vector3(minX, 0f, maxZ));
        }

        /// <summary>
        /// Packs an (x, z) alpha mask [z * res + x] transposed into Texture2D pixels [x * res + z]
        /// so OverlayEffect's (a->b = +V, a->d = +U) mapping aligns pixel-for-pixel with world (X, Z).
        /// </summary>
        public static Texture2D PackTransposedAlphaTexture(byte[] mask, int resolution)
        {
            var tex = new Texture2D(resolution, resolution, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 1
            };

            Color32[] pixels = new Color32[resolution * resolution];
            for (int z = 0; z < resolution; z++)
            {
                int maskRow = z * resolution;
                for (int x = 0; x < resolution; x++)
                {
                    // White RGB even when alpha==0 prevents dark bilinear fringes
                    pixels[x * resolution + z] = new Color32(255, 255, 255, mask[maskRow + x]);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        public static void DrawEditCapsuleOutline(
            OverlayEffect overlay,
            RenderManager.CameraInfo cameraInfo,
            Vec2[] verts,
            Color color,
            float thickness,
            float dashLength)
        {
            if (verts == null || verts.Length < 2) return;
            for (int v = 0; v < verts.Length; v++)
            {
                Vec2 va = verts[v];
                Vec2 vb = verts[(v + 1) % verts.Length];
                Segment3 seg = new Segment3(new Vector3(va.X, 0f, va.Z), new Vector3(vb.X, 0f, vb.Z));
                overlay.DrawSegment(cameraInfo, color, seg, thickness, dashLength, MinOverlayY, MaxOverlayY, false, true);
            }
        }

        public string GetName() => "PolyDistrictZones";

        public DrawCallData GetDrawCallData() => default(DrawCallData);

        public void BeginRendering(RenderManager.CameraInfo cameraInfo)
        {
        }

        public void EndRendering(RenderManager.CameraInfo cameraInfo)
        {
        }

        public void BeginOverlay(RenderManager.CameraInfo cameraInfo)
        {
            if (!LayerActiveFromTool && !ModSettings.Current.AlwaysShowLayer) return;
            if (!Singleton<RenderManager>.exists) return;

            OverlayEffect overlay = Singleton<RenderManager>.instance.OverlayEffect;
            if (overlay == null) return;

            CustomZoneData[] zones = CustomZoneManager.Instance.ZonesSnapshot;
            if (zones.Length == 0)
            {
                if (_cache.Count > 0) ClearTextureCache();
                return;
            }

            PruneStaleEntries(zones);

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null && LayerActiveFromTool ? tool.SelectedZoneId : -1;
            int hoveredId = tool != null && LayerActiveFromTool ? tool.HoveredZoneId : -1;
            bool isEditMode = tool != null && LayerActiveFromTool && tool.Mode == CustomToolMode.Edit;
            bool isDeleteMode = tool != null && LayerActiveFromTool && tool.Mode == CustomToolMode.Delete;
            bool isDraggingSelected = tool != null && LayerActiveFromTool && tool.DraggingVertexIndex >= 0;
            bool showFills = ModSettings.Current.ShowFillsLayer;
            bool showOutlinesGlobal = ModSettings.Current.ShowOutlinesLayer;

            if (!showFills && !showOutlinesGlobal && !isEditMode && !isDeleteMode)
            {
                return;
            }

            for (int i = 0; i < zones.Length; i++)
            {
                CustomZoneData zone = zones[i];
                if (!zone.Visible) continue;

                // While actively dragging a vertex of this zone, CustomPolygonTool draws its live preview
                if (isDraggingSelected && zone.Id == selectedId) continue;

                CachedZoneTextures entry = GetOrBuildTextures(zone);
                if (entry == null || entry.InfillTexture == null) continue;

                bool selected = zone.Id == selectedId;
                bool hovered = zone.Id == hoveredId;

                Color fillColor;
                if (hovered && isDeleteMode)
                {
                    fillColor = new Color(0.95f, 0.22f, 0.22f, Mathf.Max(0.45f, zone.A / 255f));
                }
                else
                {
                    float r = zone.R / 255f;
                    float g = zone.G / 255f;
                    float b = zone.B / 255f;
                    float a = zone.A / 255f;
                    if (selected) a = Mathf.Min(0.88f, a + 0.10f);
                    else if (hovered) a = Mathf.Min(0.85f, a + 0.06f);
                    fillColor = new Color(r, g, b, a);
                }

                // 1. Clean borderless solid infill (respects global Fill toggle; delete hover still highlights target)
                if (showFills || (hovered && isDeleteMode))
                {
                    overlay.DrawQuad(cameraInfo, entry.InfillTexture, fillColor, entry.WorldQuad, MinOverlayY, MaxOverlayY, false, true);
                }

                // 2. Outline rendering (respects global Outline toggle):
                //    - Selected zone in Edit mode: hollow capsule DrawSegment edit style
                //    - Normal view mode (and non-selected zones): crisp single line + circular vertex anchors
                if (showOutlinesGlobal || (hovered && isDeleteMode))
                {
                    if (isEditMode && selected)
                    {
                        Color editOutlineColor = new Color(zone.OutlineR / 255f, zone.OutlineG / 255f, zone.OutlineB / 255f, 0.96f);
                        float editThick = Mathf.Max(2.5f, zone.OutlineThickness);
                        DrawEditCapsuleOutline(overlay, cameraInfo, zone.Polygon.Vertices, editOutlineColor, editThick, zone.OutlineDash);
                    }
                    else if (zone.ShowOutline && entry.OutlineTexture != null)
                    {
                        Color outlineColor = hovered && isDeleteMode
                            ? new Color(1f, 0.25f, 0.25f, 0.98f)
                            : new Color(zone.OutlineR / 255f, zone.OutlineG / 255f, zone.OutlineB / 255f, zone.OutlineA / 255f);
                        overlay.DrawQuad(cameraInfo, entry.OutlineTexture, outlineColor, entry.WorldQuad, MinOverlayY, MaxOverlayY, false, true);
                    }
                }
            }
        }

        private CachedZoneTextures GetOrBuildTextures(CustomZoneData zone)
        {
            float neededPad = Math.Max(4f, zone.OutlineThickness * 1.6f);

            if (_cache.TryGetValue(zone.Id, out CachedZoneTextures existing))
            {
                bool samePoly = ReferenceEquals(existing.SourcePolygon, zone.Polygon);
                bool padEnough = (zone.Polygon.MinX - existing.PadMinX) >= neededPad * 0.8f;

                if (samePoly && padEnough && existing.InfillTexture != null)
                {
                    if (zone.ShowOutline &&
                        (existing.OutlineTexture == null ||
                         Mathf.Abs(existing.CachedThickness - zone.OutlineThickness) > 0.01f ||
                         Mathf.Abs(existing.CachedDash - zone.OutlineDash) > 0.01f))
                    {
                        RebuildOutlineTexture(existing, zone);
                    }
                    return existing;
                }

                DestroyEntry(existing);
            }

            PolygonMaskGenerator.ComputePaddedBounds(
                zone.Polygon,
                PolygonMaskGenerator.DefaultOutlineResolution,
                neededPad,
                out float minX,
                out float minZ,
                out float maxX,
                out float maxZ);

            byte[] infillMask = PolygonMaskGenerator.RasterizeAlphaMaskWithinBounds(
                zone.Polygon,
                PolygonMaskGenerator.DefaultInfillResolution,
                PolygonMaskGenerator.DefaultInfillResolution,
                minX, minZ, maxX, maxZ);

            var created = new CachedZoneTextures
            {
                SourcePolygon = zone.Polygon,
                PadMinX = minX,
                PadMinZ = minZ,
                PadMaxX = maxX,
                PadMaxZ = maxZ,
                WorldQuad = MakeAlignedWorldQuad(minX, minZ, maxX, maxZ),
                InfillTexture = PackTransposedAlphaTexture(infillMask, PolygonMaskGenerator.DefaultInfillResolution)
            };

            if (zone.ShowOutline)
            {
                RebuildOutlineTexture(created, zone);
            }

            _cache[zone.Id] = created;
            return created;
        }

        private static void RebuildOutlineTexture(CachedZoneTextures entry, CustomZoneData zone)
        {
            if (entry.OutlineTexture != null)
            {
                UnityEngine.Object.Destroy(entry.OutlineTexture);
                entry.OutlineTexture = null;
            }

            byte[] outlineMask = PolygonMaskGenerator.RasterizeOutlineAndAnchorsMask(
                zone.Polygon,
                PolygonMaskGenerator.DefaultOutlineResolution,
                PolygonMaskGenerator.DefaultOutlineResolution,
                entry.PadMinX,
                entry.PadMinZ,
                entry.PadMaxX,
                entry.PadMaxZ,
                zone.OutlineThickness,
                zone.OutlineDash);

            entry.OutlineTexture = PackTransposedAlphaTexture(outlineMask, PolygonMaskGenerator.DefaultOutlineResolution);
            entry.CachedThickness = zone.OutlineThickness;
            entry.CachedDash = zone.OutlineDash;
        }

        private static void DestroyEntry(CachedZoneTextures entry)
        {
            if (entry == null) return;
            if (entry.InfillTexture != null)
            {
                UnityEngine.Object.Destroy(entry.InfillTexture);
                entry.InfillTexture = null;
            }
            if (entry.OutlineTexture != null)
            {
                UnityEngine.Object.Destroy(entry.OutlineTexture);
                entry.OutlineTexture = null;
            }
        }

        private void PruneStaleEntries(CustomZoneData[] zones)
        {
            if (_cache.Count == 0) return;
            _staleIds.Clear();
            foreach (int cachedId in _cache.Keys)
            {
                bool found = false;
                for (int i = 0; i < zones.Length; i++)
                {
                    if (zones[i].Id == cachedId)
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) _staleIds.Add(cachedId);
            }

            for (int i = 0; i < _staleIds.Count; i++)
            {
                int id = _staleIds[i];
                if (_cache.TryGetValue(id, out CachedZoneTextures entry))
                {
                    DestroyEntry(entry);
                }
                _cache.Remove(id);
            }
        }

        public void EndOverlay(RenderManager.CameraInfo cameraInfo)
        {
        }

        public void UndergroundOverlay(RenderManager.CameraInfo cameraInfo)
        {
        }

        public void CheckReferences()
        {
        }

        public void InitRenderData()
        {
        }

        public bool CalculateGroupData(
            int groupX,
            int groupZ,
            int layer,
            ref int vertexCount,
            ref int triangleCount,
            ref int objectCount,
            ref RenderGroup.VertexArrays vertexArrays)
        {
            return false;
        }

        public void PopulateGroupData(
            int groupX,
            int groupZ,
            int layer,
            ref int vertexIndex,
            ref int triangleIndex,
            Vector3 groupPosition,
            RenderGroup.MeshData data,
            ref Vector3 min,
            ref Vector3 max,
            ref float maxRenderDistance,
            ref float maxInstanceDistance,
            ref bool requireSurfaceMaps)
        {
        }
    }
}
