using System;
using System.Collections.Generic;
using ColossalFramework.UI;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using PolyDistrict.Policies;
using PolyDistrict.Tools;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Categorized Policies side panel displaying Cities: Skylines built-in IconPolicy* icons
    /// across Services, Taxation, City Planning, and Area / DLC tabs, with building/overlap telemetry.
    /// </summary>
    public static class CustomPoliciesPanel
    {
        private const string PanelName = "PolyDistrictPoliciesPanel";
        private const float PanelWidth = 436f;
        private const float PanelHeight = 492f;

        private sealed class PolicyButtonSlot
        {
            public PolicyDefinition Definition;
            public UIButton Button;
            public UISprite Icon;
            public UILabel Label;
            public bool IsLoaded;
        }

        private static UIPanel _panel;
        private static UILabel _contextLabel;
        private static UILabel _statsLabel;
        private static UILabel _footerSummaryLabel;
        private static UIButton _clearAllBtn;

        private static readonly UIButton[] _tabButtons = new UIButton[4];
        private static UIScrollablePanel _scrollPanel;
        private static UIScrollbar _scrollbar;
        private static readonly List<PolicyButtonSlot> _currentSlots = new List<PolicyButtonSlot>();

        private static PolicyCategory _activeCategory = PolicyCategory.Services;
        private static PolicyCategory _builtCategory = (PolicyCategory)(-1);
        private static bool _userClosedManually;
        private static bool _hasPositionedOnce;
        private static bool _registrySubscribed;

        public static bool IsVisible => _panel != null && _panel.isVisible;

        public static void Install(UIView view)
        {
            if (view == null) return;
            if (_panel != null) return;

            UIComponent existing = view.FindUIComponent<UIPanel>(PanelName);
            if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);

            _panel = view.AddUIComponent(typeof(UIPanel)) as UIPanel;
            if (_panel == null) return;

            _panel.name = PanelName;
            _panel.atlas = view.defaultAtlas;
            _panel.backgroundSprite = _panel.atlas != null && _panel.atlas["MenuPanel2"] != null
                ? "MenuPanel2"
                : "GenericPanel";
            _panel.color = new Color32(42, 49, 58, 246);
            _panel.size = new Vector2(PanelWidth, PanelHeight);
            _panel.zOrder = 102;
            _panel.isInteractive = true;
            _panel.isVisible = false;

            _hasPositionedOnce = false;
            PositionNextToMainPanel(view);

            // Drag handle across header
            UIDragHandle drag = _panel.AddUIComponent<UIDragHandle>();
            drag.target = _panel;
            drag.constrainToScreen = true;
            drag.size = new Vector2(PanelWidth - 38f, 32f);
            drag.relativePosition = new Vector3(0f, 0f);

            UILabel title = CreateLabel(view, _panel, "District Policies", 14f, 8f, 220f, 20f, 0.95f);
            title.textColor = new Color32(220, 238, 255, 255);
            title.isInteractive = false;

            UIButton closeBtn = CreateButton(view, _panel, "X", PanelWidth - 32f, 5f, 24f, 22f, "Hide Policies Panel", () =>
            {
                _userClosedManually = true;
                _panel.isVisible = false;
                CustomDistrictsUI.RefreshUI();
            });
            closeBtn.color = new Color32(138, 58, 58, 255);
            closeBtn.hoveredColor = new Color32(195, 72, 72, 255);

            AddDivider(view, _panel, 12f, 32f, PanelWidth - 24f);

            // Context & building record telemetry row
            _contextLabel = CreateLabel(view, _panel, "New Zone Defaults", 14f, 37f, 224f, 18f, 0.78f);
            _contextLabel.textColor = new Color32(180, 220, 255, 255);

            _statsLabel = CreateLabel(view, _panel, "", 240f, 37f, PanelWidth - 254f, 18f, 0.75f);
            _statsLabel.textAlignment = UIHorizontalAlignment.Right;
            _statsLabel.textColor = new Color32(175, 195, 215, 255);

            // 4 Wiki Category Tabs
            float tabY = 58f;
            float tabW = 98f;
            float tabGap = 6f;
            for (int i = 0; i < 4; i++)
            {
                PolicyCategory cat = (PolicyCategory)i;
                float tx = 12f + i * (tabW + tabGap);
                _tabButtons[i] = CreateButton(
                    view,
                    _panel,
                    PolicyCatalog.GetCategoryTitle(cat),
                    tx,
                    tabY,
                    tabW,
                    26f,
                    PolicyCatalog.GetCategoryTitle(cat) + " Policies",
                    () => SelectCategory(cat));
                _tabButtons[i].textScale = 0.72f;
            }

            AddDivider(view, _panel, 12f, 89f, PanelWidth - 24f);

            // Scrollable Policy Grid container
            float scrollX = 12f;
            float scrollY = 95f;
            float scrollW = PanelWidth - 38f;
            float scrollH = 354f;

            _scrollPanel = _panel.AddUIComponent<UIScrollablePanel>();
            _scrollPanel.size = new Vector2(scrollW, scrollH);
            _scrollPanel.relativePosition = new Vector3(scrollX, scrollY);
            _scrollPanel.clipChildren = true;
            _scrollPanel.scrollWheelDirection = UIOrientation.Vertical;
            _scrollPanel.builtinKeyNavigation = true;
            _scrollPanel.scrollWithArrowKeys = true;
            _scrollPanel.scrollWheelAmount = 32;

            CreateScrollbar(view, _panel, _scrollPanel, scrollX + scrollW + 4f, scrollY, 12f, scrollH);

            AddDivider(view, _panel, 12f, 453f, PanelWidth - 24f);

            // Footer
            _footerSummaryLabel = CreateLabel(view, _panel, "Click a policy to toggle", 14f, 461f, 290f, 18f, 0.74f);
            _footerSummaryLabel.textColor = new Color32(175, 195, 215, 255);

            _clearAllBtn = CreateButton(view, _panel, "Clear All", PanelWidth - 106f, 458f, 94f, 24f, "Disable all policies on target", ClearAllTargetPolicies);
            _clearAllBtn.color = new Color32(110, 62, 62, 255);
            _clearAllBtn.hoveredColor = new Color32(165, 76, 76, 255);
            _clearAllBtn.textScale = 0.75f;

            if (!_registrySubscribed)
            {
                _registrySubscribed = true;
                ZoneBuildingRegistry.Instance.OnRegistryChanged += OnRegistryChanged;
            }

            if (_panel.gameObject.GetComponent<PoliciesPanelTelemetryRefresher>() == null)
            {
                _panel.gameObject.AddComponent<PoliciesPanelTelemetryRefresher>();
            }

            BuildCategoryGrid(view, _activeCategory);
            Refresh();
        }

        public static void Uninstall()
        {
            if (_registrySubscribed)
            {
                _registrySubscribed = false;
                ZoneBuildingRegistry.Instance.OnRegistryChanged -= OnRegistryChanged;
            }

            _currentSlots.Clear();
            _builtCategory = (PolicyCategory)(-1);
            _userClosedManually = false;
            _hasPositionedOnce = false;

            if (_panel != null)
            {
                UnityEngine.Object.Destroy(_panel.gameObject);
                _panel = null;
            }

            _contextLabel = null;
            _statsLabel = null;
            _footerSummaryLabel = null;
            _clearAllBtn = null;
            _scrollPanel = null;
            _scrollbar = null;
            for (int i = 0; i < _tabButtons.Length; i++)
            {
                _tabButtons[i] = null;
            }
        }

        public static void ToggleFromButton()
        {
            if (_panel == null) return;
            if (_panel.isVisible)
            {
                _userClosedManually = true;
                _panel.isVisible = false;
            }
            else
            {
                _userClosedManually = false;
                ShowAligned();
            }
            Refresh();
        }

        public static void SyncVisibilityWithMainPanel(bool mainPanelOpen)
        {
            if (_panel == null) return;
            if (!mainPanelOpen)
            {
                _panel.isVisible = false;
                return;
            }

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            CustomToolMode mode = tool != null ? tool.Mode : CustomToolMode.Draw;
            bool relevantMode = mode == CustomToolMode.Draw || (mode == CustomToolMode.Edit && tool != null && tool.SelectedZoneId > 0);

            if (relevantMode && !_userClosedManually)
            {
                ShowAligned();
            }
            else if (mode == CustomToolMode.Delete)
            {
                _panel.isVisible = false;
            }
        }

        public static void Refresh()
        {
            if (_panel == null) return;

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;
            PolicySet activeSet = selected != null ? selected.Policies : ModSettings.Current.ActivePolicies;

            if (_contextLabel != null)
            {
                int count = activeSet.ActiveCount;
                string suffix = count == 1 ? " (1 active)" : (" (" + count + " active)");
                _contextLabel.text = selected != null
                    ? ("Zone: " + selected.Name + suffix)
                    : ("New Zone Defaults" + suffix);
            }

            for (int i = 0; i < 4; i++)
            {
                PolicyCategory cat = (PolicyCategory)i;
                UIButton tab = _tabButtons[i];
                if (tab == null) continue;

                int catCount = activeSet.GetCategoryActiveCount(cat);
                string baseTitle = PolicyCatalog.GetCategoryTitle(cat);
                tab.text = catCount > 0 ? (baseTitle + " (" + catCount + ")") : baseTitle;
                StyleToggle(tab, cat == _activeCategory, new Color32(64, 168, 238, 255));
            }

            UIView view = UIView.GetAView();
            UITextureAtlas atlas = view != null ? view.defaultAtlas : null;

            for (int i = 0; i < _currentSlots.Count; i++)
            {
                PolicyButtonSlot slot = _currentSlots[i];
                bool loaded = PolicyCatalog.IsLoaded(slot.Definition);
                slot.IsLoaded = loaded;
                bool active = loaded && activeSet.HasBit(slot.Definition.Category, slot.Definition.BitMask);

                slot.Button.tooltip = PolicyCatalog.GetTooltip(slot.Definition, loaded);
                UpdateSlotVisuals(slot, atlas, loaded, active);
            }

            RefreshTelemetry(selected);
        }

        internal static void RefreshTelemetryOnly()
        {
            if (_panel == null || !_panel.isVisible) return;
            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;
            RefreshTelemetry(selected);
        }

        private static void RefreshTelemetry(CustomZoneData selected)
        {
            if (_statsLabel != null)
            {
                if (selected != null)
                {
                    ZoneBuildingRegistry.Instance.GetZoneStats(selected.Id, out int bldgs, out int overlaps, out int parks);
                    VirtualPolicySlotManager.Instance.GetPolicyTelemetry(selected.Policies, out int activeSlots, out bool effectActive, out long totalHits);

                    string stats = bldgs + (bldgs == 1 ? " bldg" : " bldgs");
                    if (overlaps > 0) stats += " · " + overlaps + " overlap";
                    if (parks > 0) stats += " · " + parks + (parks == 1 ? " area" : " areas");
                    _statsLabel.text = stats;
                    _statsLabel.tooltip = string.Format(
                        "{0}\nTracked buildings: {1}\nOverlapping buildings: {2}\nCovered Park/DLC areas: {3}\nVirtual simulation slots active: {4} ({5})\nTotal policy lookups served: {6}",
                        selected.Name,
                        bldgs,
                        overlaps,
                        parks,
                        activeSlots,
                        effectActive ? "Effect active" : "Pending tick",
                        totalHits);
                }
                else
                {
                    _statsLabel.text = "Applies to next drawn zone";
                    _statsLabel.tooltip = "Select policies here before drawing a polygon, or switch to Edit mode and click a zone.";
                }
            }

            if (_footerSummaryLabel != null)
            {
                if (selected != null && selected.Policies.HasDistrictPolicies)
                {
                    VirtualPolicySlotManager.Instance.GetPolicyTelemetry(selected.Policies, out int activeSlots, out bool effectActive, out long totalHits);
                    if (activeSlots > 0)
                    {
                        _footerSummaryLabel.text = string.Format(
                            "Sim live: {0} slot(s) · {1} queries{2}",
                            activeSlots,
                            totalHits,
                            effectActive ? " · Verified" : "");
                        _footerSummaryLabel.textColor = effectActive
                            ? new Color32(130, 232, 165, 255)
                            : new Color32(170, 215, 250, 255);
                    }
                    else
                    {
                        _footerSummaryLabel.text = "Waiting for sim tick (unpause game to apply)";
                        _footerSummaryLabel.textColor = new Color32(235, 200, 130, 255);
                    }
                }
                else if (selected != null && selected.Policies.HasParkPolicies)
                {
                    _footerSummaryLabel.text = "Area policies synced to overlapping Parks/Areas";
                    _footerSummaryLabel.textColor = new Color32(165, 215, 245, 255);
                }
                else
                {
                    _footerSummaryLabel.text = _activeCategory == PolicyCategory.AreaPark
                        ? "Area/DLC policies apply to overlapping Parks/Areas"
                        : "Overlapping zones combine; newest wins conflicts";
                    _footerSummaryLabel.textColor = new Color32(175, 195, 215, 255);
                }
            }
        }

        private sealed class PoliciesPanelTelemetryRefresher : MonoBehaviour
        {
            private float _nextUpdate;

            private void Update()
            {
                if (Time.unscaledTime < _nextUpdate) return;
                _nextUpdate = Time.unscaledTime + 0.75f;
                RefreshTelemetryOnly();
            }
        }

        private static void OnRegistryChanged()
        {
            if (IsVisible)
            {
                Refresh();
            }
        }

        private static void SelectCategory(PolicyCategory category)
        {
            if (_activeCategory == category) return;
            _activeCategory = category;

            UIView view = UIView.GetAView();
            if (view != null)
            {
                BuildCategoryGrid(view, category);
            }
            Refresh();
        }

        private static void BuildCategoryGrid(UIView view, PolicyCategory category)
        {
            if (_scrollPanel == null || _builtCategory == category) return;
            _builtCategory = category;

            for (int i = 0; i < _currentSlots.Count; i++)
            {
                if (_currentSlots[i].Button != null)
                {
                    UnityEngine.Object.Destroy(_currentSlots[i].Button.gameObject);
                }
            }
            _currentSlots.Clear();
            _scrollPanel.scrollPosition = Vector2.zero;

            PolicyDefinition[] defs = PolicyCatalog.GetByCategory(category);
            const float btnW = 192f;
            const float btnH = 40f;
            const float colGap = 8f;
            const float rowGap = 6f;

            for (int i = 0; i < defs.Length; i++)
            {
                PolicyDefinition def = defs[i];
                int col = i & 1;
                int row = i >> 1;
                float x = col * (btnW + colGap);
                float y = row * (btnH + rowGap);

                UIButton btn = _scrollPanel.AddUIComponent<UIButton>();
                btn.atlas = view.defaultAtlas;
                btn.font = view.defaultFont;
                btn.size = new Vector2(btnW, btnH);
                btn.relativePosition = new Vector3(x, y);
                btn.normalBgSprite = "ButtonMenu";
                btn.hoveredBgSprite = "ButtonMenuHovered";
                btn.pressedBgSprite = "ButtonMenuPressed";
                btn.focusedBgSprite = "ButtonMenu";
                btn.canFocus = false;

                UISprite icon = btn.AddUIComponent<UISprite>();
                icon.atlas = view.defaultAtlas;
                icon.size = new Vector2(30f, 30f);
                icon.relativePosition = new Vector3(5f, 5f);
                icon.isInteractive = false;

                UILabel lbl = btn.AddUIComponent<UILabel>();
                lbl.atlas = view.defaultAtlas;
                lbl.font = view.defaultFont;
                lbl.autoSize = false;
                lbl.size = new Vector2(btnW - 44f, btnH - 6f);
                lbl.relativePosition = new Vector3(40f, 3f);
                lbl.textScale = 0.72f;
                lbl.wordWrap = true;
                lbl.verticalAlignment = UIVerticalAlignment.Middle;
                lbl.textAlignment = UIHorizontalAlignment.Left;
                lbl.text = PolicyCatalog.GetDisplayName(def);
                lbl.isInteractive = false;

                var slot = new PolicyButtonSlot
                {
                    Definition = def,
                    Button = btn,
                    Icon = icon,
                    Label = lbl,
                    IsLoaded = PolicyCatalog.IsLoaded(def)
                };

                btn.eventClicked += (c, p) => OnPolicyButtonClicked(slot);
                _currentSlots.Add(slot);
            }

            if (_scrollbar != null)
            {
                _scrollbar.value = 0f;
            }
        }

        private static void OnPolicyButtonClicked(PolicyButtonSlot slot)
        {
            if (slot == null || !slot.IsLoaded) return;

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;

            PolicySet current = selected != null ? selected.Policies : ModSettings.Current.ActivePolicies;
            PolicySet updated = PolicyMerger.TogglePolicy(current, slot.Definition.Category, slot.Definition.BitMask);

            if (selected != null && tool != null)
            {
                tool.ApplyPoliciesToSelection(updated);
            }
            else
            {
                ModSettings.Current.ActivePolicies = updated;
                ModSettings.Current.Save();
            }

            Refresh();
            CustomDistrictsUI.RefreshUI();
        }

        private static void ClearAllTargetPolicies()
        {
            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;

            if (selected != null && tool != null)
            {
                tool.ApplyPoliciesToSelection(PolicySet.Empty);
            }
            else
            {
                ModSettings.Current.ActivePolicies = PolicySet.Empty;
                ModSettings.Current.Save();
            }

            Refresh();
            CustomDistrictsUI.RefreshUI();
        }

        private static void UpdateSlotVisuals(PolicyButtonSlot slot, UITextureAtlas atlas, bool loaded, bool active)
        {
            string chosenSprite = ResolvePolicySprite(atlas, slot.Definition, loaded, active, out bool fallbackDimmed);

            if (slot.Icon != null)
            {
                slot.Icon.spriteName = chosenSprite;
                if (!loaded)
                {
                    slot.Icon.color = new Color32(130, 134, 140, 130);
                }
                else if (active)
                {
                    slot.Icon.color = new Color32(255, 255, 255, 255);
                }
                else if (fallbackDimmed)
                {
                    slot.Icon.color = new Color32(150, 160, 172, 185);
                }
                else
                {
                    slot.Icon.color = new Color32(220, 226, 232, 230);
                }
            }

            if (!loaded)
            {
                slot.Button.color = new Color32(48, 52, 58, 190);
                slot.Button.hoveredColor = new Color32(54, 58, 66, 200);
                slot.Button.pressedColor = slot.Button.color;
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(128, 134, 142, 180);
            }
            else if (active)
            {
                slot.Button.color = new Color32(48, 144, 214, 255);
                slot.Button.hoveredColor = new Color32(68, 166, 236, 255);
                slot.Button.pressedColor = new Color32(40, 124, 188, 255);
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(255, 255, 255, 255);
            }
            else
            {
                slot.Button.color = new Color32(66, 74, 84, 255);
                slot.Button.hoveredColor = new Color32(88, 98, 112, 255);
                slot.Button.pressedColor = new Color32(58, 65, 74, 255);
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(215, 224, 232, 255);
            }
        }

        private static string ResolvePolicySprite(
            UITextureAtlas atlas,
            PolicyDefinition def,
            bool loaded,
            bool active,
            out bool fallbackDimmed)
        {
            fallbackDimmed = false;
            if (atlas == null || def == null) return string.Empty;

            if (active && loaded)
            {
                if (atlas[def.IconNormal] != null) return def.IconNormal;
                if (atlas[def.IconFocused] != null) return def.IconFocused;
            }
            else
            {
                if (atlas[def.IconDisabled] != null) return def.IconDisabled;
                if (atlas[def.IconNormal] != null)
                {
                    fallbackDimmed = true;
                    return def.IconNormal;
                }
            }

            if (atlas["InfoIconPolicies"] != null)
            {
                fallbackDimmed = !active;
                return "InfoIconPolicies";
            }
            if (atlas["ToolbarIconPolicies"] != null)
            {
                fallbackDimmed = !active;
                return "ToolbarIconPolicies";
            }
            fallbackDimmed = !active;
            return "GenericPanel";
        }

        private static void ShowAligned()
        {
            if (_panel == null) return;
            UIView view = UIView.GetAView();
            if (!_hasPositionedOnce && view != null)
            {
                PositionNextToMainPanel(view);
                _hasPositionedOnce = true;
            }
            ClampToScreen(view);
            _panel.isVisible = true;
        }

        private static void PositionNextToMainPanel(UIView view)
        {
            if (_panel == null || view == null) return;
            Vector2 screen = view.GetScreenResolution();
            Vector3 mainPos = CustomDistrictsUI.ToolPanelAbsolutePosition;
            Vector2 mainSize = CustomDistrictsUI.ToolPanelSize;

            float x = mainPos.x + mainSize.x + 10f;
            if (x + PanelWidth + 8f > screen.x)
            {
                x = mainPos.x - PanelWidth - 10f;
            }
            float y = mainPos.y;

            _panel.absolutePosition = ClampCoords(x, y, PanelWidth, PanelHeight, screen);
        }

        private static void ClampToScreen(UIView view)
        {
            if (_panel == null || view == null) return;
            Vector2 screen = view.GetScreenResolution();
            _panel.absolutePosition = ClampCoords(_panel.absolutePosition.x, _panel.absolutePosition.y, PanelWidth, PanelHeight, screen);
        }

        private static Vector3 ClampCoords(float x, float y, float w, float h, Vector2 screen)
        {
            float cx = Mathf.Clamp(x, 8f, Mathf.Max(8f, screen.x - w - 8f));
            float cy = Mathf.Clamp(y, 8f, Mathf.Max(8f, screen.y - h - 8f));
            return new Vector3(cx, cy);
        }

        private static void CreateScrollbar(
            UIView view,
            UIPanel parent,
            UIScrollablePanel target,
            float x,
            float y,
            float w,
            float h)
        {
            _scrollbar = parent.AddUIComponent<UIScrollbar>();
            _scrollbar.size = new Vector2(w, h);
            _scrollbar.relativePosition = new Vector3(x, y);
            _scrollbar.orientation = UIOrientation.Vertical;
            _scrollbar.minValue = 0f;
            _scrollbar.value = 0f;
            _scrollbar.incrementAmount = 32f;

            UISlicedSprite track = _scrollbar.AddUIComponent<UISlicedSprite>();
            track.atlas = view.defaultAtlas;
            track.spriteName = "ScrollbarTrack";
            track.size = _scrollbar.size;
            track.relativePosition = Vector3.zero;
            track.color = new Color32(30, 34, 40, 220);
            _scrollbar.trackObject = track;

            UISlicedSprite thumb = track.AddUIComponent<UISlicedSprite>();
            thumb.atlas = view.defaultAtlas;
            thumb.spriteName = "ScrollbarThumb";
            thumb.size = new Vector2(w, 40f);
            thumb.color = new Color32(140, 165, 190, 235);
            _scrollbar.thumbObject = thumb;

            target.verticalScrollbar = _scrollbar;
        }

        private static void AddDivider(UIView view, UIPanel parent, float x, float y, float w)
        {
            UISprite line = parent.AddUIComponent<UISprite>();
            line.atlas = view.defaultAtlas;
            line.spriteName = "GenericPanel";
            line.color = new Color32(255, 255, 255, 28);
            line.size = new Vector2(w, 1f);
            line.relativePosition = new Vector3(x, y);
            line.isInteractive = false;
        }

        private static UIButton CreateButton(
            UIView view,
            UIPanel parent,
            string text,
            float x,
            float y,
            float w,
            float h,
            string tooltip,
            Action onClick)
        {
            UIButton btn = parent.AddUIComponent<UIButton>();
            btn.atlas = view.defaultAtlas;
            btn.font = view.defaultFont;
            btn.text = text;
            btn.tooltip = tooltip;
            btn.size = new Vector2(w, h);
            btn.relativePosition = new Vector3(x, y);
            btn.textScale = 0.78f;
            btn.textHorizontalAlignment = UIHorizontalAlignment.Center;
            btn.textVerticalAlignment = UIVerticalAlignment.Middle;
            btn.normalBgSprite = "ButtonMenu";
            btn.hoveredBgSprite = "ButtonMenuHovered";
            btn.pressedBgSprite = "ButtonMenuPressed";
            btn.focusedBgSprite = "ButtonMenu";
            btn.canFocus = false;
            btn.eventClicked += (c, p) => onClick();
            return btn;
        }

        private static UILabel CreateLabel(UIView view, UIPanel parent, string text, float x, float y, float w, float h, float scale)
        {
            UILabel lbl = parent.AddUIComponent<UILabel>();
            lbl.atlas = view.defaultAtlas;
            lbl.font = view.defaultFont;
            lbl.text = text;
            lbl.autoSize = false;
            lbl.size = new Vector2(w, h);
            lbl.relativePosition = new Vector3(x, y);
            lbl.textScale = scale;
            lbl.textColor = new Color32(225, 232, 238, 255);
            return lbl;
        }

        private static void StyleToggle(UIButton btn, bool active, Color32 activeColor)
        {
            if (btn == null) return;
            if (active)
            {
                btn.color = activeColor;
                btn.hoveredColor = activeColor;
                btn.pressedColor = activeColor;
                btn.focusedColor = activeColor;
                btn.textColor = new Color32(255, 255, 255, 255);
            }
            else
            {
                btn.color = new Color32(76, 84, 94, 255);
                btn.hoveredColor = new Color32(102, 112, 124, 255);
                btn.pressedColor = new Color32(64, 70, 78, 255);
                btn.focusedColor = btn.color;
                btn.textColor = new Color32(215, 222, 230, 255);
            }
        }
    }
}
