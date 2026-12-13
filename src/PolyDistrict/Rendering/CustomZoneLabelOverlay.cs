using System.Collections.Generic;
using ColossalFramework;
using ColossalFramework.UI;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using PolyDistrict.Policies;
using PolyDistrict.UI;
using UnityEngine;

namespace PolyDistrict.Rendering
{
    /// <summary>
    /// Renders floating world-projected zone names, optional district-type subtitles, and
    /// transparent pooled UIView UISprite policy icons inside UIView at the lowest zOrder (-50)
    /// so all game/mod UI panels render cleanly in front of map zone labels and icons.
    /// </summary>
    public sealed class CustomZoneLabelOverlay : MonoBehaviour
    {
        private const string OverlayRootName = "PolyDistrictMapOverlayRoot";
        private const float PolicyIconSize = 24f;
        private const float PolicyIconGap = 3f;
        private const int PolicyIconsPerRow = 8;

        private static GameObject _hostObject;

        private readonly List<SpecializationDefinition> _activeSpecsScratch = new List<SpecializationDefinition>(4);
        private readonly List<PolicyDefinition> _activePoliciesScratch = new List<PolicyDefinition>(16);
        private readonly List<string> _resolvedSpritesScratch = new List<string>(20);
        private readonly List<UILabel> _nameLabelPool = new List<UILabel>(16);
        private readonly List<int> _nameLabelZoneIds = new List<int>(16);
        private readonly List<UILabel> _subLabelPool = new List<UILabel>(16);
        private readonly List<UISprite> _iconPool = new List<UISprite>(32);

        private UIPanel _overlayRoot;
        private string _cachedFontName;
        private UIFont _cachedUiFont;
        private int _hoveredNameSlot = -1;

        public static void Install()
        {
            if (_hostObject != null) return;
            _hostObject = new GameObject("PolyDistrictLabelOverlay");
            _hostObject.AddComponent<CustomZoneLabelOverlay>();
        }

        public static void Uninstall()
        {
            if (_hostObject != null)
            {
                Destroy(_hostObject);
                _hostObject = null;
            }
        }

