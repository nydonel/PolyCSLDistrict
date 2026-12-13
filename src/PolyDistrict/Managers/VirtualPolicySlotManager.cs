using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using ColossalFramework;
using HarmonyLib;
using PolyDistrict.Geometry;
using UnityEngine;

namespace PolyDistrict.Managers
{
    /// <summary>
    /// Allocates ephemeral top-down virtual slots (127, 126, ...) in DistrictManager.m_districts.m_buffer
    /// deduplicated by (BaseNativeDistrictId, MergedPolicies) without setting District.Flags.Created,
    /// without resizing m_districts, and without writing to m_districtGrid. Cleared during vanilla
    /// serialization so savegames remain 100% vanilla-compatible and DistrictTool.CheckDistricts
    /// never sees or releases virtual slots.
    /// </summary>
    public sealed class VirtualPolicySlotManager
    {
        public static readonly VirtualPolicySlotManager Instance = new VirtualPolicySlotManager();

        private const int BufferSize = 128;
        private const int MinVirtualSlot = 1;

        private static readonly FieldInfo UnusedCountField = AccessTools.Field(typeof(Array8<District>), "m_unusedCount");
        private static readonly FieldInfo UnusedItemsField = AccessTools.Field(typeof(Array8<District>), "m_unusedItems");

        private struct SlotSignature : IEquatable<SlotSignature>
        {
            public readonly byte BaseDistrictId;
            public readonly uint Services;
            public readonly uint Taxation;
            public readonly uint CityPlanning;
            public readonly uint Specialization;

            public SlotSignature(
                byte baseDistrictId,
                uint services,
                uint taxation,
                uint cityPlanning,
                uint specialization)
            {
                BaseDistrictId = baseDistrictId;
                Services = services;
                Taxation = taxation;
                CityPlanning = cityPlanning;
                Specialization = specialization;
            }

            public bool Equals(SlotSignature other)
            {
                return BaseDistrictId == other.BaseDistrictId
                    && Services == other.Services
                    && Taxation == other.Taxation
                    && CityPlanning == other.CityPlanning
                    && Specialization == other.Specialization;
            }

            public override bool Equals(object obj)
            {
                return obj is SlotSignature other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int h = BaseDistrictId;
                    h = (h * 397) ^ (int)Services;
                    h = (h * 397) ^ (int)Taxation;
                    h = (h * 397) ^ (int)CityPlanning;
                    h = (h * 397) ^ (int)Specialization;
                    return h;
                }
            }
        }

        private readonly object _lock = new object();
        private readonly bool[] _isVirtualSlot = new bool[BufferSize];
        private readonly SlotSignature[] _slotSignatures = new SlotSignature[BufferSize];
        private readonly Dictionary<SlotSignature, byte> _signatureToSlot = new Dictionary<SlotSignature, byte>();
        private readonly List<byte> _suspendedSlots = new List<byte>();

        private volatile PolicySpatialIndex _spatialIndex = PolicySpatialIndex.Empty;
        private volatile bool _suspendedForSerialization;
        private volatile int _activeVirtualSlotCount;
        private long _totalSimulationHits;

        private VirtualPolicySlotManager()
        {
        }

        public bool HasActivePolicies => _spatialIndex.HasAnyDistrictPolicies && !_suspendedForSerialization;
        public bool HasVirtualSlots => _activeVirtualSlotCount > 0 && !_suspendedForSerialization;
        public int ActiveVirtualSlotCount => _activeVirtualSlotCount;
        public long TotalSimulationHits => Interlocked.Read(ref _totalSimulationHits);

        public void RebuildFromZones()
        {
            CustomZoneData[] zones = CustomZoneManager.Instance.ZonesSnapshot;
            var newIndex = new PolicySpatialIndex(zones);
            _spatialIndex = newIndex;

            // Prune existing virtual slots cleanly so edits immediately reflect without stale cache entries.
            if (Singleton<DistrictManager>.exists)
            {
                ClearVirtualSlotsInBuffer(Singleton<DistrictManager>.instance);
            }
            else
            {
                ResetTrackingLocked();
            }
        }

