using System;
using ColossalFramework.UI;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using PolyDistrict.Rendering;
using PolyDistrict.Tools;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Floating draggable polygon-icon button and neatened Custom Districts panel featuring:
    /// - 7 custom district types
    /// - Full interactive 2D HSV Color Picker (for both Infill & Outline) + presets + opacity
    /// - Outlines section: tick toggle (on by default), colour, thickness, and dash sliders
    /// - Built-in game font selector + font size slider + type subtitle toggle
    /// </summary>
    public static class CustomDistrictsUI
    {
        private const string ButtonName = "PolyDistrictFloatingIconBtn";
        private const string PanelName = "PolyDistrictCustomPanel";
        private const float DragThresholdSq = 25f;

        private static UIButton _toggleButton;
        private static UISprite _toggleIcon;
        private static UIPanel _toolPanel;

        private static UIButton _drawBtn;
        private static UIButton _editBtn;
        private static UIButton _deleteBtn;
        private static UIButton _snapBtn;
        private static UIButton _alwaysShowBtn;
        private static UIButton _typeSubBtn;
        private static UIButton _policiesBtn;
        private static UIButton _specsBtn;
        private static UIButton _curveBtn;

        private static UIDropDown _typeDropdown;
        private static UITextField _nameField;

        // Colour picker targets either Infill or Outline
        private static bool _editingOutlineColor;
        private static UIButton _infillTargetBtn;
        private static UIButton _outlineTargetBtn;
        private static HsvColorPickerControl _colorPicker;
        private static UISprite _colorPreview;
        private static UILabel _hexLabel;
        private static UISlider _opacitySlider;
        private static UILabel _opacityValueLabel;

        // Outlines section controls
        private static UISprite _outlineColorSwatch;
        private static UISlider _thicknessSlider;
        private static UILabel _thicknessValueLabel;
        private static UISlider _dashSlider;
        private static UILabel _dashValueLabel;

        // Font section controls
        private static UIDropDown _fontDropdown;
        private static UISlider _fontSizeSlider;
        private static UILabel _fontSizeValueLabel;
        private static UILabel _zoneCountLabel;

        // Dedicated visibility icon row controls (Outline, Name, Fill, Policies) + Icon Opacity
        private static UIButton _visOutlineBtn;
        private static UISprite _visOutlineIcon;
        private static UIButton _visNameBtn;
        private static UISprite _visNameIcon;
        private static UIButton _visFillBtn;
        private static UISprite _visFillIcon;
        private static UIButton _visPolicyBtn;
        private static UISprite _visPolicyIcon;
        private static UISlider _iconOpacitySlider;
        private static UILabel _iconOpacityValueLabel;

        private static bool _suppressCallbacks;
        private static bool _zoneEventSubscribed;
        private static bool _toolEventSubscribed;
        private static int _lastSyncedSelectedZoneId = -1;

        // Drag state for floating icon button
        private static bool _buttonPointerDown;
        private static bool _buttonDragged;
        private static Vector2 _dragStartGuiMouse;
        private static Vector3 _dragStartButtonPos;

        internal static Vector3 ToolPanelAbsolutePosition => _toolPanel != null ? _toolPanel.absolutePosition : Vector3.zero;
        internal static Vector2 ToolPanelSize => _toolPanel != null ? _toolPanel.size : new Vector2(468f, 492f);

        public static void Install()
        {
            UIView view = UIView.GetAView();
            if (view == null)
            {
                Debug.LogWarning("[PolyDistrict] UIView not available during Install.");
                return;
            }

            GameFontCatalog.Refresh();
            if (!UnifiedUIIntegration.TryRegister(SetCustomDistrictsMode))
            {
                CreateFloatingIconButton(view);
            }
            CreateToolPanel(view);
            CustomPoliciesPanel.Install(view);
            SubscribeEvents();
            RefreshUI();
            Debug.Log("[PolyDistrict] Custom Districts UI installed.");
        }

        public static void Uninstall()
        {
            UnsubscribeEvents();
            CustomPoliciesPanel.Uninstall();
            UnifiedUIIntegration.Unregister();

            if (_colorPicker != null)
            {
                _colorPicker.DestroyTextures();
                _colorPicker = null;
            }
            if (_toggleButton != null)
            {
                UnityEngine.Object.Destroy(_toggleButton.gameObject);
                _toggleButton = null;
                _toggleIcon = null;
            }
            if (_toolPanel != null)
            {
                UnityEngine.Object.Destroy(_toolPanel.gameObject);
                _toolPanel = null;
            }

            _drawBtn = null;
            _editBtn = null;
            _deleteBtn = null;
            _snapBtn = null;
            _alwaysShowBtn = null;
            _typeSubBtn = null;
            _policiesBtn = null;
            _specsBtn = null;
            _curveBtn = null;
            _typeDropdown = null;
            _nameField = null;
            _infillTargetBtn = null;
            _outlineTargetBtn = null;
            _colorPreview = null;
            _hexLabel = null;
            _opacitySlider = null;
            _opacityValueLabel = null;
            _outlineColorSwatch = null;
            _thicknessSlider = null;
            _thicknessValueLabel = null;
            _dashSlider = null;
            _dashValueLabel = null;
            _fontDropdown = null;
            _fontSizeSlider = null;
            _fontSizeValueLabel = null;
            _zoneCountLabel = null;
            _visOutlineBtn = null;
            _visOutlineIcon = null;
            _visNameBtn = null;
            _visNameIcon = null;
            _visFillBtn = null;
            _visFillIcon = null;
            _visPolicyBtn = null;
            _visPolicyIcon = null;
            _iconOpacitySlider = null;
            _iconOpacityValueLabel = null;
            _lastSyncedSelectedZoneId = -1;
            _editingOutlineColor = false;
        }

        public static void BindToolEvents()
        {
            if (_toolEventSubscribed || CustomPolygonTool.Instance == null) return;
            _toolEventSubscribed = true;
            CustomPolygonTool.Instance.OnStateChanged += RefreshUI;
        }

        public static void OnToolActivated()
        {
            if (_toolPanel != null)
            {
                ClampPanelToScreen();
                _toolPanel.isVisible = true;
            }
            CustomPoliciesPanel.SyncVisibilityWithMainPanel(true);
            RefreshUI();
        }

        public static void OnToolDeactivated()
        {
            if (_toolPanel != null)
            {
                _toolPanel.isVisible = false;
            }
            CustomPoliciesPanel.SyncVisibilityWithMainPanel(false);
            RefreshUI();
        }

        private static void ToggleCustomDistrictsMode()
        {
            bool currentlyOpen = _toolPanel != null && _toolPanel.isVisible && CustomPolygonTool.IsToolActive;
            SetCustomDistrictsMode(!currentlyOpen);
        }

        private static void SetCustomDistrictsMode(bool open)
        {
            if (!open)
            {
                if (_toolPanel != null) _toolPanel.isVisible = false;
                CustomPoliciesPanel.SyncVisibilityWithMainPanel(false);
                CustomPolygonTool.Deactivate();
            }
            else
            {
                if (_toolPanel != null)
                {
                    ClampPanelToScreen();
                    _toolPanel.isVisible = true;
                }
                CustomPolygonTool.Activate();
                CustomPoliciesPanel.SyncVisibilityWithMainPanel(true);
            }
            RefreshUI();
        }

        private static void CreateFloatingIconButton(UIView view)
        {
            if (_toggleButton != null) return;

            UIComponent existing = view.FindUIComponent<UIButton>(ButtonName);
            if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);

            _toggleButton = view.AddUIComponent(typeof(UIButton)) as UIButton;
            if (_toggleButton == null) return;

            _toggleButton.name = ButtonName;
            _toggleButton.atlas = view.defaultAtlas;
            _toggleButton.tooltip = "Custom Districts — Click to open/close, drag to move";
            _toggleButton.size = new Vector2(46f, 46f);
            _toggleButton.zOrder = 100;
            _toggleButton.canFocus = false;

            bool hasToolbarSprites = _toggleButton.atlas != null && _toggleButton.atlas["ToolbarIconGroup6Normal"] != null;
            if (hasToolbarSprites)
            {
                _toggleButton.normalBgSprite = "ToolbarIconGroup6Normal";
                _toggleButton.hoveredBgSprite = "ToolbarIconGroup6Hovered";
                _toggleButton.pressedBgSprite = "ToolbarIconGroup6Pressed";
                _toggleButton.focusedBgSprite = "ToolbarIconGroup6Focused";
            }
            else
            {
                _toggleButton.normalBgSprite = "ButtonMenu";
                _toggleButton.hoveredBgSprite = "ButtonMenuHovered";
                _toggleButton.pressedBgSprite = "ButtonMenuPressed";
                _toggleButton.focusedBgSprite = "ButtonMenu";
            }

            _toggleIcon = _toggleButton.AddUIComponent<UISprite>();
            _toggleIcon.name = "PolyDistrictIcon";
            _toggleIcon.atlas = ProceduralAtlas.GetOrCreate();
            _toggleIcon.spriteName = ProceduralAtlas.IconSpriteName;
            _toggleIcon.size = new Vector2(32f, 32f);
            _toggleIcon.relativePosition = new Vector3(7f, 7f);
            _toggleIcon.isInteractive = false;

            Vector2 screen = view.GetScreenResolution();
            ModSettings s = ModSettings.Current;
            float bx = s.ButtonPosX >= 0f ? s.ButtonPosX : 184f;
            float by = s.ButtonPosY >= 0f ? s.ButtonPosY : (screen.y - 160f);
            _toggleButton.absolutePosition = ClampToScreen(bx, by, _toggleButton.width, _toggleButton.height, screen);

            _toggleButton.eventMouseDown += (comp, p) =>
            {
                if (!p.buttons.IsFlagSet(UIMouseButton.Left)) return;
                _buttonPointerDown = true;
                _buttonDragged = false;
                _dragStartGuiMouse = view.ScreenPointToGUI(p.position);
                _dragStartButtonPos = _toggleButton.absolutePosition;
            };

            _toggleButton.eventMouseMove += (comp, p) =>
            {
                if (!_buttonPointerDown) return;
                if (!p.buttons.IsFlagSet(UIMouseButton.Left))
                {
                    _buttonPointerDown = false;
                    return;
                }

                Vector2 curGui = view.ScreenPointToGUI(p.position);
                Vector2 delta = curGui - _dragStartGuiMouse;
                if (!_buttonDragged && delta.sqrMagnitude >= DragThresholdSq)
                {
                    _buttonDragged = true;
                }

                if (_buttonDragged)
                {
                    Vector2 curScreen = view.GetScreenResolution();
                    _toggleButton.absolutePosition = ClampToScreen(
                        _dragStartButtonPos.x + delta.x,
                        _dragStartButtonPos.y + delta.y,
                        _toggleButton.width,
                        _toggleButton.height,
                        curScreen);
                }
            };

            _toggleButton.eventMouseUp += (comp, p) =>
            {
                if (!_buttonPointerDown) return;
                _buttonPointerDown = false;

                if (_buttonDragged)
                {
                    _buttonDragged = false;
                    ModSettings.Current.ButtonPosX = _toggleButton.absolutePosition.x;
                    ModSettings.Current.ButtonPosY = _toggleButton.absolutePosition.y;
                    ModSettings.Current.Save();
                }
                else
                {
                    ToggleCustomDistrictsMode();
                }
            };
        }

        private static void CreateToolPanel(UIView view)
        {
            if (_toolPanel != null) return;

            UIComponent existing = view.FindUIComponent<UIPanel>(PanelName);
            if (existing != null) UnityEngine.Object.Destroy(existing.gameObject);

            _toolPanel = view.AddUIComponent(typeof(UIPanel)) as UIPanel;
            if (_toolPanel == null) return;

            const float panelW = 468f;
            const float panelH = 492f;

            _toolPanel.name = PanelName;
            _toolPanel.atlas = view.defaultAtlas;
            _toolPanel.backgroundSprite = _toolPanel.atlas != null && _toolPanel.atlas["MenuPanel2"] != null
                ? "MenuPanel2"
                : "GenericPanel";
            _toolPanel.color = new Color32(42, 49, 58, 246);
            _toolPanel.size = new Vector2(panelW, panelH);
            _toolPanel.zOrder = 101;
            _toolPanel.isInteractive = true;
            _toolPanel.isVisible = false;

            Vector2 screen = view.GetScreenResolution();
            ModSettings s = ModSettings.Current;
            float px = s.PanelPosX >= 0f ? s.PanelPosX : ((screen.x - panelW) * 0.5f);
            float py = s.PanelPosY >= 0f ? s.PanelPosY : Mathf.Max(20f, screen.y - panelH - 130f);
            _toolPanel.absolutePosition = ClampToScreen(px, py, panelW, panelH, screen);

            // Title bar + drag handle (leaves Policies, Specializations, Curve, and Close buttons clickable)
            UIDragHandle drag = _toolPanel.AddUIComponent<UIDragHandle>();
            drag.target = _toolPanel;
            drag.constrainToScreen = true;
            drag.size = new Vector2(128f, 32f);
            drag.relativePosition = new Vector3(0f, 0f);
            drag.eventMouseUp += (c, p) =>
            {
                ModSettings.Current.PanelPosX = _toolPanel.absolutePosition.x;
                ModSettings.Current.PanelPosY = _toolPanel.absolutePosition.y;
                ModSettings.Current.Save();
            };

            UILabel title = CreateLabel(view, _toolPanel, "Custom Districts", 12f, 8f, 116f, 20f, 0.85f);
            title.textColor = new Color32(220, 238, 255, 255);
            title.isInteractive = false;

            _policiesBtn = CreateButton(view, _toolPanel, "Policies", 130f, 5f, 80f, 22f, "Open / Hide Policies Panel", () =>
            {
                CustomPoliciesPanel.ToggleFromButton();
                RefreshUI();
            });
            _policiesBtn.textScale = 0.68f;

            _specsBtn = CreateButton(view, _toolPanel, "Specializations", 214f, 5f, 104f, 22f, "Open / Hide District Specializations Tab", () =>
            {
                CustomPoliciesPanel.ToggleSpecializationsFromButton();
                RefreshUI();
            });
            _specsBtn.textScale = 0.66f;

            _curveBtn = CreateButton(view, _toolPanel, "Curve", 322f, 5f, 52f, 22f, "Toggle Curved Edge Drawing Mode (Quadratic Bezier)", () =>
            {
                if (CustomPolygonTool.Instance != null)
                {
                    if (CustomPolygonTool.Instance.Mode != CustomToolMode.Draw)
                    {
                        CustomPolygonTool.Instance.Mode = CustomToolMode.Draw;
                        CustomPolygonTool.Instance.CurveMode = true;
                    }
                    else
                    {
                        CustomPolygonTool.Instance.CurveMode = !CustomPolygonTool.Instance.CurveMode;
                    }
                }
                RefreshUI();
            });
            _curveBtn.textScale = 0.68f;

            _zoneCountLabel = CreateLabel(view, _toolPanel, "0 zones", 376f, 9f, 56f, 18f, 0.72f);
            _zoneCountLabel.textAlignment = UIHorizontalAlignment.Right;
            _zoneCountLabel.textColor = new Color32(170, 190, 210, 255);
            _zoneCountLabel.isInteractive = false;

            UIButton closeBtn = CreateButton(view, _toolPanel, "X", panelW - 32f, 5f, 24f, 22f, "Close", () =>
            {
                _toolPanel.isVisible = false;
                CustomPoliciesPanel.SyncVisibilityWithMainPanel(false);
                CustomPolygonTool.Deactivate();
                RefreshUI();
            });
            closeBtn.color = new Color32(138, 58, 58, 255);
            closeBtn.hoveredColor = new Color32(195, 72, 72, 255);

            AddDivider(view, _toolPanel, 12f, 33f, panelW - 24f);

            // Section 1: Mode & Layer Toggles
            float y = 41f;
            _drawBtn = CreateButton(view, _toolPanel, "Draw", 12f, y, 72f, 26f, "Draw Polygon (Hold Shift for 5/90 deg snap)", () =>
            {
                if (CustomPolygonTool.Instance != null) CustomPolygonTool.Instance.Mode = CustomToolMode.Draw;
                RefreshUI();
            });
            _editBtn = CreateButton(view, _toolPanel, "Edit", 88f, y, 72f, 26f, "Select & Reshape Zones", () =>
            {
                if (CustomPolygonTool.Instance != null) CustomPolygonTool.Instance.Mode = CustomToolMode.Edit;
                RefreshUI();
            });
            _deleteBtn = CreateButton(view, _toolPanel, "Delete", 164f, y, 76f, 26f, "Click a Zone to Delete", () =>
            {
                if (CustomPolygonTool.Instance != null) CustomPolygonTool.Instance.Mode = CustomToolMode.Delete;
                RefreshUI();
            });

            _snapBtn = CreateButton(view, _toolPanel, "Snap", 256f, y, 88f, 26f, "Snap to Roads & Zone Edges (Alt to bypass)", () =>
            {
                ModSettings.Current.EnableSnapping = !ModSettings.Current.EnableSnapping;
                ModSettings.Current.Save();
                RefreshUI();
            });
            _alwaysShowBtn = CreateButton(view, _toolPanel, "Show Layer", 348f, y, 108f, 26f, "Keep Custom Zones Visible When Closed", () =>
            {
                ModSettings.Current.AlwaysShowLayer = !ModSettings.Current.AlwaysShowLayer;
                ModSettings.Current.Save();
                RefreshUI();
            });

            AddDivider(view, _toolPanel, 12f, 74f, panelW - 24f);

            // Section 2: District Type & Name
            y = 81f;
            CreateLabel(view, _toolPanel, "District Type", 14f, y, 210f, 16f, 0.75f).textColor = new Color32(175, 195, 215, 255);
            CreateLabel(view, _toolPanel, "Zone Name", 242f, y, 210f, 16f, 0.75f).textColor = new Color32(175, 195, 215, 255);

            _typeDropdown = CreateDropDown(view, _toolPanel, 12f, y + 17f, 220f, 26f, CustomDistrictTypeInfo.DisplayNames);
            _typeDropdown.selectedIndex = (int)ModSettings.Current.ActiveDistrictType;
            _typeDropdown.eventSelectedIndexChanged += (comp, idx) =>
            {
                if (_suppressCallbacks || idx < 0 || idx >= CustomDistrictTypeInfo.AllTypes.Length) return;
                CustomDistrictType chosen = CustomDistrictTypeInfo.AllTypes[idx];
                ModSettings.Current.ActiveDistrictType = chosen;

                Color32 typeColor = CustomZoneManager.GetDefaultTypeColor(chosen);
                Color32 brightOutline = new Color32(
                    CustomZoneData.BrightenChannel(typeColor.r),
                    CustomZoneData.BrightenChannel(typeColor.g),
                    CustomZoneData.BrightenChannel(typeColor.b),
                    235);

                ModSettings.Current.ActiveColor = typeColor;
                ModSettings.Current.ActiveOutlineColor = brightOutline;
                ModSettings.Current.Save();

                if (_colorPicker != null)
                {
                    _colorPicker.SetColor(_editingOutlineColor ? brightOutline : typeColor, false);
                }

                if (CustomPolygonTool.Instance != null && CustomPolygonTool.Instance.SelectedZoneId > 0)
                {
                    CustomZoneData sel = CustomZoneManager.Instance.FindById(CustomPolygonTool.Instance.SelectedZoneId);
                    CustomPolygonTool.Instance.ApplyTypeToSelection(chosen);
                    CustomPolygonTool.Instance.ApplyActiveColorToSelection(typeColor, ModSettings.Current.DefaultOpacity);
                    if (sel != null)
                    {
                        CustomPolygonTool.Instance.ApplyOutlineToSelection(sel.ShowOutline, brightOutline, sel.OutlineThickness, sel.OutlineDash);
                    }
                }

                RefreshUI();
            };

            _nameField = _toolPanel.AddUIComponent<UITextField>();
            _nameField.atlas = view.defaultAtlas;
            _nameField.font = view.defaultFont;
            _nameField.size = new Vector2(216f, 26f);
            _nameField.relativePosition = new Vector3(240f, y + 17f);
            _nameField.normalBgSprite = "TextFieldPanel";
            _nameField.hoveredBgSprite = "TextFieldPanelHovered";
            _nameField.focusedBgSprite = "TextFieldPanel";
            _nameField.selectionSprite = "EmptySprite";
            _nameField.padding = new RectOffset(8, 8, 5, 4);
            _nameField.horizontalAlignment = UIHorizontalAlignment.Left;
            _nameField.verticalAlignment = UIVerticalAlignment.Middle;
            _nameField.textScale = 0.8f;
            _nameField.maxLength = 42;
            _nameField.builtinKeyNavigation = true;
            _nameField.submitOnFocusLost = true;
            _nameField.selectOnFocus = true;
            _nameField.eventTextSubmitted += (c, txt) => ApplyNameField(txt);
            _nameField.eventTextChanged += (c, txt) => ApplyNameField(txt);

            AddDivider(view, _toolPanel, 12f, 131f, panelW - 24f);

            // Section 3: Interactive 2D HSV Colour Picker (Infill / Outline switch) + Presets + Opacity
            y = 138f;
            _infillTargetBtn = CreateButton(view, _toolPanel, "Infill", 14f, y, 94f, 22f, "Pick Zone Infill Colour", () =>
            {
                SetColorPickerTarget(false);
            });
            _outlineTargetBtn = CreateButton(view, _toolPanel, "Outline", 112f, y, 94f, 22f, "Pick Zone Outline Colour", () =>
            {
                SetColorPickerTarget(true);
            });

            CreateLabel(view, _toolPanel, "Presets & Opacity", 220f, y + 3f, 230f, 16f, 0.75f).textColor = new Color32(175, 195, 215, 255);

            _colorPicker = new HsvColorPickerControl(view, _toolPanel, 14f, y + 26f, 192f, 84f);
            _colorPicker.SetColor(ModSettings.Current.ActiveColor, false);
            _colorPicker.OnColorChanged += OnColorPickerChanged;

            _colorPreview = _toolPanel.AddUIComponent<UISprite>();
            _colorPreview.atlas = view.defaultAtlas;
            _colorPreview.spriteName = "GenericPanel";
            _colorPreview.size = new Vector2(34f, 34f);
            _colorPreview.relativePosition = new Vector3(220f, y + 26f);
            _colorPreview.color = ModSettings.Current.ActiveColor;

            _hexLabel = CreateLabel(view, _toolPanel, "#F4B03A", 262f, y + 34f, 84f, 18f, 0.85f);
            _hexLabel.textColor = new Color32(235, 240, 245, 255);

            UIButton matchBtn = CreateButton(view, _toolPanel, "Match Infill", 356f, y + 31f, 94f, 24f, "Set Outline Colour to Bright Infill Colour", () =>
            {
                Color32 src = GetEffectiveInfillColor();
                Color32 bright = new Color32(
                    CustomZoneData.BrightenChannel(src.r),
                    CustomZoneData.BrightenChannel(src.g),
                    CustomZoneData.BrightenChannel(src.b),
                    235);
                ApplyOutlineColor(bright);
                if (_editingOutlineColor && _colorPicker != null) _colorPicker.SetColor(bright, false);
                RefreshUI();
            });
            matchBtn.textScale = 0.72f;

            // Quick Preset Swatches (all district types + Neutral Gray #BAD0DB)
            int typeCount = CustomDistrictTypeInfo.AllTypes.Length;
            int totalSwatches = typeCount + 1;
            const float swatchW = 23f;
            const float swatchPitch = 26f;

            for (int i = 0; i < totalSwatches; i++)
            {
                Color32 preset;
                string presetTooltip;
                if (i < typeCount)
                {
                    CustomDistrictType dt = CustomDistrictTypeInfo.AllTypes[i];
                    preset = CustomZoneManager.GetDefaultTypeColor(dt);
                    presetTooltip = CustomDistrictTypeInfo.GetDisplayName(dt) + " colour preset";
                }
                else
                {
                    preset = new Color32(0xBA, 0xD0, 0xDB, 255); // #BAD0DB Neutral Gray
                    presetTooltip = "Neutral Gray (#BAD0DB) colour preset";
                }

                UIButton sw = _toolPanel.AddUIComponent<UIButton>();
                sw.atlas = view.defaultAtlas;
                sw.size = new Vector2(swatchW, 20f);
                sw.relativePosition = new Vector3(220f + i * swatchPitch, y + 66f);
                sw.tooltip = presetTooltip;
                sw.normalBgSprite = "GenericPanel";
                sw.hoveredBgSprite = "GenericPanel";
                sw.pressedBgSprite = "GenericPanel";
                sw.focusedBgSprite = "GenericPanel";
                sw.color = preset;
                sw.hoveredColor = new Color32(
                    (byte)Mathf.Min(255, preset.r + 25),
                    (byte)Mathf.Min(255, preset.g + 25),
                    (byte)Mathf.Min(255, preset.b + 25),
                    255);
                sw.pressedColor = preset;
                sw.focusedColor = preset;
                sw.canFocus = false;
                sw.eventClicked += (c, p) =>
                {
                    if (_colorPicker != null) _colorPicker.SetColor(preset, true);
                };
            }

            CreateLabel(view, _toolPanel, "Infill Opacity", 220f, y + 92f, 90f, 16f, 0.75f).textColor = new Color32(195, 208, 220, 255);
            _opacityValueLabel = CreateLabel(view, _toolPanel, "38%", 406f, y + 92f, 44f, 16f, 0.75f);
            _opacityValueLabel.textAlignment = UIHorizontalAlignment.Right;

            _opacitySlider = CreateSlider(view, _toolPanel, 220f, y + 112f, 230f, 0.10f, 0.85f, 0.01f, ModSettings.Current.DefaultOpacity);
            _opacitySlider.eventValueChanged += (comp, val) =>
            {
                if (_suppressCallbacks) return;
                ModSettings.Current.DefaultOpacity = Mathf.Clamp(val, 0.10f, 0.85f);
                ModSettings.Current.Save();
                if (CustomPolygonTool.Instance != null && CustomPolygonTool.Instance.SelectedZoneId > 0)
                {
                    CustomZoneData sel = CustomZoneManager.Instance.FindById(CustomPolygonTool.Instance.SelectedZoneId);
                    if (sel != null)
                    {
                        CustomZoneManager.Instance.TryUpdateZoneColor(
                            sel.Id,
                            new Color32(sel.R, sel.G, sel.B, 255),
                            ModSettings.Current.DefaultOpacity);
                    }
                }
                RefreshUI();
            };

            AddDivider(view, _toolPanel, 12f, 274f, panelW - 24f);

            // Section 4: Outlines styling (colour swatch, thickness, dash; visibility is in the icon row below)
            y = 282f;
            CreateLabel(view, _toolPanel, "Outline", 14f, y + 4f, 52f, 16f, 0.78f).textColor = new Color32(195, 208, 220, 255);

            _outlineColorSwatch = _toolPanel.AddUIComponent<UISprite>();
            _outlineColorSwatch.atlas = view.defaultAtlas;
            _outlineColorSwatch.spriteName = "GenericPanel";
            _outlineColorSwatch.size = new Vector2(24f, 24f);
            _outlineColorSwatch.relativePosition = new Vector3(70f, y);
            _outlineColorSwatch.tooltip = "Click to pick Outline Colour";
            _outlineColorSwatch.isInteractive = true;
            _outlineColorSwatch.eventClick += (c, p) => SetColorPickerTarget(true);

            // Thickness slider
            CreateLabel(view, _toolPanel, "Thickness", 110f, y - 2f, 70f, 16f, 0.75f).textColor = new Color32(195, 208, 220, 255);
            _thicknessValueLabel = CreateLabel(view, _toolPanel, "3.0m", 228f, y - 2f, 44f, 16f, 0.75f);
            _thicknessValueLabel.textAlignment = UIHorizontalAlignment.Right;

            _thicknessSlider = CreateSlider(view, _toolPanel, 110f, y + 16f, 162f, 0.5f, 14.0f, 0.5f, ModSettings.Current.DefaultOutlineThickness);
            _thicknessSlider.eventValueChanged += (comp, val) =>
            {
                if (_suppressCallbacks) return;
                float clamped = CustomZoneData.ClampThickness(val);
                ModSettings.Current.DefaultOutlineThickness = clamped;
                ModSettings.Current.Save();
                PushOutlineToSelection(GetEffectiveShowOutline(), GetEffectiveOutlineColor(), clamped, GetEffectiveOutlineDash());
                RefreshUI();
            };

            // Dash slider
            CreateLabel(view, _toolPanel, "Dash", 288f, y - 2f, 50f, 16f, 0.75f).textColor = new Color32(195, 208, 220, 255);
            _dashValueLabel = CreateLabel(view, _toolPanel, "Solid", 408f, y - 2f, 46f, 16f, 0.75f);
            _dashValueLabel.textAlignment = UIHorizontalAlignment.Right;

            _dashSlider = CreateSlider(view, _toolPanel, 288f, y + 16f, 166f, 0f, 40f, 2f, ModSettings.Current.DefaultOutlineDash);
            _dashSlider.eventValueChanged += (comp, val) =>
            {
                if (_suppressCallbacks) return;
                float clamped = CustomZoneData.ClampDash(val);
                ModSettings.Current.DefaultOutlineDash = clamped;
                ModSettings.Current.Save();
                PushOutlineToSelection(GetEffectiveShowOutline(), GetEffectiveOutlineColor(), GetEffectiveOutlineThickness(), clamped);
                RefreshUI();
            };

            AddDivider(view, _toolPanel, 12f, 352f, panelW - 24f);

            // Section 5: Built-in Game Font Customization
            y = 360f;
            CreateLabel(view, _toolPanel, "Zone Text Font (Built-in)", 14f, y, 210f, 16f, 0.75f).textColor = new Color32(175, 195, 215, 255);
            CreateLabel(view, _toolPanel, "Size", 242f, y, 50f, 16f, 0.75f).textColor = new Color32(175, 195, 215, 255);
            _fontSizeValueLabel = CreateLabel(view, _toolPanel, "15pt", 332f, y, 42f, 16f, 0.75f);
            _fontSizeValueLabel.textAlignment = UIHorizontalAlignment.Right;

            string[] fontNames = GameFontCatalog.GetFontNames();
            _fontDropdown = CreateDropDown(view, _toolPanel, 12f, y + 18f, 220f, 26f, fontNames);
            _fontDropdown.selectedIndex = GameFontCatalog.GetIndexForName(ModSettings.Current.LabelFontName);
            _fontDropdown.eventSelectedIndexChanged += (comp, idx) =>
            {
                if (_suppressCallbacks) return;
                string[] names = GameFontCatalog.GetFontNames();
                if (idx >= 0 && idx < names.Length)
                {
                    ModSettings.Current.LabelFontName = idx == 0 ? string.Empty : names[idx];
                    ModSettings.Current.Save();
                }
            };

            _fontSizeSlider = CreateSlider(view, _toolPanel, 242f, y + 25f, 132f, 10f, 28f, 1f, ModSettings.Current.LabelFontSize);
            _fontSizeSlider.eventValueChanged += (comp, val) =>
            {
                if (_suppressCallbacks) return;
                ModSettings.Current.LabelFontSize = Mathf.Clamp(Mathf.RoundToInt(val), 10, 28);
                ModSettings.Current.Save();
                RefreshUI();
            };

            _typeSubBtn = CreateButton(view, _toolPanel, "Type Tag", 384f, y + 18f, 72f, 26f, "Show District Type Subtitle Below Zone Name", () =>
            {
                ModSettings.Current.ShowTypeSubLabel = !ModSettings.Current.ShowTypeSubLabel;
                ModSettings.Current.Save();
                RefreshUI();
            });

            AddDivider(view, _toolPanel, 12f, 413f, panelW - 24f);

            // Section 6: Dedicated row of 4 icon toggle buttons (Outline, District Name, District Fill, District Policies)
            y = 420f;
            const float visBtnW = 106f;
            const float visBtnH = 30f;
            const float visGap = 6f;

            _visOutlineBtn = CreateIconToggleButton(
                view, _toolPanel, ProceduralAtlas.OutlineToggleIconName,
                12f, y, visBtnW, visBtnH,
                "Toggle District Outlines",
                out _visOutlineIcon,
                () =>
                {
                    ModSettings.Current.ShowOutlinesLayer = !ModSettings.Current.ShowOutlinesLayer;
                    ModSettings.Current.Save();
                    RefreshUI();
                });

            _visNameBtn = CreateIconToggleButton(
                view, _toolPanel, ProceduralAtlas.NameToggleIconName,
                12f + (visBtnW + visGap), y, visBtnW, visBtnH,
                "Toggle District Names",
                out _visNameIcon,
                () =>
                {
                    ModSettings.Current.ShowLabels = !ModSettings.Current.ShowLabels;
                    ModSettings.Current.Save();
                    RefreshUI();
                });

            _visFillBtn = CreateIconToggleButton(
                view, _toolPanel, ProceduralAtlas.FillToggleIconName,
                12f + 2f * (visBtnW + visGap), y, visBtnW, visBtnH,
                "Toggle District Fill",
                out _visFillIcon,
                () =>
                {
                    ModSettings.Current.ShowFillsLayer = !ModSettings.Current.ShowFillsLayer;
                    ModSettings.Current.Save();
                    RefreshUI();
                });

            _visPolicyBtn = CreateIconToggleButton(
                view, _toolPanel, ProceduralAtlas.PolicyToggleIconName,
                12f + 3f * (visBtnW + visGap), y, visBtnW, visBtnH,
                "Toggle District Policy Icons",
                out _visPolicyIcon,
                () =>
                {
                    ModSettings.Current.ShowPolicyIcons = !ModSettings.Current.ShowPolicyIcons;
                    ModSettings.Current.Save();
                    RefreshUI();
                });

            // Section 7: Compact Policy Icon Opacity slider
            y = 458f;
            CreateLabel(view, _toolPanel, "Icon Opacity", 14f, y + 3f, 88f, 16f, 0.74f).textColor = new Color32(195, 208, 220, 255);
            _iconOpacitySlider = CreateSlider(view, _toolPanel, 108f, y + 7f, 150f, 0.10f, 1.00f, 0.05f, ModSettings.Current.PolicyIconOpacity);
            _iconOpacitySlider.eventValueChanged += (comp, val) =>
            {
                if (_suppressCallbacks) return;
                ModSettings.Current.PolicyIconOpacity = Mathf.Clamp(val, 0.10f, 1.00f);
                ModSettings.Current.Save();
                RefreshUI();
            };
            _iconOpacityValueLabel = CreateLabel(view, _toolPanel, "100%", 264f, y + 3f, 42f, 16f, 0.74f);
            _iconOpacityValueLabel.textAlignment = UIHorizontalAlignment.Left;
        }

        private static void SetColorPickerTarget(bool outlineTarget)
        {
            _editingOutlineColor = outlineTarget;
            Color32 col = _editingOutlineColor ? GetEffectiveOutlineColor() : GetEffectiveInfillColor();
            if (_colorPicker != null) _colorPicker.SetColor(col, false);
            UpdateColorDisplay(col);
            RefreshUI();
        }

        private static void OnColorPickerChanged(Color32 color)
        {
            if (_editingOutlineColor)
            {
                ApplyOutlineColor(color);
            }
            else
            {
                ModSettings.Current.ActiveColor = color;
                ModSettings.Current.Save();
                if (CustomPolygonTool.Instance != null && CustomPolygonTool.Instance.SelectedZoneId > 0)
                {
                    CustomPolygonTool.Instance.ApplyActiveColorToSelection(color, ModSettings.Current.DefaultOpacity);
                }
            }

            UpdateColorDisplay(color);
            if (_outlineColorSwatch != null) _outlineColorSwatch.color = GetEffectiveOutlineColor();
        }

        private static void ApplyOutlineColor(Color32 color)
        {
            ModSettings.Current.ActiveOutlineColor = color;
            ModSettings.Current.Save();
            PushOutlineToSelection(GetEffectiveShowOutline(), color, GetEffectiveOutlineThickness(), GetEffectiveOutlineDash());
        }

        private static void PushOutlineToSelection(bool show, Color32 color, float thickness, float dash)
        {
            if (CustomPolygonTool.Instance != null && CustomPolygonTool.Instance.SelectedZoneId > 0)
            {
                CustomPolygonTool.Instance.ApplyOutlineToSelection(show, color, thickness, dash);
            }
        }

        private static CustomZoneData GetSelectedZone()
        {
            CustomPolygonTool tool = CustomPolygonTool.Instance;
            return tool != null && tool.SelectedZoneId > 0
                ? CustomZoneManager.Instance.FindById(tool.SelectedZoneId)
                : null;
        }

        private static Color32 GetEffectiveInfillColor()
        {
            CustomZoneData sel = GetSelectedZone();
            return sel != null ? new Color32(sel.R, sel.G, sel.B, 255) : ModSettings.Current.ActiveColor;
        }

        private static Color32 GetEffectiveOutlineColor()
        {
            CustomZoneData sel = GetSelectedZone();
            return sel != null ? new Color32(sel.OutlineR, sel.OutlineG, sel.OutlineB, 255) : ModSettings.Current.ActiveOutlineColor;
        }

        private static bool GetEffectiveShowOutline()
        {
            CustomZoneData sel = GetSelectedZone();
            return sel != null ? sel.ShowOutline : ModSettings.Current.DefaultShowOutline;
        }

        private static float GetEffectiveOutlineThickness()
        {
            CustomZoneData sel = GetSelectedZone();
            return sel != null ? sel.OutlineThickness : ModSettings.Current.DefaultOutlineThickness;
        }

        private static float GetEffectiveOutlineDash()
        {
            CustomZoneData sel = GetSelectedZone();
            return sel != null ? sel.OutlineDash : ModSettings.Current.DefaultOutlineDash;
        }

        private static void UpdateColorDisplay(Color32 color)
        {
            if (_colorPreview != null) _colorPreview.color = color;
            if (_hexLabel != null)
            {
                _hexLabel.text = string.Format("#{0:X2}{1:X2}{2:X2}", color.r, color.g, color.b);
            }
        }

        private static void ApplyNameField(string txt)
        {
            if (_suppressCallbacks) return;
            if (CustomPolygonTool.Instance != null && CustomPolygonTool.Instance.SelectedZoneId > 0)
            {
                CustomPolygonTool.Instance.ApplyNameToSelection(txt);
            }
        }

        private static void ClampPanelToScreen()
        {
            if (_toolPanel == null) return;
            UIView view = UIView.GetAView();
            if (view == null) return;
            Vector2 screen = view.GetScreenResolution();
            _toolPanel.absolutePosition = ClampToScreen(
                _toolPanel.absolutePosition.x,
                _toolPanel.absolutePosition.y,
                _toolPanel.width,
                _toolPanel.height,
                screen);
        }

        private static Vector3 ClampToScreen(float x, float y, float w, float h, Vector2 screen)
        {
            float cx = Mathf.Clamp(x, 8f, Mathf.Max(8f, screen.x - w - 8f));
            float cy = Mathf.Clamp(y, 8f, Mathf.Max(8f, screen.y - h - 8f));
            return new Vector3(cx, cy);
        }

        private static void SubscribeEvents()
        {
            if (!_zoneEventSubscribed)
            {
                _zoneEventSubscribed = true;
                CustomZoneManager.Instance.OnZonesChanged += RefreshUI;
            }
            BindToolEvents();
        }

        private static void UnsubscribeEvents()
        {
            if (_zoneEventSubscribed)
            {
                _zoneEventSubscribed = false;
                CustomZoneManager.Instance.OnZonesChanged -= RefreshUI;
            }
            if (_toolEventSubscribed && CustomPolygonTool.Instance != null)
            {
                _toolEventSubscribed = false;
                CustomPolygonTool.Instance.OnStateChanged -= RefreshUI;
            }
            _toolEventSubscribed = false;
        }

        public static void RefreshUI()
        {
            bool active = CustomPolygonTool.IsToolActive;
            UnifiedUIIntegration.SetPressed(active);
            if (_toggleButton != null)
            {
                _toggleButton.color = active
                    ? new Color32(110, 215, 255, 255)
                    : new Color32(255, 255, 255, 255);
            }
            if (_toggleIcon != null)
            {
                _toggleIcon.color = active
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(215, 232, 245, 235);
            }

            if (_toolPanel == null) return;

            CustomPolygonTool tool = CustomPolygonTool.Instance;
            CustomToolMode mode = tool != null ? tool.Mode : CustomToolMode.Draw;

            StyleToggle(_drawBtn, mode == CustomToolMode.Draw, new Color32(64, 168, 238, 255));
            StyleToggle(_editBtn, mode == CustomToolMode.Edit, new Color32(232, 170, 48, 255));
            StyleToggle(_deleteBtn, mode == CustomToolMode.Delete, new Color32(216, 70, 70, 255));

            StyleToggle(_snapBtn, ModSettings.Current.EnableSnapping, new Color32(56, 178, 124, 255));
            StyleToggle(_alwaysShowBtn, ModSettings.Current.AlwaysShowLayer, new Color32(64, 168, 238, 255));
            StyleToggle(_typeSubBtn, ModSettings.Current.ShowTypeSubLabel, new Color32(64, 168, 238, 255));
            StyleToggle(_curveBtn, tool != null && mode == CustomToolMode.Draw && tool.CurveMode, new Color32(56, 178, 124, 255));

            StyleIconToggle(_visOutlineBtn, _visOutlineIcon, ModSettings.Current.ShowOutlinesLayer, "Toggle District Outlines");
            StyleIconToggle(_visNameBtn, _visNameIcon, ModSettings.Current.ShowLabels, "Toggle District Names");
            StyleIconToggle(_visFillBtn, _visFillIcon, ModSettings.Current.ShowFillsLayer, "Toggle District Fill");
            StyleIconToggle(_visPolicyBtn, _visPolicyIcon, ModSettings.Current.ShowPolicyIcons, "Toggle District Policy Icons");

            StyleToggle(_infillTargetBtn, !_editingOutlineColor, new Color32(64, 168, 238, 255));
            StyleToggle(_outlineTargetBtn, _editingOutlineColor, new Color32(64, 168, 238, 255));

            if (_zoneCountLabel != null)
            {
                int count = CustomZoneManager.Instance.ZoneCount;
                _zoneCountLabel.text = count == 1 ? "1 zone" : (count + " zones");
            }

            _suppressCallbacks = true;
            try
            {
                int selId = tool != null ? tool.SelectedZoneId : -1;
                CustomZoneData selected = selId > 0 ? CustomZoneManager.Instance.FindById(selId) : null;

                PolicySet targetPolicies = selected != null ? selected.Policies : ModSettings.Current.ActivePolicies;

                if (_policiesBtn != null)
                {
                    int pCount = targetPolicies.ActiveCount;
                    _policiesBtn.text = pCount > 0 ? ("Policies (" + pCount + ")") : "Policies";
                    StyleToggle(_policiesBtn, CustomPoliciesPanel.IsVisible && !CustomPoliciesPanel.IsOnSpecializationsTab, new Color32(64, 168, 238, 255));
                }

                if (_specsBtn != null)
                {
                    int sCount = targetPolicies.SpecializationCount;
                    _specsBtn.text = sCount > 0 ? ("Specs (" + sCount + "/4)") : "Specializations";
                    StyleToggle(_specsBtn, CustomPoliciesPanel.IsVisible && CustomPoliciesPanel.IsOnSpecializationsTab, new Color32(56, 178, 124, 255));
                }

                if (selected != null)
                {
                    if (_lastSyncedSelectedZoneId != selId)
                    {
                        _lastSyncedSelectedZoneId = selId;
                        Color32 targetCol = _editingOutlineColor
                            ? new Color32(selected.OutlineR, selected.OutlineG, selected.OutlineB, 255)
                            : new Color32(selected.R, selected.G, selected.B, 255);
                        if (_colorPicker != null) _colorPicker.SetColor(targetCol, false);
                        UpdateColorDisplay(targetCol);
                    }

                    if (_typeDropdown != null) _typeDropdown.selectedIndex = (int)selected.DistrictType;
                    if (_nameField != null)
                    {
                        _nameField.isEnabled = true;
                        if (!_nameField.hasFocus) _nameField.text = selected.Name;
                    }
                }
                else
                {
                    _lastSyncedSelectedZoneId = -1;
                    if (_typeDropdown != null) _typeDropdown.selectedIndex = (int)ModSettings.Current.ActiveDistrictType;
                    Color32 targetCol = _editingOutlineColor ? ModSettings.Current.ActiveOutlineColor : ModSettings.Current.ActiveColor;
                    UpdateColorDisplay(targetCol);
                    if (_nameField != null)
                    {
                        _nameField.isEnabled = false;
                        _nameField.text = "(Select zone in Edit)";
                    }
                }

                // Outlines UI state
                if (_outlineColorSwatch != null)
                {
                    _outlineColorSwatch.color = GetEffectiveOutlineColor();
                }

                float thick = GetEffectiveOutlineThickness();
                if (_thicknessSlider != null) _thicknessSlider.value = thick;
                if (_thicknessValueLabel != null) _thicknessValueLabel.text = thick.ToString("F1") + "m";

                float dash = GetEffectiveOutlineDash();
                if (_dashSlider != null) _dashSlider.value = dash;
                if (_dashValueLabel != null) _dashValueLabel.text = dash < 0.5f ? "Solid" : (Mathf.RoundToInt(dash) + "m");

                if (_opacitySlider != null) _opacitySlider.value = ModSettings.Current.DefaultOpacity;
                if (_opacityValueLabel != null)
                {
                    _opacityValueLabel.text = Mathf.RoundToInt(ModSettings.Current.DefaultOpacity * 100f) + "%";
                }

                if (_fontSizeSlider != null) _fontSizeSlider.value = ModSettings.Current.LabelFontSize;
                if (_fontSizeValueLabel != null)
                {
                    _fontSizeValueLabel.text = ModSettings.Current.LabelFontSize + "pt";
                }

                if (_iconOpacitySlider != null) _iconOpacitySlider.value = ModSettings.Current.PolicyIconOpacity;
                if (_iconOpacityValueLabel != null)
                {
                    _iconOpacityValueLabel.text = Mathf.RoundToInt(ModSettings.Current.PolicyIconOpacity * 100f) + "%";
                }
            }
            finally
            {
                _suppressCallbacks = false;
            }

            CustomPoliciesPanel.SyncVisibilityWithMainPanel(_toolPanel.isVisible);
            CustomPoliciesPanel.Refresh();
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

        private static UIDropDown CreateDropDown(UIView view, UIPanel parent, float x, float y, float w, float h, string[] items)
        {
            UIDropDown dd = parent.AddUIComponent<UIDropDown>();
            dd.atlas = view.defaultAtlas;
            dd.font = view.defaultFont;
            dd.size = new Vector2(w, h);
            dd.relativePosition = new Vector3(x, y);
            dd.listBackground = "GenericPanelDark";
            dd.itemHeight = 24;
            dd.itemHover = "ListItemHover";
            dd.itemHighlight = "ListItemHighlight";
            dd.normalBgSprite = "ButtonMenu";
            dd.hoveredBgSprite = "ButtonMenuHovered";
            dd.focusedBgSprite = "ButtonMenu";
            dd.listWidth = (int)w;
            dd.listHeight = 200;
            dd.foregroundSpriteMode = UIForegroundSpriteMode.Stretch;
            dd.popupColor = new Color32(45, 52, 60, 250);
            dd.popupTextColor = new Color32(235, 240, 245, 255);
            dd.textColor = new Color32(235, 240, 245, 255);
            dd.textScale = 0.8f;
            dd.verticalAlignment = UIVerticalAlignment.Middle;
            dd.horizontalAlignment = UIHorizontalAlignment.Left;
            dd.textFieldPadding = new RectOffset(8, 22, 5, 4);
            dd.itemPadding = new RectOffset(8, 8, 4, 4);
            dd.clampListToScreen = true;
            dd.triggerButton = dd;
            dd.items = items;
            return dd;
        }

        private static UISlider CreateSlider(UIView view, UIPanel parent, float x, float y, float w, float min, float max, float step, float initial)
        {
            UISlider slider = parent.AddUIComponent<UISlider>();
            slider.atlas = view.defaultAtlas;
            slider.backgroundSprite = "ScrollbarTrack";
            slider.size = new Vector2(w, 10f);
            slider.relativePosition = new Vector3(x, y);
            slider.orientation = UIOrientation.Horizontal;
            slider.minValue = min;
            slider.maxValue = max;
            slider.stepSize = step;
            slider.value = initial;

            UISprite thumb = slider.AddUIComponent<UISprite>();
            thumb.atlas = view.defaultAtlas;
            thumb.spriteName = "ScrollbarThumb";
            thumb.size = new Vector2(12f, 16f);
            slider.thumbObject = thumb;
            return slider;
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

        private static UIButton CreateIconToggleButton(
            UIView view,
            UIPanel parent,
            string spriteName,
            float x,
            float y,
            float w,
            float h,
            string tooltip,
            out UISprite iconSprite,
            Action onClick)
        {
            UIButton btn = CreateButton(view, parent, string.Empty, x, y, w, h, tooltip, onClick);
            const float iconSize = 24f;
            iconSprite = btn.AddUIComponent<UISprite>();
            iconSprite.atlas = ProceduralAtlas.GetOrCreate();
            iconSprite.spriteName = spriteName;
            iconSprite.size = new Vector2(iconSize, iconSize);
            iconSprite.relativePosition = new Vector3((w - iconSize) * 0.5f, (h - iconSize) * 0.5f);
            iconSprite.isInteractive = false;
            return btn;
        }

        private static void StyleIconToggle(UIButton btn, UISprite icon, bool active, string baseTooltip)
        {
            if (btn == null) return;
            StyleToggle(btn, active, new Color32(56, 178, 124, 255));
            btn.tooltip = baseTooltip + (active ? " (On)" : " (Off)");
            if (icon != null)
            {
                icon.color = active
                    ? new Color32(255, 255, 255, 255)
                    : new Color32(165, 172, 182, 140);
            }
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
