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
    /// Immutable bitmask container for Services, Taxation, CityPlanning, and Area/Park policies.
    /// Values correspond directly to Cities: Skylines DistrictPolicies.* flags.
    /// </summary>
    public struct PolicySet : IEquatable<PolicySet>
    {
        public static readonly PolicySet Empty = default(PolicySet);

        public readonly uint Services;
        public readonly uint Taxation;
        public readonly uint CityPlanning;
        public readonly uint Park;

        public PolicySet(uint services, uint taxation, uint cityPlanning, uint park = 0u)
        {
            Services = services;
            Taxation = taxation;
            CityPlanning = cityPlanning;
            Park = park;
        }

        public bool HasDistrictPolicies => (Services | Taxation | CityPlanning) != 0u;

        public bool HasParkPolicies => Park != 0u;

        public bool IsEmpty => (Services | Taxation | CityPlanning | Park) == 0u;

        public int ActiveCount =>
            CountBits(Services) + CountBits(Taxation) + CountBits(CityPlanning) + CountBits(Park);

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

        public PolicySet WithMask(PolicyCategory category, uint mask)
        {
            switch (category)
            {
                case PolicyCategory.Services: return new PolicySet(mask, Taxation, CityPlanning, Park);
                case PolicyCategory.Taxation: return new PolicySet(Services, mask, CityPlanning, Park);
                case PolicyCategory.CityPlanning: return new PolicySet(Services, Taxation, mask, Park);
                case PolicyCategory.AreaPark: return new PolicySet(Services, Taxation, CityPlanning, mask);
                default: return this;
            }
        }

        public bool Equals(PolicySet other)
        {
            return Services == other.Services
                && Taxation == other.Taxation
                && CityPlanning == other.CityPlanning
                && Park == other.Park;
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
