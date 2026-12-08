using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;

namespace PolyDistrict.Rendering
{
    /// <summary>
    /// Discovers and resolves all built-in UnityEngine.Font and UIFont assets loaded by Cities: Skylines.
    /// Any dynamically wrapped UIDynamicFont always receives its own isolated Material instance so it
    /// can NEVER overwrite the game's shared UIView.defaultFont material texture.
    /// </summary>
    public static class GameFontCatalog
    {
        public const string DefaultFontLabel = "Default (GUI)";
        private const string WrappedPrefix = "PolyDistrictFont_";

        private sealed class WrappedFontEntry
        {
            public UIDynamicFont Font;
            public Material Material;
        }

        private static string[] _cachedNames;
        private static readonly Dictionary<string, Font> _fontsByName = new Dictionary<string, Font>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, UIFont> _uiFontsByName = new Dictionary<string, UIFont>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, WrappedFontEntry> _wrappedFonts = new Dictionary<string, WrappedFontEntry>(StringComparer.OrdinalIgnoreCase);

        public static void Refresh()
        {
            CleanupWrappedFonts();
            _fontsByName.Clear();
            _uiFontsByName.Clear();
            var names = new List<string>();

            Font[] loadedFonts = Resources.FindObjectsOfTypeAll<Font>();
            if (loadedFonts != null)
            {
                for (int i = 0; i < loadedFonts.Length; i++)
                {
                    AddCandidate(loadedFonts[i], names);
                }
            }

            UIDynamicFont[] uiDynamicFonts = Resources.FindObjectsOfTypeAll<UIDynamicFont>();
            if (uiDynamicFonts != null)
            {
                for (int i = 0; i < uiDynamicFonts.Length; i++)
                {
                    UIDynamicFont udf = uiDynamicFonts[i];
                    if (udf == null) continue;
                    if (!string.IsNullOrEmpty(udf.name) && udf.name.StartsWith(WrappedPrefix, StringComparison.Ordinal))
                    {
                        continue;
                    }

                    if (!string.IsNullOrEmpty(udf.name) && !_uiFontsByName.ContainsKey(udf.name.Trim()))
                    {
                        _uiFontsByName[udf.name.Trim()] = udf;
                    }
                    if (udf.baseFont != null)
                    {
                        string baseName = udf.baseFont.name != null ? udf.baseFont.name.Trim() : string.Empty;
                        if (baseName.Length > 0 && !_uiFontsByName.ContainsKey(baseName))
                        {
                            _uiFontsByName[baseName] = udf;
                        }
                        AddCandidate(udf.baseFont, names);
                    }
                }
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            names.Insert(0, DefaultFontLabel);
            _cachedNames = names.ToArray();

            Debug.Log("[PolyDistrict] Discovered " + (_cachedNames.Length - 1) + " built-in game fonts.");
        }

        public static void CleanupWrappedFonts()
        {
            foreach (KeyValuePair<string, WrappedFontEntry> kv in _wrappedFonts)
            {
                WrappedFontEntry entry = kv.Value;
                if (entry == null) continue;
                if (entry.Font != null)
                {
                    UnityEngine.Object.Destroy(entry.Font);
                }
                if (entry.Material != null)
                {
                    UnityEngine.Object.Destroy(entry.Material);
                }
            }
            _wrappedFonts.Clear();
        }

        public static string[] GetFontNames()
        {
            if (_cachedNames == null || _cachedNames.Length <= 1)
            {
                Refresh();
            }
            return _cachedNames ?? new[] { DefaultFontLabel };
        }

        public static Font ResolveFont(string fontName)
        {
            if (string.IsNullOrEmpty(fontName) ||
                string.Equals(fontName, DefaultFontLabel, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            if (_fontsByName.Count == 0)
            {
                Refresh();
            }

            if (_fontsByName.TryGetValue(fontName, out Font found) && found != null)
            {
                return found;
            }
            return null;
        }

        public static UIFont ResolveUIFont(string fontName, UIView view)
        {
            UIFont fallback = view != null ? view.defaultFont : null;
            if (string.IsNullOrEmpty(fontName) ||
                string.Equals(fontName, DefaultFontLabel, StringComparison.OrdinalIgnoreCase))
            {
                return fallback;
            }

            if (_fontsByName.Count == 0 && _uiFontsByName.Count == 0)
            {
                Refresh();
            }

            if (_uiFontsByName.TryGetValue(fontName, out UIFont existingUiFont) && existingUiFont != null)
            {
                return existingUiFont;
            }

            if (_wrappedFonts.TryGetValue(fontName, out WrappedFontEntry cached) && cached != null && cached.Font != null)
            {
                return cached.Font;
            }

            Font rawFont = ResolveFont(fontName);
            if (rawFont != null && fallback is UIDynamicFont template)
            {
                Material templateMat = template.material;
                Material isolatedMat = null;
                if (templateMat != null)
                {
                    isolatedMat = new Material(templateMat);
                }
                else if (template.shader != null)
                {
                    isolatedMat = new Material(template.shader);
                }

                if (isolatedMat == null)
                {
                    return fallback;
                }

                isolatedMat.hideFlags = HideFlags.DontSave;

                UIDynamicFont clone = UnityEngine.Object.Instantiate(template) as UIDynamicFont;
                if (clone == null)
                {
                    UnityEngine.Object.Destroy(isolatedMat);
                    return fallback;
                }

                clone.name = WrappedPrefix + fontName;
                clone.hideFlags = HideFlags.DontSave;

                // CRITICAL: Assign isolated Material BEFORE touching baseFont.
                // UIDynamicFont.get_material writes m_BaseFont.material.mainTexture into m_Material;
                // sharing template.material would corrupt every UILabel/UIButton in the game.
                clone.material = isolatedMat;
                if (ReferenceEquals(clone.material, templateMat))
                {
                    Debug.LogWarning("[PolyDistrict] Refused to bind font '" + fontName + "' because material was not isolated.");
                    UnityEngine.Object.Destroy(clone);
                    UnityEngine.Object.Destroy(isolatedMat);
                    return fallback;
                }

                clone.baseFont = rawFont;
                _wrappedFonts[fontName] = new WrappedFontEntry { Font = clone, Material = isolatedMat };
                return clone;
            }

            return fallback;
        }

        public static int GetIndexForName(string fontName)
        {
            string[] names = GetFontNames();
            if (string.IsNullOrEmpty(fontName)) return 0;
            for (int i = 0; i < names.Length; i++)
            {
                if (string.Equals(names[i], fontName, StringComparison.OrdinalIgnoreCase))
                {
                    return i;
                }
            }
            return 0;
        }

        private static void AddCandidate(Font font, List<string> names)
        {
            if (font == null || string.IsNullOrEmpty(font.name)) return;
            string trimmed = font.name.Trim();
            if (trimmed.Length == 0) return;
            if (_fontsByName.ContainsKey(trimmed)) return;

            _fontsByName[trimmed] = font;
            names.Add(trimmed);
        }
    }
}
