using ColossalFramework.UI;
using PolyDistrict.Stats;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Anti-aliased procedural donut/pie chart rendered into a reusable RGBA32 Texture2D
    /// displayed via UITextureSprite. Re-rasterizes only when slice counts change.
    /// </summary>
    public sealed class ProceduralPieChart
    {
        private const int TexSize = 160;
        private const int Supersample = 4;
        private const float OuterRadius = TexSize * 0.47f;
        private const float InnerRadius = TexSize * 0.27f;
        private const float DividerHalfWidthPx = 0.85f;

        private static readonly Color32 EmptyRingColor = new Color32(62, 72, 84, 190);
        private static readonly Color32 DividerColor = new Color32(34, 40, 48, 255);

        private readonly UITextureSprite _sprite;
        private readonly UILabel _centerPrimaryLabel;
        private readonly UILabel _centerSecondaryLabel;
        private readonly Texture2D _texture;
        private readonly Color32[] _pixels = new Color32[TexSize * TexSize];
        private readonly Color32[] _sliceColors;

        private int[] _lastCounts;
        private bool _hasRendered;

        public ProceduralPieChart(
            UIView view,
            UIPanel parent,
            float x,
            float y,
            float displaySize,
            Color32[] sliceColors)
        {
            _sliceColors = sliceColors ?? new Color32[0];

            _texture = new Texture2D(TexSize, TexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            _sprite = parent.AddUIComponent<UITextureSprite>();
            _sprite.name = "PolyDistrictBuildingPieChart";
            _sprite.texture = _texture;
            _sprite.size = new Vector2(displaySize, displaySize);
            _sprite.relativePosition = new Vector3(x, y);
            _sprite.isInteractive = false;

            _centerPrimaryLabel = _sprite.AddUIComponent<UILabel>();
            _centerPrimaryLabel.atlas = view.defaultAtlas;
            _centerPrimaryLabel.font = view.defaultFont;
            _centerPrimaryLabel.autoSize = false;
            _centerPrimaryLabel.size = new Vector2(displaySize * 0.56f, 22f);
            _centerPrimaryLabel.relativePosition = new Vector3(displaySize * 0.22f, displaySize * 0.5f - 16f);
            _centerPrimaryLabel.textAlignment = UIHorizontalAlignment.Center;
            _centerPrimaryLabel.verticalAlignment = UIVerticalAlignment.Middle;
            _centerPrimaryLabel.textScale = 0.95f;
            _centerPrimaryLabel.textColor = new Color32(236, 244, 252, 255);
            _centerPrimaryLabel.isInteractive = false;

            _centerSecondaryLabel = _sprite.AddUIComponent<UILabel>();
            _centerSecondaryLabel.atlas = view.defaultAtlas;
            _centerSecondaryLabel.font = view.defaultFont;
            _centerSecondaryLabel.autoSize = false;
            _centerSecondaryLabel.size = new Vector2(displaySize * 0.56f, 16f);
            _centerSecondaryLabel.relativePosition = new Vector3(displaySize * 0.22f, displaySize * 0.5f + 4f);
            _centerSecondaryLabel.textAlignment = UIHorizontalAlignment.Center;
            _centerSecondaryLabel.verticalAlignment = UIVerticalAlignment.Middle;
            _centerSecondaryLabel.textScale = 0.62f;
            _centerSecondaryLabel.textColor = new Color32(154, 174, 194, 255);
            _centerSecondaryLabel.isInteractive = false;

            SetData(new int[_sliceColors.Length]);
        }

        public void SetData(int[] counts)
        {
            if (counts == null) counts = new int[0];

            if (_hasRendered && CountsMatch(counts, _lastCounts))
            {
                return;
            }

            _lastCounts = new int[counts.Length];
            long total = 0;
            int nonZeroSlices = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                int v = counts[i] > 0 ? counts[i] : 0;
                _lastCounts[i] = v;
                total += v;
                if (v > 0) nonZeroSlices++;
            }

            _hasRendered = true;

            if (total <= 0)
            {
                RenderEmptyRing();
                _centerPrimaryLabel.text = "0";
                _centerSecondaryLabel.text = "zoned";
            }
            else
            {
                float[] sliceEnds = DistrictStatsCalculator.ComputeNormalizedSlices(_lastCounts);
                RenderSlices(_lastCounts, sliceEnds, nonZeroSlices > 1);
                _centerPrimaryLabel.text = DistrictStatsCalculator.FormatPopulation((int)total);
                _centerSecondaryLabel.text = total == 1 ? "building" : "zoned";
            }
        }

        public void DestroyTexture()
        {
            if (_texture != null)
            {
                Object.Destroy(_texture);
            }
        }

        private void RenderEmptyRing()
        {
            const float center = TexSize * 0.5f;
            const float invSs = 1f / Supersample;
            const float invSamples = 1f / (Supersample * Supersample);
            const float outerSq = OuterRadius * OuterRadius;
            const float innerSq = InnerRadius * InnerRadius;
            const float maxCheckSq = (OuterRadius + 1.5f) * (OuterRadius + 1.5f);
            const float minCheckSq = (InnerRadius - 1.5f) * (InnerRadius - 1.5f);

            for (int y = 0; y < TexSize; y++)
            {
                int row = y * TexSize;
                float dyCenter = (y + 0.5f) - center;
                for (int x = 0; x < TexSize; x++)
                {
                    float dxCenter = (x + 0.5f) - center;
                    float distSqCenter = dxCenter * dxCenter + dyCenter * dyCenter;
                    if (distSqCenter > maxCheckSq || distSqCenter < minCheckSq)
                    {
                        _pixels[row + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    int hits = 0;
                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        float dy = (y + (sy + 0.5f) * invSs) - center;
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            float dx = (x + (sx + 0.5f) * invSs) - center;
                            float rSq = dx * dx + dy * dy;
                            if (rSq <= outerSq && rSq >= innerSq)
                            {
                                hits++;
                            }
                        }
                    }

                    if (hits == 0)
                    {
                        _pixels[row + x] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        byte alpha = (byte)Mathf.Clamp(Mathf.RoundToInt(EmptyRingColor.a * (hits * invSamples)), 0, 255);
                        _pixels[row + x] = new Color32(EmptyRingColor.r, EmptyRingColor.g, EmptyRingColor.b, alpha);
                    }
                }
            }

            _texture.SetPixels32(_pixels);
            _texture.Apply(false, false);
        }

        private void RenderSlices(int[] counts, float[] sliceEnds, bool drawDividers)
        {
            const float center = TexSize * 0.5f;
            const float invSs = 1f / Supersample;
            const float invSamples = 1f / (Supersample * Supersample);
            const float outerSq = OuterRadius * OuterRadius;
            const float innerSq = InnerRadius * InnerRadius;
            const float maxCheckSq = (OuterRadius + 1.5f) * (OuterRadius + 1.5f);
            const float minCheckSq = (InnerRadius - 1.5f) * (InnerRadius - 1.5f);
            const float twoPi = Mathf.PI * 2f;
            const float invTwoPi = 1f / twoPi;

            int sliceCount = counts.Length;

            for (int y = 0; y < TexSize; y++)
            {
                int row = y * TexSize;
                float dyCenter = (y + 0.5f) - center;
                for (int x = 0; x < TexSize; x++)
                {
                    float dxCenter = (x + 0.5f) - center;
                    float distSqCenter = dxCenter * dxCenter + dyCenter * dyCenter;
                    if (distSqCenter > maxCheckSq || distSqCenter < minCheckSq)
                    {
                        _pixels[row + x] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    float accR = 0f;
                    float accG = 0f;
                    float accB = 0f;
                    float accA = 0f;

                    for (int sy = 0; sy < Supersample; sy++)
                    {
                        float dy = (y + (sy + 0.5f) * invSs) - center;
                        for (int sx = 0; sx < Supersample; sx++)
                        {
                            float dx = (x + (sx + 0.5f) * invSs) - center;
                            float rSq = dx * dx + dy * dy;
                            if (rSq > outerSq || rSq < innerSq) continue;

                            // Clockwise angle from 12 o'clock (+Y in Unity Texture2D space)
                            float angle = Mathf.Atan2(dx, dy);
                            if (angle < 0f) angle += twoPi;
                            float norm = angle * invTwoPi;

                            Color32 sampleColor = EmptyRingColor;
                            bool onDivider = false;

                            if (drawDividers)
                            {
                                float dist = Mathf.Sqrt(rSq);
                                float normHalfWidth = DividerHalfWidthPx / (twoPi * dist);
                                if (CircularNormDistance(norm, 0f) <= normHalfWidth)
                                {
                                    onDivider = true;
                                }
                                else
                                {
                                    for (int s = 0; s < sliceCount; s++)
                                    {
                                        if (counts[s] <= 0) continue;
                                        if (CircularNormDistance(norm, sliceEnds[s]) <= normHalfWidth)
                                        {
                                            onDivider = true;
                                            break;
                                        }
                                    }
                                }
                            }

                            if (onDivider)
                            {
                                sampleColor = DividerColor;
                            }
                            else
                            {
                                for (int s = 0; s < sliceCount; s++)
                                {
                                    if (counts[s] <= 0) continue;
                                    if (norm <= sliceEnds[s] || s == sliceCount - 1)
                                    {
                                        sampleColor = s < _sliceColors.Length ? _sliceColors[s] : EmptyRingColor;
                                        break;
                                    }
                                }
                            }

                            float a = sampleColor.a / 255f;
                            accR += (sampleColor.r / 255f) * a;
                            accG += (sampleColor.g / 255f) * a;
                            accB += (sampleColor.b / 255f) * a;
                            accA += a;
                        }
                    }

                    float finalA = accA * invSamples;
                    if (finalA <= 0.002f)
                    {
                        _pixels[row + x] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        float invA = 1f / accA;
                        byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(accR * invA * 255f), 0, 255);
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(accG * invA * 255f), 0, 255);
                        byte b = (byte)Mathf.Clamp(Mathf.RoundToInt(accB * invA * 255f), 0, 255);
                        byte a = (byte)Mathf.Clamp(Mathf.RoundToInt(finalA * 255f), 0, 255);
                        _pixels[row + x] = new Color32(r, g, b, a);
                    }
                }
            }

            _texture.SetPixels32(_pixels);
            _texture.Apply(false, false);
        }

        private static float CircularNormDistance(float a, float b)
        {
            float d = Mathf.Abs(a - b);
            return d > 0.5f ? (1f - d) : d;
        }

        private static bool CountsMatch(int[] a, int[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                int av = a[i] > 0 ? a[i] : 0;
                if (av != b[i]) return false;
            }
            return true;
        }
    }
}
