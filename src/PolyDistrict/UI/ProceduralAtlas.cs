using ColossalFramework.UI;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Procedurally generates the polygon toolbar icon UITextureAtlas in memory so no external PNG assets are required.
    /// </summary>
    public static class ProceduralAtlas
    {
        public const string IconSpriteName = "PolyZonesIcon";

        private static UITextureAtlas _atlas;

        public static UITextureAtlas GetOrCreate()
        {
            if (_atlas != null) return _atlas;

            const int size = 36;
            Texture2D tex = BuildPolygonIconTexture(size);

            _atlas = ScriptableObject.CreateInstance<UITextureAtlas>();
            _atlas.name = "PolyDistrictAtlas";
            _atlas.material = new Material(Shader.Find("UI/Default UI Shader"));
            _atlas.material.mainTexture = tex;

            var sprite = new UITextureAtlas.SpriteInfo
            {
                name = IconSpriteName,
                texture = tex,
                region = new Rect(0f, 0f, 1f, 1f)
            };

            _atlas.AddSprite(sprite);
            _atlas.RebuildIndexes();
            return _atlas;
        }

        private static Texture2D BuildPolygonIconTexture(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };

            Vector2[] poly =
            {
                new Vector2(8f, 9f),
                new Vector2(26f, 7f),
                new Vector2(30f, 20f),
                new Vector2(20f, 29f),
                new Vector2(7f, 22f)
            };

            Color32 clear = new Color32(0, 0, 0, 0);
            Color32 fill = new Color32(72, 208, 255, 130);
            Color32 stroke = new Color32(240, 250, 255, 255);
            Color32 vertex = new Color32(255, 255, 255, 255);

            Color32[] pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float minEdgeDist = MinDistanceToEdges(p, poly);
                    float minVertDist = MinDistanceToVertices(p, poly);

                    if (minVertDist <= 2.4f)
                    {
                        pixels[y * size + x] = vertex;
                    }
                    else if (minEdgeDist <= 1.5f)
                    {
                        pixels[y * size + x] = stroke;
                    }
                    else if (ContainsPoint(p, poly))
                    {
                        pixels[y * size + x] = fill;
                    }
                    else
                    {
                        pixels[y * size + x] = clear;
                    }
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply();
            return tex;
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