        public bool TryResolveVirtualSlot(
            DistrictManager dm,
            Vector3 worldPos,
            byte baseNativeDistrictId,
            out byte virtualSlot)
        {
            virtualSlot = baseNativeDistrictId;
            if (_suspendedForSerialization || dm == null || dm.m_districts == null || dm.m_districts.m_buffer == null)
            {
                return false;
            }

            PolicySpatialIndex index = _spatialIndex;
            if (!index.HasAnyDistrictPolicies)
            {
                return false;
            }

            District[] buffer = dm.m_districts.m_buffer;
            if (baseNativeDistrictId >= buffer.Length)
            {
                baseNativeDistrictId = 0;
            }

            // If vanilla returned one of our own virtual slots cleanly fallback base to 0
            if (_isVirtualSlot[baseNativeDistrictId])
            {
                baseNativeDistrictId = _slotSignatures[baseNativeDistrictId].BaseDistrictId;
            }

            uint baseSrv = (uint)buffer[baseNativeDistrictId].m_servicePolicies;
            uint baseTax = (uint)buffer[baseNativeDistrictId].m_taxationPolicies;
            uint baseCp = (uint)buffer[baseNativeDistrictId].m_cityPlanningPolicies;
            uint baseSpec = (uint)buffer[baseNativeDistrictId].m_specializationPolicies;

            if (!index.TryMergeDistrictPoliciesAt(
                worldPos.x, worldPos.z,
                baseSrv, baseTax, baseCp, baseSpec,
                out uint mergedSrv, out uint mergedTax, out uint mergedCp, out uint mergedSpec))
            {
                return false;
            }

            if (mergedSrv == baseSrv && mergedTax == baseTax && mergedCp == baseCp && mergedSpec == baseSpec)
            {
                return false;
            }

            var sig = new SlotSignature(baseNativeDistrictId, mergedSrv, mergedTax, mergedCp, mergedSpec);

            lock (_lock)
            {
                if (_suspendedForSerialization) return false;

                if (_signatureToSlot.TryGetValue(sig, out byte existingSlot))
                {
                    if (existingSlot < buffer.Length
                        && _isVirtualSlot[existingSlot]
                        && (buffer[existingSlot].m_flags & District.Flags.Created) == 0)
                    {
                        Interlocked.Increment(ref _totalSimulationHits);
                        virtualSlot = existingSlot;
                        return true;
                    }
                    if (_isVirtualSlot[existingSlot])
                    {
                        _isVirtualSlot[existingSlot] = false;
                        if (_activeVirtualSlotCount > 0) _activeVirtualSlotCount--;
                    }
                    _signatureToSlot.Remove(sig);
                }

                // Allocate top-down from highest free index (127 -> 1), preferring slots >= m_size first
                int maxIdx = Math.Min(BufferSize, buffer.Length) - 1;
                int sizeFloor = (int)dm.m_districts.m_size;
                int chosen = -1;
                for (int i = maxIdx; i >= sizeFloor && i >= MinVirtualSlot; i--)
                {
                    if (!_isVirtualSlot[i] && (buffer[i].m_flags & District.Flags.Created) == 0)
                    {
                        chosen = i;
                        break;
                    }
                }
                if (chosen < 0)
                {
                    for (int i = maxIdx; i >= MinVirtualSlot; i--)
                    {
                        if (!_isVirtualSlot[i] && (buffer[i].m_flags & District.Flags.Created) == 0)
                        {
                            chosen = i;
                            break;
                        }
                    }
                }

                if (chosen < 0)
                {
                    return false;
                }

                byte slot = (byte)chosen;
                InitializeVirtualDistrictStruct(ref buffer[slot], ref buffer[baseNativeDistrictId], sig);
                _isVirtualSlot[slot] = true;
                _slotSignatures[slot] = sig;
                _signatureToSlot[sig] = slot;
                _activeVirtualSlotCount++;
                Interlocked.Increment(ref _totalSimulationHits);
                virtualSlot = slot;
                return true;
            }
        }

        public void StepVirtualSlots(DistrictManager dm, int subStep)
        {
            if (subStep == 0 || !HasVirtualSlots) return;
            if (dm == null || dm.m_districts == null || dm.m_districts.m_buffer == null || !Singleton<SimulationManager>.exists)
            {
                return;
            }

            District[] buffer = dm.m_districts.m_buffer;
            int frame = (int)(Singleton<SimulationManager>.instance.m_currentFrameIndex & 255u);
            int start = (frame * 128) >> 8;
            int end = ((frame + 1) * 128) >> 8;

            for (int i = start; i < end; i++)
            {
                if (i > 0 && i < buffer.Length && _isVirtualSlot[i] && (buffer[i].m_flags & District.Flags.Created) == 0)
                {
                    buffer[i].SimulationStep((byte)i);
                }
            }
        }

