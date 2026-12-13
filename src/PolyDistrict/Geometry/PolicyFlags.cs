using System;

namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Policy categories matching the Cities: Skylines district/area policies panel.
    /// </summary>
    public enum PolicyCategory
    {
        Services = 0,
        Taxation = 1,
        CityPlanning = 2,
        AreaPark = 3
    }

    /// <summary>
    /// The four Cities: Skylines zone categories that support independent district specializations.
    /// A single district may hold at most one active specialization per category (up to 4 total).
    /// </summary>
    public enum SpecializationCategory
    {
        Industrial = 0,
        Commercial = 1,
        Office = 2,
        Residential = 3
    }

    /// <summary>
    /// Engine-independent bitmask constants matching Cities: Skylines DistrictPolicies.Specialization
    /// and Leisure-specific policy flags in Assembly-CSharp.
    /// </summary>
    public static class SpecializationMasks
    {
        public const uint None = 0u;

        // Industrial specializations (DistrictPolicies.Specialization, group mask 0x000F)
        public const uint Forest = 0x1u;
        public const uint Farming = 0x2u;
        public const uint Oil = 0x4u;
        public const uint Ore = 0x8u;
        public const uint IndustrialMask = Forest | Farming | Oil | Ore;

        // Commercial specializations (DistrictPolicies.Specialization, group mask 0x0470)
        public const uint Leisure = 0x10u;
        public const uint Tourist = 0x20u;
        public const uint Organic = 0x40u;
        public const uint CommercialWallToWall = 0x400u;
        public const uint CommercialMask = Leisure | Tourist | Organic | CommercialWallToWall;

        // Residential specializations (DistrictPolicies.Specialization, group mask 0x0280)
        public const uint Selfsufficient = 0x80u;
        public const uint ResidentialWallToWall = 0x200u;
        public const uint ResidentialMask = Selfsufficient | ResidentialWallToWall;

        // Office specializations (DistrictPolicies.Specialization, group mask 0x1900)
        public const uint Hightech = 0x100u;
        public const uint OfficeWallToWall = 0x800u;
        public const uint Financial = 0x1000u;
        public const uint OfficeMask = Hightech | OfficeWallToWall | Financial;

        public const uint AllKnown = IndustrialMask | CommercialMask | ResidentialMask | OfficeMask;

        // Leisure-specific vanilla district policies
        public const uint TaxationDontTaxLeisure = 0x400u;
        public const uint CityPlanningNoLoudNoises = 0x100u;

        public static uint GetCategoryMask(SpecializationCategory category)
        {
            switch (category)
            {
                case SpecializationCategory.Industrial: return IndustrialMask;
                case SpecializationCategory.Commercial: return CommercialMask;
                case SpecializationCategory.Office: return OfficeMask;
                case SpecializationCategory.Residential: return ResidentialMask;
                default: return 0u;
            }
        }

        public static bool TryGetCategoryForBit(uint bit, out SpecializationCategory category)
        {
            if (bit != 0u)
            {
                if ((bit & IndustrialMask) == bit)
                {
                    category = SpecializationCategory.Industrial;
                    return true;
                }
                if ((bit & CommercialMask) == bit)
                {
                    category = SpecializationCategory.Commercial;
                    return true;
                }
                if ((bit & OfficeMask) == bit)
                {
                    category = SpecializationCategory.Office;
                    return true;
                }
                if ((bit & ResidentialMask) == bit)
                {
                    category = SpecializationCategory.Residential;
                    return true;
                }
            }

            category = SpecializationCategory.Industrial;
            return false;
        }
    }

    /// <summary>
    /// Immutable bitmask container for Services, Taxation, CityPlanning, Area/Park policies,
    /// and district Specializations. Values correspond directly to Cities: Skylines DistrictPolicies.* flags.
    /// </summary>
    public struct PolicySet : IEquatable<PolicySet>
    {
        public static readonly PolicySet Empty = default(PolicySet);

        public readonly uint Services;
        public readonly uint Taxation;
        public readonly uint CityPlanning;
        public readonly uint Park;
        public readonly uint Specialization;

        public PolicySet(
            uint services,
            uint taxation,
            uint cityPlanning,
            uint park = 0u,
            uint specialization = 0u)
        {
            Services = services;
            Taxation = taxation;
            CityPlanning = cityPlanning;
            Park = park;
            Specialization = specialization & SpecializationMasks.AllKnown;
        }

        public bool HasDistrictPolicies => (Services | Taxation | CityPlanning | Specialization) != 0u;

        public bool HasRegularDistrictPolicies => (Services | Taxation | CityPlanning) != 0u;

        public bool HasSpecializations => Specialization != 0u;

        public bool HasParkPolicies => Park != 0u;

        public bool IsEmpty => (Services | Taxation | CityPlanning | Park | Specialization) == 0u;

        public int ActiveCount =>
            CountBits(Services) + CountBits(Taxation) + CountBits(CityPlanning) + CountBits(Park);

        public int SpecializationCount => CountBits(Specialization);

        public int TotalActiveCount => ActiveCount + SpecializationCount;

        public uint GetMask(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Services: return Services;
                case PolicyCategory.Taxation: return Taxation;
                case PolicyCategory.CityPlanning: return CityPlanning;
                case PolicyCategory.AreaPark: return Park;
                default: return 0u;
            }
        }

        public int GetCategoryActiveCount(PolicyCategory category)
        {
            return CountBits(GetMask(category));
        }

        public bool HasBit(PolicyCategory category, uint bit)
        {
            return (GetMask(category) & bit) == bit && bit != 0u;
        }

        public uint GetSpecialization(SpecializationCategory category)
        {
            return Specialization & SpecializationMasks.GetCategoryMask(category);
        }

        public bool HasSpecializationBit(uint bit)
        {
            return bit != 0u && (Specialization & bit) == bit;
        }

        public PolicySet WithMask(PolicyCategory category, uint mask)
        {
            switch (category)
            {
                case PolicyCategory.Services: return new PolicySet(mask, Taxation, CityPlanning, Park, Specialization);
                case PolicyCategory.Taxation: return new PolicySet(Services, mask, CityPlanning, Park, Specialization);
                case PolicyCategory.CityPlanning: return new PolicySet(Services, Taxation, mask, Park, Specialization);
                case PolicyCategory.AreaPark: return new PolicySet(Services, Taxation, CityPlanning, mask, Specialization);
                default: return this;
            }
        }

        public PolicySet WithSpecialization(uint specialization)
        {
            return new PolicySet(Services, Taxation, CityPlanning, Park, specialization);
        }

        public PolicySet ClearPoliciesPreserveSpecializations()
        {
            return new PolicySet(0u, 0u, 0u, 0u, Specialization);
        }

        public bool Equals(PolicySet other)
        {
            return Services == other.Services
                && Taxation == other.Taxation
                && CityPlanning == other.CityPlanning
                && Park == other.Park
                && Specialization == other.Specialization;
        }

        public override bool Equals(object obj)
        {
            return obj is PolicySet other && Equals(other);
        }

        public override int GetHashCode()
        {
            unchecked
            {
                int hash = (int)Services;
                hash = (hash * 397) ^ (int)Taxation;
                hash = (hash * 397) ^ (int)CityPlanning;
                hash = (hash * 397) ^ (int)Park;
                hash = (hash * 397) ^ (int)Specialization;
                return hash;
            }
        }

        public static bool operator ==(PolicySet left, PolicySet right) => left.Equals(right);

        public static bool operator !=(PolicySet left, PolicySet right) => !left.Equals(right);

        private static int CountBits(uint v)
        {
            int c = 0;
            while (v != 0u)
            {
                v &= v - 1u;
                c++;
            }
            return c;
        }
    }
}
