using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Math;
using HarmonyLib;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using PolyDistrict.Rendering;
using UnityEngine;

namespace PolyDistrict.Tools
{
    public enum CustomToolMode
    {
        Draw = 0,
        Edit = 1,
        Delete = 2
    }

    /// <summary>
    /// Standalone ToolBase for drawing, editing, coloring, and deleting custom polygon zones
    /// completely independent of the native DistrictTool and DistrictManager.
    /// </summary>
    public sealed class CustomPolygonTool : ToolBase
    {
        private const float MinOverlayY = -500f;
        private const float MaxOverlayY = 2000f;

        private static readonly FieldInfo ToolsArrayField = AccessTools.Field(typeof(ToolController), "m_tools");
        private static readonly MethodInfo CollectToolsMethod = AccessTools.Method(typeof(ToolsModifierControl), "CollectTools");

        public static CustomPolygonTool Instance { get; private set; }
        public static bool IsToolActive => Instance != null && Instance.enabled;
        private static bool _allowEnable;

        private readonly List<Vec2> _draftVertices = new List<Vec2>();
        private readonly Stack<int> _draftStrokeVertexCounts = new Stack<int>();
        private CustomToolMode _mode = CustomToolMode.Draw;
        private bool _curveMode;
        private bool _hasCurveControlPoint;
        private Vec2 _curveControlPoint;
        private Vec2[] _previewCurvePoints;

        private Vector3 _cursorWorldPos;
        private bool _cursorValid;
        private SnapResult _currentSnap;
        private bool _draftWouldIntersect;
        private float _lastClickTime;
        private Vec2 _lastClickPos;
        private string _statusMessage;
        private float _statusMessageUntil;

        // Edit / Delete hover & selection state
        private int _selectedZoneId = -1;
        private int _hoveredZoneId = -1;
        private int _hoveredVertexIndex = -1;
        private int _hoveredEdgeIndex = -1;
        private Vec2 _hoveredEdgePoint;
        private int _draggingVertexIndex = -1;
        private Vec2[] _dragPreviewVertices;
        private bool _dragPreviewValid;

        // Cached preview infill texture for Draw mode and Edit vertex-dragging
        private Texture2D _previewMaskTex;
        private Quad3 _previewMaskQuad;
        private int _previewMaskHash;

        public event Action OnStateChanged;

        public CustomToolMode Mode
        {
            get => _mode;
            set
            {
                if (_mode == value) return;
                _mode = value;
                ClearDraftAndEditSelection();
                RaiseStateChanged();
            }
        }

        public bool CurveMode
        {
            get => _curveMode;
            set
            {
                if (_curveMode == value) return;
                _curveMode = value;
                _hasCurveControlPoint = false;
                _previewCurvePoints = null;
                RaiseStateChanged();
            }
        }

        public int SelectedZoneId => _selectedZoneId;
        public int HoveredZoneId => _hoveredZoneId;
        public int HoveredVertexIndex => _hoveredVertexIndex;
        public int HoveredEdgeIndex => _hoveredEdgeIndex;
        public Vec2 HoveredEdgePoint => _hoveredEdgePoint;
        public int DraggingVertexIndex => _draggingVertexIndex;
        public Vec2[] DragPreviewVertices => _dragPreviewVertices;
        public bool DragPreviewValid => _dragPreviewValid;

        public static void Install()
        {
            if (Instance != null) return;
            ToolController tc = ToolsModifierControl.toolController;
            if (tc == null) return;

            _allowEnable = false;
            Instance = tc.gameObject.GetComponent<CustomPolygonTool>();
            if (Instance == null)
            {
                Instance = tc.gameObject.AddComponent<CustomPolygonTool>();
            }
            Instance.enabled = false;

            if (ToolsArrayField != null)
            {
                ToolBase[] current = ToolsArrayField.GetValue(tc) as ToolBase[];
                var list = new List<ToolBase>(current ?? new ToolBase[0]);
                if (!list.Contains(Instance))
                {
                    list.Add(Instance);
                    ToolsArrayField.SetValue(tc, list.ToArray());
                }
            }

            CollectToolsMethod?.Invoke(null, null);
            UI.CustomDistrictsUI.BindToolEvents();
            Debug.Log("[PolyDistrict] CustomPolygonTool installed.");
        }

        public static void Uninstall()
        {
            if (Instance == null) return;

            ToolController tc = ToolsModifierControl.toolController;
            if (tc != null && tc.CurrentTool == Instance)
            {
                tc.CurrentTool = ToolsModifierControl.GetTool<DefaultTool>();
            }

            if (ToolsArrayField != null && tc != null)
            {
                ToolBase[] current = ToolsArrayField.GetValue(tc) as ToolBase[];
                if (current != null)
                {
                    var list = new List<ToolBase>(current);
                    list.Remove(Instance);
                    ToolsArrayField.SetValue(tc, list.ToArray());
                }
            }

            Destroy(Instance);
            Instance = null;
            CollectToolsMethod?.Invoke(null, null);
        }

        public static void Activate()
        {
            if (Instance == null) Install();
            if (Instance == null) return;

            _allowEnable = true;
            ToolController tc = ToolsModifierControl.toolController;
            if (tc != null)
            {
                if (tc.CurrentTool != Instance)
                {
                    tc.CurrentTool = Instance;
                }
                else if (!Instance.enabled)
                {
                    Instance.enabled = true;
                }
            }
        }

