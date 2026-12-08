using System;
using System.Collections.Generic;
using ColossalFramework;
using PolyDistrict.Geometry;

namespace PolyDistrict.Managers
{
    /// <summary>
    /// Synchronizes 4th-tab Area/DLC (DistrictPolicies.Park) policies from overlapping custom
    /// zones onto real vanilla DistrictPark instances while preserving clean native baselines
    /// across savegame serialization.
    /// </summary>
    public sealed class ParkPolicySyncManager
    {
        public static readonly ParkPolicySyncManager Instance = new ParkPolicySyncManager();

        private readonly object _lock = new object();
        private readonly Dictionary<byte, DistrictPolicies.Park> _nativeBaselines = new Dictionary<byte, DistrictPolicies.Park>();
        private readonly Dictionary<byte, DistrictPolicies.Park> _lastApplied = new Dictionary<byte, DistrictPolicies.Park>();
        private volatile bool _suspended;

        private ParkPolicySyncManager()
        {
        }

        public void SyncFromRegistry(ZoneBuildingRegistry registry)
        {
            if (_suspended || !Singleton<DistrictManager>.exists) return;
            DistrictManager dm = Singleton<DistrictManager>.instance;
            if (dm == null || dm.m_parks == null || dm.m_parks.m_buffer == null) return;

            Dictionary<byte, int[]> parkToZones = registry.SnapshotParkToZones();
            DistrictPark[] parks = dm.m_parks.m_buffer;

            lock (_lock)
            {
                // 1. Reconcile previously touched parks and restore any no longer covered
                var existingKeys = new List<byte>(_nativeBaselines.Keys);
                for (int i = 0; i < existingKeys.Count; i++)
                {
                    byte parkId = existingKeys[i];
                    if (parkId == 0 || parkId >= parks.Length || (parks[parkId].m_flags & DistrictPark.Flags.Created) == 0)
                    {
                        _nativeBaselines.Remove(parkId);
                        _lastApplied.Remove(parkId);
                        continue;
                    }

                    // Preserve manual vanilla edits made while synced
                    if (_lastApplied.TryGetValue(parkId, out DistrictPolicies.Park prevApplied))
                    {
                        DistrictPolicies.Park currentInGame = parks[parkId].m_parkPolicies;
                        if (currentInGame != prevApplied)
                        {
                            uint diff = (uint)currentInGame ^ (uint)prevApplied;
                            uint baseline = (uint)_nativeBaselines[parkId];
                            baseline = (baseline & ~diff) | ((uint)currentInGame & diff);
                            _nativeBaselines[parkId] = (DistrictPolicies.Park)baseline;
                        }
                    }

                    if (!parkToZones.TryGetValue(parkId, out int[] zoneIds) || !AnyZoneHasParkPolicy(zoneIds))
                    {
                        parks[parkId].m_parkPolicies = _nativeBaselines[parkId];
                        _nativeBaselines.Remove(parkId);
                        _lastApplied.Remove(parkId);
                    }
                }

                // 2. Apply merged Park policies onto covered real parks
                foreach (KeyValuePair<byte, int[]> kv in parkToZones)
                {
                    byte parkId = kv.Key;
                    if (parkId == 0 || parkId >= parks.Length || (parks[parkId].m_flags & DistrictPark.Flags.Created) == 0)
                    {
                        continue;
                    }

                    int[] zoneIds = kv.Value;
                    if (!AnyZoneHasParkPolicy(zoneIds)) continue;

                    if (!_nativeBaselines.TryGetValue(parkId, out DistrictPolicies.Park basePolicy))
                    {
                        basePolicy = parks[parkId].m_parkPolicies;
                        _nativeBaselines[parkId] = basePolicy;
                    }

                    uint mergedMask = (uint)basePolicy;
                    for (int zi = 0; zi < zoneIds.Length; zi++)
                    {
                        CustomZoneData zone = CustomZoneManager.Instance.FindById(zoneIds[zi]);
                        if (zone == null || !zone.Visible || !zone.Policies.HasParkPolicies) continue;
                        mergedMask = PolicyMerger.ApplyParkMask(mergedMask, zone.Policies.Park);
                    }

                    DistrictPolicies.Park applied = (DistrictPolicies.Park)mergedMask;
                    parks[parkId].m_parkPolicies = applied;
                    _lastApplied[parkId] = applied;
                }
            }
        }

        public void SuspendForSerialization(DistrictManager dm)
        {
            _suspended = true;
            if (dm == null || dm.m_parks == null || dm.m_parks.m_buffer == null) return;
            DistrictPark[] parks = dm.m_parks.m_buffer;

            lock (_lock)
            {
                foreach (KeyValuePair<byte, DistrictPolicies.Park> kv in _nativeBaselines)
                {
                    byte parkId = kv.Key;
                    if (parkId > 0 && parkId < parks.Length && (parks[parkId].m_flags & DistrictPark.Flags.Created) != 0)
                    {
                        parks[parkId].m_parkPolicies = kv.Value;
                    }
                }
            }
        }

        public void RestoreAfterSerialization(DistrictManager dm)
        {
            if (dm != null && dm.m_parks != null && dm.m_parks.m_buffer != null)
            {
                DistrictPark[] parks = dm.m_parks.m_buffer;
                lock (_lock)
                {
                    foreach (KeyValuePair<byte, DistrictPolicies.Park> kv in _lastApplied)
                    {
                        byte parkId = kv.Key;
                        if (parkId > 0 && parkId < parks.Length && (parks[parkId].m_flags & DistrictPark.Flags.Created) != 0)
                        {
                            parks[parkId].m_parkPolicies = kv.Value;
                        }
                    }
                }
            }
            _suspended = false;
        }

        public void ClearAll()
        {
            if (Singleton<DistrictManager>.exists)
            {
                SuspendForSerialization(Singleton<DistrictManager>.instance);
            }
            lock (_lock)
            {
                _nativeBaselines.Clear();
                _lastApplied.Clear();
            }
            _suspended = false;
        }

        private static bool AnyZoneHasParkPolicy(int[] zoneIds)
        {
            if (zoneIds == null) return false;
            for (int i = 0; i < zoneIds.Length; i++)
            {
                CustomZoneData z = CustomZoneManager.Instance.FindById(zoneIds[i]);
                if (z != null && z.Visible && z.Policies.HasParkPolicies) return true;
            }
            return false;
        }
    }
}
