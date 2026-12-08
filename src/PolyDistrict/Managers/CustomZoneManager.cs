using System;
using System.Collections.Generic;
using PolyDistrict.Geometry;
using PolyDistrict.Serialization;
using UnityEngine;

namespace PolyDistrict.Managers
{
    /// <summary>
    /// Thread-safe singleton managing all standalone custom polygon zones and district-type color presets.
    /// </summary>
    public sealed class CustomZoneManager
    {
        public static readonly CustomZoneManager Instance = new CustomZoneManager();

        private readonly object _lock = new object();
        private readonly List<CustomZoneData> _zones = new List<CustomZoneData>();
        private volatile CustomZoneData[] _snapshot = new CustomZoneData[0];
        private int _nextId = 1;

        public event Action OnZonesChanged;

        private CustomZoneManager()
        {
        }

        public CustomZoneData[] ZonesSnapshot => _snapshot;

        public int ZoneCount => _snapshot.Length;

        public static Color32 GetDefaultTypeColor(CustomDistrictType type)
        {
            CustomDistrictTypeInfo.GetDefaultColor(type, out byte r, out byte g, out byte b);
            return new Color32(r, g, b, 255);
        }

        public bool TryAddZone(
            Vec2[] vertices,
            CustomDistrictType districtType,
            Color32 color,
            float opacity,
            string optionalName,
            bool showOutline,
            Color32 outlineColor,
            float outlineThickness,
            float outlineDash,
            out CustomZoneData created,
            out string error,
            PolicySet initialPolicies = default(PolicySet))
        {
            created = null;
            error = null;

            if (!Polygon2D.IsSimple(vertices))
            {
                error = "Polygon is invalid or self-intersecting.";
                return false;
            }

            var polygon = new Polygon2D(vertices);
            byte alpha = ToAlphaByte(opacity);

            lock (_lock)
            {
                int id = _nextId++;
                string name = string.IsNullOrEmpty(optionalName)
                    ? (CustomDistrictTypeInfo.GetDefaultNamePrefix(districtType) + " " + id)
                    : optionalName.Trim();
                created = new CustomZoneData(
                    id, name, polygon, color.r, color.g, color.b, alpha, true, districtType,
                    showOutline, outlineColor.r, outlineColor.g, outlineColor.b, 235, outlineThickness, outlineDash, initialPolicies);
                _zones.Add(created);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public bool TryUpdateZonePolicies(int id, PolicySet newPolicies)
        {
            lock (_lock)
            {
                int idx = FindIndexLocked(id);
                if (idx < 0) return false;
                if (_zones[idx].Policies == newPolicies) return true;
                _zones[idx] = _zones[idx].WithPolicies(newPolicies);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public bool TryUpdateZoneOutline(int id, bool showOutline, Color32 outlineColor, float thickness, float dash)
        {
            lock (_lock)
            {
                int idx = FindIndexLocked(id);
                if (idx < 0) return false;
                _zones[idx] = _zones[idx].WithOutline(
                    showOutline, outlineColor.r, outlineColor.g, outlineColor.b, 235, thickness, dash);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public bool TryUpdateZonePolygon(int id, Vec2[] newVertices)
        {
            if (!Polygon2D.IsSimple(newVertices)) return false;
            var newPoly = new Polygon2D(newVertices);

            lock (_lock)
            {
                int idx = FindIndexLocked(id);
                if (idx < 0) return false;
                _zones[idx] = _zones[idx].WithPolygon(newPoly);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public bool TryUpdateZoneColor(int id, Color32 color, float opacity)
        {
            byte alpha = ToAlphaByte(opacity);
            lock (_lock)
            {
                int idx = FindIndexLocked(id);
                if (idx < 0) return false;
                _zones[idx] = _zones[idx].WithColor(color.r, color.g, color.b, alpha);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public bool TryUpdateZoneType(int id, CustomDistrictType newType)
        {
            lock (_lock)
            {
                int idx = FindIndexLocked(id);
                if (idx < 0) return false;
                _zones[idx] = _zones[idx].WithDistrictType(newType);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public bool TryUpdateZoneName(int id, string newName)
        {
            lock (_lock)
            {
                int idx = FindIndexLocked(id);
                if (idx < 0) return false;
                _zones[idx] = _zones[idx].WithName(newName);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public bool TryDeleteZone(int id)
        {
            lock (_lock)
            {
                int idx = FindIndexLocked(id);
                if (idx < 0) return false;
                _zones.RemoveAt(idx);
                PublishSnapshotLocked();
            }

            RaiseZonesChanged();
            return true;
        }

        public CustomZoneData FindById(int id)
        {
            CustomZoneData[] snap = _snapshot;
            for (int i = 0; i < snap.Length; i++)
            {
                if (snap[i].Id == id) return snap[i];
            }
            return null;
        }

        public CustomZoneData FindTopZoneAt(float x, float z)
        {
            CustomZoneData[] snap = _snapshot;
            for (int i = snap.Length - 1; i >= 0; i--)
            {
                if (snap[i].Visible && snap[i].Polygon.Contains(x, z))
                {
                    return snap[i];
                }
            }
            return null;
        }

        public void ClearAll()
        {
            lock (_lock)
            {
                _zones.Clear();
                _nextId = 1;
                PublishSnapshotLocked();
            }
            RaiseZonesChanged();
        }

        public byte[] SerializeState()
        {
            lock (_lock)
            {
                return CustomZoneCodec.Encode(_zones, _nextId);
            }
        }

        public void LoadSerializedState(byte[] data)
        {
            if (!CustomZoneCodec.TryDecode(data, out CustomZoneCodec.Payload payload))
            {
                Debug.LogWarning("[PolyDistrict] Saved custom zones could not be decoded.");
                ClearAll();
                return;
            }

            lock (_lock)
            {
                _zones.Clear();
                _zones.AddRange(payload.Zones);
                _nextId = payload.NextId;
                PublishSnapshotLocked();
            }
            RaiseZonesChanged();
        }

        public static byte ToAlphaByte(float opacity)
        {
            float clamped = Mathf.Clamp(opacity, 0.10f, 0.85f);
            return (byte)Mathf.RoundToInt(clamped * 255f);
        }

        private int FindIndexLocked(int id)
        {
            for (int i = 0; i < _zones.Count; i++)
            {
                if (_zones[i].Id == id) return i;
            }
            return -1;
        }

        private void PublishSnapshotLocked()
        {
            _snapshot = _zones.ToArray();
        }

        private void RaiseZonesChanged()
        {
            Action handler = OnZonesChanged;
            if (handler != null) handler();
        }
    }
}
