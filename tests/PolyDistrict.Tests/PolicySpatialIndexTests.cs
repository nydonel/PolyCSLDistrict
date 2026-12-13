using System.Collections.Generic;
using PolyDistrict.Geometry;
using Xunit;

namespace PolyDistrict.Tests
{
    public class PolicySpatialIndexTests
    {
        private static Polygon2D MakeSquare(float minX, float minZ, float maxX, float maxZ)
        {
            return new Polygon2D(new[]
            {
                new Vec2(minX, minZ),
                new Vec2(maxX, minZ),
                new Vec2(maxX, maxZ),
                new Vec2(minX, maxZ)
            });
        }

        [Fact]
        public void EmptyOrParkOnlyZones_SetHasAnyDistrictPoliciesFalse()
        {
            var parkOnlyZone = new CustomZoneData(
                1,
                "Nature Reserve",
                MakeSquare(0f, 0f, 100f, 100f),
                50, 180, 70, 96,
                policies: new PolicySet(0u, 0u, 0u, 0x1u));

            var index = new PolicySpatialIndex(new[] { parkOnlyZone });
            Assert.False(index.HasAnyDistrictPolicies);
            Assert.False(index.TryMergeDistrictPoliciesAt(50f, 50f, 0u, 0u, 0u, out _, out _, out _));
        }

        [Fact]
        public void OverlappingZonesAcrossBuckets_MergeOldestToNewest()
        {
            // Spans multiple 64m cells: [-100, +100]
            var zoneOld = new CustomZoneData(
                1,
                "Old Zone",
                MakeSquare(-100f, -100f, 100f, 100f),
                200, 120, 40, 96,
                policies: new PolicySet(
                    services: 0x80u | 0x1u, // EducationBoost + PowerSaving
                    taxation: 0x1u,         // TaxRaiseResLow
                    cityPlanning: 0x10u,    // HighriseBan
                    park: 0u));

            var zoneNew = new CustomZoneData(
                2,
                "New Zone",
                MakeSquare(0f, 0f, 180f, 180f),
                60, 160, 220, 96,
                policies: new PolicySet(
                    services: 0x400u,       // SchoolsOut (conflicts with Old Zone's EducationBoost)
                    taxation: 0x20u,        // TaxLowerResLow (conflicts with Old Zone's TaxRaiseResLow)
                    cityPlanning: 0x20u,    // HeavyTrafficBan (combines additively with HighriseBan)
                    park: 0u));

            var index = new PolicySpatialIndex(new[] { zoneOld, zoneNew });
            Assert.True(index.HasAnyDistrictPolicies);

            // Point (50, 50) is inside BOTH zones
            var matchedIds = new List<int>();
            Assert.True(index.TryFindZonesAt(50f, 50f, matchedIds));
            Assert.Equal(new[] { 1, 2 }, matchedIds);

            Assert.True(index.TryMergeDistrictPoliciesAt(
                50f, 50f,
                baseServices: 0x2u, // WaterSaving from native district
                baseTaxation: 0u,
                baseCityPlanning: 0u,
                out uint srv,
                out uint tax,
                out uint cp));

            // WaterSaving(0x2) | PowerSaving(0x1) | SchoolsOut(0x400), EducationBoost(0x80) cleared
            Assert.Equal(0x1u | 0x2u | 0x400u, srv);
            // TaxLowerResLow(0x20), TaxRaiseResLow(0x1) cleared
            Assert.Equal(0x20u, tax);
            // HighriseBan(0x10) | HeavyTrafficBan(0x20)
            Assert.Equal(0x10u | 0x20u, cp);

            // Point (-50, -50) is only inside zoneOld
            Assert.True(index.TryMergeDistrictPoliciesAt(-50f, -50f, 0u, 0u, 0u, out srv, out tax, out cp));
            Assert.Equal(0x81u, srv);
            Assert.Equal(0x1u, tax);
            Assert.Equal(0x10u, cp);

            // Point (500, 500) hits nothing
            Assert.False(index.TryMergeDistrictPoliciesAt(500f, 500f, 0u, 0u, 0u, out _, out _, out _));
        }

        [Fact]
        public void SpecializationOnlyZones_AreIndexedAndMergedPerCategory()
        {
            var zoneOld = new CustomZoneData(
                1,
                "Old Specialized",
                MakeSquare(0f, 0f, 120f, 120f),
                200, 140, 40, 96,
                policies: new PolicySet(
                    0u, 0u, 0u, 0u,
                    specialization: SpecializationMasks.Farming | SpecializationMasks.Organic));

            var zoneNew = new CustomZoneData(
                2,
                "New Specialized",
                MakeSquare(40f, 40f, 160f, 160f),
                60, 160, 220, 96,
                policies: new PolicySet(
                    0u,
                    taxation: SpecializationMasks.TaxationDontTaxLeisure,
                    cityPlanning: SpecializationMasks.CityPlanningNoLoudNoises,
                    park: 0u,
                    specialization: SpecializationMasks.Leisure | SpecializationMasks.OfficeWallToWall));

            var index = new PolicySpatialIndex(new[] { zoneOld, zoneNew });
            Assert.True(index.HasAnyDistrictPolicies);

            // Overlap point (80, 80): Farming kept, Leisure overrides Organic, OfficeWallToWall added, base Residential kept
            Assert.True(index.TryMergeDistrictPoliciesAt(
                80f, 80f,
                baseServices: 0u,
                baseTaxation: 0u,
                baseCityPlanning: 0u,
                baseSpecialization: SpecializationMasks.Selfsufficient,
                out uint srv,
                out uint tax,
                out uint cp,
                out uint spec));

            Assert.Equal(0u, srv);
            Assert.Equal(SpecializationMasks.TaxationDontTaxLeisure, tax);
            Assert.Equal(SpecializationMasks.CityPlanningNoLoudNoises, cp);
            Assert.Equal(
                SpecializationMasks.Farming
                | SpecializationMasks.Leisure
                | SpecializationMasks.OfficeWallToWall
                | SpecializationMasks.Selfsufficient,
                spec);
        }
    }
}
