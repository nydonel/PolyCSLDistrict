using PolyDistrict.Stats;
using Xunit;

namespace PolyDistrict.Tests
{
    public class DistrictStatsModelTests
    {
        [Fact]
        public void Snapshot_ComputesTotalsAndClampsNegativeInputs()
        {
            var snapshot = new DistrictStatsSnapshot(
                population: 1250,
                totalBuildings: 95,
                residentialBuildings: 40,
                commercialBuildings: 25,
                industrialBuildings: 15,
                officeBuildings: 10,
                averageLandValue: 74,
                landValueFromBuildings: true,
                childCount: 150,
                teenCount: 180,
                youngCount: 270,
                adultCount: 450,
                seniorCount: 200,
                uneducatedCount: 100,
                educatedCount: 300,
                wellEducatedCount: 450,
                highlyEducatedCount: 400);

            Assert.Equal(1250, snapshot.Population);
            Assert.Equal(90, snapshot.ZonedBuildingTotal);
            Assert.Equal(1250, snapshot.AgeTotal);
            Assert.Equal(1250, snapshot.EducationTotal);
            Assert.Equal(new[] { 40, 25, 15, 10 }, snapshot.GetBuildingTypeCounts());
            Assert.Equal(new[] { 150, 180, 270, 450, 200 }, snapshot.GetAgeCounts());
            Assert.Equal(new[] { 100, 300, 450, 400 }, snapshot.GetEducationCounts());

            var clamped = new DistrictStatsSnapshot(
                -5, -1, -2, -3, -4, -5, -10, false,
                -1, -2, -3, -4, -5,
                -1, -2, -3, -4);
            Assert.Equal(0, clamped.Population);
            Assert.Equal(0, clamped.ZonedBuildingTotal);
            Assert.Equal(0, clamped.AverageLandValue);
            Assert.Equal(0, clamped.AgeTotal);
            Assert.Equal(0, clamped.EducationTotal);
        }

        [Fact]
        public void ComputePercentages_HandlesMixedSingleAndZeroCounts()
        {
            float[] mixed = DistrictStatsCalculator.ComputePercentages(new[] { 50, 25, 15, 10 });
            Assert.Equal(4, mixed.Length);
            Assert.Equal(50f, mixed[0], 3);
            Assert.Equal(25f, mixed[1], 3);
            Assert.Equal(15f, mixed[2], 3);
            Assert.Equal(10f, mixed[3], 3);

            float[] single = DistrictStatsCalculator.ComputePercentages(new[] { 0, 0, 12, 0 });
            Assert.Equal(0f, single[0]);
            Assert.Equal(0f, single[1]);
            Assert.Equal(100f, single[2], 3);
            Assert.Equal(0f, single[3]);

            float[] empty = DistrictStatsCalculator.ComputePercentages(new[] { 0, 0, 0, 0 });
            Assert.All(empty, p => Assert.Equal(0f, p));
        }

        [Fact]
        public void ComputeNormalizedSlices_TerminatesLastNonZeroSliceAtExactlyOne()
        {
            // Three equal slices (1/3 each) would suffer float drift without explicit 1.0f termination
            float[] slices = DistrictStatsCalculator.ComputeNormalizedSlices(new[] { 1, 1, 1, 0 });
            Assert.Equal(4, slices.Length);
            Assert.InRange(slices[0], 0.333f, 0.334f);
            Assert.InRange(slices[1], 0.666f, 0.667f);
            Assert.Equal(1.0f, slices[2]);
            Assert.Equal(1.0f, slices[3]);

            float[] allZero = DistrictStatsCalculator.ComputeNormalizedSlices(new[] { 0, 0, 0, 0 });
            Assert.All(allZero, v => Assert.Equal(0f, v));
        }

        [Theory]
        [InlineData(0, 0, 0)]
        [InlineData(100, 0, 0)]
        [InlineData(150, 2, 75)]
        [InlineData(151, 2, 76)]
        [InlineData(200, 3, 67)]
        [InlineData(199, 3, 66)]
        public void ComputeRoundedLandValue_RoundsHalfUpAndHandlesZeroSamples(long sum, int count, int expected)
        {
            Assert.Equal(expected, DistrictStatsCalculator.ComputeRoundedLandValue(sum, count));
        }

        [Fact]
        public void FormattingHelpers_FormatPopulationLandValueAndPercentagesCleanly()
        {
            Assert.Equal("0", DistrictStatsCalculator.FormatPopulation(0));
            Assert.Equal("12,480", DistrictStatsCalculator.FormatPopulation(12480));
            Assert.Equal("\u20A168/m\u00B2", DistrictStatsCalculator.FormatLandValue(68, null));
            Assert.Equal("$1,250/m\u00B2", DistrictStatsCalculator.FormatLandValue(1250, "$"));

            Assert.Equal("0%", DistrictStatsCalculator.FormatPercent(0f));
            Assert.Equal("<0.1%", DistrictStatsCalculator.FormatPercent(0.04f));
            Assert.Equal("52.5%", DistrictStatsCalculator.FormatPercent(52.5f));
            Assert.Equal("100%", DistrictStatsCalculator.FormatPercent(99.98f));
        }
    }
}
