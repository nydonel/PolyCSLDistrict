using System;
using System.Collections.Generic;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Fast scanline polygon infill mask rasterizer and anti-aliased single-line outline + vertex anchor rasterizer.
    /// Produces clean alpha buffers (0..255) for OverlayEffect.DrawQuad(texture, ...).
    /// </summary>
    public static class PolygonMaskGenerator
    {
        public const int DefaultInfillResolution = 384;
        public const int DefaultOutlineResolution = 512;
        private const int PaddingTexels = 10;

        /// <summary>
        /// Computes padded world AABB shared by both infill and outline masks so they align pixel-for-pixel.
        /// </summary>
        public static void ComputePaddedBounds(
            Polygon2D polygon,
            int resolution,
            float extraWorldPad,
            out float padMinX,
            out float padMinZ,
            out float padMaxX,
            out float padMaxZ)
        {
            float polyW = Math.Max(1f, polygon.MaxX - polygon.MinX);
            float polyH = Math.Max(1f, polygon.MaxZ - polygon.MinZ);

            int inner = Math.Max(8, resolution - PaddingTexels * 2);
            float padX = Math.Max(extraWorldPad, polyW * PaddingTexels / inner);
            float padZ = Math.Max(extraWorldPad, polyH * PaddingTexels / inner);

            padMinX = polygon.MinX - padX;
            padMaxX = polygon.MaxX + padX;
            padMinZ = polygon.MinZ - padZ;
            padMaxZ = polygon.MaxZ + padZ;
        }

        /// <summary>
        /// Rasterizes a polygon's solid infill into a width*height alpha mask (0..255) with 2x2 supersampled anti-aliasing.
        /// Mask index is y * width + x where x spans [padMinX..padMaxX] and y spans [padMinZ..padMaxZ].
        /// </summary>
        public static byte[] RasterizeAlphaMask(
            Polygon2D polygon,
            int width,
            int height,
            out float padMinX,
            out float padMinZ,
            out float padMaxX,
            out float padMaxZ,
            float extraWorldPad = 0f)
        {
            if (polygon == null) throw new ArgumentNullException(nameof(polygon));
            if (width < 8 || height < 8) throw new ArgumentOutOfRangeException(nameof(width));

            ComputePaddedBounds(polygon, Math.Min(width, height), extraWorldPad, out padMinX, out padMinZ, out padMaxX, out padMaxZ);
            return RasterizeAlphaMaskWithinBounds(polygon, width, height, padMinX, padMinZ, padMaxX, padMaxZ);
        }

        public static byte[] RasterizeAlphaMaskWithinBounds(
            Polygon2D polygon,
            int width,
            int height,
            float padMinX,
            float padMinZ,
            float padMaxX,
            float padMaxZ)
        {
            float spanX = padMaxX - padMinX;
            float spanZ = padMaxZ - padMinZ;

            byte[] mask = new byte[width * height];
            byte[] hits = new byte[width];
            Vec2[] verts = polygon.Vertices;
            int n = verts.Length;
            var intersections = new List<float>(16);

            for (int y = 0; y < height; y++)
            {
                Array.Clear(hits, 0, width);

                for (int sy = 0; sy < 2; sy++)
                {
                    float wz = padMinZ + ((y + (sy == 0 ? 0.25f : 0.75f)) / height) * spanZ;
                    intersections.Clear();

                    for (int i = 0, j = n - 1; i < n; j = i++)
                    {
                        Vec2 a = verts[j];
                        Vec2 b = verts[i];
                        if ((a.Z <= wz && b.Z > wz) || (b.Z <= wz && a.Z > wz))
                        {
                            float t = (wz - a.Z) / (b.Z - a.Z);
                            intersections.Add(a.X + t * (b.X - a.X));
                        }
                    }

                    if (intersections.Count < 2) continue;
                    intersections.Sort();

                    for (int k = 0; k + 1 < intersections.Count; k += 2)
                    {
                        float x0 = intersections[k];
                        float x1 = intersections[k + 1];

                        float u0 = (x0 - padMinX) / spanX * width;
                        float u1 = (x1 - padMinX) / spanX * width;

                        int sStart = (int)Math.Ceiling(u0 * 2f - 0.5f);
                        int sEnd = (int)Math.Floor(u1 * 2f - 0.5f);
                        if (sStart < 0) sStart = 0;
                        if (sEnd >= width * 2) sEnd = width * 2 - 1;

                        for (int sx = sStart; sx <= sEnd; sx++)
                        {
                            hits[sx >> 1]++;
                        }
                    }
                }

                int rowOffset = y * width;
                for (int x = 0; x < width; x++)
                {
                    byte h = hits[x];
                    if (h == 0) continue;
                    mask[rowOffset + x] = (byte)(h == 4 ? 255 : h * 64);
                }
            }

            return mask;
        }

        /// <summary>
        /// Rasterizes a crisp anti-aliased single-stroke perimeter outline (solid or dashed)
        /// plus solid circular vertex anchors at every polygon corner into a width*height alpha mask (0..255).
        /// </summary>
        public static byte[] RasterizeOutlineAndAnchorsMask(
            Polygon2D polygon,
            int width,
            int height,
            float padMinX,
            float padMinZ,
            float padMaxX,
            float padMaxZ,
            float thicknessWorld,
            float dashWorld)
        {
            if (polygon == null) throw new ArgumentNullException(nameof(polygon));

            byte[] mask = new byte[width * height];
            float spanX = padMaxX - padMinX;
            float spanZ = padMaxZ - padMinZ;
            float worldPerTexelX = spanX / width;
            float worldPerTexelZ = spanZ / height;
            float aaWidth = Math.Max(worldPerTexelX, worldPerTexelZ) * 1.15f;

            float halfStroke = Math.Max(aaWidth * 0.65f, thicknessWorld * 0.5f);
            float anchorRadius = Math.Max(halfStroke * 1.85f, aaWidth * 2.2f);
            float outerRadius = halfStroke + aaWidth;
            bool isDashed = dashWorld >= 0.5f;
            float dashPeriod = dashWorld * 2f;

            Vec2[] verts = polygon.Vertices;
            int n = verts.Length;

            // 1. Rasterize each edge within its tight texel bounding box (O(perimeter), very fast)
            for (int i = 0; i < n; i++)
            {
                Vec2 a = verts[i];
                Vec2 b = verts[(i + 1) % n];
                float dx = b.X - a.X;
                float dz = b.Z - a.Z;
                float segLen = (float)Math.Sqrt(dx * dx + dz * dz);
                if (segLen < 1e-4f) continue;

                float eMinX = Math.Min(a.X, b.X) - outerRadius;
                float eMaxX = Math.Max(a.X, b.X) + outerRadius;
                float eMinZ = Math.Min(a.Z, b.Z) - outerRadius;
                float eMaxZ = Math.Max(a.Z, b.Z) + outerRadius;

                int x0 = Clamp((int)Math.Floor((eMinX - padMinX) / spanX * width), 0, width - 1);
                int x1 = Clamp((int)Math.Ceiling((eMaxX - padMinX) / spanX * width), 0, width - 1);
                int y0 = Clamp((int)Math.Floor((eMinZ - padMinZ) / spanZ * height), 0, height - 1);
                int y1 = Clamp((int)Math.Ceiling((eMaxZ - padMinZ) / spanZ * height), 0, height - 1);

                float invLenSq = 1f / (segLen * segLen);

                for (int y = y0; y <= y1; y++)
                {
                    float wz = padMinZ + ((y + 0.5f) / height) * spanZ;
                    int rowOffset = y * width;

                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = padMinX + ((x + 0.5f) / width) * spanX;
                        float t = ((wx - a.X) * dx + (wz - a.Z) * dz) * invLenSq;
                        if (t < 0f) t = 0f;
                        else if (t > 1f) t = 1f;

                        float px = a.X + t * dx;
                        float pz = a.Z + t * dz;
                        float dist = (float)Math.Sqrt((wx - px) * (wx - px) + (wz - pz) * (wz - pz));
                        if (dist >= outerRadius) continue;

                        float cov = dist <= halfStroke ? 1f : (1f - (dist - halfStroke) / aaWidth);

                        if (isDashed)
                        {
                            float along = t * segLen;
                            float phase = along % dashPeriod;
                            if (phase > dashWorld)
                            {
                                // Soft AA transition at dash ends
                                float distFromDashEnd = Math.Min(phase - dashWorld, dashPeriod - phase);
                                if (distFromDashEnd >= aaWidth) continue;
                                cov *= 1f - (distFromDashEnd / aaWidth);
                            }
                        }

                        byte alpha = (byte)Clamp((int)Math.Round(cov * 255f), 0, 255);
                        if (alpha > mask[rowOffset + x])
                        {
                            mask[rowOffset + x] = alpha;
                        }
                    }
                }
            }

            // 2. Rasterize solid circular anchors at every polygon vertex
            float anchorOuter = anchorRadius + aaWidth;
            for (int i = 0; i < n; i++)
            {
                Vec2 v = verts[i];
                int x0 = Clamp((int)Math.Floor((v.X - anchorOuter - padMinX) / spanX * width), 0, width - 1);
                int x1 = Clamp((int)Math.Ceiling((v.X + anchorOuter - padMinX) / spanX * width), 0, width - 1);
                int y0 = Clamp((int)Math.Floor((v.Z - anchorOuter - padMinZ) / spanZ * height), 0, height - 1);
                int y1 = Clamp((int)Math.Ceiling((v.Z + anchorOuter - padMinZ) / spanZ * height), 0, height - 1);

                for (int y = y0; y <= y1; y++)
                {
                    float wz = padMinZ + ((y + 0.5f) / height) * spanZ;
                    float vz = wz - v.Z;
                    int rowOffset = y * width;

                    for (int x = x0; x <= x1; x++)
                    {
                        float wx = padMinX + ((x + 0.5f) / width) * spanX;
                        float vx = wx - v.X;
                        float dist = (float)Math.Sqrt(vx * vx + vz * vz);
                        if (dist >= anchorOuter) continue;

                        float cov = dist <= anchorRadius ? 1f : (1f - (dist - anchorRadius) / aaWidth);
                        byte alpha = (byte)Clamp((int)Math.Round(cov * 255f), 0, 255);
                        if (alpha > mask[rowOffset + x])
                        {
                            mask[rowOffset + x] = alpha;
                        }
                    }
                }
            }

            return mask;
        }

        private static int Clamp(int v, int min, int max)
        {
            if (v < min) return min;
            if (v > max) return max;
            return v;
        }
    }
}