        public void OnBeforeNativeCreateDistrict(DistrictManager dm)
        {
            if (dm == null || dm.m_districts == null || dm.m_districts.m_buffer == null) return;
            District[] buffer = dm.m_districts.m_buffer;

            lock (_lock)
            {
                if (TryPeekNextArray8Slot(dm.m_districts, out byte nextSlot))
                {
                    if (nextSlot < BufferSize && _isVirtualSlot[nextSlot])
                    {
                        VacateVirtualSlotLocked(buffer, nextSlot, clearBuffer: true);
                        return;
                    }
                }

                // Fallback: if no free non-virtual slot exists below, vacate lowest virtual slot
                int maxIdx = Math.Min(BufferSize, buffer.Length);
                for (int i = 1; i < maxIdx; i++)
                {
                    if (!_isVirtualSlot[i] && (buffer[i].m_flags & District.Flags.Created) == 0)
                    {
                        return;
                    }
                }

                for (int i = MinVirtualSlot; i < maxIdx; i++)
                {
                    if (_isVirtualSlot[i])
                    {
                        VacateVirtualSlotLocked(buffer, (byte)i, clearBuffer: true);
                        return;
                    }
                }
            }
        }

        public void OnAfterNativeCreateDistrict(byte district)
        {
            if (district == 0 || district >= BufferSize) return;

            lock (_lock)
            {
                if (_isVirtualSlot[district])
                {
                    VacateVirtualSlotLocked(null, district, clearBuffer: false);
                }
            }
        }

        public void GetPolicyTelemetry(PolicySet zonePolicies, out int matchingSlots, out bool anyEffectActive, out long totalHits)
        {
            matchingSlots = 0;
            anyEffectActive = false;
            totalHits = TotalSimulationHits;

            if (!zonePolicies.HasDistrictPolicies || !Singleton<DistrictManager>.exists) return;
            DistrictManager dm = Singleton<DistrictManager>.instance;
            if (dm == null || dm.m_districts == null || dm.m_districts.m_buffer == null) return;

            District[] buffer = dm.m_districts.m_buffer;
            lock (_lock)
            {
                int maxIdx = Math.Min(BufferSize, buffer.Length);
                for (int i = MinVirtualSlot; i < maxIdx; i++)
                {
                    if (!_isVirtualSlot[i]) continue;
                    SlotSignature sig = _slotSignatures[i];
                    if ((sig.Services & zonePolicies.Services) != 0u
                        || (sig.Taxation & zonePolicies.Taxation) != 0u
                        || (sig.CityPlanning & zonePolicies.CityPlanning) != 0u
                        || (sig.Specialization & zonePolicies.Specialization) != 0u)
                    {
                        matchingSlots++;
                        District d = buffer[i];
                        if (((uint)d.m_servicePoliciesEffect & zonePolicies.Services) != 0u
                            || ((uint)d.m_taxationPoliciesEffect & zonePolicies.Taxation) != 0u
                            || ((uint)d.m_cityPlanningPoliciesEffect & zonePolicies.CityPlanning) != 0u
                            || ((uint)d.m_specializationPoliciesEffect & zonePolicies.Specialization) != 0u)
                        {
                            anyEffectActive = true;
                        }
                    }
                }
            }
        }

        public void SuspendForSerialization(DistrictManager dm)
        {
            lock (_lock)
            {
                _suspendedForSerialization = true;
                _suspendedSlots.Clear();

                if (dm != null && dm.m_districts != null && dm.m_districts.m_buffer != null)
                {
                    District[] buffer = dm.m_districts.m_buffer;
                    int maxIdx = Math.Min(BufferSize, buffer.Length);
                    for (int i = MinVirtualSlot; i < maxIdx; i++)
                    {
                        if (_isVirtualSlot[i])
                        {
                            _suspendedSlots.Add((byte)i);
                            buffer[i] = default(District);
                        }
                    }
                }
            }
        }

