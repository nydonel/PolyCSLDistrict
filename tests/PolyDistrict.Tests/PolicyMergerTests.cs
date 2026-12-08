using System.Collections.Generic;
using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class PolicyMergerTests
    {
        [Fact]
        public void PolicySet_CountsAndBitLookups_WorkAcrossAllCategories()
        {
            var set = new PolicySet(
                services: 0x1u | 0x4u,       // 2 bits
                taxation: 0x1u,              // 1 bit
                cityPlanning: 0x10u | 0x20u, // 2 bits
                park: 0x8u);                 // 1 bit

            Assert.False(set.IsEmpty);
            Assert.True(set.HasDistrictPolicies);
            Assert.True(set.HasParkPolicies);
            Assert.Equal(6, set.ActiveCount);
            Assert.Equal(2, set.GetCategoryActiveCount(PolicyCategory.Services));
            Assert.Equal(1, set.GetCategoryActiveCount(PolicyCategory.Taxation));
            Assert.Equal(2, set.GetCategoryActiveCount(PolicyCategory.CityPlanning));
            Assert.Equal(1, set.GetCategoryActiveCount(PolicyCategory.AreaPark));
            Assert.True(set.HasBit(PolicyCategory.Services, 0x4u));
            Assert.False(set.HasBit(PolicyCategory.Services, 0x2u));
        }

        [Theory]
        [InlineData(PolicyCategory.Services, 0x80u, 0x400u)]     // EducationBoost <-> SchoolsOut
        [InlineData(PolicyCategory.Services, 0x2000u, 0x4000u)]  // NoElectricity <-> OnlyElectricity
        [InlineData(PolicyCategory.Services, 0x200u, 0x20000u)]  // FreeTransport <-> HighTicketPrices
        [InlineData(PolicyCategory.Taxation, 0x1u, 0x20u)]       // TaxRaiseResLow <-> TaxLowerResLow
        [InlineData(PolicyCategory.Taxation, 0x2u, 0x40u)]       // TaxRaiseResHigh <-> TaxLowerResHigh
        [InlineData(PolicyCategory.Taxation, 0x4u, 0x80u)]       // TaxRaiseComLow <-> TaxLowerComLow
        [InlineData(PolicyCategory.Taxation, 0x8u, 0x100u)]      // TaxRaiseComHigh <-> TaxLowerComHigh
        [InlineData(PolicyCategory.Taxation, 0x10u, 0x200u)]     // TaxRaiseOffice <-> TaxLowerOffice
        [InlineData(PolicyCategory.CityPlanning, 0x40u, 0x80u)]  // EncourageBiking <-> BikeBan
        [InlineData(PolicyCategory.AreaPark, 0x8u, 0x10u)]       // FireworksBan <-> FireworksBoost
        public void TogglePolicy_MutuallyExclusivePairs_ClearConflictingBit(PolicyCategory cat, uint bitA, uint bitB)
        {
            PolicySet s = PolicyMerger.TogglePolicy(PolicySet.Empty, cat, bitA);
            Assert.True(s.HasBit(cat, bitA));
            Assert.False(s.HasBit(cat, bitB));

            // Toggling B disables A cleanly
            s = PolicyMerger.TogglePolicy(s, cat, bitB);
            Assert.False(s.HasBit(cat, bitA));
            Assert.True(s.HasBit(cat, bitB));

            // Toggling B again turns it off
            s = PolicyMerger.TogglePolicy(s, cat, bitB);
            Assert.False(s.HasBit(cat, bitB));
            Assert.True(s.IsEmpty);
        }

        [Fact]
        public void MergeOverlapping_AdditiveUnionWithNewestWinningConflicts()
        {
            var baseNative = new PolicySet(
                services: 0x80u | 0x1u,    // EducationBoost + PowerSaving
                taxation: 0x1u,            // TaxRaiseResLow
                cityPlanning: 0x40u,       // EncourageBiking
                park: 0x8u);               // FireworksBan

            var olderZone = new PolicySet(
                services: 0x2u | 0x400u,   // WaterSaving + SchoolsOut (overrides EducationBoost!)
                taxation: 0x400u,          // DontTaxLeisure
                cityPlanning: 0x10u,       // HighriseBan
                park: 0x1u);               // AnimalEthics

            var newerZone = new PolicySet(
                services: 0x4u,            // SmokeDetectors
                taxation: 0x20u,           // TaxLowerResLow (overrides base TaxRaiseResLow!)
                cityPlanning: 0x80u,       // BikeBan (overrides base EncourageBiking!)
                park: 0x10u);              // FireworksBoost (overrides base FireworksBan!)

            PolicySet merged = PolicyMerger.MergeOverlapping(baseNative, new List<PolicySet> { olderZone, newerZone });

            // Services: PowerSaving(0x1) | WaterSaving(0x2) | SmokeDetectors(0x4) | SchoolsOut(0x400), EducationBoost(0x80) cleared
            Assert.Equal(0x1u | 0x2u | 0x4u | 0x400u, merged.Services);

            // Taxation: DontTaxLeisure(0x400) | TaxLowerResLow(0x20), TaxRaiseResLow(0x1) cleared
            Assert.Equal(0x20u | 0x400u, merged.Taxation);

            // CityPlanning: HighriseBan(0x10) | BikeBan(0x80), EncourageBiking(0x40) cleared
            Assert.Equal(0x10u | 0x80u, merged.CityPlanning);

            // Park: AnimalEthics(0x1) | FireworksBoost(0x10), FireworksBan(0x8) cleared
            Assert.Equal(0x1u | 0x10u, merged.Park);
        }
    }
}
