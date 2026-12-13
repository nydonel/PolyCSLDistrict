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
    /// Categorized Policies & Specializations side panel displaying Cities: Skylines built-in IconPolicy* icons
    /// across Services, Taxation, City Planning, Area / DLC, and Specializations tabs, with telemetry.
    /// </summary>
    public static class CustomPoliciesPanel
    {
        private const string PanelName = "PolyDistrictPoliciesPanel";
        private const float PanelWidth = 482f;
        private const float PanelHeight = 492f;
        private const int SpecializationsTabIndex = 4;
        private const int TabCount = 5;

        private sealed class PolicyButtonSlot
        {
            public PolicyDefinition Definition;
            public UIButton Button;
            public UISprite Icon;
            public UILabel Label;
            public bool IsLoaded;
        }

        private sealed class SpecRowSlot
        {
            public SpecializationDefinition Definition;
            public UIButton Button;
            public UISprite Icon;
            public UILabel Label;
            public UISprite Tick;
            public bool IsLoaded;
        }

        private sealed class LeisurePolicyRowSlot
        {
            public PolicyDefinition Definition;
            public UIButton Button;
            public UISprite AccentBar;
            public UISprite Icon;
            public UILabel Label;
            public UISprite Tick;
            public bool IsLoaded;
        }

        private static readonly Color32[] SpecCategoryColors =
        {
            new Color32(230, 168, 50, 255),  // Industrial
            new Color32(74, 156, 232, 255),  // Commercial
            new Color32(60, 200, 216, 255),  // Office
            new Color32(100, 200, 82, 255)   // Residential
        };

        private static UIPanel _panel;
        private static UILabel _contextLabel;
        private static UILabel _statsLabel;
        private static UILabel _footerSummaryLabel;
        private static UIButton _clearAllBtn;

        private static readonly UIButton[] _tabButtons = new UIButton[TabCount];
        private static UIScrollablePanel _scrollPanel;
        private static UIScrollbar _scrollbar;
        private static readonly List<PolicyButtonSlot> _currentSlots = new List<PolicyButtonSlot>();
        private static readonly List<SpecRowSlot> _specSlots = new List<SpecRowSlot>();
        private static readonly List<LeisurePolicyRowSlot> _leisurePolicySlots = new List<LeisurePolicyRowSlot>();
        private static readonly List<UIComponent> _extraGridWidgets = new List<UIComponent>();

        private static int _activeTabIndex = (int)PolicyCategory.Services;
        private static int _builtTabIndex = -1;
        private static bool _userClosedManually;
        private static bool _hasPositionedOnce;
        private static bool _registrySubscribed;

        public static bool IsVisible => _panel != null && _panel.isVisible;
        public static bool IsOnSpecializationsTab => _activeTabIndex == SpecializationsTabIndex;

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

            UILabel title = CreateLabel(view, _panel, "District Policies & Specializations", 14f, 8f, 340f, 20f, 0.92f);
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
            _contextLabel = CreateLabel(view, _panel, "New Zone Defaults", 14f, 37f, 260f, 18f, 0.78f);
            _contextLabel.textColor = new Color32(180, 220, 255, 255);

            _statsLabel = CreateLabel(view, _panel, "", 276f, 37f, PanelWidth - 290f, 18f, 0.75f);
            _statsLabel.textAlignment = UIHorizontalAlignment.Right;
            _statsLabel.textColor = new Color32(175, 195, 215, 255);

            // 5 Tabs: Services, Taxation, City Planning, Area / DLC, Specializations
            float tabY = 58f;
            float tabGap = 4f;
            float[] tabWidths = { 80f, 80f, 96f, 82f, 104f };
            float tx = 12f;
            for (int i = 0; i < TabCount; i++)
            {
                int tabIndex = i;
                string label = i < SpecializationsTabIndex
                    ? PolicyCatalog.GetCategoryTitle((PolicyCategory)i)
                    : "Specializations";
                string tip = i < SpecializationsTabIndex
                    ? (label + " Policies")
                    : "District Specializations (up to 4: Industrial, Commercial, Office, Residential)";
                _tabButtons[i] = CreateButton(
                    view,
                    _panel,
                    label,
                    tx,
                    tabY,
                    tabWidths[i],
                    26f,
                    tip,
                    () => SelectTab(tabIndex));
                _tabButtons[i].textScale = 0.65f;
                tx += tabWidths[i] + tabGap;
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

            BuildTabContent(view, _activeTabIndex);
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
            _specSlots.Clear();
            _leisurePolicySlots.Clear();
            _extraGridWidgets.Clear();
            _builtTabIndex = -1;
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
            if (_panel.isVisible && !IsOnSpecializationsTab)
            {
                _userClosedManually = true;
                _panel.isVisible = false;
            }
            else
            {
                _userClosedManually = false;
                if (IsOnSpecializationsTab)
                {
                    SelectTab((int)PolicyCategory.Services);
                }
                ShowAligned();
            }
            Refresh();
        }

        public static void ToggleSpecializationsFromButton()
        {
            if (_panel == null) return;
            if (_panel.isVisible && IsOnSpecializationsTab)
            {
                _userClosedManually = true;
                _panel.isVisible = false;
            }
            else
            {
                _userClosedManually = false;
                SelectTab(SpecializationsTabIndex);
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
                if (IsOnSpecializationsTab)
                {
                    int specCount = activeSet.SpecializationCount;
                    string suffix = " (" + specCount + "/4 specs)";
                    _contextLabel.text = selected != null
                        ? ("Zone: " + selected.Name + suffix)
                        : ("New Zone Defaults" + suffix);
                }
                else
                {
                    int count = activeSet.ActiveCount;
                    string suffix = count == 1 ? " (1 active)" : (" (" + count + " active)");
                    _contextLabel.text = selected != null
                        ? ("Zone: " + selected.Name + suffix)
                        : ("New Zone Defaults" + suffix);
                }
            }

            for (int i = 0; i < TabCount; i++)
            {
                UIButton tab = _tabButtons[i];
                if (tab == null) continue;

                if (i < SpecializationsTabIndex)
                {
                    PolicyCategory cat = (PolicyCategory)i;
                    int catCount = activeSet.GetCategoryActiveCount(cat);
                    string baseTitle = PolicyCatalog.GetCategoryTitle(cat);
                    tab.text = catCount > 0 ? (baseTitle + " (" + catCount + ")") : baseTitle;
                    StyleToggle(tab, i == _activeTabIndex, new Color32(64, 168, 238, 255));
                }
                else
                {
                    int specCount = activeSet.SpecializationCount;
                    tab.text = specCount > 0 ? ("Specs (" + specCount + "/4)") : "Specializations";
                    StyleToggle(tab, i == _activeTabIndex, new Color32(56, 178, 124, 255));
                }
            }

            if (_clearAllBtn != null)
            {
                _clearAllBtn.text = IsOnSpecializationsTab ? "Reset Specs" : "Clear All";
                _clearAllBtn.tooltip = IsOnSpecializationsTab
                    ? "Reset all 4 zone specializations to Generic"
                    : "Disable all policies on target (preserves specializations)";
            }

            UIView view = UIView.GetAView();
            UITextureAtlas atlas = view != null ? view.defaultAtlas : null;

            if (IsOnSpecializationsTab)
            {
                bool leisureActive = activeSet.HasSpecializationBit(SpecializationMasks.Leisure);

                for (int i = 0; i < _specSlots.Count; i++)
                {
                    SpecRowSlot slot = _specSlots[i];
                    SpecializationDefinition def = slot.Definition;
                    bool loaded = SpecializationCatalog.IsLoaded(def);
                    slot.IsLoaded = loaded;

                    uint activeCategoryBit = activeSet.GetSpecialization(def.Category);
                    bool selectedSpec = def.IsGeneric
                        ? (activeCategoryBit == 0u)
                        : (loaded && activeCategoryBit == def.BitMask);

                    slot.Label.text = SpecializationCatalog.GetDisplayName(def);
                    slot.Button.tooltip = SpecializationCatalog.GetTooltip(def, loaded);
                    UpdateSpecRowVisuals(slot, atlas, loaded, selectedSpec);
                }

                for (int i = 0; i < _leisurePolicySlots.Count; i++)
                {
                    LeisurePolicyRowSlot pSlot = _leisurePolicySlots[i];
                    PolicyDefinition pDef = pSlot.Definition;
                    bool loaded = PolicyCatalog.IsLoaded(pDef);
                    pSlot.IsLoaded = loaded;
                    bool active = loaded && activeSet.HasBit(pDef.Category, pDef.BitMask);

                    pSlot.Label.text = PolicyCatalog.GetDisplayName(pDef);
                    pSlot.Button.tooltip = leisureActive
                        ? PolicyCatalog.GetTooltip(pDef, loaded)
                        : (PolicyCatalog.GetTooltip(pDef, loaded) + "\n(Select Leisure specialization above to enable)");
                    UpdateLeisurePolicyRowVisuals(pSlot, atlas, loaded, leisureActive, active);
                }
            }
            else
            {
                for (int i = 0; i < _currentSlots.Count; i++)
                {
                    PolicyButtonSlot slot = _currentSlots[i];
                    bool loaded = PolicyCatalog.IsLoaded(slot.Definition);
                    slot.IsLoaded = loaded;
                    bool active = loaded && activeSet.HasBit(slot.Definition.Category, slot.Definition.BitMask);

                    slot.Button.tooltip = PolicyCatalog.GetTooltip(slot.Definition, loaded);
                    UpdateSlotVisuals(slot, atlas, loaded, active);
                }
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
                    if (IsOnSpecializationsTab)
                    {
                        _footerSummaryLabel.text = "Select up to 4 specializations (1 per zone type)";
                    }
                    else
                    {
                        _footerSummaryLabel.text = _activeTabIndex == (int)PolicyCategory.AreaPark
                            ? "Area/DLC policies apply to overlapping Parks/Areas"
                            : "Overlapping zones combine; newest wins conflicts";
                    }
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

        private static void SelectTab(int tabIndex)
        {
            if (tabIndex < 0 || tabIndex >= TabCount) return;
            if (_activeTabIndex == tabIndex && _builtTabIndex == tabIndex) return;
            _activeTabIndex = tabIndex;

            UIView view = UIView.GetAView();
            if (view != null)
            {
                BuildTabContent(view, tabIndex);
            }
            Refresh();
            CustomDistrictsUI.RefreshUI();
        }

        private static void ClearGridWidgets()
        {
            for (int i = 0; i < _currentSlots.Count; i++)
            {
                if (_currentSlots[i].Button != null)
                {
                    UnityEngine.Object.Destroy(_currentSlots[i].Button.gameObject);
                }
            }
            _currentSlots.Clear();

            for (int i = 0; i < _specSlots.Count; i++)
            {
                if (_specSlots[i].Button != null)
                {
                    UnityEngine.Object.Destroy(_specSlots[i].Button.gameObject);
                }
            }
            _specSlots.Clear();

            for (int i = 0; i < _leisurePolicySlots.Count; i++)
            {
                if (_leisurePolicySlots[i].Button != null)
                {
                    UnityEngine.Object.Destroy(_leisurePolicySlots[i].Button.gameObject);
                }
            }
            _leisurePolicySlots.Clear();

            for (int i = 0; i < _extraGridWidgets.Count; i++)
            {
                if (_extraGridWidgets[i] != null)
                {
                    UnityEngine.Object.Destroy(_extraGridWidgets[i].gameObject);
                }
            }
            _extraGridWidgets.Clear();
        }

        private static void BuildTabContent(UIView view, int tabIndex)
        {
            if (_scrollPanel == null || _builtTabIndex == tabIndex) return;
            _builtTabIndex = tabIndex;

            ClearGridWidgets();
            _scrollPanel.scrollPosition = Vector2.zero;

            if (tabIndex == SpecializationsTabIndex)
            {
                BuildSpecializationsList(view);
            }
            else
            {
                BuildPolicyGrid(view, (PolicyCategory)tabIndex);
            }

            if (_scrollbar != null)
            {
                _scrollbar.value = 0f;
            }
        }

        private static void BuildPolicyGrid(UIView view, PolicyCategory category)
        {
            PolicyDefinition[] defs = PolicyCatalog.GetByCategory(category);
            const float btnW = 216f;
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
        }

        private static void BuildSpecializationsList(UIView view)
        {
            float rowW = _scrollPanel.width - 4f;
            UITextureAtlas customAtlas = ProceduralAtlas.GetOrCreate();
            float cursorY = 2f;

            for (int c = 0; c < SpecializationCatalog.AllCategories.Length; c++)
            {
                SpecializationCategory cat = SpecializationCatalog.AllCategories[c];
                Color32 catColor = GetSpecCategoryColor(cat);

                if (c > 0)
                {
                    UISprite div = _scrollPanel.AddUIComponent<UISprite>();
                    div.atlas = view.defaultAtlas;
                    div.spriteName = "GenericPanel";
                    div.color = new Color32(255, 255, 255, 26);
                    div.size = new Vector2(rowW, 1f);
                    div.relativePosition = new Vector3(0f, cursorY + 3f);
                    div.isInteractive = false;
                    _extraGridWidgets.Add(div);
                    cursorY += 9f;
                }

                UISprite dot = _scrollPanel.AddUIComponent<UISprite>();
                dot.atlas = view.defaultAtlas;
                dot.spriteName = "GenericPanel";
                dot.size = new Vector2(9f, 9f);
                dot.relativePosition = new Vector3(4f, cursorY + 4f);
                dot.color = catColor;
                dot.isInteractive = false;
                _extraGridWidgets.Add(dot);

                UILabel header = _scrollPanel.AddUIComponent<UILabel>();
                header.atlas = view.defaultAtlas;
                header.font = view.defaultFont;
                header.text = SpecializationCatalog.GetCategoryTitle(cat);
                header.autoSize = false;
                header.size = new Vector2(rowW - 20f, 16f);
                header.relativePosition = new Vector3(18f, cursorY);
                header.textScale = 0.72f;
                header.textColor = catColor;
                header.isInteractive = false;
                _extraGridWidgets.Add(header);
                cursorY += 20f;

                SpecializationDefinition[] options = SpecializationCatalog.GetOptions(cat);
                for (int i = 0; i < options.Length; i++)
                {
                    SpecializationDefinition def = options[i];
                    SpecRowSlot slot = CreateSpecRow(view, customAtlas, def, cursorY, rowW);
                    _specSlots.Add(slot);
                    cursorY += 30f;

                    if (def.BitMask == SpecializationMasks.Leisure)
                    {
                        PolicyDefinition[] leisurePolicies = SpecializationCatalog.LeisurePolicies;
                        for (int lp = 0; lp < leisurePolicies.Length; lp++)
                        {
                            LeisurePolicyRowSlot pSlot = CreateLeisurePolicyRow(view, customAtlas, leisurePolicies[lp], cursorY, rowW);
                            _leisurePolicySlots.Add(pSlot);
                            cursorY += 27f;
                        }
                    }
                }
            }
        }

        private static SpecRowSlot CreateSpecRow(
            UIView view,
            UITextureAtlas customAtlas,
            SpecializationDefinition def,
            float y,
            float width)
        {
            UIButton btn = _scrollPanel.AddUIComponent<UIButton>();
            btn.atlas = view.defaultAtlas;
            btn.font = view.defaultFont;
            btn.size = new Vector2(width, 27f);
            btn.relativePosition = new Vector3(0f, y);
            btn.normalBgSprite = "GenericPanel";
            btn.hoveredBgSprite = "GenericPanel";
            btn.pressedBgSprite = "GenericPanel";
            btn.focusedBgSprite = "GenericPanel";
            btn.canFocus = false;

            UISprite icon = btn.AddUIComponent<UISprite>();
            icon.atlas = view.defaultAtlas;
            if (def.IsGeneric)
            {
                icon.spriteName = "GenericPanel";
                icon.size = new Vector2(10f, 10f);
                icon.relativePosition = new Vector3(11f, 8.5f);
            }
            else
            {
                icon.size = new Vector2(21f, 21f);
                icon.relativePosition = new Vector3(6f, 3f);
            }
            icon.isInteractive = false;

            UILabel lbl = btn.AddUIComponent<UILabel>();
            lbl.atlas = view.defaultAtlas;
            lbl.font = view.defaultFont;
            lbl.text = SpecializationCatalog.GetDisplayName(def);
            lbl.autoSize = false;
            lbl.size = new Vector2(width - 62f, 19f);
            lbl.relativePosition = new Vector3(34f, 4f);
            lbl.textScale = 0.76f;
            lbl.verticalAlignment = UIVerticalAlignment.Middle;
            lbl.isInteractive = false;

            UISprite tick = btn.AddUIComponent<UISprite>();
            tick.atlas = customAtlas;
            tick.spriteName = ProceduralAtlas.CheckmarkIconName;
            tick.size = new Vector2(16f, 16f);
            tick.relativePosition = new Vector3(width - 24f, 5.5f);
            tick.color = new Color32(255, 255, 255, 255);
            tick.isInteractive = false;
            tick.isVisible = false;

            var slot = new SpecRowSlot
            {
                Definition = def,
                Button = btn,
                Icon = icon,
                Label = lbl,
                Tick = tick,
                IsLoaded = SpecializationCatalog.IsLoaded(def)
            };

            btn.eventClicked += (c, p) => OnSpecRowClicked(slot);
            return slot;
        }

        private static LeisurePolicyRowSlot CreateLeisurePolicyRow(
            UIView view,
            UITextureAtlas customAtlas,
            PolicyDefinition def,
            float y,
            float width)
        {
            const float indent = 20f;
            float rowW = width - indent;

            UIButton btn = _scrollPanel.AddUIComponent<UIButton>();
            btn.atlas = view.defaultAtlas;
            btn.font = view.defaultFont;
            btn.size = new Vector2(rowW, 25f);
            btn.relativePosition = new Vector3(indent, y);
            btn.normalBgSprite = "GenericPanel";
            btn.hoveredBgSprite = "GenericPanel";
            btn.pressedBgSprite = "GenericPanel";
            btn.focusedBgSprite = "GenericPanel";
            btn.canFocus = false;

            UISprite accent = btn.AddUIComponent<UISprite>();
            accent.atlas = view.defaultAtlas;
            accent.spriteName = "GenericPanel";
            accent.size = new Vector2(3f, 18f);
            accent.relativePosition = new Vector3(4f, 3.5f);
            accent.color = new Color32(96, 168, 240, 210);
            accent.isInteractive = false;

            UISprite icon = btn.AddUIComponent<UISprite>();
            icon.atlas = view.defaultAtlas;
            icon.size = new Vector2(18f, 18f);
            icon.relativePosition = new Vector3(12f, 3.5f);
            icon.isInteractive = false;

            UILabel lbl = btn.AddUIComponent<UILabel>();
            lbl.atlas = view.defaultAtlas;
            lbl.font = view.defaultFont;
            lbl.text = PolicyCatalog.GetDisplayName(def);
            lbl.autoSize = false;
            lbl.size = new Vector2(rowW - 60f, 18f);
            lbl.relativePosition = new Vector3(36f, 3.5f);
            lbl.textScale = 0.72f;
            lbl.verticalAlignment = UIVerticalAlignment.Middle;
            lbl.isInteractive = false;

            UISprite tick = btn.AddUIComponent<UISprite>();
            tick.atlas = customAtlas;
            tick.spriteName = ProceduralAtlas.CheckmarkIconName;
            tick.size = new Vector2(15f, 15f);
            tick.relativePosition = new Vector3(rowW - 22f, 5f);
            tick.color = new Color32(255, 255, 255, 255);
            tick.isInteractive = false;
            tick.isVisible = false;

            var slot = new LeisurePolicyRowSlot
            {
                Definition = def,
                Button = btn,
                AccentBar = accent,
                Icon = icon,
                Label = lbl,
                Tick = tick,
                IsLoaded = PolicyCatalog.IsLoaded(def)
            };

            btn.eventClicked += (c, p) => OnLeisurePolicyRowClicked(slot);
            return slot;
        }

        private static void OnSpecRowClicked(SpecRowSlot slot)
        {
            if (slot == null || !slot.IsLoaded) return;

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;

            PolicySet current = selected != null ? selected.Policies : ModSettings.Current.ActivePolicies;
            PolicySet updated = PolicyMerger.ToggleSpecialization(current, slot.Definition.Category, slot.Definition.BitMask);

            ApplyUpdatedPolicies(tool, selected, updated);
        }

        private static void OnLeisurePolicyRowClicked(LeisurePolicyRowSlot slot)
        {
            if (slot == null || !slot.IsLoaded) return;

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;

            PolicySet current = selected != null ? selected.Policies : ModSettings.Current.ActivePolicies;
            if (!current.HasSpecializationBit(SpecializationMasks.Leisure)) return;

            PolicySet updated = PolicyMerger.TogglePolicy(current, slot.Definition.Category, slot.Definition.BitMask);
            ApplyUpdatedPolicies(tool, selected, updated);
        }

        private static void ApplyUpdatedPolicies(CustomPolygonTool tool, CustomZoneData selected, PolicySet updated)
        {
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
            DistrictStatsModal.RefreshNow();
        }

        private static void OnPolicyButtonClicked(PolicyButtonSlot slot)
        {
            if (slot == null || !slot.IsLoaded) return;

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;

            PolicySet current = selected != null ? selected.Policies : ModSettings.Current.ActivePolicies;
            PolicySet updated = PolicyMerger.TogglePolicy(current, slot.Definition.Category, slot.Definition.BitMask);

            ApplyUpdatedPolicies(tool, selected, updated);
        }

        private static void ClearAllTargetPolicies()
        {
            CustomPolygonTool tool = CustomPolygonTool.Instance;
            int selectedId = tool != null ? tool.SelectedZoneId : -1;
            CustomZoneData selected = selectedId > 0 ? CustomZoneManager.Instance.FindById(selectedId) : null;

            PolicySet current = selected != null ? selected.Policies : ModSettings.Current.ActivePolicies;
            PolicySet updated = IsOnSpecializationsTab
                ? current.WithSpecialization(0u)
                : current.ClearPoliciesPreserveSpecializations();

            ApplyUpdatedPolicies(tool, selected, updated);
        }

        private static void UpdateSpecRowVisuals(SpecRowSlot slot, UITextureAtlas atlas, bool loaded, bool selected)
        {
            SpecializationDefinition def = slot.Definition;
            Color32 catColor = GetSpecCategoryColor(def.Category);

            if (!def.IsGeneric && slot.Icon != null)
            {
                string spriteName = ResolveSpecSprite(atlas, def, loaded, selected, out bool dimmed);
                slot.Icon.spriteName = spriteName;
                slot.Icon.isVisible = !string.IsNullOrEmpty(spriteName);
                if (!loaded)
                {
                    slot.Icon.color = new Color32(130, 134, 140, 120);
                }
                else if (selected)
                {
                    slot.Icon.color = new Color32(255, 255, 255, 255);
                }
                else if (dimmed)
                {
                    slot.Icon.color = new Color32(158, 168, 180, 190);
                }
                else
                {
                    slot.Icon.color = new Color32(220, 228, 236, 235);
                }
            }
            else if (def.IsGeneric && slot.Icon != null)
            {
                slot.Icon.color = selected
                    ? catColor
                    : new Color32((byte)(catColor.r * 0.55f), (byte)(catColor.g * 0.55f), (byte)(catColor.b * 0.55f), 175);
            }

            if (!loaded)
            {
                slot.Button.color = new Color32(42, 46, 52, 190);
                slot.Button.hoveredColor = new Color32(48, 52, 60, 200);
                slot.Button.pressedColor = slot.Button.color;
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(124, 132, 140, 175);
                slot.Tick.isVisible = false;
                return;
            }

            if (selected)
            {
                if (def.IsGeneric)
                {
                    slot.Button.color = new Color32(58, 76, 94, 255);
                    slot.Button.hoveredColor = new Color32(72, 92, 114, 255);
                    slot.Button.pressedColor = new Color32(48, 64, 80, 255);
                    slot.Tick.color = new Color32(180, 222, 250, 255);
                }
                else
                {
                    Color32 selBg = GetSpecSelectedBg(def.Category);
                    slot.Button.color = selBg;
                    slot.Button.hoveredColor = new Color32(
                        (byte)Mathf.Min(255, selBg.r + 22),
                        (byte)Mathf.Min(255, selBg.g + 22),
                        (byte)Mathf.Min(255, selBg.b + 22),
                        255);
                    slot.Button.pressedColor = new Color32(
                        (byte)Mathf.Max(0, selBg.r - 18),
                        (byte)Mathf.Max(0, selBg.g - 18),
                        (byte)Mathf.Max(0, selBg.b - 18),
                        255);
                    slot.Tick.color = new Color32(255, 255, 255, 255);
                }
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(255, 255, 255, 255);
                slot.Tick.isVisible = true;
            }
            else
            {
                slot.Button.color = new Color32(52, 60, 70, 240);
                slot.Button.hoveredColor = new Color32(72, 84, 98, 255);
                slot.Button.pressedColor = new Color32(44, 50, 58, 255);
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(212, 222, 232, 255);
                slot.Tick.isVisible = false;
            }
        }

        private static void UpdateLeisurePolicyRowVisuals(
            LeisurePolicyRowSlot slot,
            UITextureAtlas atlas,
            bool loaded,
            bool leisureActive,
            bool active)
        {
            PolicyDefinition def = slot.Definition;
            bool enabled = loaded && leisureActive;

            if (slot.Icon != null)
            {
                string spriteName = ResolvePolicySprite(atlas, def, enabled, active, out bool dimmed);
                slot.Icon.spriteName = spriteName;
                slot.Icon.isVisible = !string.IsNullOrEmpty(spriteName);
                if (!enabled)
                {
                    slot.Icon.color = new Color32(130, 136, 144, 120);
                }
                else if (active)
                {
                    slot.Icon.color = new Color32(255, 255, 255, 255);
                }
                else if (dimmed)
                {
                    slot.Icon.color = new Color32(158, 168, 180, 190);
                }
                else
                {
                    slot.Icon.color = new Color32(215, 224, 232, 230);
                }
            }

            if (!enabled)
            {
                slot.Button.color = new Color32(40, 45, 52, 180);
                slot.Button.hoveredColor = slot.Button.color;
                slot.Button.pressedColor = slot.Button.color;
                slot.Button.focusedColor = slot.Button.color;
                slot.AccentBar.color = new Color32(82, 96, 114, 120);
                slot.Label.textColor = new Color32(126, 136, 148, 175);
                slot.Tick.isVisible = active;
                slot.Tick.color = new Color32(140, 160, 180, 150);
                return;
            }

            if (active)
            {
                slot.Button.color = new Color32(52, 118, 186, 255);
                slot.Button.hoveredColor = new Color32(68, 138, 210, 255);
                slot.Button.pressedColor = new Color32(42, 98, 158, 255);
                slot.Button.focusedColor = slot.Button.color;
                slot.AccentBar.color = new Color32(170, 224, 255, 255);
                slot.Label.textColor = new Color32(255, 255, 255, 255);
                slot.Tick.color = new Color32(255, 255, 255, 255);
                slot.Tick.isVisible = true;
            }
            else
            {
                slot.Button.color = new Color32(44, 52, 62, 235);
                slot.Button.hoveredColor = new Color32(62, 74, 88, 255);
                slot.Button.pressedColor = new Color32(38, 46, 54, 255);
                slot.Button.focusedColor = slot.Button.color;
                slot.AccentBar.color = new Color32(96, 168, 240, 200);
                slot.Label.textColor = new Color32(202, 216, 228, 255);
                slot.Tick.isVisible = false;
            }
        }

        private static Color32 GetSpecCategoryColor(SpecializationCategory category)
        {
            int idx = (int)category;
            if (idx >= 0 && idx < SpecCategoryColors.Length) return SpecCategoryColors[idx];
            return new Color32(180, 200, 220, 255);
        }

        private static Color32 GetSpecSelectedBg(SpecializationCategory category)
        {
            switch (category)
            {
                case SpecializationCategory.Industrial: return new Color32(158, 108, 30, 255);
                case SpecializationCategory.Commercial: return new Color32(42, 114, 186, 255);
                case SpecializationCategory.Office: return new Color32(34, 134, 152, 255);
                case SpecializationCategory.Residential: return new Color32(58, 138, 56, 255);
                default: return new Color32(48, 130, 198, 255);
            }
        }

        private static string ResolveSpecSprite(
            UITextureAtlas atlas,
            SpecializationDefinition def,
            bool loaded,
            bool selected,
            out bool fallbackDimmed)
        {
            fallbackDimmed = false;
            if (atlas == null || def == null || def.IsGeneric) return string.Empty;

            if (selected && loaded)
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
                fallbackDimmed = !selected;
                return "InfoIconPolicies";
            }
            return string.Empty;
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