        private void LateUpdate()
        {
            ModSettings settings = ModSettings.Current;
            bool layerVisible = CustomZoneRenderer.LayerActiveFromTool || settings.AlwaysShowLayer;
            bool anyElementEnabled = settings.ShowLabels || settings.ShowPolicyIcons;

            Camera cam = (layerVisible && anyElementEnabled) ? Camera.main : null;
            CustomZoneData[] zones = (cam != null) ? CustomZoneManager.Instance.ZonesSnapshot : null;
            UIView view = (zones != null && zones.Length > 0) ? UIView.GetAView() : null;
            UITextureAtlas atlas = view != null ? view.defaultAtlas : null;

            if (view == null || atlas == null)
            {
                if (_overlayRoot != null) _overlayRoot.isVisible = false;
                return;
            }

            EnsureOverlayRoot(view);
            if (_overlayRoot == null) return;

            _overlayRoot.isVisible = true;
            if (_overlayRoot.zOrder > 0)
            {
                _overlayRoot.zOrder = -50;
                _overlayRoot.SendToBack();
            }

            UIFont resolvedFont = ResolveCachedUIFont(settings.LabelFontName, view);
            Vector2 uiRes = view.GetScreenResolution();
            float scaleX = uiRes.x / Mathf.Max(1f, Screen.width);
            float scaleY = uiRes.y / Mathf.Max(1f, Screen.height);

            float nameScale = Mathf.Clamp(settings.LabelFontSize, 10, 28) / 16f;
            float subScale = Mathf.Max(9, settings.LabelFontSize - 4) / 16f;
            float iconOpacity = Mathf.Clamp(settings.PolicyIconOpacity, 0.10f, 1.0f);
            bool hasTerrain = Singleton<TerrainManager>.exists;
            bool labelsClickable = CanClickMapLabels();
            if (!labelsClickable) _hoveredNameSlot = -1;

            int usedNames = 0;
            int usedSubs = 0;
            int usedSprites = 0;

            for (int zi = 0; zi < zones.Length; zi++)
            {
                CustomZoneData zone = zones[zi];
                if (!zone.Visible) continue;

                bool drawText = settings.ShowLabels && !string.IsNullOrEmpty(zone.Name);
                bool drawIcons = settings.ShowPolicyIcons && !zone.Policies.IsEmpty;
                if (!drawText && !drawIcons) continue;

                float y = hasTerrain
                    ? Singleton<TerrainManager>.instance.SampleRawHeightSmooth(new Vector3(zone.LabelAnchor.X, 0f, zone.LabelAnchor.Z)) + 4f
                    : 20f;
                Vector3 screen = cam.WorldToScreenPoint(new Vector3(zone.LabelAnchor.X, y, zone.LabelAnchor.Z));
                if (screen.z <= 1f || screen.z > 4500f) continue;

                float screenTopY = Screen.height - screen.y;
                if (screen.x < -200f || screen.x > Screen.width + 200f || screenTopY < -100f || screenTopY > Screen.height + 100f)
                {
                    continue;
                }

                float centerX = screen.x * scaleX;
                float centerY = screenTopY * scaleY;
                float nextY = centerY - PolicyIconSize * 0.5f;

                if (drawText)
                {
                    int nameSlot = usedNames++;
                    UILabel nameLbl = AcquirePooledLabel(_nameLabelPool, nameSlot, atlas, resolvedFont, true);
                    if (nameLbl != null)
                    {
                        while (_nameLabelZoneIds.Count <= nameSlot) _nameLabelZoneIds.Add(-1);
                        _nameLabelZoneIds[nameSlot] = zone.Id;

                        bool isHovered = labelsClickable && _hoveredNameSlot == nameSlot;
                        nameLbl.isInteractive = labelsClickable;
                        nameLbl.text = zone.Name;
                        nameLbl.textScale = nameScale;
                        nameLbl.textColor = isHovered
                            ? new Color32(150, 224, 255, 255)
                            : new Color32(255, 255, 255, 245);
                        Vector2 minSize = nameLbl.CalculateMinimumSize();
                        float lw = Mathf.Max(minSize.x, nameLbl.width);
                        float lh = Mathf.Max(minSize.y, nameLbl.height);
                        float nameTopY = centerY - lh * 0.5f;
                        nameLbl.absolutePosition = new Vector3(centerX - lw * 0.5f, nameTopY);
                        nameLbl.isVisible = true;
                        nextY = nameTopY + lh + 1f;
                    }

                    if (settings.ShowTypeSubLabel)
                    {
                        UILabel subLbl = AcquirePooledLabel(_subLabelPool, usedSubs++, atlas, resolvedFont, false);
                        if (subLbl != null)
                        {
                            subLbl.text = CustomDistrictTypeInfo.GetDisplayName(zone.DistrictType);
                            subLbl.textScale = subScale;
                            subLbl.textColor = new Color32(224, 237, 250, 224);
                            Vector2 minSize = subLbl.CalculateMinimumSize();
                            float sw = Mathf.Max(minSize.x, subLbl.width);
                            float sh = Mathf.Max(minSize.y, subLbl.height);
                            subLbl.absolutePosition = new Vector3(centerX - sw * 0.5f, nextY);
                            subLbl.isVisible = true;
                            nextY += sh + 3f;
                        }
                    }
                }

                if (drawIcons)
                {
                    SpecializationCatalog.CollectActiveSpecializations(zone.Policies, _activeSpecsScratch);
                    PolicyCatalog.CollectActiveDefinitions(zone.Policies, _activePoliciesScratch);
                    _resolvedSpritesScratch.Clear();

                    for (int i = 0; i < _activeSpecsScratch.Count; i++)
                    {
                        string sp = ResolveSpecializationIconSpriteName(atlas, _activeSpecsScratch[i]);
                        if (!string.IsNullOrEmpty(sp)) _resolvedSpritesScratch.Add(sp);
                    }
                    for (int i = 0; i < _activePoliciesScratch.Count; i++)
                    {
                        string sp = ResolveIconSpriteName(atlas, _activePoliciesScratch[i]);
                        if (!string.IsNullOrEmpty(sp)) _resolvedSpritesScratch.Add(sp);
                    }

                    int count = _resolvedSpritesScratch.Count;
                    if (count > 0)
                    {
                        int rows = (count + PolicyIconsPerRow - 1) / PolicyIconsPerRow;
                        for (int r = 0; r < rows; r++)
                        {
                            int start = r * PolicyIconsPerRow;
                            int rowCount = Mathf.Min(PolicyIconsPerRow, count - start);
                            float rowWidth = rowCount * PolicyIconSize + (rowCount - 1) * PolicyIconGap;
                            float rowX = centerX - rowWidth * 0.5f;
                            float rowY = nextY + r * (PolicyIconSize + PolicyIconGap);

                            for (int c = 0; c < rowCount; c++)
                            {
                                string spriteName = _resolvedSpritesScratch[start + c];
                                UISprite sprite = AcquirePooledSprite(usedSprites++, atlas);
                                if (sprite == null) continue;

                                sprite.atlas = atlas;
                                sprite.spriteName = spriteName;
                                sprite.size = new Vector2(PolicyIconSize, PolicyIconSize);
                                sprite.absolutePosition = new Vector3(rowX + c * (PolicyIconSize + PolicyIconGap), rowY);
                                sprite.opacity = iconOpacity;
                                sprite.color = new Color32(255, 255, 255, 255);
                                sprite.isInteractive = false;
                                sprite.isVisible = true;
                            }
                        }
                    }
                }
            }

            HideUnused(_nameLabelPool, usedNames);
            for (int i = usedNames; i < _nameLabelZoneIds.Count; i++)
            {
                _nameLabelZoneIds[i] = -1;
            }
            if (_hoveredNameSlot >= usedNames) _hoveredNameSlot = -1;

            HideUnused(_subLabelPool, usedSubs);
            for (int i = usedSprites; i < _iconPool.Count; i++)
            {
                if (_iconPool[i] != null) _iconPool[i].isVisible = false;
            }
        }

