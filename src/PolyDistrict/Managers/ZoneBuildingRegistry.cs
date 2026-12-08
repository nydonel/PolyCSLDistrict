using System;
using System.Collections.Generic;
using ColossalFramework;
using PolyDistrict.Geometry;
using UnityEngine;

namespace PolyDistrict.Managers
{
    /// <summary>
    /// Tracks which buildings belong to each custom zone, all overlapping zones containing each
    /// building (ordered oldest -> newest), merged effective policies per building, and overlapping
    /// vanilla DistrictPark areas.
    /// </summary>
    public sealed class ZoneBuildingRegistry
    {
        public static readonly ZoneBuildingRegistry Instance = new ZoneBuildingRegistry();

        private readonly object _lock = new object();
        private readonly Dictionary<int, List<ushort>> _zoneBuildings = new Dictionary<int, List<ushort>>();
        private readonly Dictionary<ushort, List<int>> _buildingZones = new Dictionary<ushort, List<int>>();
        private readonly Dictionary<ushort, PolicySet> _buildingPolicies = new Dictionary<ushort, PolicySet>();
        private readonly Dictionary<int, int> _zoneOverlapCounts = new Dictionary<int, int>();
        private readonly Dictionary<byte, List<int>> _parkToZones = new Dictionary<byte, List<int>>();
        private readonly Dictionary<int, int> _zoneParkCounts = new Dictionary<int, int>();

        public event Action OnRegistryChanged;

        private ZoneBuildingRegistry()
        {
        }

        public void RebuildAll()
        {
            CustomZoneData[] zones = CustomZoneManager.Instance.ZonesSnapshot;

            lock (_lock)
            {
                _zoneBuildings.Clear();
                _buildingZones.Clear();
                _buildingPolicies.Clear();
                _zoneOverlapCounts.Clear();
                _parkToZones.Clear();
                _zoneParkCounts.Clear();

                for (int zi = 0; zi < zones.Length; zi++)
                {
                    int zoneId = zones[zi].Id;
                    _zoneBuildings[zoneId] = new List<ushort>();
                    _zoneOverlapCounts[zoneId] = 0;
                    _zoneParkCounts[zoneId] = 0;
                }

                if (zones.Length > 0 && Singleton<BuildingManager>.exists)
                {
                    Building[] buildings = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
                    DistrictManager dm = Singleton<DistrictManager>.exists ? Singleton<DistrictManager>.instance : null;

                    var matchedZoneIndices = new List<int>(4);
                    var parkSeenByZone = new HashSet<long>();

                    for (int id = 1; id < buildings.Length; id++)
                    {
                        Building b = buildings[id];
                        if ((b.m_flags & Building.Flags.Created) == 0 || (b.m_flags & Building.Flags.Deleted) != 0)
                        {
                            continue;
                        }

                        ushort buildingId = (ushort)id;
                        float x = b.m_position.x;
                        float z = b.m_position.z;

                        matchedZoneIndices.Clear();
                        for (int zi = 0; zi < zones.Length; zi++)
                        {
                            CustomZoneData zone = zones[zi];
                            if (!zone.Visible || !zone.Polygon.Contains(x, z)) continue;
                            matchedZoneIndices.Add(zi);
                        }

                        if (matchedZoneIndices.Count == 0) continue;

                        RecordBuildingMatchesLocked(buildingId, b.m_position, matchedZoneIndices, zones, dm, parkSeenByZone);
                    }

                    // Also match active vanilla parks whose name location lies inside a custom zone
                    if (dm != null && dm.m_parks != null && dm.m_parks.m_buffer != null)
                    {
                        DistrictPark[] parks = dm.m_parks.m_buffer;
                        for (int p = 1; p < parks.Length; p++)
                        {
                            DistrictPark park = parks[p];
                            if ((park.m_flags & DistrictPark.Flags.Created) == 0) continue;

                            float px = park.m_nameLocation.x;
                            float pz = park.m_nameLocation.z;
                            for (int zi = 0; zi < zones.Length; zi++)
                            {
                                CustomZoneData zone = zones[zi];
                                if (!zone.Visible || !zone.Polygon.Contains(px, pz)) continue;
                                RegisterParkZoneLinkLocked((byte)p, zone.Id);
                            }
                        }
                    }
                }
            }

            ParkPolicySyncManager.Instance.SyncFromRegistry(this);
            RaiseRegistryChanged();
        }

        public void OnBuildingCreated(ushort buildingId, Vector3 position)
        {
            if (buildingId == 0) return;

            CustomZoneData[] zones = CustomZoneManager.Instance.ZonesSnapshot;
            bool changed = false;

            lock (_lock)
            {
                RemoveBuildingLocked(buildingId);

                if (zones.Length > 0)
                {
                    var matchedZoneIndices = new List<int>(4);
                    for (int zi = 0; zi < zones.Length; zi++)
                    {
                        CustomZoneData zone = zones[zi];
                        if (!zone.Visible || !zone.Polygon.Contains(position.x, position.z)) continue;
                        matchedZoneIndices.Add(zi);
                    }

                    if (matchedZoneIndices.Count > 0)
                    {
                        DistrictManager dm = Singleton<DistrictManager>.exists ? Singleton<DistrictManager>.instance : null;
                        RecordBuildingMatchesLocked(buildingId, position, matchedZoneIndices, zones, dm, null);
                        changed = true;
                    }
                }
            }

            if (changed)
            {
                ParkPolicySyncManager.Instance.SyncFromRegistry(this);
                RaiseRegistryChanged();
            }
        }

