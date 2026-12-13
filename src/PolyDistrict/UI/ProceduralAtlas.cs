using ColossalFramework.UI;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Procedurally generates the PolyDistrict UITextureAtlas in memory containing the main
    /// custom-SVG polygon icon plus 4 cohesive visibility-toggle icons (Outline, Name, Fill, Policy).
    /// </summary>
    public static class ProceduralAtlas
    {
        public const string IconSpriteName = "PolyZonesIcon";
        public const string OutlineToggleIconName = "PolyToggleOutline";
        public const string NameToggleIconName = "PolyToggleName";
        public const string FillToggleIconName = "PolyToggleFill";
        public const string PolicyToggleIconName = "PolyTogglePolicy";
        public const string CheckmarkIconName = "PolySpecCheckmark";
        public const string DropdownChevronIconName = "PolySpecChevron";

        private const int CellSize = 64;
        private const int SlotCount = 7;

        private static UITextureAtlas _atlas;

        // Exact SVG coordinates (viewBox 0 0 801 801)
        private static readonly Vector2[] SvgPolygon =
        {
            new Vector2(228.998f, 260.92f),
            new Vector2(126f, 439.429f),
            new Vector2(517.132f, 619f),
            new Vector2(675f, 322.903f),
            new Vector2(418.375f, 183f)
        };

        private struct SvgEllipse
        {
            public readonly float Cx, Cy, Rx, Ry;
            public SvgEllipse(float cx, float cy, float rx, float ry) { Cx = cx; Cy = cy; Rx = rx; Ry = ry; }
        }

        private static readonly SvgEllipse[] SvgDots =
        {
            new SvgEllipse(420.5f, 171f, 35.5f, 35f),
            new SvgEllipse(524.5f, 631f, 35.5f, 35f),
            new SvgEllipse(683.5f, 313.5f, 35.5f, 35.5f),
            new SvgEllipse(112.5f, 442.5f, 35.5f, 35.5f)
        };

        private static readonly Vector2[] BasePentagon36 =
        {
            new Vector2(8f, 9f),
            new Vector2(26f, 7f),
            new Vector2(30f, 20f),
            new Vector2(20f, 29f),
            new Vector2(7f, 22f)
        };

        public static UITextureAtlas GetOrCreate()
        {
            if (_atlas != null) return _atlas;

            int texW = CellSize * SlotCount;
            int texH = CellSize;
            var tex = new Texture2D(texW, texH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[texW * texH];
            PaintSvgMainIcon(pixels, texW, 0, CellSize);
            PaintOutlineToggleIcon(pixels, texW, 1);
            PaintNameToggleIcon(pixels, texW, 2);
            PaintFillToggleIcon(pixels, texW, 3);
            PaintPolicyToggleIcon(pixels, texW, 4);
            PaintCheckmarkIcon(pixels, texW, 5);
            PaintDropdownChevronIcon(pixels, texW, 6);

            tex.SetPixels32(pixels);
            tex.Apply();

            _atlas = ScriptableObject.CreateInstance<UITextureAtlas>();
            _atlas.name = "PolyDistrictAtlas";
            _atlas.material = new Material(Shader.Find("UI/Default UI Shader"));
            _atlas.material.mainTexture = tex;

            string[] names =
            {
                IconSpriteName,
                OutlineToggleIconName,
                NameToggleIconName,
                FillToggleIconName,
                PolicyToggleIconName,
                CheckmarkIconName,
                DropdownChevronIconName
            };

            float slotUvW = 1f / SlotCount;
            float padU = 1f / texW;
            for (int i = 0; i < names.Length; i++)
            {
                var sprite = new UITextureAtlas.SpriteInfo
                {
                    name = names[i],
                    texture = tex,
                    region = new Rect(i * slotUvW + padU, 0f, slotUvW - 2f * padU, 1f)
                };
                _atlas.AddSprite(sprite);
            }

            _atlas.RebuildIndexes();
            return _atlas;
        }

        /// <summary>
        /// Builds a standalone 64x64 RGBA32 Texture2D of the main SVG polygon icon (e.g., for UnifiedUI).
        /// Caller owns the returned Texture2D and should destroy it on teardown.
        /// </summary>
        public static Texture2D BuildStandaloneIconTexture()
        {
            var tex = new Texture2D(CellSize, CellSize, TextureFormat.RGBA32, false)
            {
                name = IconSpriteName,
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Color32[] pixels = new Color32[CellSize * CellSize];
            PaintSvgMainIcon(pixels, CellSize, 0, CellSize);
            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
        }

        /// <summary>
        /// Rasterizes the exact 801x801 SVG icon with 4x4 supersampling onto a transparent background:
        /// - Linear gradient fill (#76BFED -> #31A5ED -> #1C5E87)
        /// - Outer white stroke (half-width 32 in 801-space, masked outside fill)
        /// - 4 crisp white vertex anchor circles on top
        /// </summary>
        private static void PaintSvgMainIcon(Color32[] atlasPixels, int atlasW, int slot, int size)
        {
            int xOff = slot * size;

            // Gradient line from (173.656, 67.5119) to (661.683, 1126.27)
            Vector2 g0 = new Vector2(173.656f, 67.5119f);
            Vector2 g1 = new Vector2(661.683f, 1126.27f);
            Vector2 gDir = g1 - g0;
            float gLenSq = gDir.sqrMagnitude;

            Color cStop0 = new Color(118f / 255f, 191f / 255f, 237f / 255f, 1f); // #76BFED @ 0.0
            Color cStop1 = new Color(49f / 255f, 165f / 255f, 237f / 255f, 1f);  // #31A5ED @ 0.366493
            Color cStop2 = new Color(28f / 255f, 94f / 255f, 135f / 255f, 1f);   // #1C5E87 @ 0.66321

            const float strokeHalfWidth = 32f; // stroke-width="64" masked outside fill -> 32px outward
            const int ss = 4;
            const float invSs = 1f / ss;
            const float invSamples = 1f / (ss * ss);
            float scale = 801f / size;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float accR = 0f, accG = 0f, accB = 0f, accA = 0f;

                    for (int sy = 0; sy < ss; sy++)
                    {
                        float py = y + (sy + 0.5f) * invSs;
                        // Flip Y: Unity Texture2D y=0 is bottom, SVG y=0 is top
                        float svgY = 801f - py * scale;

                        for (int sx = 0; sx < ss; sx++)
                        {
                            float px = x + (sx + 0.5f) * invSs;
                            float svgX = px * scale;
                            Vector2 p = new Vector2(svgX, svgY);

                            // Layer 3 (topmost): 4 white vertex ellipses/circles
                            bool inDot = false;
                            for (int d = 0; d < SvgDots.Length; d++)
                            {
                                SvgEllipse el = SvgDots[d];
                                float dx = (svgX - el.Cx) / el.Rx;
                                float dy = (svgY - el.Cy) / el.Ry;
                                if (dx * dx + dy * dy <= 1f)
                                {
                                    inDot = true;
                                    break;
                                }
                            }

                            if (inDot)
                            {
                                accR += 1f; accG += 1f; accB += 1f; accA += 1f;
                                continue;
                            }

                            // Layer 1 & 2: Gradient fill inside polygon, outer white stroke outside polygon
                            bool inside = ContainsPoint(p, SvgPolygon);
                            if (inside)
                            {
                                float t = Mathf.Clamp01(Vector2.Dot(p - g0, gDir) / gLenSq);
                                Color gc;
                                if (t <= 0.366493f)
                                {
                                    gc = Color.Lerp(cStop0, cStop1, t / 0.366493f);
                                }
                                else if (t <= 0.66321f)
                                {
                                    gc = Color.Lerp(cStop1, cStop2, (t - 0.366493f) / (0.66321f - 0.366493f));
                                }
                                else
                                {
                                    gc = cStop2;
                                }
                                accR += gc.r; accG += gc.g; accB += gc.b; accA += 1f;
                            }
                            else
                            {
                                float edgeDist = MinDistanceToEdges(p, SvgPolygon);
                                if (edgeDist <= strokeHalfWidth)
                                {
                                    accR += 1f; accG += 1f; accB += 1f; accA += 1f;
                                }
                            }
                        }
                    }

                    float finalA = accA * invSamples;
                    if (finalA <= 0.001f)
                    {
                        atlasPixels[y * atlasW + xOff + x] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        // Un-premultiply RGB so alpha edges stay crisp with zero dark halo
                        float invA = 1f / accA;
                        byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(accR * invA * 255f), 0, 255);
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(accG * invA * 255f), 0, 255);
                        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(accB * invA * 255f), 0, 255);
                        byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(finalA * 255f), 0, 255);
                        atlasPixels[y * atlasW + xOff + x] = new Color32(r, g, b, a);
                    }
                }
            }
        }

        /// <summary>
        /// Hollow polygon outline with bright vertex anchor dots (transparent interior).
        /// </summary>
        private static void PaintOutlineToggleIcon(Color32[] atlasPixels, int atlasW, int slot)
        {
            int xOff = slot * CellSize;
            float invScale = 36f / CellSize;
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * invScale, (y + 0.5f) * invScale);
                    float edgeDist = MinDistanceToEdges(p, BasePentagon36);
                    float vertDist = MinDistanceToVertices(p, BasePentagon36);

                    float alphaVert = SmoothStep(3.1f, 2.1f, vertDist);
                    float alphaEdge = SmoothStep(2.0f, 1.1f, edgeDist);
                    float a = Mathf.Max(alphaVert, alphaEdge);

                    atlasPixels[y * atlasW + xOff + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }

        /// <summary>
        /// Bold typography 'T' glyph + subtle baseline representing district name text.
        /// </summary>
        private static void PaintNameToggleIcon(Color32[] atlasPixels, int atlasW, int slot)
        {
            int xOff = slot * CellSize;
            float invScale = 36f / CellSize;
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * invScale, (y + 0.5f) * invScale);

                    float dTop = DistanceToBox(p, new Vector2(18f, 27.2f), new Vector2(10.8f, 2.0f));
                    float dSerifL = DistanceToBox(p, new Vector2(8.6f, 24.4f), new Vector2(1.4f, 1.8f));
                    float dSerifR = DistanceToBox(p, new Vector2(27.4f, 24.4f), new Vector2(1.4f, 1.8f));
                    float dStem = DistanceToBox(p, new Vector2(18f, 18.6f), new Vector2(2.1f, 8.6f));
                    float dFoot = DistanceToBox(p, new Vector2(18f, 10.6f), new Vector2(4.6f, 1.4f));
                    float dUnderline = DistanceToBox(p, new Vector2(18f, 6.2f), new Vector2(10.5f, 1.0f));

                    float dGlyph = Mathf.Min(Mathf.Min(dTop, dStem), Mathf.Min(Mathf.Min(dSerifL, dSerifR), dFoot));
                    float aGlyph = SmoothStep(0.7f, -0.15f, dGlyph);
                    float aLine = SmoothStep(0.7f, -0.15f, dUnderline) * 0.70f;
                    float a = Mathf.Max(aGlyph, aLine);

                    atlasPixels[y * atlasW + xOff + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }

        /// <summary>
        /// Solid filled polygon representing district color infill.
        /// </summary>
        private static void PaintFillToggleIcon(Color32[] atlasPixels, int atlasW, int slot)
        {
            int xOff = slot * CellSize;
            float invScale = 36f / CellSize;
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * invScale, (y + 0.5f) * invScale);
                    bool inside = ContainsPoint(p, BasePentagon36);
                    float edgeDist = MinDistanceToEdges(p, BasePentagon36);
                    float signedDist = inside ? -edgeDist : edgeDist;

                    float a = SmoothStep(0.8f, -0.2f, signedDist);
                    byte alphaByte = (byte)Mathf.RoundToInt(a * 245f);
                    atlasPixels[y * atlasW + xOff + x] = new Color32(255, 255, 255, alphaByte);
                }
            }
        }

        /// <summary>
        /// Policy scroll/checklist card icon representing floating district policy icons.
        /// </summary>
        private static void PaintPolicyToggleIcon(Color32[] atlasPixels, int atlasW, int slot)
        {
            int xOff = slot * CellSize;
            float invScale = 36f / CellSize;
            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * invScale, (y + 0.5f) * invScale);

                    float dOuter = DistanceToBox(p, new Vector2(18f, 18f), new Vector2(9.5f, 11.5f));
                    float dInner = DistanceToBox(p, new Vector2(18f, 18f), new Vector2(7.3f, 9.3f));
                    float frameAlpha = SmoothStep(0.7f, -0.15f, dOuter) * SmoothStep(-0.15f, 0.7f, dInner);

                    float dL1 = DistanceToBox(p, new Vector2(19.6f, 23.0f), new Vector2(4.4f, 1.1f));
                    float dL2 = DistanceToBox(p, new Vector2(19.6f, 18.0f), new Vector2(4.4f, 1.1f));
                    float dL3 = DistanceToBox(p, new Vector2(19.6f, 13.0f), new Vector2(4.4f, 1.1f));

                    float dB1 = Vector2.Distance(p, new Vector2(13.0f, 23.0f)) - 1.4f;
                    float dB2 = Vector2.Distance(p, new Vector2(13.0f, 18.0f)) - 1.4f;
                    float dB3 = Vector2.Distance(p, new Vector2(13.0f, 13.0f)) - 1.4f;

                    float dLines = Mathf.Min(Mathf.Min(dL1, dL2), dL3);
                    float dBullets = Mathf.Min(Mathf.Min(dB1, dB2), dB3);
                    float contentAlpha = SmoothStep(0.65f, -0.15f, Mathf.Min(dLines, dBullets));

                    float a = Mathf.Max(frameAlpha, contentAlpha);
                    atlasPixels[y * atlasW + xOff + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }

        /// <summary>
        /// Crisp anti-aliased checkmark (tick) icon for selected dropdown items.
        /// </summary>
        private static void PaintCheckmarkIcon(Color32[] atlasPixels, int atlasW, int slot)
        {
            int xOff = slot * CellSize;
            float invScale = 36f / CellSize;
            Vector2 p0 = new Vector2(8.0f, 17.5f);
            Vector2 p1 = new Vector2(14.8f, 10.5f);
            Vector2 p2 = new Vector2(28.0f, 25.5f);

            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * invScale, (y + 0.5f) * invScale);
                    float d1 = DistanceToSegment(p, p0, p1);
                    float d2 = DistanceToSegment(p, p1, p2);
                    float d = Mathf.Min(d1, d2);
                    float a = SmoothStep(3.1f, 2.0f, d);
                    atlasPixels[y * atlasW + xOff + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }

        /// <summary>
        /// Crisp downward-pointing chevron icon for dropdown buttons.
        /// </summary>
        private static void PaintDropdownChevronIcon(Color32[] atlasPixels, int atlasW, int slot)
        {
            int xOff = slot * CellSize;
            float invScale = 36f / CellSize;
            Vector2 p0 = new Vector2(9.5f, 22.5f);
            Vector2 p1 = new Vector2(18.0f, 13.0f);
            Vector2 p2 = new Vector2(26.5f, 22.5f);

            for (int y = 0; y < CellSize; y++)
            {
                for (int x = 0; x < CellSize; x++)
                {
                    Vector2 p = new Vector2((x + 0.5f) * invScale, (y + 0.5f) * invScale);
                    float d1 = DistanceToSegment(p, p0, p1);
                    float d2 = DistanceToSegment(p, p1, p2);
                    float d = Mathf.Min(d1, d2);
                    float a = SmoothStep(2.8f, 1.8f, d);
                    atlasPixels[y * atlasW + xOff + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
        }

        private static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float lenSq = ab.sqrMagnitude;
            float t = lenSq > 1e-5f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
            return Vector2.Distance(p, a + ab * t);
        }

        private static float DistanceToBox(Vector2 p, Vector2 center, Vector2 halfSize)
        {
            Vector2 d = new Vector2(Mathf.Abs(p.x - center.x) - halfSize.x, Mathf.Abs(p.y - center.y) - halfSize.y);
            float outDist = new Vector2(Mathf.Max(d.x, 0f), Mathf.Max(d.y, 0f)).magnitude;
            float inDist = Mathf.Min(Mathf.Max(d.x, d.y), 0f);
            return outDist + inDist;
        }

        private static float SmoothStep(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        private static bool ContainsPoint(Vector2 p, Vector2[] poly)
        {
            bool inside = false;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                if ((poly[i].y > p.y) != (poly[j].y > p.y) &&
                    p.x < (poly[j].x - poly[i].x) * (p.y - poly[i].y) / (poly[j].y - poly[i].y) + poly[i].x)
                {
                    inside = !inside;
                }
            }
            return inside;
        }

        private static float MinDistanceToVertices(Vector2 p, Vector2[] poly)
        {
            float best = float.MaxValue;
            for (int i = 0; i < poly.Length; i++)
            {
                float d = Vector2.Distance(p, poly[i]);
                if (d < best) best = d;
            }
            return best;
        }

        private static float MinDistanceToEdges(Vector2 p, Vector2[] poly)
        {
            float best = float.MaxValue;
            for (int i = 0, j = poly.Length - 1; i < poly.Length; j = i++)
            {
                Vector2 a = poly[j];
                Vector2 b = poly[i];
                Vector2 ab = b - a;
                float lenSq = ab.sqrMagnitude;
                float t = lenSq > 1e-5f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / lenSq) : 0f;
                float d = Vector2.Distance(p, a + ab * t);
                if (d < best) best = d;
            }
            return best;
        }
    }
}