        private void OnDestroy()
        {
            _nameLabelPool.Clear();
            _nameLabelZoneIds.Clear();
            _subLabelPool.Clear();
            _iconPool.Clear();
            _cachedUiFont = null;
            _cachedFontName = null;
            _hoveredNameSlot = -1;

            if (_overlayRoot != null)
            {
                Destroy(_overlayRoot.gameObject);
                _overlayRoot = null;
            }
        }

        private void EnsureOverlayRoot(UIView view)
        {
            if (_overlayRoot != null) return;

            UIComponent existing = view.FindUIComponent<UIPanel>(OverlayRootName);
            if (existing != null) Destroy(existing.gameObject);
            UIComponent legacy = view.FindUIComponent<UIPanel>("PolyDistrictMapPolicyIconsRoot");
            if (legacy != null) Destroy(legacy.gameObject);

            _overlayRoot = view.AddUIComponent(typeof(UIPanel)) as UIPanel;
            if (_overlayRoot == null) return;

            _overlayRoot.name = OverlayRootName;
            _overlayRoot.backgroundSprite = string.Empty;
            _overlayRoot.isInteractive = false;
            _overlayRoot.clipChildren = false;
            _overlayRoot.size = view.GetScreenResolution();
            _overlayRoot.relativePosition = Vector3.zero;
            _overlayRoot.zOrder = -50;
            _overlayRoot.SendToBack();
        }

        private UIFont ResolveCachedUIFont(string fontName, UIView view)
        {
            string normalized = fontName ?? string.Empty;
            if (_cachedUiFont == null || _cachedFontName != normalized)
            {
                _cachedFontName = normalized;
                _cachedUiFont = GameFontCatalog.ResolveUIFont(normalized, view);
            }
            return _cachedUiFont;
        }

