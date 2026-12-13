using System.Collections.Generic;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Handles mutually exclusive vanilla policy pairs and merges overlapping custom zone policies
    /// using additive union where newer/topmost zones override conflicting bits.
    /// </summary>
    public static class PolicyMerger
    {
        // DistrictPolicies.Services exclusive bits
        private const uint SrvEducationBoost = 0x80u;
        private const uint SrvSchoolsOut = 0x400u;
        private const uint SrvNoElectricity = 0x2000u;
        private const uint SrvOnlyElectricity = 0x4000u;
        private const uint SrvFreeTransport = 0x200u;
        private const uint SrvHighTicketPrices = 0x20000u;

        // DistrictPolicies.Taxation exclusive bits
        private const uint TaxRaiseResLow = 0x1u;
        private const uint TaxRaiseResHigh = 0x2u;
        private const uint TaxRaiseComLow = 0x4u;
        private const uint TaxRaiseComHigh = 0x8u;
        private const uint TaxRaiseOffice = 0x10u;
        private const uint TaxLowerResLow = 0x20u;
        private const uint TaxLowerResHigh = 0x40u;
        private const uint TaxLowerComLow = 0x80u;
        private const uint TaxLowerComHigh = 0x100u;
        private const uint TaxLowerOffice = 0x200u;

        // DistrictPolicies.CityPlanning exclusive bits
        private const uint CpEncourageBiking = 0x40u;
        private const uint CpBikeBan = 0x80u;

        // DistrictPolicies.Park exclusive bits
        private const uint ParkFireworksBan = 0x8u;
        private const uint ParkFireworksBoost = 0x10u;

        public static uint GetConflictingBits(PolicyCategory category, uint bit)
        {
            switch (category)
            {
                case PolicyCategory.Services:
                    if (bit == SrvEducationBoost) return SrvSchoolsOut;
                    if (bit == SrvSchoolsOut) return SrvEducationBoost;
                    if (bit == SrvNoElectricity) return SrvOnlyElectricity;
                    if (bit == SrvOnlyElectricity) return SrvNoElectricity;
                    if (bit == SrvFreeTransport) return SrvHighTicketPrices;
                    if (bit == SrvHighTicketPrices) return SrvFreeTransport;
                    return 0u;

                case PolicyCategory.Taxation:
                    if (bit == TaxRaiseResLow) return TaxLowerResLow;
                    if (bit == TaxLowerResLow) return TaxRaiseResLow;
                    if (bit == TaxRaiseResHigh) return TaxLowerResHigh;
                    if (bit == TaxLowerResHigh) return TaxRaiseResHigh;
                    if (bit == TaxRaiseComLow) return TaxLowerComLow;
                    if (bit == TaxLowerComLow) return TaxRaiseComLow;
                    if (bit == TaxRaiseComHigh) return TaxLowerComHigh;
                    if (bit == TaxLowerComHigh) return TaxRaiseComHigh;
                    if (bit == TaxRaiseOffice) return TaxLowerOffice;
                    if (bit == TaxLowerOffice) return TaxRaiseOffice;
                    return 0u;

                case PolicyCategory.CityPlanning:
                    if (bit == CpEncourageBiking) return CpBikeBan;
                    if (bit == CpBikeBan) return CpEncourageBiking;
                    return 0u;

                case PolicyCategory.AreaPark:
                    if (bit == ParkFireworksBan) return ParkFireworksBoost;
                    if (bit == ParkFireworksBoost) return ParkFireworksBan;
                    return 0u;

                default:
                    return 0u;
            }
        }

        public static PolicySet TogglePolicy(PolicySet current, PolicyCategory category, uint bit)
        {
            if (bit == 0u) return current;
            uint mask = current.GetMask(category);
            if ((mask & bit) == bit)
            {
                mask &= ~bit;
            }
            else
            {
                mask &= ~GetConflictingBits(category, bit);
                mask |= bit;
            }
            return current.WithMask(category, mask);
        }

        /// <summary>
        /// Sets the specialization for one zone category (clearing any previous specialization in that
        /// same category while leaving the other 3 zone categories untouched). Pass 0 for Generic.
        /// </summary>
        public static PolicySet SetSpecialization(PolicySet current, SpecializationCategory category, uint specializationBit)
        {
            uint categoryMask = SpecializationMasks.GetCategoryMask(category);
            uint updated = (current.Specialization & ~categoryMask) | (specializationBit & categoryMask);
            return current.WithSpecialization(updated);
        }

        /// <summary>
        /// Toggles a specialization option in a multi-select list:
        /// - Clicking Generic (bit == 0) clears that category back to Generic.
        /// - Clicking an already-active specialization toggles it off back to Generic.
        /// - Clicking an inactive specialization activates it and replaces any other specialization in that same category.
        /// Up to 4 specializations (one per zone category) can remain selected simultaneously.
        /// </summary>
        public static PolicySet ToggleSpecialization(PolicySet current, SpecializationCategory category, uint specializationBit)
        {
            uint categoryMask = SpecializationMasks.GetCategoryMask(category);
            uint validBit = specializationBit & categoryMask;
            if (validBit == 0u)
            {
                return current.WithSpecialization(current.Specialization & ~categoryMask);
            }

            if ((current.Specialization & validBit) == validBit)
            {
                return current.WithSpecialization(current.Specialization & ~categoryMask);
            }

            uint updated = (current.Specialization & ~categoryMask) | validBit;
            return current.WithSpecialization(updated);
        }

        /// <summary>
        /// Applies overlay specialization bits onto a base specialization mask using vanilla
        /// per-category mutual exclusion (Industrial, Commercial, Office, Residential).
        /// </summary>
        public static uint ApplySpecializationMask(uint baseMask, uint overlayMask)
        {
            overlayMask &= SpecializationMasks.AllKnown;
            if (overlayMask == 0u) return baseMask;

            baseMask = ApplySpecializationCategory(baseMask, overlayMask, SpecializationMasks.IndustrialMask);
            baseMask = ApplySpecializationCategory(baseMask, overlayMask, SpecializationMasks.CommercialMask);
            baseMask = ApplySpecializationCategory(baseMask, overlayMask, SpecializationMasks.ResidentialMask);
            baseMask = ApplySpecializationCategory(baseMask, overlayMask, SpecializationMasks.OfficeMask);
            return baseMask;
        }

        private static uint ApplySpecializationCategory(uint baseMask, uint overlayMask, uint categoryMask)
        {
            uint overlayCat = overlayMask & categoryMask;
            if (overlayCat == 0u) return baseMask;
            return (baseMask & ~categoryMask) | overlayCat;
        }

        public static uint ApplyServicesMask(uint baseMask, uint overlayMask)
        {
            if (overlayMask == 0u) return baseMask;
            baseMask = ClearPairConflict(baseMask, overlayMask, SrvEducationBoost, SrvSchoolsOut);
            baseMask = ClearPairConflict(baseMask, overlayMask, SrvNoElectricity, SrvOnlyElectricity);
            baseMask = ClearPairConflict(baseMask, overlayMask, SrvFreeTransport, SrvHighTicketPrices);
            return baseMask | overlayMask;
        }

        public static uint ApplyTaxationMask(uint baseMask, uint overlayMask)
        {
            if (overlayMask == 0u) return baseMask;
            baseMask = ClearPairConflict(baseMask, overlayMask, TaxRaiseResLow, TaxLowerResLow);
            baseMask = ClearPairConflict(baseMask, overlayMask, TaxRaiseResHigh, TaxLowerResHigh);
            baseMask = ClearPairConflict(baseMask, overlayMask, TaxRaiseComLow, TaxLowerComLow);
            baseMask = ClearPairConflict(baseMask, overlayMask, TaxRaiseComHigh, TaxLowerComHigh);
            baseMask = ClearPairConflict(baseMask, overlayMask, TaxRaiseOffice, TaxLowerOffice);
            return baseMask | overlayMask;
        }

        public static uint ApplyCityPlanningMask(uint baseMask, uint overlayMask)
        {
            if (overlayMask == 0u) return baseMask;
            baseMask = ClearPairConflict(baseMask, overlayMask, CpEncourageBiking, CpBikeBan);
            return baseMask | overlayMask;
        }

        public static uint ApplyParkMask(uint baseMask, uint overlayMask)
        {
            if (overlayMask == 0u) return baseMask;
            baseMask = ClearPairConflict(baseMask, overlayMask, ParkFireworksBan, ParkFireworksBoost);
            return baseMask | overlayMask;
        }

        public static PolicySet ApplyLayer(PolicySet baseSet, PolicySet overlay)
        {
            if (overlay.IsEmpty) return baseSet;
            return new PolicySet(
                ApplyServicesMask(baseSet.Services, overlay.Services),
                ApplyTaxationMask(baseSet.Taxation, overlay.Taxation),
                ApplyCityPlanningMask(baseSet.CityPlanning, overlay.CityPlanning),
                ApplyParkMask(baseSet.Park, overlay.Park),
                ApplySpecializationMask(baseSet.Specialization, overlay.Specialization));
        }

        public static PolicySet MergeOverlapping(PolicySet baseNative, IList<PolicySet> orderedCustomZones)
        {
            PolicySet result = baseNative;
            if (orderedCustomZones == null) return result;

            for (int i = 0; i < orderedCustomZones.Count; i++)
            {
                result = ApplyLayer(result, orderedCustomZones[i]);
            }
            return result;
        }

        public static PolicySet MergeDistrictOnly(
            uint baseServices,
            uint baseTaxation,
            uint baseCityPlanning,
            CustomZoneData[] zones,
            int[] zoneIndices,
            int count)
        {
            return MergeDistrictOnly(baseServices, baseTaxation, baseCityPlanning, 0u, zones, zoneIndices, count);
        }

        public static PolicySet MergeDistrictOnly(
            uint baseServices,
            uint baseTaxation,
            uint baseCityPlanning,
            uint baseSpecialization,
            CustomZoneData[] zones,
            int[] zoneIndices,
            int count)
        {
            uint srv = baseServices;
            uint tax = baseTaxation;
            uint cp = baseCityPlanning;
            uint spec = baseSpecialization;

            if (zones != null && zoneIndices != null)
            {
                for (int i = 0; i < count; i++)
                {
                    PolicySet p = zones[zoneIndices[i]].Policies;
                    srv = ApplyServicesMask(srv, p.Services);
                    tax = ApplyTaxationMask(tax, p.Taxation);
                    cp = ApplyCityPlanningMask(cp, p.CityPlanning);
                    spec = ApplySpecializationMask(spec, p.Specialization);
                }
            }

            return new PolicySet(srv, tax, cp, 0u, spec);
        }

        private static uint ClearPairConflict(uint baseMask, uint overlayMask, uint bitA, uint bitB)
        {
            bool hasA = (overlayMask & bitA) != 0u;
            bool hasB = (overlayMask & bitB) != 0u;
            if (hasA && !hasB) baseMask &= ~bitB;
            else if (hasB && !hasA) baseMask &= ~bitA;
            return baseMask;
        }
    }
}
