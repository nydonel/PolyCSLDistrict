using System;
using ColossalFramework.UI;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Self-contained interactive 2D HSV Color Picker (Saturation/Value square + Rainbow Hue bar)
    /// rendered via procedural Texture2D UITextureSprites.
    /// </summary>
    public sealed class HsvColorPickerControl
    {
        private const int SvTexSize = 64;
        private const int HueTexWidth = 128;

        private readonly UIView _view;
        private readonly UITextureSprite _svSprite;
        private readonly UITextureSprite _hueSprite;
        private readonly UISprite _svCursor;
        private readonly UISprite _hueCursor;
        private readonly Texture2D _svTexture;
        private readonly Texture2D _hueTexture;
        private readonly Color32[] _svPixels = new Color32[SvTexSize * SvTexSize];

        private float _h; // 0..1
        private float _s = 0.75f; // 0..1
        private float _v = 0.95f; // 0..1
        private bool _draggingSv;
        private bool _draggingHue;

        public event Action<Color32> OnColorChanged;

        public HsvColorPickerControl(UIView view, UIPanel parent, float x, float y, float width, float svHeight)
        {
            _view = view;

            _svTexture = new Texture2D(SvTexSize, SvTexSize, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            _hueTexture = new Texture2D(HueTexWidth, 1, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            BuildHueTexture();

            // 2D Saturation x Value square
            _svSprite = parent.AddUIComponent<UITextureSprite>();
            _svSprite.name = "PolyHsvSvSquare";
            _svSprite.texture = _svTexture;
            _svSprite.size = new Vector2(width, svHeight);
            _svSprite.relativePosition = new Vector3(x, y);
            _svSprite.isInteractive = true;

            _svCursor = _svSprite.AddUIComponent<UISprite>();
            _svCursor.atlas = view.defaultAtlas;
            _svCursor.spriteName = "GenericPanel";
            _svCursor.size = new Vector2(8f, 8f);
            _svCursor.color = new Color32(255, 255, 255, 255);
            _svCursor.isInteractive = false;

            // Rainbow Hue strip below SV square
            _hueSprite = parent.AddUIComponent<UITextureSprite>();
            _hueSprite.name = "PolyHsvHueBar";
            _hueSprite.texture = _hueTexture;
            _hueSprite.size = new Vector2(width, 14f);
            _hueSprite.relativePosition = new Vector3(x, y + svHeight + 6f);
            _hueSprite.isInteractive = true;

            _hueCursor = _hueSprite.AddUIComponent<UISprite>();
            _hueCursor.atlas = view.defaultAtlas;
            _hueCursor.spriteName = "GenericPanel";
            _hueCursor.size = new Vector2(4f, 16f);
            _hueCursor.color = new Color32(255, 255, 255, 255);
            _hueCursor.isInteractive = false;

            WireSvEvents();
            WireHueEvents();
            RebuildSvTexture();
            UpdateCursors();
        }

        public Color32 CurrentColor => HsvToRgb(_h, _s, _v);

        public void SetColor(Color32 color, bool notify = false)
        {
            RgbToHsv(color, out float h, out float s, out float v);
            if (s > 0.01f) _h = h;
            _s = s;
            _v = v;
            RebuildSvTexture();
            UpdateCursors();
            if (notify) RaiseChanged();
        }

        public void DestroyTextures()
        {
            if (_svTexture != null) UnityEngine.Object.Destroy(_svTexture);
            if (_hueTexture != null) UnityEngine.Object.Destroy(_hueTexture);
        }

        private void WireSvEvents()
        {
            _svSprite.eventMouseDown += (c, p) =>
            {
                if (!p.buttons.IsFlagSet(UIMouseButton.Left)) return;
                _draggingSv = true;
                SampleSvFromMouse(p.position);
            };
            _svSprite.eventMouseMove += (c, p) =>
            {
                if (!_draggingSv) return;
                if (!p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    _draggingSv = false;
                    return;
                }
                SampleSvFromMouse(p.position);
            };
            _svSprite.eventMouseUp += (c, p) => _draggingSv = false;
        }

        private void WireHueEvents()
        {
            _hueSprite.eventMouseDown += (c, p) =>
            {
                if (!p.buttons.IsFlagSet(UIMouseButton.Left)) return;
                _draggingHue = true;
                SampleHueFromMouse(p.position);
            };
            _hueSprite.eventMouseMove += (c, p) =>
            {
                if (!_draggingHue) return;
                if (!p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    _draggingHue = false;
                    return;
                }
                SampleHueFromMouse(p.position);
            };
            _hueSprite.eventMouseUp += (c, p) => _draggingHue = false;
        }

        private void SampleSvFromMouse(Vector2 screenPos)
        {
            if (_view == null || _svSprite == null) return;
            Vector2 gui = _view.ScreenPointToGUI(screenPos);
            Vector3 abs = _svSprite.absolutePosition;
            _s = Mathf.Clamp01((gui.x - abs.x) / _svSprite.width);
            _v = Mathf.Clamp01(1f - (gui.y - abs.y) / _svSprite.height);
            UpdateCursors();
            RaiseChanged();
        }

        private void SampleHueFromMouse(Vector2 screenPos)
        {
            if (_view == null || _hueSprite == null) return;
            Vector2 gui = _view.ScreenPointToGUI(screenPos);
            Vector3 abs = _hueSprite.absolutePosition;
            _h = Mathf.Clamp01((gui.x - abs.x) / _hueSprite.width);
            RebuildSvTexture();
            UpdateCursors();
            RaiseChanged();
        }

        private void BuildHueTexture()
        {
            Color32[] pixels = new Color32[HueTexWidth];
            for (int x = 0; x < HueTexWidth; x++)
            {
                float h = x / (float)(HueTexWidth - 1);
                pixels[x] = HsvToRgb(h, 1f, 1f);
            }
            _hueTexture.SetPixels32(pixels);
            _hueTexture.Apply(false, false);
        }

        private void RebuildSvTexture()
        {
            for (int y = 0; y < SvTexSize; y++)
            {
                float v = y / (float)(SvTexSize - 1);
                int row = y * SvTexSize;
                for (int x = 0; x < SvTexSize; x++)
                {
                    float s = x / (float)(SvTexSize - 1);
                    _svPixels[row + x] = HsvToRgb(_h, s, v);
                }
            }
            _svTexture.SetPixels32(_svPixels);
            _svTexture.Apply(false, false);
        }

        private void UpdateCursors()
        {
            if (_svCursor != null && _svSprite != null)
            {
                float cx = _s * _svSprite.width - _svCursor.width * 0.5f;
                float cy = (1f - _v) * _svSprite.height - _svCursor.height * 0.5f;
                _svCursor.relativePosition = new Vector3(cx, cy);
                _svCursor.color = _v > 0.65f && _s < 0.4f ? new Color32(20, 20, 20, 255) : new Color32(255, 255, 255, 255);
            }

            if (_hueCursor != null && _hueSprite != null)
            {
                float hx = _h * _hueSprite.width - _hueCursor.width * 0.5f;
                _hueCursor.relativePosition = new Vector3(hx, -1f);
            }
        }

        private void RaiseChanged()
        {
            Action<Color32> handler = OnColorChanged;
            if (handler != null) handler(CurrentColor);
        }

        public static Color32 HsvToRgb(float h, float s, float v)
        {
            h = (h % 1f + 1f) % 1f;
            float r = v, g = v, b = v;
            if (s > 1e-5f)
            {
                float sector = h * 6f;
                int i = Mathf.FloorToInt(sector);
                float f = sector - i;
                float p = v * (1f - s);
                float q = v * (1f - s * f);
                float t = v * (1f - s * (1f - f));
                switch (i % 6)
                {
                    case 0: r = v; g = t; b = p; break;
                    case 1: r = q; g = v; b = p; break;
                    case 2: r = p; g = v; b = t; break;
                    case 3: r = p; g = q; b = v; break;
                    case 4: r = t; g = p; b = v; break;
                    default: r = v; g = p; b = q; break;
                }
            }
            return new Color32(
                (byte)Mathf.Clamp(Mathf.RoundToInt(r * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(g * 255f), 0, 255),
                (byte)Mathf.Clamp(Mathf.RoundToInt(b * 255f), 0, 255),
                255);
        }

        public static void RgbToHsv(Color32 c, out float h, out float s, out float v)
        {
            float r = c.r / 255f;
            float g = c.g / 255f;
            float b = c.b / 255f;
            float max = Mathf.Max(r, Mathf.Max(g, b));
            float min = Mathf.Min(r, Mathf.Min(g, b));
            float delta = max - min;

            v = max;
            s = max > 1e-5f ? (delta / max) : 0f;

            if (delta <= 1e-5f)
            {
                h = 0f;
            }
            else if (max == r)
            {
                h = ((g - b) / delta) % 6f;
                if (h < 0f) h += 6f;
                h /= 6f;
            }
            else if (max == g)
            {
                h = (((b - r) / delta) + 2f) / 6f;
            }
            else
            {
                h = (((r - g) / delta) + 4f) / 6f;
            }
        }
    }
}