        private UILabel AcquirePooledLabel(List<UILabel> pool, int index, UITextureAtlas atlas, UIFont font, bool clickable)
        {
            while (pool.Count <= index)
            {
                if (_overlayRoot == null) return null;
                int capturedSlot = pool.Count;
                UILabel lbl = _overlayRoot.AddUIComponent<UILabel>();
                lbl.atlas = atlas;
                lbl.font = font;
                lbl.autoSize = true;
                lbl.wordWrap = false;
                lbl.textAlignment = UIHorizontalAlignment.Center;
                lbl.isInteractive = false;
                lbl.useDropShadow = true;
                lbl.dropShadowColor = new Color32(0, 0, 0, 215);
                lbl.dropShadowOffset = new Vector2(1.5f, -1.5f);
                lbl.isVisible = false;

                if (clickable)
                {
                    lbl.padding = new RectOffset(4, 4, 2, 2);
                    lbl.eventMouseEnter += (c, p) =>
                    {
                        if (CanClickMapLabels()) _hoveredNameSlot = capturedSlot;
                    };
                    lbl.eventMouseLeave += (c, p) =>
                    {
                        if (_hoveredNameSlot == capturedSlot) _hoveredNameSlot = -1;
                    };
                    lbl.eventClick += (c, p) =>
                    {
                        if (!CanClickMapLabels()) return;
                        if (capturedSlot >= 0 && capturedSlot < _nameLabelZoneIds.Count)
                        {
                            int zoneId = _nameLabelZoneIds[capturedSlot];
                            if (zoneId > 0)
                            {
                                DistrictStatsModal.Open(zoneId);
                                p.Use();
                            }
                        }
                    };
                }

                pool.Add(lbl);
            }

            UILabel existing = pool[index];
            if (existing != null && font != null && existing.font != font)
            {
                existing.font = font;
            }
            return existing;
        }

        private static bool CanClickMapLabels()
        {
            if (UIView.HasModalInput()) return false;
            ToolController tc = ToolsModifierControl.toolController;
            return tc == null || tc.CurrentTool is DefaultTool;
        }

        private UISprite AcquirePooledSprite(int index, UITextureAtlas atlas)
        {
            while (_iconPool.Count <= index)
            {
                if (_overlayRoot == null) return null;
                UISprite s = _overlayRoot.AddUIComponent<UISprite>();
                s.atlas = atlas;
                s.isInteractive = false;
                s.isVisible = false;
                _iconPool.Add(s);
            }
            return _iconPool[index];
        }

        private static void HideUnused(List<UILabel> pool, int startIndex)
        {
            for (int i = startIndex; i < pool.Count; i++)
            {
                if (pool[i] != null)
                {
                    pool[i].isVisible = false;
                    pool[i].isInteractive = false;
                }
            }
        }

        internal static string ResolveIconSpriteName(UITextureAtlas atlas, PolicyDefinition def)
        {
            if (atlas == null || def == null) return string.Empty;
            if (atlas[def.IconNormal] != null) return def.IconNormal;
            if (atlas[def.IconFocused] != null) return def.IconFocused;
            if (atlas[def.IconDisabled] != null) return def.IconDisabled;
            if (atlas["InfoIconPolicies"] != null) return "InfoIconPolicies";
            return atlas["ToolbarIconPolicies"] != null ? "ToolbarIconPolicies" : string.Empty;
        }

        internal static string ResolveSpecializationIconSpriteName(UITextureAtlas atlas, SpecializationDefinition def)
        {
            if (atlas == null || def == null || def.IsGeneric) return string.Empty;
            if (atlas[def.IconNormal] != null) return def.IconNormal;
            if (atlas[def.IconFocused] != null) return def.IconFocused;
            if (atlas[def.IconDisabled] != null) return def.IconDisabled;
            if (atlas["InfoIconPolicies"] != null) return "InfoIconPolicies";
            return atlas["ToolbarIconPolicies"] != null ? "ToolbarIconPolicies" : string.Empty;
        }
    }
}