        public void RestoreAfterSerialization(DistrictManager dm)
        {
            lock (_lock)
            {
                if (dm != null && dm.m_districts != null && dm.m_districts.m_buffer != null)
                {
                    District[] buffer = dm.m_districts.m_buffer;
                    for (int i = 0; i < _suspendedSlots.Count; i++)
                    {
                        byte slot = _suspendedSlots[i];
                        if (_isVirtualSlot[slot] && slot < buffer.Length)
                        {
                            SlotSignature sig = _slotSignatures[slot];
                            byte baseId = sig.BaseDistrictId < buffer.Length ? sig.BaseDistrictId : (byte)0;
                            InitializeVirtualDistrictStruct(ref buffer[slot], ref buffer[baseId], sig);
                        }
                    }
                }
                _suspendedSlots.Clear();
                _suspendedForSerialization = false;
            }
        }

        public bool IsVirtualSlot(byte slot)
        {
            return slot < BufferSize && _isVirtualSlot[slot];
        }

        public void ClearAll()
        {
            _spatialIndex = PolicySpatialIndex.Empty;
            if (Singleton<DistrictManager>.exists)
            {
                ClearVirtualSlotsInBuffer(Singleton<DistrictManager>.instance);
            }
            else
            {
                lock (_lock)
                {
                    ResetTrackingLocked();
                }
            }
        }

        private void ClearVirtualSlotsInBuffer(DistrictManager dm)
        {
            lock (_lock)
            {
                if (dm != null && dm.m_districts != null && dm.m_districts.m_buffer != null)
                {
                    District[] buffer = dm.m_districts.m_buffer;
                    int maxIdx = Math.Min(BufferSize, buffer.Length);
                    for (int i = MinVirtualSlot; i < maxIdx; i++)
                    {
                        if (_isVirtualSlot[i])
                        {
                            buffer[i] = default(District);
                        }
                    }
                }
                ResetTrackingLocked();
            }
        }

        private void ResetTrackingLocked()
        {
            Array.Clear(_isVirtualSlot, 0, _isVirtualSlot.Length);
            Array.Clear(_slotSignatures, 0, _slotSignatures.Length);
            _signatureToSlot.Clear();
            _suspendedSlots.Clear();
            _suspendedForSerialization = false;
            _activeVirtualSlotCount = 0;
        }

        private void VacateVirtualSlotLocked(District[] buffer, byte slot, bool clearBuffer)
        {
            if (slot >= BufferSize || !_isVirtualSlot[slot]) return;
            _signatureToSlot.Remove(_slotSignatures[slot]);
            _isVirtualSlot[slot] = false;
            _slotSignatures[slot] = default(SlotSignature);
            if (_activeVirtualSlotCount > 0) _activeVirtualSlotCount--;
            if (clearBuffer && buffer != null && slot < buffer.Length)
            {
                buffer[slot] = default(District);
            }
        }

        private static bool TryPeekNextArray8Slot(Array8<District> array, out byte nextSlot)
        {
            nextSlot = 0;
            if (array == null || UnusedCountField == null || UnusedItemsField == null) return false;
            try
            {
                uint unusedCount = (uint)UnusedCountField.GetValue(array);
                if (unusedCount > 0u)
                {
                    byte[] unusedItems = UnusedItemsField.GetValue(array) as byte[];
                    if (unusedItems != null && unusedCount <= unusedItems.Length)
                    {
                        nextSlot = unusedItems[unusedCount - 1u];
                        return true;
                    }
                }
                else
                {
                    uint size = array.m_size;
                    if (size < BufferSize)
                    {
                        nextSlot = (byte)size;
                        return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        private static void InitializeVirtualDistrictStruct(ref District slot, ref District baseNative, SlotSignature sig)
        {
            slot = default(District);
            // CRITICAL: Keep District.Flags.None so DistrictTool.CheckDistricts never treats virtual slots
            // as empty native districts or calls Array8.ReleaseItem on them. Simulation is driven safely
            // by DistrictManager.SimulationStepImpl postfix calling StepVirtualSlots.
            slot.m_flags = District.Flags.None;
            slot.m_totalAlpha = 0u;
            slot.m_nameLocation = Vector3.zero;
            slot.m_nameSize = Vector2.zero;
            slot.m_specializationPolicies = (DistrictPolicies.Specialization)sig.Specialization;
            slot.m_Style = baseNative.m_Style;
            slot.m_servicePolicies = (DistrictPolicies.Services)sig.Services;
            slot.m_taxationPolicies = (DistrictPolicies.Taxation)sig.Taxation;
            slot.m_cityPlanningPolicies = (DistrictPolicies.CityPlanning)sig.CityPlanning;
        }
    }
}