        public void OnBuildingReleased(ushort buildingId)
        {
            if (buildingId == 0) return;

            bool removed;
            lock (_lock)
            {
                removed = RemoveBuildingLocked(buildingId);
            }

            if (removed)
            {
                RaiseRegistryChanged();
            }
        }

        public void GetZoneStats(int zoneId, out int buildingCount, out int overlappingBuildingCount, out int coveredParkCount)
        {
            lock (_lock)
            {
                buildingCount = _zoneBuildings.TryGetValue(zoneId, out List<ushort> list) ? list.Count : 0;
                overlappingBuildingCount = _zoneOverlapCounts.TryGetValue(zoneId, out int ov) ? ov : 0;
                coveredParkCount = _zoneParkCounts.TryGetValue(zoneId, out int pk) ? pk : 0;
            }
        }

        public ushort[] GetBuildingsInZone(int zoneId)
        {
            lock (_lock)
            {
                if (_zoneBuildings.TryGetValue(zoneId, out List<ushort> list) && list.Count > 0)
                {
                    return list.ToArray();
                }
                return new ushort[0];
            }
        }

        public int[] GetBuildingZones(ushort buildingId)
        {
            lock (_lock)
            {
                if (_buildingZones.TryGetValue(buildingId, out List<int> list) && list.Count > 0)
                {
                    return list.ToArray();
                }
                return new int[0];
            }
        }

        public PolicySet GetEffectiveBuildingPolicies(ushort buildingId)
        {
            lock (_lock)
            {
                return _buildingPolicies.TryGetValue(buildingId, out PolicySet p) ? p : PolicySet.Empty;
            }
        }

        public Dictionary<byte, int[]> SnapshotParkToZones()
        {
            var copy = new Dictionary<byte, int[]>();
            lock (_lock)
            {
                foreach (KeyValuePair<byte, List<int>> kv in _parkToZones)
                {
                    copy[kv.Key] = kv.Value.ToArray();
                }
            }
            return copy;
        }

        public void Clear()
        {
            lock (_lock)
            {
                _zoneBuildings.Clear();
                _buildingZones.Clear();
                _buildingPolicies.Clear();
                _zoneOverlapCounts.Clear();
                _parkToZones.Clear();
                _zoneParkCounts.Clear();
            }
            RaiseRegistryChanged();
        }

        private void RecordBuildingMatchesLocked(
            ushort buildingId,
            Vector3 position,
            List<int> matchedZoneIndices,
            CustomZoneData[] zones,
            DistrictManager dm,
            HashSet<long> parkSeenByZone)
        {
            var zoneIds = new List<int>(matchedZoneIndices.Count);
            PolicySet effective = PolicySet.Empty;
            bool isOverlap = matchedZoneIndices.Count > 1;

            byte parkId = 0;
            if (dm != null)
            {
                parkId = dm.GetPark(position);
            }

            for (int i = 0; i < matchedZoneIndices.Count; i++)
            {
                CustomZoneData zone = zones[matchedZoneIndices[i]];
                int zid = zone.Id;
                zoneIds.Add(zid);

                if (!_zoneBuildings.TryGetValue(zid, out List<ushort> bList))
                {
                    bList = new List<ushort>();
                    _zoneBuildings[zid] = bList;
                }
                bList.Add(buildingId);

                if (isOverlap)
                {
                    _zoneOverlapCounts.TryGetValue(zid, out int ov);
                    _zoneOverlapCounts[zid] = ov + 1;
                }

                if (parkId != 0)
                {
                    if (parkSeenByZone == null)
                    {
                        RegisterParkZoneLinkLocked(parkId, zid);
                    }
                    else
                    {
                        long key = ((long)parkId << 32) | (uint)zid;
                        if (parkSeenByZone.Add(key))
                        {
                            RegisterParkZoneLinkLocked(parkId, zid);
                        }
                    }
                }

                effective = PolicyMerger.ApplyLayer(effective, zone.Policies);
            }

            _buildingZones[buildingId] = zoneIds;
            _buildingPolicies[buildingId] = effective;
        }

        private void RegisterParkZoneLinkLocked(byte parkId, int zoneId)
        {
            if (parkId == 0) return;

            if (!_parkToZones.TryGetValue(parkId, out List<int> list))
            {
                list = new List<int>(2);
                _parkToZones[parkId] = list;
            }
            if (!list.Contains(zoneId))
            {
                list.Add(zoneId);
                _zoneParkCounts.TryGetValue(zoneId, out int count);
                _zoneParkCounts[zoneId] = count + 1;
            }
        }

        private bool RemoveBuildingLocked(ushort buildingId)
        {
            if (!_buildingZones.TryGetValue(buildingId, out List<int> zList))
            {
                return false;
            }

            bool wasOverlapped = zList.Count > 1;
            for (int i = 0; i < zList.Count; i++)
            {
                int zid = zList[i];
                if (_zoneBuildings.TryGetValue(zid, out List<ushort> bList))
                {
                    bList.Remove(buildingId);
                }
                if (wasOverlapped && _zoneOverlapCounts.TryGetValue(zid, out int ov) && ov > 0)
                {
                    _zoneOverlapCounts[zid] = ov - 1;
                }
            }

            _buildingZones.Remove(buildingId);
            _buildingPolicies.Remove(buildingId);
            return true;
        }

        private void RaiseRegistryChanged()
        {
            Action handler = OnRegistryChanged;
            if (handler != null) handler();
        }
    }
}
