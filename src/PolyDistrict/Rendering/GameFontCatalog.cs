using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using UnityEngine;

namespace PolyDistrict.Rendering
{
    /// <summary>
    /// Discovers and resolves all built-in UnityEngine.Font assets loaded by Cities: Skylines.
    /// </summary>
    public static class GameFontCatalog
    {
        public const string DefaultFontLabel = "Default (GUI)";

        private static string[] _cachedNames;
        private static readonly Dictionary<string, Font> _fontsByName = new Dictionary<string, Font>(StringComparer.OrdinalIgnoreCase);

        public static void Refresh()
        {
            _fontsByName.Clear();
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
                    if (uiDynamicFonts[i] != null && uiDynamicFonts[i].baseFont != null)
                    {
                        AddCandidate(uiDynamicFonts[i].baseFont, names);
                    }
                }
            }

            names.Sort(StringComparer.OrdinalIgnoreCase);
            names.Insert(0, DefaultFontLabel);
            _cachedNames = names.ToArray();

            Debug.Log("[PolyDistrict] Discovered " + (_cachedNames.Length - 1) + " built-in game fonts.");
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
