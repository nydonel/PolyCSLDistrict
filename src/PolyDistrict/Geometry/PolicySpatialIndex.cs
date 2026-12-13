using System;
using System.Collections.Generic;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Immutable copy-on-write 64m bucket spatial hash for zero-allocation district policy lookups
    /// across 81-tile map coordinates [-8640, +8640].
    /// </summary>
    public sealed class PolicySpatialIndex
    {
        public const float CellSize = 64f;
        public const float HalfMapExtent = 8640f;
        public const int GridDim = 270; // 270 * 64 = 17280 = [-8640, +8640]

        public static readonly PolicySpatialIndex Empty = new PolicySpatialIndex(new CustomZoneData[0]);

        private readonly CustomZoneData[] _zones;
        private readonly int[][] _buckets;
        public readonly bool HasAnyDistrictPolicies;

        public PolicySpatialIndex(CustomZoneData[] zones)
        {
            _zones = zones ?? new CustomZoneData[0];

            bool any = false;
            for (int i = 0; i < _zones.Length; i++)
            {
                CustomZoneData z = _zones[i];
                if (z != null && z.Visible && z.Policies.HasDistrictPolicies)
                {
                    any = true;
                    break;
                }
            }

            HasAnyDistrictPolicies = any;
            if (!any)
            {
                _buckets = null;
                return;
            }

            _buckets = new int[GridDim * GridDim][];
            var cellLists = new List<int>[GridDim * GridDim];

            // Iterate oldest -> newest so bucket lists naturally preserve ascending draw/age order.
            for (int zi = 0; zi < _zones.Length; zi++)
            {
                CustomZoneData z = _zones[zi];
                if (z == null || !z.Visible || !z.Policies.HasDistrictPolicies) continue;

                Polygon2D poly = z.Polygon;
                int minGx = WorldToCell(poly.MinX);
                int maxGx = WorldToCell(poly.MaxX);
                int minGz = WorldToCell(poly.MinZ);
                int maxGz = WorldToCell(poly.MaxZ);

                for (int gz = minGz; gz <= maxGz; gz++)
                {
                    int rowOffset = gz * GridDim;
                    for (int gx = minGx; gx <= maxGx; gx++)
                    {
                        int cellIdx = rowOffset + gx;
                        List<int> list = cellLists[cellIdx];
                        if (list == null)
                        {
                            list = new List<int>(2);
                            cellLists[cellIdx] = list;
                        }
                        list.Add(zi);
                    }
                }
            }

            for (int i = 0; i < cellLists.Length; i++)
            {
                if (cellLists[i] != null)
                {
                    _buckets[i] = cellLists[i].ToArray();
                }
            }
        }

        public bool TryMergeDistrictPoliciesAt(
            float x,
            float z,
            uint baseServices,
            uint baseTaxation,
            uint baseCityPlanning,
            out uint mergedServices,
            out uint mergedTaxation,
            out uint mergedCityPlanning)
        {
            return TryMergeDistrictPoliciesAt(
                x,
                z,
                baseServices,
                baseTaxation,
                baseCityPlanning,
                0u,
                out mergedServices,
                out mergedTaxation,
                out mergedCityPlanning,
                out _);
        }

        public bool TryMergeDistrictPoliciesAt(
            float x,
            float z,
            uint baseServices,
            uint baseTaxation,
            uint baseCityPlanning,
            uint baseSpecialization,
            out uint mergedServices,
            out uint mergedTaxation,
            out uint mergedCityPlanning,
            out uint mergedSpecialization)
        {
            mergedServices = baseServices;
            mergedTaxation = baseTaxation;
            mergedCityPlanning = baseCityPlanning;
            mergedSpecialization = baseSpecialization;

            if (!HasAnyDistrictPolicies || _buckets == null)
            {
                return false;
            }

            int gx = WorldToCell(x);
            int gz = WorldToCell(z);
            int[] bucket = _buckets[gz * GridDim + gx];
            if (bucket == null)
            {
                return false;
            }

            bool matched = false;
            for (int i = 0; i < bucket.Length; i++)
            {
                CustomZoneData zone = _zones[bucket[i]];
                if (!zone.Polygon.Contains(x, z)) continue;

                matched = true;
                PolicySet p = zone.Policies;
                mergedServices = PolicyMerger.ApplyServicesMask(mergedServices, p.Services);
                mergedTaxation = PolicyMerger.ApplyTaxationMask(mergedTaxation, p.Taxation);
                mergedCityPlanning = PolicyMerger.ApplyCityPlanningMask(mergedCityPlanning, p.CityPlanning);
                mergedSpecialization = PolicyMerger.ApplySpecializationMask(mergedSpecialization, p.Specialization);
            }

            return matched;
        }

        public bool TryFindZonesAt(float x, float z, List<int> outZoneIds)
        {
            if (outZoneIds != null) outZoneIds.Clear();
            if (!HasAnyDistrictPolicies || _buckets == null) return false;

            int gx = WorldToCell(x);
            int gz = WorldToCell(z);
            int[] bucket = _buckets[gz * GridDim + gx];
            if (bucket == null) return false;

            bool matched = false;
            for (int i = 0; i < bucket.Length; i++)
            {
                CustomZoneData zone = _zones[bucket[i]];
                if (!zone.Polygon.Contains(x, z)) continue;
                matched = true;
                if (outZoneIds != null) outZoneIds.Add(zone.Id);
            }

            return matched;
        }

        public static int WorldToCell(float coord)
        {
            int idx = (int)Math.Floor((coord + HalfMapExtent) / CellSize);
            if (idx < 0) return 0;
            if (idx >= GridDim) return GridDim - 1;
            return idx;
        }
    }
}