        public static void Deactivate()
        {
            ToolController tc = ToolsModifierControl.toolController;
            if (tc != null && Instance != null && tc.CurrentTool == Instance)
            {
                tc.CurrentTool = ToolsModifierControl.GetTool<DefaultTool>();
            }
            UI.CustomDistrictsUI.OnToolDeactivated();
        }

        public void ApplyActiveColorToSelection(Color32 color, float opacity)
        {
            if (_selectedZoneId > 0)
            {
                CustomZoneManager.Instance.TryUpdateZoneColor(_selectedZoneId, color, opacity);
            }
        }

        public void ApplyNameToSelection(string name)
        {
            if (_selectedZoneId > 0)
            {
                CustomZoneManager.Instance.TryUpdateZoneName(_selectedZoneId, name);
            }
        }

        public void ApplyTypeToSelection(CustomDistrictType type)
        {
            if (_selectedZoneId > 0)
            {
                CustomZoneManager.Instance.TryUpdateZoneType(_selectedZoneId, type);
            }
        }

        public void ApplyOutlineToSelection(bool showOutline, Color32 outlineColor, float thickness, float dash)
        {
            if (_selectedZoneId > 0)
            {
                CustomZoneManager.Instance.TryUpdateZoneOutline(_selectedZoneId, showOutline, outlineColor, thickness, dash);
            }
        }

        public void ApplyPoliciesToSelection(PolicySet policies)
        {
            if (_selectedZoneId > 0)
            {
                CustomZoneManager.Instance.TryUpdateZonePolicies(_selectedZoneId, policies);
            }
        }

        protected override void Awake()
        {
            base.Awake();
            enabled = false;
        }

        protected override void OnEnable()
        {
            if (!_allowEnable)
            {
                enabled = false;
                return;
            }
            base.OnEnable();
            CustomZoneRenderer.LayerActiveFromTool = true;
            if (m_toolController != null)
            {
                m_toolController.SetBrush(null, Vector3.zero, 1f);
            }
            ClearDraftAndEditSelection();
            RaiseStateChanged();
            UI.CustomDistrictsUI.OnToolActivated();
            Debug.Log("[PolyDistrict] CustomPolygonTool enabled.");
        }

        protected override void OnDisable()
        {
            _allowEnable = false;
            base.OnDisable();
            CustomZoneRenderer.LayerActiveFromTool = false;
            ClearDraftAndEditSelection();
            ClearPreviewMask();
            ShowToolInfo(false, null, Vector3.zero);
            RaiseStateChanged();
            UI.CustomDistrictsUI.OnToolDeactivated();
            Debug.Log("[PolyDistrict] CustomPolygonTool disabled.");
        }

        protected override void OnToolUpdate()
        {
            base.OnToolUpdate();

            if (m_toolController != null)
            {
                m_toolController.SetBrush(null, Vector3.zero, 1f);
            }

            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (_draggingVertexIndex >= 0)
                {
                    _draggingVertexIndex = -1;
                    _dragPreviewVertices = null;
                }
                else if (_hasCurveControlPoint)
                {
                    _hasCurveControlPoint = false;
                    _previewCurvePoints = null;
                }
                else if (_draftVertices.Count > 0)
                {
                    _draftVertices.Clear();
                    _draftStrokeVertexCounts.Clear();
                }
                else if (_selectedZoneId >= 0)
                {
                    _selectedZoneId = -1;
                    RaiseStateChanged();
                }
                else
                {
                    Deactivate();
                }
                return;
            }

            if (_mode == CustomToolMode.Draw && (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter)))
            {
                TryCommitDraft();
                return;
            }

            if (_mode == CustomToolMode.Edit && _selectedZoneId > 0 && Input.GetKeyDown(KeyCode.Delete))
            {
                if (CustomZoneManager.Instance.TryDeleteZone(_selectedZoneId))
                {
                    _selectedZoneId = -1;
                    SetStatus("Zone deleted.");
                    RaiseStateChanged();
                }
                return;
            }

