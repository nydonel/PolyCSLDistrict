using System;
using System.Collections.Generic;
using System.Text;
using ColossalFramework.Globalization;
using ColossalFramework.UI;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using PolyDistrict.Policies;
using PolyDistrict.Stats;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Floating modal displaying live district statistics when the user clicks a custom
    /// district's name text on the map:
    /// - Population & tracked building count
    /// - Average land value (in game currency / m^2)
    /// - Building types breakdown pie chart (Residential, Commercial, Industry, Office)
    /// - Demographics: Age distribution & Education distribution
    /// </summary>
    public static class DistrictStatsModal
    {
        private const string PanelName = "PolyDistrictStatsModal";
        private const string SpecDropdownPanelName = "PolyDistrictSpecDropdown";
        private const float PanelWidth = 440f;
        private const float PanelHeight = 516f;
        private const float BarWidth = 412f;
        private const float BarHeight = 14f;
        private const float SpecDropdownWidth = 304f;
        private const float SpecDropdownHeight = 456f;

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

        private static readonly string[] BuildingTypeNames =
        {
            "Residential",
            "Commercial",
            "Industry",
            "Office"
        };

        private static readonly Color32[] BuildingTypeColors =
        {
            new Color32(100, 200, 82, 255),  // Residential (CSL Green)
            new Color32(74, 156, 232, 255),  // Commercial (CSL Blue)
            new Color32(230, 168, 50, 255),  // Industry (CSL Amber)
            new Color32(60, 200, 216, 255)   // Office (CSL Cyan)
        };

        private static readonly string[] AgeGroupNames =
        {
            "Children",
            "Teens",
            "Young Adults",
            "Adults",
            "Seniors"
        };

        private static readonly Color32[] AgeGroupColors =
        {
            new Color32(116, 214, 128, 255), // Children
            new Color32(78, 205, 196, 255),  // Teens
            new Color32(92, 156, 230, 255),  // Young Adults
            new Color32(240, 184, 90, 255),  // Adults
            new Color32(194, 139, 232, 255)  // Seniors
        };

        private static readonly string[] EducationLevelNames =
        {
            "Uneducated",
            "Educated",
            "Well Educated",
            "Highly Educated"
        };

        private static readonly Color32[] EducationLevelColors =
        {
            new Color32(224, 109, 83, 255),  // Uneducated
            new Color32(232, 184, 75, 255),  // Educated
            new Color32(92, 174, 232, 255),  // Well Educated
            new Color32(103, 207, 126, 255)  // Highly Educated
        };

        private static UIPanel _panel;
        private static UISprite _zoneColorSwatch;
        private static UILabel _titleLabel;
        private static UILabel _typeSubtitleLabel;
        private static UIButton _specDropdownButton;
        private static UILabel _specDropdownBtnLabel;
        private static UISprite _specDropdownChevron;

        private static UIPanel _specDropdownPanel;
        private static UILabel _specDropdownCountLabel;
        private static UIScrollablePanel _specScrollPanel;
        private static UIScrollbar _specScrollbar;
        private static readonly List<SpecRowSlot> _specRows = new List<SpecRowSlot>();
        private static readonly List<LeisurePolicyRowSlot> _leisurePolicyRows = new List<LeisurePolicyRowSlot>();
        private static readonly List<SpecializationDefinition> _activeSpecsScratch = new List<SpecializationDefinition>(4);
        private static bool _specDropdownOpen;

        private static UILabel _populationValueLabel;
        private static UILabel _populationSubLabel;
        private static UILabel _landValueValueLabel;
        private static UILabel _landValueSubLabel;

        private static ProceduralPieChart _buildingPieChart;
        private static readonly UILabel[] _buildingLegendValueLabels = new UILabel[4];

        private static readonly UISprite[] _ageBarSegments = new UISprite[5];
        private static readonly UILabel[] _ageLegendValueLabels = new UILabel[5];
        private static UILabel _ageEmptyLabel;

        private static readonly UISprite[] _eduBarSegments = new UISprite[4];
        private static readonly UILabel[] _eduLegendValueLabels = new UILabel[4];
        private static UILabel _eduEmptyLabel;

        private static int _activeZoneId = -1;
        private static bool _hasPositionedOnce;
        private static bool _eventsSubscribed;

        public static bool IsVisible => _panel != null && _panel.isVisible;
        public static int ActiveZoneId => _activeZoneId;

        public static void Install()
        {
            UIView view = UIView.GetAView();
            if (view == null || _panel != null) return;

            UIComponent existing = view.FindUIComponent<UIPanel>(PanelName);
            if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);

            _panel = view.AddUIComponent(typeof(UIPanel)) as UIPanel;
            if (_panel == null) return;

            _panel.name = PanelName;
            _panel.atlas = view.defaultAtlas;
            _panel.backgroundSprite = _panel.atlas != null && _panel.atlas["MenuPanel2"] != null
                ? "MenuPanel2"
                : "GenericPanel";
            _panel.color = new Color32(42, 49, 58, 248);
            _panel.size = new Vector2(PanelWidth, PanelHeight);
            _panel.zOrder = 105;
            _panel.isInteractive = true;
            _panel.isVisible = false;

            BuildHeader(view);
            BuildSpecializationDropdown(view);
            AddDivider(view, _panel, 12f, 44f, PanelWidth - 24f);

            BuildKpiCards(view, 52f);
            AddDivider(view, _panel, 12f, 114f, PanelWidth - 24f);

            BuildBuildingTypesSection(view, 122f);
            AddDivider(view, _panel, 12f, 282f, PanelWidth - 24f);

            BuildAgeSection(view, 290f);
            AddDivider(view, _panel, 12f, 394f, PanelWidth - 24f);

            BuildEducationSection(view, 402f);

            UILabel footer = CreateLabel(
                view,
                _panel,
                "Press Esc to close",
                14f,
                492f,
                PanelWidth - 28f,
                16f,
                0.66f);
            footer.textAlignment = UIHorizontalAlignment.Center;
            footer.textColor = new Color32(132, 152, 174, 235);
            footer.isInteractive = false;

            if (_panel.gameObject.GetComponent<StatsModalRefresher>() == null)
            {
                _panel.gameObject.AddComponent<StatsModalRefresher>();
            }

            SubscribeEvents();
            _hasPositionedOnce = false;
            _activeZoneId = -1;
        }

        public static void Uninstall()
        {
            UnsubscribeEvents();

            if (_buildingPieChart != null)
            {
                _buildingPieChart.DestroyTexture();
                _buildingPieChart = null;
            }

            if (_specDropdownPanel != null)
            {
                UnityEngine.Object.Destroy(_specDropdownPanel.gameObject);
                _specDropdownPanel = null;
            }
            _specRows.Clear();
            _leisurePolicyRows.Clear();
            _specDropdownOpen = false;
            _specDropdownButton = null;
            _specDropdownBtnLabel = null;
            _specDropdownChevron = null;
            _specDropdownCountLabel = null;
            _specScrollPanel = null;
            _specScrollbar = null;

            if (_panel != null)
            {
                UnityEngine.Object.Destroy(_panel.gameObject);
                _panel = null;
            }

            _zoneColorSwatch = null;
            _titleLabel = null;
            _typeSubtitleLabel = null;
            _populationValueLabel = null;
            _populationSubLabel = null;
            _landValueValueLabel = null;
            _landValueSubLabel = null;
            _ageEmptyLabel = null;
            _eduEmptyLabel = null;

            Array.Clear(_buildingLegendValueLabels, 0, _buildingLegendValueLabels.Length);
            Array.Clear(_ageBarSegments, 0, _ageBarSegments.Length);
            Array.Clear(_ageLegendValueLabels, 0, _ageLegendValueLabels.Length);
            Array.Clear(_eduBarSegments, 0, _eduBarSegments.Length);
            Array.Clear(_eduLegendValueLabels, 0, _eduLegendValueLabels.Length);

            _activeZoneId = -1;
            _hasPositionedOnce = false;
        }

        public static void Open(int zoneId)
        {
            if (zoneId <= 0) return;

            if (_panel == null)
            {
                Install();
                if (_panel == null) return;
            }

            CustomZoneData zone = CustomZoneManager.Instance.FindById(zoneId);
            if (zone == null) return;

            _activeZoneId = zoneId;
            CloseSpecDropdown();

            UIView view = UIView.GetAView();
            if (view != null)
            {
                Vector2 screen = view.GetScreenResolution();
                if (!_hasPositionedOnce)
                {
                    _hasPositionedOnce = true;
                    float cx = (screen.x - PanelWidth) * 0.5f;
                    float cy = (screen.y - PanelHeight) * 0.5f;
                    _panel.absolutePosition = ClampCoords(cx, cy, PanelWidth, PanelHeight, screen);
                }
                else
                {
                    _panel.absolutePosition = ClampCoords(
                        _panel.absolutePosition.x,
                        _panel.absolutePosition.y,
                        PanelWidth,
                        PanelHeight,
                        screen);
                }
            }

            _panel.isVisible = true;
            _panel.BringToFront();
            RefreshNow();
        }

        public static void Close()
        {
            CloseSpecDropdown();
            _activeZoneId = -1;
            if (_panel != null)
            {
                _panel.isVisible = false;
            }
        }

        public static void RefreshNow()
        {
            if (_panel == null || !_panel.isVisible || _activeZoneId <= 0) return;

            CustomZoneData zone = CustomZoneManager.Instance.FindById(_activeZoneId);
            if (zone == null)
            {
                Close();
                return;
            }

            if (_zoneColorSwatch != null)
            {
                _zoneColorSwatch.color = new Color32(zone.R, zone.G, zone.B, 255);
            }

            if (_titleLabel != null)
            {
                _titleLabel.text = string.IsNullOrEmpty(zone.Name) ? ("District " + zone.Id) : zone.Name;
            }

            if (_typeSubtitleLabel != null)
            {
                _typeSubtitleLabel.text = BuildHeaderSubtitle(zone);
            }

            RefreshSpecializationControls(zone);

            DistrictStatsSnapshot stats = DistrictStatsCollector.Collect(zone);
            ApplyStats(stats);
        }

        private static void ApplyStats(DistrictStatsSnapshot stats)
        {
            if (_populationValueLabel != null)
            {
                _populationValueLabel.text = DistrictStatsCalculator.FormatPopulation(stats.Population);
            }

            if (_populationSubLabel != null)
            {
                _populationSubLabel.text = stats.TotalBuildings == 1
                    ? "1 tracked building"
                    : (DistrictStatsCalculator.FormatPopulation(stats.TotalBuildings) + " tracked buildings");
            }

            if (_landValueValueLabel != null)
            {
                _landValueValueLabel.text = DistrictStatsCalculator.FormatLandValue(stats.AverageLandValue, ResolveCurrencySymbol());
            }

            if (_landValueSubLabel != null)
            {
                _landValueSubLabel.text = stats.LandValueFromBuildings
                    ? "Avg across buildings"
                    : "Avg across district area";
            }

            // Building Types Pie Chart & Legend
            int[] buildingCounts = stats.GetBuildingTypeCounts();
            float[] buildingPcts = DistrictStatsCalculator.ComputePercentages(buildingCounts);
            if (_buildingPieChart != null)
            {
                _buildingPieChart.SetData(buildingCounts);
            }

            for (int i = 0; i < _buildingLegendValueLabels.Length; i++)
            {
                UILabel lbl = _buildingLegendValueLabels[i];
                if (lbl == null) continue;
                lbl.text = string.Format(
                    "{0}  ({1})",
                    DistrictStatsCalculator.FormatPopulation(buildingCounts[i]),
                    DistrictStatsCalculator.FormatPercent(buildingPcts[i]));
            }

            // Demographics: Age Distribution
            int[] ageCounts = stats.GetAgeCounts();
            float[] agePcts = DistrictStatsCalculator.ComputePercentages(ageCounts);
            UpdateStackedBar(_ageBarSegments, agePcts, stats.AgeTotal > 0);
            if (_ageEmptyLabel != null)
            {
                _ageEmptyLabel.isVisible = stats.AgeTotal <= 0;
            }
            for (int i = 0; i < _ageLegendValueLabels.Length; i++)
            {
                UILabel lbl = _ageLegendValueLabels[i];
                if (lbl == null) continue;
                lbl.text = string.Format(
                    "{0} ({1})",
                    DistrictStatsCalculator.FormatPercent(agePcts[i]),
                    DistrictStatsCalculator.FormatPopulation(ageCounts[i]));
            }

            // Demographics: Education Distribution
            int[] eduCounts = stats.GetEducationCounts();
            float[] eduPcts = DistrictStatsCalculator.ComputePercentages(eduCounts);
            UpdateStackedBar(_eduBarSegments, eduPcts, stats.EducationTotal > 0);
            if (_eduEmptyLabel != null)
            {
                _eduEmptyLabel.isVisible = stats.EducationTotal <= 0;
            }
            for (int i = 0; i < _eduLegendValueLabels.Length; i++)
            {
                UILabel lbl = _eduLegendValueLabels[i];
                if (lbl == null) continue;
                lbl.text = string.Format(
                    "{0} ({1})",
                    DistrictStatsCalculator.FormatPercent(eduPcts[i]),
                    DistrictStatsCalculator.FormatPopulation(eduCounts[i]));
            }
        }

        private static void UpdateStackedBar(UISprite[] segments, float[] percentages, bool hasData)
        {
            if (segments == null || percentages == null) return;

            if (!hasData)
            {
                for (int i = 0; i < segments.Length; i++)
                {
                    if (segments[i] != null) segments[i].isVisible = false;
                }
                return;
            }

            int lastActive = -1;
            for (int i = 0; i < segments.Length && i < percentages.Length; i++)
            {
                if (percentages[i] > 0f) lastActive = i;
            }

            float cursorX = 0f;
            for (int i = 0; i < segments.Length && i < percentages.Length; i++)
            {
                UISprite seg = segments[i];
                if (seg == null) continue;

                float pct = percentages[i];
                if (pct <= 0f)
                {
                    seg.isVisible = false;
                    continue;
                }

                float segWidth = i == lastActive
                    ? Mathf.Max(1f, BarWidth - cursorX)
                    : Mathf.Clamp(BarWidth * (pct / 100f), 1f, Mathf.Max(1f, BarWidth - cursorX));

                seg.relativePosition = new Vector3(cursorX, 0f);
                seg.size = new Vector2(segWidth, BarHeight);
                seg.isVisible = true;
                cursorX += segWidth;
            }
        }

        private static void BuildHeader(UIView view)
        {
            UIDragHandle drag = _panel.AddUIComponent<UIDragHandle>();
            drag.target = _panel;
            drag.constrainToScreen = true;
            drag.size = new Vector2(240f, 42f);
            drag.relativePosition = Vector3.zero;

            _zoneColorSwatch = _panel.AddUIComponent<UISprite>();
            _zoneColorSwatch.atlas = view.defaultAtlas;
            _zoneColorSwatch.spriteName = "GenericPanel";
            _zoneColorSwatch.size = new Vector2(14f, 14f);
            _zoneColorSwatch.relativePosition = new Vector3(14f, 14f);
            _zoneColorSwatch.color = new Color32(244, 176, 58, 255);
            _zoneColorSwatch.isInteractive = false;

            _titleLabel = CreateLabel(view, _panel, "District Statistics", 35f, 7f, 204f, 19f, 0.92f);
            _titleLabel.textColor = new Color32(224, 240, 255, 255);
            _titleLabel.isInteractive = false;

            _typeSubtitleLabel = CreateLabel(view, _panel, string.Empty, 35f, 26f, 204f, 14f, 0.68f);
            _typeSubtitleLabel.textColor = new Color32(156, 184, 212, 240);
            _typeSubtitleLabel.isInteractive = false;

            // Specialization multi-select dropdown trigger right next to the district name
            _specDropdownButton = _panel.AddUIComponent<UIButton>();
            _specDropdownButton.atlas = view.defaultAtlas;
            _specDropdownButton.font = view.defaultFont;
            _specDropdownButton.size = new Vector2(158f, 24f);
            _specDropdownButton.relativePosition = new Vector3(244f, 9f);
            _specDropdownButton.normalBgSprite = "ButtonMenu";
            _specDropdownButton.hoveredBgSprite = "ButtonMenuHovered";
            _specDropdownButton.pressedBgSprite = "ButtonMenuPressed";
            _specDropdownButton.focusedBgSprite = "ButtonMenu";
            _specDropdownButton.color = new Color32(58, 70, 84, 255);
            _specDropdownButton.hoveredColor = new Color32(76, 92, 112, 255);
            _specDropdownButton.pressedColor = new Color32(48, 58, 70, 255);
            _specDropdownButton.focusedColor = _specDropdownButton.color;
            _specDropdownButton.canFocus = false;
            _specDropdownButton.eventClicked += (c, p) => ToggleSpecDropdown();

            _specDropdownBtnLabel = CreateLabel(view, _specDropdownButton, "Specializations", 8f, 4f, 130f, 16f, 0.70f);
            _specDropdownBtnLabel.textColor = new Color32(230, 240, 250, 255);
            _specDropdownBtnLabel.verticalAlignment = UIVerticalAlignment.Middle;
            _specDropdownBtnLabel.isInteractive = false;

            _specDropdownChevron = _specDropdownButton.AddUIComponent<UISprite>();
            _specDropdownChevron.atlas = ProceduralAtlas.GetOrCreate();
            _specDropdownChevron.spriteName = ProceduralAtlas.DropdownChevronIconName;
            _specDropdownChevron.size = new Vector2(12f, 12f);
            _specDropdownChevron.relativePosition = new Vector3(140f, 6f);
            _specDropdownChevron.color = new Color32(210, 226, 242, 255);
            _specDropdownChevron.isInteractive = false;

            UIButton closeBtn = _panel.AddUIComponent<UIButton>();
            closeBtn.atlas = view.defaultAtlas;
            closeBtn.font = view.defaultFont;
            closeBtn.text = "X";
            closeBtn.tooltip = "Close District Stats (Esc)";
            closeBtn.size = new Vector2(24f, 22f);
            closeBtn.relativePosition = new Vector3(PanelWidth - 32f, 10f);
            closeBtn.textScale = 0.78f;
            closeBtn.textHorizontalAlignment = UIHorizontalAlignment.Center;
            closeBtn.textVerticalAlignment = UIVerticalAlignment.Middle;
            closeBtn.normalBgSprite = "ButtonMenu";
            closeBtn.hoveredBgSprite = "ButtonMenuHovered";
            closeBtn.pressedBgSprite = "ButtonMenuPressed";
            closeBtn.focusedBgSprite = "ButtonMenu";
            closeBtn.color = new Color32(138, 58, 58, 255);
            closeBtn.hoveredColor = new Color32(195, 72, 72, 255);
            closeBtn.pressedColor = new Color32(118, 46, 46, 255);
            closeBtn.focusedColor = closeBtn.color;
            closeBtn.canFocus = false;
            closeBtn.eventClicked += (c, p) => Close();
        }

        private static void BuildSpecializationDropdown(UIView view)
        {
            UIComponent old = view.FindUIComponent<UIPanel>(SpecDropdownPanelName);
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);

            _specDropdownPanel = view.AddUIComponent(typeof(UIPanel)) as UIPanel;
            if (_specDropdownPanel == null) return;

            _specDropdownPanel.name = SpecDropdownPanelName;
            _specDropdownPanel.atlas = view.defaultAtlas;
            _specDropdownPanel.backgroundSprite = _specDropdownPanel.atlas != null && _specDropdownPanel.atlas["MenuPanel2"] != null
                ? "MenuPanel2"
                : "GenericPanel";
            _specDropdownPanel.color = new Color32(34, 40, 48, 252);
            _specDropdownPanel.size = new Vector2(SpecDropdownWidth, SpecDropdownHeight);
            _specDropdownPanel.zOrder = 120;
            _specDropdownPanel.isInteractive = true;
            _specDropdownPanel.isVisible = false;

            _specDropdownCountLabel = CreateLabel(view, _specDropdownPanel, "Specializations (0/4)", 10f, 8f, 214f, 18f, 0.76f);
            _specDropdownCountLabel.textColor = new Color32(216, 234, 250, 255);
            _specDropdownCountLabel.isInteractive = false;

            UIButton resetBtn = _specDropdownPanel.AddUIComponent<UIButton>();
            resetBtn.atlas = view.defaultAtlas;
            resetBtn.font = view.defaultFont;
            resetBtn.text = "Reset";
            resetBtn.tooltip = "Reset all 4 zone categories to Generic";
            resetBtn.size = new Vector2(56f, 20f);
            resetBtn.relativePosition = new Vector3(SpecDropdownWidth - 66f, 6f);
            resetBtn.textScale = 0.68f;
            resetBtn.textHorizontalAlignment = UIHorizontalAlignment.Center;
            resetBtn.textVerticalAlignment = UIVerticalAlignment.Middle;
            resetBtn.normalBgSprite = "ButtonMenu";
            resetBtn.hoveredBgSprite = "ButtonMenuHovered";
            resetBtn.pressedBgSprite = "ButtonMenuPressed";
            resetBtn.focusedBgSprite = "ButtonMenu";
            resetBtn.color = new Color32(102, 62, 62, 255);
            resetBtn.hoveredColor = new Color32(154, 76, 76, 255);
            resetBtn.pressedColor = new Color32(84, 50, 50, 255);
            resetBtn.focusedColor = resetBtn.color;
            resetBtn.canFocus = false;
            resetBtn.eventClicked += (c, p) => ResetAllSpecializations();

            AddDivider(view, _specDropdownPanel, 8f, 30f, SpecDropdownWidth - 16f);

            const float scrollX = 8f;
            const float scrollY = 35f;
            const float scrollW = SpecDropdownWidth - 30f;
            const float scrollH = SpecDropdownHeight - 43f;

            _specScrollPanel = _specDropdownPanel.AddUIComponent<UIScrollablePanel>();
            _specScrollPanel.size = new Vector2(scrollW, scrollH);
            _specScrollPanel.relativePosition = new Vector3(scrollX, scrollY);
            _specScrollPanel.clipChildren = true;
            _specScrollPanel.scrollWheelDirection = UIOrientation.Vertical;
            _specScrollPanel.builtinKeyNavigation = true;
            _specScrollPanel.scrollWithArrowKeys = true;
            _specScrollPanel.scrollWheelAmount = 28;

            CreateSpecScrollbar(view, _specDropdownPanel, _specScrollPanel, scrollX + scrollW + 4f, scrollY, 10f, scrollH);

            _specRows.Clear();
            _leisurePolicyRows.Clear();

            UITextureAtlas customAtlas = ProceduralAtlas.GetOrCreate();
            float cursorY = 2f;

            for (int c = 0; c < SpecializationCatalog.AllCategories.Length; c++)
            {
                SpecializationCategory cat = SpecializationCatalog.AllCategories[c];
                Color32 catColor = GetCategoryColor(cat);

                if (c > 0)
                {
                    AddDivider(view, _specScrollPanel, 2f, cursorY + 2f, scrollW - 4f);
                    cursorY += 7f;
                }

                // Category header pill + title
                UISprite dot = _specScrollPanel.AddUIComponent<UISprite>();
                dot.atlas = view.defaultAtlas;
                dot.spriteName = "GenericPanel";
                dot.size = new Vector2(8f, 8f);
                dot.relativePosition = new Vector3(4f, cursorY + 4f);
                dot.color = catColor;
                dot.isInteractive = false;

                UILabel catHeader = CreateLabel(view, _specScrollPanel, SpecializationCatalog.GetCategoryTitle(cat), 16f, cursorY, scrollW - 20f, 16f, 0.68f);
                catHeader.textColor = catColor;
                catHeader.isInteractive = false;
                cursorY += 18f;

                SpecializationDefinition[] options = SpecializationCatalog.GetOptions(cat);
                for (int i = 0; i < options.Length; i++)
                {
                    SpecializationDefinition def = options[i];
                    SpecRowSlot slot = CreateSpecRow(view, customAtlas, def, cursorY, scrollW);
                    _specRows.Add(slot);
                    cursorY += 27f;

                    // Place Leisure's linked policies indented right beneath Leisure
                    if (def.BitMask == SpecializationMasks.Leisure)
                    {
                        PolicyDefinition[] leisurePolicies = SpecializationCatalog.LeisurePolicies;
                        for (int lp = 0; lp < leisurePolicies.Length; lp++)
                        {
                            LeisurePolicyRowSlot pSlot = CreateLeisurePolicyRow(view, customAtlas, leisurePolicies[lp], cursorY, scrollW);
                            _leisurePolicyRows.Add(pSlot);
                            cursorY += 25f;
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
            UIButton btn = _specScrollPanel.AddUIComponent<UIButton>();
            btn.atlas = view.defaultAtlas;
            btn.font = view.defaultFont;
            btn.size = new Vector2(width, 25f);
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
                icon.relativePosition = new Vector3(10f, 7.5f);
            }
            else
            {
                icon.size = new Vector2(19f, 19f);
                icon.relativePosition = new Vector3(6f, 3f);
            }
            icon.isInteractive = false;

            UILabel lbl = CreateLabel(view, btn, SpecializationCatalog.GetDisplayName(def), 30f, 4f, width - 56f, 17f, 0.72f);
            lbl.verticalAlignment = UIVerticalAlignment.Middle;
            lbl.isInteractive = false;

            UISprite tick = btn.AddUIComponent<UISprite>();
            tick.atlas = customAtlas;
            tick.spriteName = ProceduralAtlas.CheckmarkIconName;
            tick.size = new Vector2(15f, 15f);
            tick.relativePosition = new Vector3(width - 22f, 5f);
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
            const float indent = 16f;
            float rowW = width - indent;

            UIButton btn = _specScrollPanel.AddUIComponent<UIButton>();
            btn.atlas = view.defaultAtlas;
            btn.font = view.defaultFont;
            btn.size = new Vector2(rowW, 23f);
            btn.relativePosition = new Vector3(indent, y);
            btn.normalBgSprite = "GenericPanel";
            btn.hoveredBgSprite = "GenericPanel";
            btn.pressedBgSprite = "GenericPanel";
            btn.focusedBgSprite = "GenericPanel";
            btn.canFocus = false;

            UISprite accent = btn.AddUIComponent<UISprite>();
            accent.atlas = view.defaultAtlas;
            accent.spriteName = "GenericPanel";
            accent.size = new Vector2(3f, 17f);
            accent.relativePosition = new Vector3(3f, 3f);
            accent.color = new Color32(96, 168, 240, 210);
            accent.isInteractive = false;

            UISprite icon = btn.AddUIComponent<UISprite>();
            icon.atlas = view.defaultAtlas;
            icon.size = new Vector2(17f, 17f);
            icon.relativePosition = new Vector3(10f, 3f);
            icon.isInteractive = false;

            UILabel lbl = CreateLabel(view, btn, PolicyCatalog.GetDisplayName(def), 31f, 3f, rowW - 54f, 17f, 0.68f);
            lbl.verticalAlignment = UIVerticalAlignment.Middle;
            lbl.isInteractive = false;

            UISprite tick = btn.AddUIComponent<UISprite>();
            tick.atlas = customAtlas;
            tick.spriteName = ProceduralAtlas.CheckmarkIconName;
            tick.size = new Vector2(14f, 14f);
            tick.relativePosition = new Vector3(rowW - 20f, 4.5f);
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

        private static void ToggleSpecDropdown()
        {
            if (_specDropdownOpen)
            {
                CloseSpecDropdown();
            }
            else
            {
                OpenSpecDropdown();
            }
        }

        private static void OpenSpecDropdown()
        {
            if (_specDropdownPanel == null || _activeZoneId <= 0) return;
            _specDropdownOpen = true;
            PositionSpecDropdown();
            _specDropdownPanel.isVisible = true;
            _specDropdownPanel.BringToFront();

            CustomZoneData zone = CustomZoneManager.Instance.FindById(_activeZoneId);
            if (zone != null)
            {
                RefreshSpecializationControls(zone);
            }
        }

        private static void CloseSpecDropdown()
        {
            _specDropdownOpen = false;
            if (_specDropdownPanel != null)
            {
                _specDropdownPanel.isVisible = false;
            }

            CustomZoneData zone = _activeZoneId > 0 ? CustomZoneManager.Instance.FindById(_activeZoneId) : null;
            if (zone != null)
            {
                RefreshSpecButtonVisuals(zone.Policies);
            }
        }

        private static void PositionSpecDropdown()
        {
            if (_specDropdownPanel == null || _specDropdownButton == null) return;
            UIView view = UIView.GetAView();
            if (view == null) return;

            Vector2 screen = view.GetScreenResolution();
            Vector3 btnPos = _specDropdownButton.absolutePosition;
            float x = btnPos.x + _specDropdownButton.width - SpecDropdownWidth;
            float y = btnPos.y + _specDropdownButton.height + 4f;
            if (y + SpecDropdownHeight + 8f > screen.y)
            {
                y = Mathf.Max(8f, btnPos.y - SpecDropdownHeight - 4f);
            }
            _specDropdownPanel.absolutePosition = ClampCoords(x, y, SpecDropdownWidth, SpecDropdownHeight, screen);
        }

        private static void OnSpecRowClicked(SpecRowSlot slot)
        {
            if (slot == null || !slot.IsLoaded || _activeZoneId <= 0) return;
            CustomZoneData zone = CustomZoneManager.Instance.FindById(_activeZoneId);
            if (zone == null) return;

            PolicySet updated = PolicyMerger.ToggleSpecialization(
                zone.Policies,
                slot.Definition.Category,
                slot.Definition.BitMask);

            CustomZoneManager.Instance.TryUpdateZonePolicies(zone.Id, updated);
            CustomPoliciesPanel.Refresh();
            CustomDistrictsUI.RefreshUI();
            RefreshNow();
        }

        private static void OnLeisurePolicyRowClicked(LeisurePolicyRowSlot slot)
        {
            if (slot == null || !slot.IsLoaded || _activeZoneId <= 0) return;
            CustomZoneData zone = CustomZoneManager.Instance.FindById(_activeZoneId);
            if (zone == null) return;

            // Only toggle Leisure policies when Leisure specialization is active on this district
            if (!zone.Policies.HasSpecializationBit(SpecializationMasks.Leisure)) return;

            PolicySet updated = PolicyMerger.TogglePolicy(
                zone.Policies,
                slot.Definition.Category,
                slot.Definition.BitMask);

            CustomZoneManager.Instance.TryUpdateZonePolicies(zone.Id, updated);
            CustomPoliciesPanel.Refresh();
            CustomDistrictsUI.RefreshUI();
            RefreshNow();
        }

        private static void ResetAllSpecializations()
        {
            if (_activeZoneId <= 0) return;
            CustomZoneData zone = CustomZoneManager.Instance.FindById(_activeZoneId);
            if (zone == null || !zone.Policies.HasSpecializations) return;

            PolicySet updated = zone.Policies.WithSpecialization(0u);
            CustomZoneManager.Instance.TryUpdateZonePolicies(zone.Id, updated);
            CustomPoliciesPanel.Refresh();
            CustomDistrictsUI.RefreshUI();
            RefreshNow();
        }

        private static void RefreshSpecializationControls(CustomZoneData zone)
        {
            if (zone == null) return;
            PolicySet policies = zone.Policies;

            RefreshSpecButtonVisuals(policies);

            if (_specDropdownCountLabel != null)
            {
                _specDropdownCountLabel.text = string.Format("Specializations ({0}/4 selected)", policies.SpecializationCount);
            }

            if (!_specDropdownOpen) return;

            UIView view = UIView.GetAView();
            UITextureAtlas atlas = view != null ? view.defaultAtlas : null;
            bool leisureActive = policies.HasSpecializationBit(SpecializationMasks.Leisure);

            for (int i = 0; i < _specRows.Count; i++)
            {
                SpecRowSlot slot = _specRows[i];
                SpecializationDefinition def = slot.Definition;
                bool loaded = SpecializationCatalog.IsLoaded(def);
                slot.IsLoaded = loaded;

                uint activeCategoryBit = policies.GetSpecialization(def.Category);
                bool selected = def.IsGeneric
                    ? (activeCategoryBit == 0u)
                    : (loaded && activeCategoryBit == def.BitMask);

                slot.Label.text = SpecializationCatalog.GetDisplayName(def);
                slot.Button.tooltip = SpecializationCatalog.GetTooltip(def, loaded);
                UpdateSpecRowVisuals(slot, atlas, loaded, selected);
            }

            for (int i = 0; i < _leisurePolicyRows.Count; i++)
            {
                LeisurePolicyRowSlot pSlot = _leisurePolicyRows[i];
                PolicyDefinition pDef = pSlot.Definition;
                bool loaded = PolicyCatalog.IsLoaded(pDef);
                pSlot.IsLoaded = loaded;
                bool active = loaded && policies.HasBit(pDef.Category, pDef.BitMask);

                pSlot.Label.text = PolicyCatalog.GetDisplayName(pDef);
                pSlot.Button.tooltip = leisureActive
                    ? PolicyCatalog.GetTooltip(pDef, loaded)
                    : (PolicyCatalog.GetTooltip(pDef, loaded) + "\n(Select Leisure specialization above to enable)");
                UpdateLeisurePolicyRowVisuals(pSlot, atlas, loaded, leisureActive, active);
            }
        }

        private static void RefreshSpecButtonVisuals(PolicySet policies)
        {
            if (_specDropdownButton == null) return;

            int count = policies.SpecializationCount;
            if (_specDropdownBtnLabel != null)
            {
                _specDropdownBtnLabel.text = count > 0
                    ? string.Format("Specializations ({0}/4)", count)
                    : "Specializations";
            }

            _specDropdownButton.tooltip = SpecializationCatalog.BuildSummaryTooltip(policies);

            if (_specDropdownOpen)
            {
                _specDropdownButton.color = new Color32(48, 134, 204, 255);
                _specDropdownButton.hoveredColor = new Color32(62, 152, 224, 255);
                _specDropdownButton.pressedColor = new Color32(40, 114, 176, 255);
                _specDropdownButton.focusedColor = _specDropdownButton.color;
            }
            else if (count > 0)
            {
                _specDropdownButton.color = new Color32(42, 108, 162, 255);
                _specDropdownButton.hoveredColor = new Color32(58, 132, 194, 255);
                _specDropdownButton.pressedColor = new Color32(36, 92, 138, 255);
                _specDropdownButton.focusedColor = _specDropdownButton.color;
            }
            else
            {
                _specDropdownButton.color = new Color32(58, 70, 84, 255);
                _specDropdownButton.hoveredColor = new Color32(76, 92, 112, 255);
                _specDropdownButton.pressedColor = new Color32(48, 58, 70, 255);
                _specDropdownButton.focusedColor = _specDropdownButton.color;
            }
        }

        private static void UpdateSpecRowVisuals(SpecRowSlot slot, UITextureAtlas atlas, bool loaded, bool selected)
        {
            SpecializationDefinition def = slot.Definition;
            Color32 catColor = GetCategoryColor(def.Category);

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
                slot.Button.color = new Color32(40, 44, 50, 190);
                slot.Button.hoveredColor = new Color32(44, 48, 56, 200);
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
                    Color32 selBg = GetCategorySelectedBg(def.Category);
                    slot.Button.color = selBg;
                    slot.Button.hoveredColor = BrightenColor(selBg, 22);
                    slot.Button.pressedColor = DarkenColor(selBg, 18);
                    slot.Tick.color = new Color32(255, 255, 255, 255);
                }
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(255, 255, 255, 255);
                slot.Tick.isVisible = true;
            }
            else
            {
                slot.Button.color = new Color32(48, 56, 66, 240);
                slot.Button.hoveredColor = new Color32(66, 78, 92, 255);
                slot.Button.pressedColor = new Color32(42, 48, 56, 255);
                slot.Button.focusedColor = slot.Button.color;
                slot.Label.textColor = new Color32(208, 218, 228, 255);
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
                slot.Button.color = new Color32(38, 43, 50, 180);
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
                slot.Button.color = new Color32(42, 50, 60, 235);
                slot.Button.hoveredColor = new Color32(60, 72, 86, 255);
                slot.Button.pressedColor = new Color32(36, 44, 52, 255);
                slot.Button.focusedColor = slot.Button.color;
                slot.AccentBar.color = new Color32(96, 168, 240, 200);
                slot.Label.textColor = new Color32(198, 212, 226, 255);
                slot.Tick.isVisible = false;
            }
        }

        private static string BuildHeaderSubtitle(CustomZoneData zone)
        {
            string baseType = CustomDistrictTypeInfo.GetDisplayName(zone.DistrictType);
            if (!zone.Policies.HasSpecializations) return baseType;

            SpecializationCatalog.CollectActiveSpecializations(zone.Policies, _activeSpecsScratch);
            if (_activeSpecsScratch.Count == 0) return baseType;

            var sb = new StringBuilder(baseType);
            sb.Append(" \u00B7 ");
            for (int i = 0; i < _activeSpecsScratch.Count; i++)
            {
                if (i > 0) sb.Append(", ");
                sb.Append(SpecializationCatalog.GetDisplayName(_activeSpecsScratch[i]));
            }
            return sb.ToString();
        }

        private static Color32 GetCategoryColor(SpecializationCategory category)
        {
            switch (category)
            {
                case SpecializationCategory.Industrial: return BuildingTypeColors[2];
                case SpecializationCategory.Commercial: return BuildingTypeColors[1];
                case SpecializationCategory.Office: return BuildingTypeColors[3];
                case SpecializationCategory.Residential: return BuildingTypeColors[0];
                default: return new Color32(180, 200, 220, 255);
            }
        }

        private static Color32 GetCategorySelectedBg(SpecializationCategory category)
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

        private static Color32 BrightenColor(Color32 c, int delta)
        {
            return new Color32(
                (byte)Mathf.Min(255, c.r + delta),
                (byte)Mathf.Min(255, c.g + delta),
                (byte)Mathf.Min(255, c.b + delta),
                c.a);
        }

        private static Color32 DarkenColor(Color32 c, int delta)
        {
            return new Color32(
                (byte)Mathf.Max(0, c.r - delta),
                (byte)Mathf.Max(0, c.g - delta),
                (byte)Mathf.Max(0, c.b - delta),
                c.a);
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

        private static string ResolvePolicySprite(
            UITextureAtlas atlas,
            PolicyDefinition def,
            bool enabled,
            bool active,
            out bool fallbackDimmed)
        {
            fallbackDimmed = false;
            if (atlas == null || def == null) return string.Empty;

            if (active && enabled)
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
            return string.Empty;
        }

        private static void CreateSpecScrollbar(
            UIView view,
            UIPanel parent,
            UIScrollablePanel target,
            float x,
            float y,
            float w,
            float h)
        {
            _specScrollbar = parent.AddUIComponent<UIScrollbar>();
            _specScrollbar.size = new Vector2(w, h);
            _specScrollbar.relativePosition = new Vector3(x, y);
            _specScrollbar.orientation = UIOrientation.Vertical;
            _specScrollbar.minValue = 0f;
            _specScrollbar.value = 0f;
            _specScrollbar.incrementAmount = 28f;

            UISlicedSprite track = _specScrollbar.AddUIComponent<UISlicedSprite>();
            track.atlas = view.defaultAtlas;
            track.spriteName = "ScrollbarTrack";
            track.size = _specScrollbar.size;
            track.relativePosition = Vector3.zero;
            track.color = new Color32(24, 28, 34, 220);
            _specScrollbar.trackObject = track;

            UISlicedSprite thumb = track.AddUIComponent<UISlicedSprite>();
            thumb.atlas = view.defaultAtlas;
            thumb.spriteName = "ScrollbarThumb";
            thumb.size = new Vector2(w, 40f);
            thumb.color = new Color32(130, 155, 180, 235);
            _specScrollbar.thumbObject = thumb;

            target.verticalScrollbar = _specScrollbar;
        }

        private static bool IsMouseOverComponent(UIComponent comp)
        {
            if (comp == null || !comp.isVisible) return false;
            UIView view = UIView.GetAView();
            if (view == null) return false;
            Vector2 uiRes = view.GetScreenResolution();
            float scaleX = uiRes.x / Mathf.Max(1f, Screen.width);
            float scaleY = uiRes.y / Mathf.Max(1f, Screen.height);
            float mx = Input.mousePosition.x * scaleX;
            float my = (Screen.height - Input.mousePosition.y) * scaleY;
            Vector3 pos = comp.absolutePosition;
            Vector2 sz = comp.size;
            return mx >= pos.x && mx <= pos.x + sz.x && my >= pos.y && my <= pos.y + sz.y;
        }

        private static void BuildKpiCards(UIView view, float y)
        {
            const float cardW = 200f;
            const float cardH = 54f;

            UIPanel popCard = CreateCard(view, _panel, 14f, y, cardW, cardH);
            UILabel popHeader = CreateLabel(view, popCard, "POPULATION", 10f, 5f, cardW - 20f, 13f, 0.64f);
            popHeader.textColor = new Color32(150, 174, 198, 255);
            popHeader.isInteractive = false;

            _populationValueLabel = CreateLabel(view, popCard, "0", 10f, 18f, cardW - 20f, 21f, 1.15f);
            _populationValueLabel.textColor = new Color32(242, 248, 255, 255);
            _populationValueLabel.isInteractive = false;

            _populationSubLabel = CreateLabel(view, popCard, "0 tracked buildings", 10f, 38f, cardW - 20f, 13f, 0.63f);
            _populationSubLabel.textColor = new Color32(142, 164, 186, 235);
            _populationSubLabel.isInteractive = false;

            UIPanel lvCard = CreateCard(view, _panel, 226f, y, cardW, cardH);
            UILabel lvHeader = CreateLabel(view, lvCard, "AVERAGE LAND VALUE", 10f, 5f, cardW - 20f, 13f, 0.64f);
            lvHeader.textColor = new Color32(150, 174, 198, 255);
            lvHeader.isInteractive = false;

            _landValueValueLabel = CreateLabel(view, lvCard, "\u20A10/m\u00B2", 10f, 18f, cardW - 20f, 21f, 1.15f);
            _landValueValueLabel.textColor = new Color32(142, 230, 166, 255);
            _landValueValueLabel.isInteractive = false;

            _landValueSubLabel = CreateLabel(view, lvCard, "Avg across district area", 10f, 38f, cardW - 20f, 13f, 0.63f);
            _landValueSubLabel.textColor = new Color32(142, 164, 186, 235);
            _landValueSubLabel.isInteractive = false;
        }

        private static void BuildBuildingTypesSection(UIView view, float y)
        {
            UILabel header = CreateLabel(view, _panel, "BUILDING TYPES BREAKDOWN", 14f, y, PanelWidth - 28f, 16f, 0.72f);
            header.textColor = new Color32(175, 195, 215, 255);
            header.isInteractive = false;

            _buildingPieChart = new ProceduralPieChart(view, _panel, 20f, y + 20f, 132f, BuildingTypeColors);

            const float legendX = 168f;
            const float legendW = PanelWidth - legendX - 16f;
            const float rowStartY = 26f;
            const float rowPitch = 30f;

            for (int i = 0; i < 4; i++)
            {
                float ry = y + rowStartY + i * rowPitch;

                UISprite swatch = _panel.AddUIComponent<UISprite>();
                swatch.atlas = view.defaultAtlas;
                swatch.spriteName = "GenericPanel";
                swatch.size = new Vector2(12f, 12f);
                swatch.relativePosition = new Vector3(legendX, ry + 3f);
                swatch.color = BuildingTypeColors[i];
                swatch.isInteractive = false;

                UILabel nameLbl = CreateLabel(view, _panel, BuildingTypeNames[i], legendX + 18f, ry, 108f, 18f, 0.78f);
                nameLbl.textColor = new Color32(226, 234, 242, 255);
                nameLbl.isInteractive = false;

                UILabel valLbl = CreateLabel(view, _panel, "0  (0%)", legendX + 126f, ry, legendW - 126f, 18f, 0.76f);
                valLbl.textAlignment = UIHorizontalAlignment.Right;
                valLbl.textColor = new Color32(190, 206, 222, 255);
                valLbl.isInteractive = false;
                _buildingLegendValueLabels[i] = valLbl;
            }
        }

        private static void BuildAgeSection(UIView view, float y)
        {
            UILabel header = CreateLabel(view, _panel, "DEMOGRAPHICS \u2014 AGE DISTRIBUTION", 14f, y, PanelWidth - 28f, 16f, 0.72f);
            header.textColor = new Color32(175, 195, 215, 255);
            header.isInteractive = false;

            CreateStackedBarTrack(view, _panel, 14f, y + 20f, _ageBarSegments, AgeGroupColors, out _ageEmptyLabel);
            _ageEmptyLabel.text = "No residents in district";

            const float colW = 202f;
            const float colGap = 8f;
            const float gridStartY = 40f;
            const float rowPitch = 20f;

            for (int i = 0; i < AgeGroupNames.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float rx = 14f + col * (colW + colGap);
                float ry = y + gridStartY + row * rowPitch;

                BuildDemographicLegendRow(
                    view,
                    rx,
                    ry,
                    colW,
                    AgeGroupColors[i],
                    AgeGroupNames[i],
                    out _ageLegendValueLabels[i]);
            }
        }

        private static void BuildEducationSection(UIView view, float y)
        {
            UILabel header = CreateLabel(view, _panel, "DEMOGRAPHICS \u2014 EDUCATION DISTRIBUTION", 14f, y, PanelWidth - 28f, 16f, 0.72f);
            header.textColor = new Color32(175, 195, 215, 255);
            header.isInteractive = false;

            CreateStackedBarTrack(view, _panel, 14f, y + 20f, _eduBarSegments, EducationLevelColors, out _eduEmptyLabel);
            _eduEmptyLabel.text = "No residents in district";

            const float colW = 202f;
            const float colGap = 8f;
            const float gridStartY = 40f;
            const float rowPitch = 20f;

            for (int i = 0; i < EducationLevelNames.Length; i++)
            {
                int col = i % 2;
                int row = i / 2;
                float rx = 14f + col * (colW + colGap);
                float ry = y + gridStartY + row * rowPitch;

                BuildDemographicLegendRow(
                    view,
                    rx,
                    ry,
                    colW,
                    EducationLevelColors[i],
                    EducationLevelNames[i],
                    out _eduLegendValueLabels[i]);
            }
        }

        private static UIPanel CreateStackedBarTrack(
            UIView view,
            UIPanel parent,
            float x,
            float y,
            UISprite[] segmentSlots,
            Color32[] colors,
            out UILabel emptyLabel)
        {
            UIPanel track = parent.AddUIComponent<UIPanel>();
            track.atlas = view.defaultAtlas;
            track.backgroundSprite = "GenericPanel";
            track.color = new Color32(28, 33, 40, 235);
            track.size = new Vector2(BarWidth, BarHeight);
            track.relativePosition = new Vector3(x, y);
            track.clipChildren = true;
            track.isInteractive = false;

            for (int i = 0; i < segmentSlots.Length; i++)
            {
                UISprite seg = track.AddUIComponent<UISprite>();
                seg.atlas = view.defaultAtlas;
                seg.spriteName = "GenericPanel";
                seg.color = i < colors.Length ? colors[i] : new Color32(180, 180, 180, 255);
                seg.size = new Vector2(0f, BarHeight);
                seg.relativePosition = Vector3.zero;
                seg.isInteractive = false;
                seg.isVisible = false;
                segmentSlots[i] = seg;
            }

            emptyLabel = CreateLabel(view, track, "No data", 0f, 0f, BarWidth, BarHeight, 0.62f);
            emptyLabel.textAlignment = UIHorizontalAlignment.Center;
            emptyLabel.verticalAlignment = UIVerticalAlignment.Middle;
            emptyLabel.textColor = new Color32(138, 154, 170, 220);
            emptyLabel.isInteractive = false;
            return track;
        }

        private static void BuildDemographicLegendRow(
            UIView view,
            float x,
            float y,
            float width,
            Color32 color,
            string label,
            out UILabel valueLabel)
        {
            UISprite swatch = _panel.AddUIComponent<UISprite>();
            swatch.atlas = view.defaultAtlas;
            swatch.spriteName = "GenericPanel";
            swatch.size = new Vector2(10f, 10f);
            swatch.relativePosition = new Vector3(x, y + 3f);
            swatch.color = color;
            swatch.isInteractive = false;

            UILabel nameLbl = CreateLabel(view, _panel, label, x + 14f, y, 106f, 16f, 0.70f);
            nameLbl.textColor = new Color32(216, 226, 236, 255);
            nameLbl.isInteractive = false;

            valueLabel = CreateLabel(view, _panel, "0% (0)", x + 114f, y, width - 114f, 16f, 0.68f);
            valueLabel.textAlignment = UIHorizontalAlignment.Right;
            valueLabel.textColor = new Color32(178, 196, 214, 255);
            valueLabel.isInteractive = false;
        }

        private static UIPanel CreateCard(UIView view, UIPanel parent, float x, float y, float w, float h)
        {
            UIPanel card = parent.AddUIComponent<UIPanel>();
            card.atlas = view.defaultAtlas;
            card.backgroundSprite = "GenericPanel";
            card.color = new Color32(30, 36, 44, 230);
            card.size = new Vector2(w, h);
            card.relativePosition = new Vector3(x, y);
            card.isInteractive = false;
            return card;
        }

        private static void AddDivider(UIView view, UIComponent parent, float x, float y, float w)
        {
            UISprite line = parent.AddUIComponent<UISprite>();
            line.atlas = view.defaultAtlas;
            line.spriteName = "GenericPanel";
            line.color = new Color32(255, 255, 255, 28);
            line.size = new Vector2(w, 1f);
            line.relativePosition = new Vector3(x, y);
            line.isInteractive = false;
        }

        private static UILabel CreateLabel(UIView view, UIComponent parent, string text, float x, float y, float w, float h, float scale)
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

        private static string ResolveCurrencySymbol()
        {
            try
            {
                if (Locale.Exists("MONEY_CURRENCY"))
                {
                    string localized = Locale.Get("MONEY_CURRENCY");
                    if (!string.IsNullOrEmpty(localized)) return localized;
                }
            }
            catch
            {
                // Ignore locale errors and fall back to default symbol.
            }
            return "\u20A1";
        }

        private static Vector3 ClampCoords(float x, float y, float w, float h, Vector2 screen)
        {
            float cx = Mathf.Clamp(x, 8f, Mathf.Max(8f, screen.x - w - 8f));
            float cy = Mathf.Clamp(y, 8f, Mathf.Max(8f, screen.y - h - 8f));
            return new Vector3(cx, cy);
        }

        private static void SubscribeEvents()
        {
            if (_eventsSubscribed) return;
            _eventsSubscribed = true;
            CustomZoneManager.Instance.OnZonesChanged += OnDataSourceChanged;
            ZoneBuildingRegistry.Instance.OnRegistryChanged += OnDataSourceChanged;
        }

        private static void UnsubscribeEvents()
        {
            if (!_eventsSubscribed) return;
            _eventsSubscribed = false;
            CustomZoneManager.Instance.OnZonesChanged -= OnDataSourceChanged;
            ZoneBuildingRegistry.Instance.OnRegistryChanged -= OnDataSourceChanged;
        }

        private static void OnDataSourceChanged()
        {
            if (IsVisible)
            {
                RefreshNow();
            }
        }

        private sealed class StatsModalRefresher : MonoBehaviour
        {
            private const float RefreshIntervalSeconds = 1.0f;
            private float _nextRefresh;

            private void Update()
            {
                if (!IsVisible) return;

                if (_specDropdownOpen)
                {
                    PositionSpecDropdown();

                    if (Input.GetMouseButtonDown(0)
                        && !IsMouseOverComponent(_specDropdownPanel)
                        && !IsMouseOverComponent(_specDropdownButton))
                    {
                        CloseSpecDropdown();
                    }
                }

                if (Input.GetKeyDown(KeyCode.Escape))
                {
                    if (_specDropdownOpen)
                    {
                        CloseSpecDropdown();
                    }
                    else
                    {
                        Close();
                    }
                    return;
                }

                if (Time.unscaledTime >= _nextRefresh)
                {
                    _nextRefresh = Time.unscaledTime + RefreshIntervalSeconds;
                    RefreshNow();
                }
            }
        }
    }
}