            UpdateRaycastAndSnap();
            UpdateTooltip();
        }

        protected override void OnToolGUI(Event e)
        {
            base.OnToolGUI(e);
            if (e == null) return;

            bool insideUI = m_toolController != null && m_toolController.IsInsideUI;
            if (insideUI && _draggingVertexIndex < 0) return;

            switch (_mode)
            {
                case CustomToolMode.Draw:
                    HandleDrawGUI(e);
                    break;
                case CustomToolMode.Edit:
                    HandleEditGUI(e);
                    break;
                case CustomToolMode.Delete:
                    HandleDeleteGUI(e);
                    break;
            }
        }

        public override void RenderOverlay(RenderManager.CameraInfo cameraInfo)
        {
            base.RenderOverlay(cameraInfo);
            if (!Singleton<RenderManager>.exists) return;
            OverlayEffect overlay = Singleton<RenderManager>.instance.OverlayEffect;
            if (overlay == null) return;

            if (_mode == CustomToolMode.Draw)
            {
                RenderDrawPreview(overlay, cameraInfo);
            }
            else if (_mode == CustomToolMode.Edit)
            {
                RenderEditPreview(overlay, cameraInfo);
            }

            if (_cursorValid)
            {
                bool hasSnap = _currentSnap.Kind != SnapKind.None;
                Color c = hasSnap
                    ? new Color(1f, 0.92f, 0.2f, 0.95f)
                    : (_mode == CustomToolMode.Delete
                        ? new Color(1f, 0.3f, 0.3f, 0.95f)
                        : GetActiveUnityColor(0.95f));
                float size = _currentSnap.Kind == SnapKind.CloseLoop ? 11f : (hasSnap ? 8f : 5.5f);
                overlay.DrawCircle(cameraInfo, c, _cursorWorldPos, size, MinOverlayY, MaxOverlayY, false, true);
            }
        }

        private void HandleDrawGUI(Event e)
        {
            if (e.type == EventType.MouseDown && e.button == 0)
            {
                if (!_cursorValid) return;

                Vec2 snapped = _currentSnap.Position;
                float now = Time.realtimeSinceStartup;
                bool isDoubleClick = (now - _lastClickTime) < 0.30f && Vec2.DistanceSquared(snapped, _lastClickPos) < 4f;
                _lastClickTime = now;
                _lastClickPos = snapped;

                if (_curveMode)
                {
                    HandleCurveDrawLeftClick(snapped, isDoubleClick);
                    e.Use();
                    return;
                }

                if (_draftVertices.Count >= 3 && (_currentSnap.Kind == SnapKind.CloseLoop || isDoubleClick))
                {
                    TryCommitDraft();
                    e.Use();
                    return;
                }

                if (_draftVertices.Count > 0 && Vec2.DistanceSquared(snapped, _draftVertices[_draftVertices.Count - 1]) < 0.25f)
                {
                    e.Use();
                    return;
                }

                if (_draftWouldIntersect)
                {
                    SetStatus("Cannot add vertex: edges cannot self-intersect.");
                    e.Use();
                    return;
                }

                _draftVertices.Add(snapped);
                _draftStrokeVertexCounts.Push(1);
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 1)
            {
                if (_hasCurveControlPoint)
                {
                    _hasCurveControlPoint = false;
                    _previewCurvePoints = null;
                    e.Use();
                }
                else if (_draftVertices.Count > 0)
                {
                    int removeCount = _draftStrokeVertexCounts.Count > 0 ? _draftStrokeVertexCounts.Pop() : 1;
                    removeCount = Math.Min(removeCount, _draftVertices.Count);
                    if (removeCount > 0)
                    {
                        _draftVertices.RemoveRange(_draftVertices.Count - removeCount, removeCount);
                    }
                    e.Use();
                }
            }
        }

        private void HandleCurveDrawLeftClick(Vec2 snapped, bool isDoubleClick)
        {
            if (_draftVertices.Count == 0)
            {
                _draftVertices.Add(snapped);
                _draftStrokeVertexCounts.Push(1);
                return;
            }

            if (!_hasCurveControlPoint)
            {
                if (_draftVertices.Count >= 3 && (_currentSnap.Kind == SnapKind.CloseLoop || isDoubleClick))
                {
                    TryCommitDraft();
                    return;
                }

                if (Vec2.DistanceSquared(snapped, _draftVertices[_draftVertices.Count - 1]) < 0.25f)
                {
                    return;
                }

                _curveControlPoint = snapped;
                _hasCurveControlPoint = true;
                return;
            }

            if (_draftWouldIntersect)
            {
                SetStatus("Cannot add curved edge: edges cannot self-intersect.");
                return;
            }

            bool closing = _draftVertices.Count >= 2 && _currentSnap.Kind == SnapKind.CloseLoop;
            Vec2 targetEnd = closing ? _draftVertices[0] : snapped;
            Vec2 p0 = _draftVertices[_draftVertices.Count - 1];
            Vec2[] pts = CurveSampler.SampleQuadraticBezier(p0, _curveControlPoint, targetEnd);

            _hasCurveControlPoint = false;
            _previewCurvePoints = null;

            if (closing)
            {
                for (int i = 0; i < pts.Length - 1; i++)
                {
                    _draftVertices.Add(pts[i]);
                }
                TryCommitDraft();
            }
            else
            {
                for (int i = 0; i < pts.Length; i++)
                {
                    _draftVertices.Add(pts[i]);
                }
                _draftStrokeVertexCounts.Push(pts.Length);
            }
        }

        private void HandleEditGUI(Event e)
        {
            if (!_cursorValid) return;

            if (e.type == EventType.MouseDown && e.button == 0)
            {
                bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
                CustomZoneData selected = _selectedZoneId > 0 ? CustomZoneManager.Instance.FindById(_selectedZoneId) : null;

                if (selected != null)
                {
                    if (alt && _hoveredVertexIndex >= 0)
                    {
                        if (selected.Polygon.Vertices.Length <= 3)
                        {
                            if (CustomZoneManager.Instance.TryDeleteZone(selected.Id))
                            {
                                _selectedZoneId = -1;
                                SetStatus("Zone deleted.");
                                RaiseStateChanged();
                            }
                        }
                        else if (PolygonOperations.TryDeleteVertex(selected.Polygon, _hoveredVertexIndex, out Polygon2D shrunk))
                        {
                            CustomZoneManager.Instance.TryUpdateZonePolygon(selected.Id, shrunk.Vertices);
                            _hoveredVertexIndex = -1;
                        }
                        e.Use();
                        return;
                    }

                    if (_hoveredVertexIndex >= 0)
                    {
                        _draggingVertexIndex = _hoveredVertexIndex;
                        _dragPreviewVertices = (Vec2[])selected.Polygon.Vertices.Clone();
                        _dragPreviewValid = true;
                        e.Use();
                        return;
                    }

                    if (_hoveredEdgeIndex >= 0)
                    {
                        if (PolygonOperations.TryInsertVertex(selected.Polygon, _hoveredEdgeIndex, _hoveredEdgePoint, out Polygon2D inserted))
                        {
                            if (CustomZoneManager.Instance.TryUpdateZonePolygon(selected.Id, inserted.Vertices))
                            {
                                int newIdx = FindClosestVertexIndex(inserted.Vertices, _hoveredEdgePoint);
                                if (newIdx >= 0)
                                {
                                    _draggingVertexIndex = newIdx;
                                    _dragPreviewVertices = (Vec2[])inserted.Vertices.Clone();
                                    _dragPreviewValid = true;
                                }
                            }
                        }
                        e.Use();
                        return;
                    }
                }

                if (_hoveredZoneId > 0)
                {
                    _selectedZoneId = _hoveredZoneId;
                    RaiseStateChanged();
                    e.Use();
                }
                else if (_selectedZoneId > 0)
                {
                    _selectedZoneId = -1;
                    RaiseStateChanged();
                    e.Use();
                }
            }
            else if (e.type == EventType.MouseUp && e.button == 0 && _draggingVertexIndex >= 0)
            {
                if (_dragPreviewValid && _dragPreviewVertices != null && _selectedZoneId > 0)
                {
                    CustomZoneManager.Instance.TryUpdateZonePolygon(_selectedZoneId, _dragPreviewVertices);
                }
                _draggingVertexIndex = -1;
                _dragPreviewVertices = null;
                _dragPreviewValid = false;
                e.Use();
            }
            else if (e.type == EventType.MouseDown && e.button == 1 && _selectedZoneId > 0)
            {
                if (_draggingVertexIndex >= 0)
                {
                    _draggingVertexIndex = -1;
                    _dragPreviewVertices = null;
                }
                else
                {
                    _selectedZoneId = -1;
                    RaiseStateChanged();
                }
                e.Use();
            }
        }

        private void HandleDeleteGUI(Event e)
        {
            if (!_cursorValid) return;

            if (e.type == EventType.MouseDown && e.button == 0 && _hoveredZoneId > 0)
            {
                if (CustomZoneManager.Instance.TryDeleteZone(_hoveredZoneId))
                {
                    if (_selectedZoneId == _hoveredZoneId) _selectedZoneId = -1;
                    _hoveredZoneId = -1;
                    SetStatus("Zone deleted.");
                    RaiseStateChanged();
                }
                e.Use();
            }
        }

        private void UpdateRaycastAndSnap()
        {
            _cursorValid = false;
            if (Camera.main == null || !Singleton<TerrainManager>.exists) return;
            if (m_toolController != null && m_toolController.IsInsideUI && _draggingVertexIndex < 0) return;

            Ray ray = Camera.main.ScreenPointToRay(Input.mousePosition);
            RaycastInput input = new RaycastInput(ray, Camera.main.farClipPlane)
            {
                m_ignoreTerrain = false,
                m_ignoreNodeFlags = NetNode.Flags.All,
                m_ignoreSegmentFlags = NetSegment.Flags.All,
                m_ignoreBuildingFlags = Building.Flags.All,
                m_ignorePropFlags = PropInstance.Flags.All,
                m_ignoreTreeFlags = TreeInstance.Flags.All,
                m_ignoreVehicleFlags = Vehicle.Flags.Created,
                m_ignoreParkedVehicleFlags = VehicleParked.Flags.All,
                m_ignoreCitizenFlags = CitizenInstance.Flags.All,
                m_ignoreTransportFlags = TransportLine.Flags.All,
                m_ignoreDistrictFlags = District.Flags.All,
                m_ignoreParkFlags = DistrictPark.Flags.All,
                m_ignoreDisasterFlags = DisasterData.Flags.All
            };

            Vector3 hit;
            if (RayCast(input, out RaycastOutput output))
            {
                hit = output.m_hitPos;
            }
            else
            {
                Segment3 seg = new Segment3(ray.origin, ray.origin + ray.direction * 12000f);
                if (!Singleton<TerrainManager>.instance.RayCast(seg, out hit))
                {
                    return;
                }
            }

            _cursorValid = true;
            Vec2 rawPos = new Vec2(hit.x, hit.z);
            bool alt = Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt);
            bool shift = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            CustomZoneData[] zones = CustomZoneManager.Instance.ZonesSnapshot;

            if (_mode == CustomToolMode.Draw)
            {
                _currentSnap = SnapEngine.ComputeSnap(rawPos, _draftVertices, zones, true, alt);

                if (_curveMode && _hasCurveControlPoint && _draftVertices.Count == 2 && !alt && ModSettings.Current.EnableSnapping)
                {
                    float closeR = ModSettings.Current.SnapRadius * 1.15f;
                    if (Vec2.DistanceSquared(rawPos, _draftVertices[0]) <= closeR * closeR)
                    {
                        _currentSnap = new SnapResult { Position = _draftVertices[0], Kind = SnapKind.CloseLoop, Label = "Close Polygon" };
                    }
                }

                if (shift && _draftVertices.Count >= 1 && _currentSnap.Kind != SnapKind.CloseLoop)
                {
                    Vec2 anchor = (_curveMode && _hasCurveControlPoint)
                        ? _curveControlPoint
                        : _draftVertices[_draftVertices.Count - 1];
                    bool hasRef = (_curveMode && _hasCurveControlPoint) || _draftVertices.Count >= 2;
                    Vec2 refDir = (_curveMode && _hasCurveControlPoint)
                        ? (_curveControlPoint - _draftVertices[_draftVertices.Count - 1])
                        : (hasRef ? (_draftVertices[_draftVertices.Count - 1] - _draftVertices[_draftVertices.Count - 2]) : default(Vec2));
                    Vec2 angled = AngleSnapper.SnapAngle(anchor, rawPos, hasRef, refDir, out float deg, out bool isRight);
                    _currentSnap = new SnapResult
                    {
                        Position = angled,
                        Kind = SnapKind.Angle,
                        Label = isRight ? "90 deg (Shift)" : (Mathf.RoundToInt(deg) + " deg (Shift)")
                    };
                }

                if (_curveMode && _hasCurveControlPoint && _draftVertices.Count >= 1)
                {
                    bool closing = _draftVertices.Count >= 2 && _currentSnap.Kind == SnapKind.CloseLoop;
                    Vec2 targetEnd = closing ? _draftVertices[0] : _currentSnap.Position;
                    _previewCurvePoints = CurveSampler.SampleQuadraticBezier(
                        _draftVertices[_draftVertices.Count - 1],
                        _curveControlPoint,
                        targetEnd);
                    _draftWouldIntersect = CurveSampler.WouldCurveSelfIntersect(_draftVertices, _previewCurvePoints, closing);
                }
                else
                {
                    _previewCurvePoints = null;
                    _draftWouldIntersect = _currentSnap.Kind != SnapKind.CloseLoop &&
                                           PolygonOperations.WouldDraftSelfIntersect(_draftVertices, _currentSnap.Position);
                }
                _hoveredZoneId = -1;
                _hoveredVertexIndex = -1;
                _hoveredEdgeIndex = -1;
            }
            else if (_mode == CustomToolMode.Edit)
            {
                _currentSnap = SnapEngine.ComputeSnap(rawPos, null, zones, false, alt);
                if (shift && _draggingVertexIndex >= 0 && _dragPreviewVertices != null && _dragPreviewVertices.Length >= 3)
                {
                    int n = _dragPreviewVertices.Length;
                    Vec2 prev = _dragPreviewVertices[(_draggingVertexIndex - 1 + n) % n];
                    Vec2 prevPrev = _dragPreviewVertices[(_draggingVertexIndex - 2 + n) % n];
                    Vec2 refDir = prev - prevPrev;
                    Vec2 angled = AngleSnapper.SnapAngle(prev, rawPos, true, refDir, out float deg, out bool isRight);
                    _currentSnap = new SnapResult
                    {
                        Position = angled,
                        Kind = SnapKind.Angle,
                        Label = isRight ? "90 deg (Shift)" : (Mathf.RoundToInt(deg) + " deg (Shift)")
                    };
                }
                UpdateEditHover(_currentSnap.Position, rawPos);
            }
            else
            {
                _currentSnap = new SnapResult { Position = rawPos, Kind = SnapKind.None, Label = string.Empty };
                CustomZoneData hitZone = CustomZoneManager.Instance.FindTopZoneAt(rawPos.X, rawPos.Z);
                _hoveredZoneId = hitZone != null ? hitZone.Id : -1;
                _hoveredVertexIndex = -1;
                _hoveredEdgeIndex = -1;
            }

            float y = Singleton<TerrainManager>.instance.SampleRawHeightSmooth(
                new Vector3(_currentSnap.Position.X, hit.y, _currentSnap.Position.Z));
            _cursorWorldPos = new Vector3(_currentSnap.Position.X, y, _currentSnap.Position.Z);
        }

        private void UpdateEditHover(Vec2 snappedPos, Vec2 rawPos)
        {
            if (_draggingVertexIndex >= 0 && _dragPreviewVertices != null)
            {
                _dragPreviewVertices[_draggingVertexIndex] = snappedPos;
                _dragPreviewValid = Polygon2D.IsSimple(_dragPreviewVertices);
                return;
            }

            _hoveredVertexIndex = -1;
            _hoveredEdgeIndex = -1;
            _hoveredZoneId = -1;

            float pickRadius = Math.Max(8f, ModSettings.Current.SnapRadius);
            CustomZoneData selected = _selectedZoneId > 0 ? CustomZoneManager.Instance.FindById(_selectedZoneId) : null;
            if (selected != null)
            {
                int vIdx = PolygonOperations.FindNearestVertex(selected.Polygon, rawPos, pickRadius, out _);
                if (vIdx >= 0)
                {
                    _hoveredVertexIndex = vIdx;
                    return;
                }

                int eIdx = PolygonOperations.FindNearestEdge(selected.Polygon, rawPos, pickRadius * 0.8f, out Vec2 proj, out _);
                if (eIdx >= 0)
                {
                    _hoveredEdgeIndex = eIdx;
                    _hoveredEdgePoint = proj;
                    return;
                }
            }

            CustomZoneData hitZone = CustomZoneManager.Instance.FindTopZoneAt(rawPos.X, rawPos.Z);
            if (hitZone != null)
            {
                _hoveredZoneId = hitZone.Id;
            }
        }

        private void TryCommitDraft()
        {
            if (_draftVertices.Count < 3)
            {
                SetStatus("Place at least 3 vertices to create a zone.");
                return;
            }

            ModSettings s = ModSettings.Current;
            Color32 color = s.ActiveColor;
            if (!CustomZoneManager.Instance.TryAddZone(
                _draftVertices.ToArray(),
                s.ActiveDistrictType,
                color,
                s.DefaultOpacity,
                null,
                s.DefaultShowOutline,
                s.ActiveOutlineColor,
                s.DefaultOutlineThickness,
                s.DefaultOutlineDash,
                out CustomZoneData created,
                out string error,
                s.ActivePolicies))
            {
                SetStatus(error ?? "Invalid polygon.");
                return;
            }

            _draftVertices.Clear();
            _draftStrokeVertexCounts.Clear();
            _hasCurveControlPoint = false;
            _previewCurvePoints = null;
            _draftWouldIntersect = false;
            _selectedZoneId = created.Id;
            RaiseStateChanged();
        }

        private void RenderDrawPreview(OverlayEffect overlay, RenderManager.CameraInfo cameraInfo)
        {
            if (_draftVertices.Count == 0) return;

            Color lineColor = GetActiveUnityColor(0.95f);

            // Clean borderless translucent infill preview when >= 3 vertices (including live curved preview if valid)
            Vec2[] fillVerts = BuildDrawFillPreviewVerts();
            if (fillVerts != null && fillVerts.Length >= 3 && Polygon2D.IsSimple(fillVerts))
            {
                EnsurePreviewMask(fillVerts);
                if (_previewMaskTex != null)
                {
                    Color fillColor = GetActiveUnityColor(ModSettings.Current.DefaultOpacity * 0.75f);
                    overlay.DrawQuad(cameraInfo, _previewMaskTex, fillColor, _previewMaskQuad, MinOverlayY, MaxOverlayY, false, true);
                }
            }

            for (int i = 0; i < _draftVertices.Count; i++)
            {
                Vector3 p = new Vector3(_draftVertices[i].X, 0f, _draftVertices[i].Z);
                float vSize = i == 0 && _draftVertices.Count >= 3 ? 7.5f : 5.0f;
                Color vc = i == 0 && _currentSnap.Kind == SnapKind.CloseLoop
                    ? new Color(1f, 0.92f, 0.2f, 0.95f)
                    : lineColor;
                overlay.DrawCircle(cameraInfo, vc, p, vSize, MinOverlayY, MaxOverlayY, false, true);

                if (i > 0)
                {
                    Vector3 prev = new Vector3(_draftVertices[i - 1].X, 0f, _draftVertices[i - 1].Z);
                    overlay.DrawSegment(cameraInfo, lineColor, new Segment3(prev, p), 2.5f, 0f, MinOverlayY, MaxOverlayY, false, true);
                }
            }

            if (_cursorValid)
            {
                Vec2 last = _draftVertices[_draftVertices.Count - 1];
                Vector3 lastV = new Vector3(last.X, 0f, last.Z);

                if (_curveMode && _hasCurveControlPoint)
                {
                    Vector3 ctrlV = new Vector3(_curveControlPoint.X, 0f, _curveControlPoint.Z);
                    Color guideCol = new Color(0.75f, 0.90f, 1f, 0.40f);
                    overlay.DrawSegment(cameraInfo, guideCol, new Segment3(lastV, ctrlV), 1.5f, 6f, MinOverlayY, MaxOverlayY, false, true);
                    overlay.DrawSegment(cameraInfo, guideCol, new Segment3(ctrlV, _cursorWorldPos), 1.5f, 6f, MinOverlayY, MaxOverlayY, false, true);
                    overlay.DrawCircle(cameraInfo, new Color(0.45f, 0.95f, 1f, 0.95f), ctrlV, 5.5f, MinOverlayY, MaxOverlayY, false, true);

                    Color curveCol = _draftWouldIntersect
                        ? new Color(1f, 0.2f, 0.2f, 0.95f)
                        : (_currentSnap.Kind == SnapKind.Angle ? new Color(1f, 0.92f, 0.25f, 0.95f) : lineColor);

                    if (_previewCurvePoints != null && _previewCurvePoints.Length > 0)
                    {
                        Vector3 segStart = lastV;
                        for (int i = 0; i < _previewCurvePoints.Length; i++)
                        {
                            Vector3 segEnd = new Vector3(_previewCurvePoints[i].X, 0f, _previewCurvePoints[i].Z);
                            overlay.DrawSegment(cameraInfo, curveCol, new Segment3(segStart, segEnd), 2.8f, 0f, MinOverlayY, MaxOverlayY, false, true);
                            segStart = segEnd;
                        }
                    }

                    if (_draftVertices.Count >= 3 && _currentSnap.Kind != SnapKind.CloseLoop)
                    {
                        Vector3 firstV = new Vector3(_draftVertices[0].X, 0f, _draftVertices[0].Z);
                        Color closePreview = new Color(lineColor.r, lineColor.g, lineColor.b, 0.35f);
                        overlay.DrawSegment(cameraInfo, closePreview, new Segment3(_cursorWorldPos, firstV), 2.0f, 10f, MinOverlayY, MaxOverlayY, false, true);
                    }
                }
                else
                {
                    Color rubberColor = _draftWouldIntersect
                        ? new Color(1f, 0.2f, 0.2f, 0.95f)
                        : (_currentSnap.Kind == SnapKind.Angle ? new Color(1f, 0.92f, 0.25f, 0.95f) : lineColor);
                    overlay.DrawSegment(cameraInfo, rubberColor, new Segment3(lastV, _cursorWorldPos), 2.5f, 8f, MinOverlayY, MaxOverlayY, false, true);

                    if (_draftVertices.Count >= 3 && _currentSnap.Kind != SnapKind.CloseLoop)
                    {
                        Vector3 firstV = new Vector3(_draftVertices[0].X, 0f, _draftVertices[0].Z);
                        Color closePreview = new Color(lineColor.r, lineColor.g, lineColor.b, 0.35f);
                        overlay.DrawSegment(cameraInfo, closePreview, new Segment3(_cursorWorldPos, firstV), 2.0f, 10f, MinOverlayY, MaxOverlayY, false, true);
                    }
                }
            }
        }

        private Vec2[] BuildDrawFillPreviewVerts()
        {
            if (_curveMode && _hasCurveControlPoint && _previewCurvePoints != null && _previewCurvePoints.Length > 0 && !_draftWouldIntersect)
            {
                bool closing = _draftVertices.Count >= 2 && _currentSnap.Kind == SnapKind.CloseLoop;
                int extra = closing ? _previewCurvePoints.Length - 1 : _previewCurvePoints.Length;
                if (_draftVertices.Count + extra >= 3)
                {
                    var verts = new Vec2[_draftVertices.Count + extra];
                    for (int i = 0; i < _draftVertices.Count; i++) verts[i] = _draftVertices[i];
                    for (int i = 0; i < extra; i++) verts[_draftVertices.Count + i] = _previewCurvePoints[i];
                    return verts;
                }
            }
            return _draftVertices.Count >= 3 ? _draftVertices.ToArray() : null;
        }

        private void RenderEditPreview(OverlayEffect overlay, RenderManager.CameraInfo cameraInfo)
        {
            if (_selectedZoneId <= 0) return;

            CustomZoneData zone = CustomZoneManager.Instance.FindById(_selectedZoneId);
            if (zone == null) return;

            Vec2[] verts = (_draggingVertexIndex >= 0 && _dragPreviewVertices != null)
                ? _dragPreviewVertices
                : zone.Polygon.Vertices;

            if (verts == null) return;

            // While dragging a vertex, render live borderless clean infill + optional custom outline
            if (_draggingVertexIndex >= 0 && _dragPreviewValid)
            {
                EnsurePreviewMask(verts);
                if (_previewMaskTex != null)
                {
                    Color fillColor = new Color(zone.R / 255f, zone.G / 255f, zone.B / 255f, Mathf.Min(0.88f, zone.A / 255f + 0.12f));
                    overlay.DrawQuad(cameraInfo, _previewMaskTex, fillColor, _previewMaskQuad, MinOverlayY, MaxOverlayY, false, true);
                }
                if (zone.ShowOutline)
                {
                    Color outColor = new Color(zone.OutlineR / 255f, zone.OutlineG / 255f, zone.OutlineB / 255f, zone.OutlineA / 255f);
                    CustomZoneRenderer.DrawEditCapsuleOutline(overlay, cameraInfo, verts, outColor, Mathf.Max(2.5f, zone.OutlineThickness), zone.OutlineDash);
                }
            }

            Color handleColor = _draggingVertexIndex >= 0 && !_dragPreviewValid
                ? new Color(1f, 0.2f, 0.2f, 0.95f)
                : new Color(1f, 0.92f, 0.25f, 0.95f);

            for (int i = 0; i < verts.Length; i++)
            {
                Vec2 a = verts[i];
                bool activeV = i == _hoveredVertexIndex || i == _draggingVertexIndex;
                Color vc = activeV ? new Color(1f, 1f, 1f, 1f) : handleColor;
                overlay.DrawCircle(cameraInfo, vc, new Vector3(a.X, 0f, a.Z), activeV ? 8f : 5.5f, MinOverlayY, MaxOverlayY, false, true);
            }

            if (_hoveredEdgeIndex >= 0 && _draggingVertexIndex < 0)
            {
                overlay.DrawCircle(
                    cameraInfo,
                    new Color(0.35f, 1f, 0.85f, 0.95f),
                    new Vector3(_hoveredEdgePoint.X, 0f, _hoveredEdgePoint.Z),
                    6.5f, MinOverlayY, MaxOverlayY, false, true);
            }
        }

        private void EnsurePreviewMask(Vec2[] verts)
        {
            int hash = ComputeVertsHash(verts);
            if (_previewMaskTex != null && _previewMaskHash == hash) return;

            ClearPreviewMask();
            _previewMaskTex = CustomZoneRenderer.BuildMaskTexture(new Polygon2D(verts), 128, out _previewMaskQuad);
            _previewMaskHash = hash;
        }

        private void ClearPreviewMask()
        {
            if (_previewMaskTex != null)
            {
                Destroy(_previewMaskTex);
                _previewMaskTex = null;
            }
            _previewMaskHash = 0;
        }

        private static int ComputeVertsHash(Vec2[] verts)
        {
            unchecked
            {
                int h = 17;
                for (int i = 0; i < verts.Length; i++)
                {
                    h = h * 31 + verts[i].X.GetHashCode();
                    h = h * 31 + verts[i].Z.GetHashCode();
                }
                return h;
            }
        }

        private void UpdateTooltip()
        {
            if (!ModSettings.Current.ShowAreaTooltip) return;
            if (!_cursorValid)
            {
                ShowToolInfo(false, null, Vector3.zero);
                return;
            }

            string text;
            if (!string.IsNullOrEmpty(_statusMessage) && Time.realtimeSinceStartup < _statusMessageUntil)
            {
                text = _statusMessage;
            }
            else if (_mode == CustomToolMode.Delete)
            {
                CustomZoneData hz = _hoveredZoneId > 0 ? CustomZoneManager.Instance.FindById(_hoveredZoneId) : null;
                text = hz != null ? ("Click to delete \"" + hz.Name + "\"") : "Delete Mode: Click a custom zone";
            }
            else if (_mode == CustomToolMode.Edit)
            {
                if (_draggingVertexIndex >= 0)
                {
                    string snapPart = _currentSnap.Kind != SnapKind.None ? ("\nSnap: " + _currentSnap.Label) : "\nHold Shift: 5 deg / 90 deg snap";
                    text = (_dragPreviewValid ? "Release to move vertex" : "Invalid shape (self-intersecting)") + snapPart;
                }
                else if (_hoveredVertexIndex >= 0)
                {
                    text = "Drag vertex | Alt+Click: delete";
                }
                else if (_hoveredEdgeIndex >= 0)
                {
                    text = "Click edge to insert vertex";
                }
                else if (_selectedZoneId > 0)
                {
                    text = "Editing zone | Delete key: remove | Esc: deselect";
                }
                else
                {
                    text = "Edit Mode: Click a custom zone to select";
                }
            }
            else
            {
                if (_draftVertices.Count == 0)
                {
                    string snapPart = _currentSnap.Kind != SnapKind.None ? "\nSnap: " + _currentSnap.Label : "";
                    text = (_curveMode ? "Curve Mode: Click start point" : "Custom Polygon Zone: Click to start") + snapPart;
                }
                else if (_curveMode)
                {
                    string snapPart = _currentSnap.Kind != SnapKind.None ? "\nSnap: " + _currentSnap.Label : "\nHold Shift: 5 deg / 90 deg snap";
                    string warn = _draftWouldIntersect ? "\n[Invalid: self-intersecting]" : "";
                    if (!_hasCurveControlPoint)
                    {
                        text = "Curve Mode (" + _draftVertices.Count + " pts): Click bend point" +
                               (_draftVertices.Count >= 3 ? "\nDouble-Click or Enter: finish" : "") +
                               "\nRight-Click: undo last curve" + snapPart;
                    }
                    else
                    {
                        text = "Curve Mode: Click curve end point" +
                               "\nRight-Click: cancel bend | Snap start to close" + snapPart + warn;
                    }
                }
                else
                {
                    string areaStr = string.Empty;
                    if (_draftVertices.Count >= 2)
                    {
                        var temp = new Vec2[_draftVertices.Count + 1];
                        for (int i = 0; i < _draftVertices.Count; i++) temp[i] = _draftVertices[i];
                        temp[_draftVertices.Count] = _currentSnap.Position;
                        float zoningCells = Mathf.Abs(Polygon2D.ComputeSignedArea(temp)) / 64f;
                        areaStr = " | ~" + zoningCells.ToString("F0") + " squares";
                    }

                    string snapPart = _currentSnap.Kind != SnapKind.None ? "\nSnap: " + _currentSnap.Label : "\nHold Shift: 5 deg / 90 deg snap";
                    string warn = _draftWouldIntersect ? "\n[Invalid: self-intersecting]" : "";
                    text = "Custom Zone: " + _draftVertices.Count + " vertices" + areaStr +
                           "\nRight-Click: undo | Enter/Double-Click: finish" + snapPart + warn;
                }
            }

            ShowToolInfo(true, text, _cursorWorldPos);
        }

        private void ClearDraftAndEditSelection()
        {
            _draftVertices.Clear();
            _draftStrokeVertexCounts.Clear();
            _hasCurveControlPoint = false;
            _previewCurvePoints = null;
            _draftWouldIntersect = false;
            _selectedZoneId = -1;
            _hoveredZoneId = -1;
            _hoveredVertexIndex = -1;
            _hoveredEdgeIndex = -1;
            _draggingVertexIndex = -1;
            _dragPreviewVertices = null;
            _dragPreviewValid = false;
        }

        private void SetStatus(string msg)
        {
            _statusMessage = msg;
            _statusMessageUntil = Time.realtimeSinceStartup + 2.5f;
        }

        private void RaiseStateChanged()
        {
            Action handler = OnStateChanged;
            if (handler != null) handler();
        }

        private static Color GetActiveUnityColor(float alpha)
        {
            Color32 c = ModSettings.Current.ActiveColor;
            return new Color(c.r / 255f, c.g / 255f, c.b / 255f, alpha);
        }

        private static int FindClosestVertexIndex(Vec2[] verts, Vec2 pos)
        {
            int best = -1;
            float bestSq = float.MaxValue;
            for (int i = 0; i < verts.Length; i++)
            {
                float dSq = Vec2.DistanceSquared(verts[i], pos);
                if (dSq < bestSq)
                {
                    bestSq = dSq;
                    best = i;
                }
            }
            return best;
        }
    }
}
