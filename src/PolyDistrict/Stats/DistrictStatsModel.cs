using System;
using System.Globalization;

namespace PolyDistrict.Stats
{
    /// <summary>
    /// Immutable snapshot of aggregated statistics for a single custom district.
    /// Pure C# (no Unity/ColossalFramework dependencies) so all aggregation math and
    /// formatting helpers can be verified directly in PolyDistrict.Tests.
    /// </summary>
    public sealed class DistrictStatsSnapshot
    {
        public static readonly DistrictStatsSnapshot Empty = new DistrictStatsSnapshot(
            0, 0,
            0, 0, 0, 0,
            0, false,
            0, 0, 0, 0, 0,
            0, 0, 0, 0);

        public readonly int Population;
        public readonly int TotalBuildings;

        public readonly int ResidentialBuildings;
        public readonly int CommercialBuildings;
        public readonly int IndustrialBuildings;
        public readonly int OfficeBuildings;

        public readonly int AverageLandValue;
        public readonly bool LandValueFromBuildings;

        public readonly int ChildCount;
        public readonly int TeenCount;
        public readonly int YoungCount;
        public readonly int AdultCount;
        public readonly int SeniorCount;

        public readonly int UneducatedCount;
        public readonly int EducatedCount;
        public readonly int WellEducatedCount;
        public readonly int HighlyEducatedCount;

        public DistrictStatsSnapshot(
            int population,
            int totalBuildings,
            int residentialBuildings,
            int commercialBuildings,
            int industrialBuildings,
            int officeBuildings,
            int averageLandValue,
            bool landValueFromBuildings,
            int childCount,
            int teenCount,
            int youngCount,
            int adultCount,
            int seniorCount,
            int uneducatedCount,
            int educatedCount,
            int wellEducatedCount,
            int highlyEducatedCount)
        {
            Population = Math.Max(0, population);
            TotalBuildings = Math.Max(0, totalBuildings);

            ResidentialBuildings = Math.Max(0, residentialBuildings);
            CommercialBuildings = Math.Max(0, commercialBuildings);
            IndustrialBuildings = Math.Max(0, industrialBuildings);
            OfficeBuildings = Math.Max(0, officeBuildings);

            AverageLandValue = Math.Max(0, averageLandValue);
            LandValueFromBuildings = landValueFromBuildings;

            ChildCount = Math.Max(0, childCount);
            TeenCount = Math.Max(0, teenCount);
            YoungCount = Math.Max(0, youngCount);
            AdultCount = Math.Max(0, adultCount);
            SeniorCount = Math.Max(0, seniorCount);

            UneducatedCount = Math.Max(0, uneducatedCount);
            EducatedCount = Math.Max(0, educatedCount);
            WellEducatedCount = Math.Max(0, wellEducatedCount);
            HighlyEducatedCount = Math.Max(0, highlyEducatedCount);
        }

        public int ZonedBuildingTotal =>
            ResidentialBuildings + CommercialBuildings + IndustrialBuildings + OfficeBuildings;

        public int AgeTotal =>
            ChildCount + TeenCount + YoungCount + AdultCount + SeniorCount;

        public int EducationTotal =>
            UneducatedCount + EducatedCount + WellEducatedCount + HighlyEducatedCount;

        public int[] GetBuildingTypeCounts()
        {
            return new[]
            {
                ResidentialBuildings,
                CommercialBuildings,
                IndustrialBuildings,
                OfficeBuildings
            };
        }

        public int[] GetAgeCounts()
        {
            return new[]
            {
                ChildCount,
                TeenCount,
                YoungCount,
                AdultCount,
                SeniorCount
            };
        }

        public int[] GetEducationCounts()
        {
            return new[]
            {
                UneducatedCount,
                EducatedCount,
                WellEducatedCount,
                HighlyEducatedCount
            };
        }
    }

    /// <summary>
    /// Pure math and formatting helpers for district statistics, pie chart slices, and demographic bars.
    /// </summary>
    public static class DistrictStatsCalculator
    {
        public static float[] ComputePercentages(int[] counts)
        {
            if (counts == null || counts.Length == 0)
            {
                return new float[0];
            }

            float[] result = new float[counts.Length];
            long total = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0) total += counts[i];
            }

            if (total <= 0)
            {
                return result;
            }

            double invTotal = 100.0 / total;
            for (int i = 0; i < counts.Length; i++)
            {
                result[i] = counts[i] > 0 ? (float)(counts[i] * invTotal) : 0f;
            }

            return result;
        }

        /// <summary>
        /// Computes cumulative normalized slice end angles in [0, 1] for pie chart rendering.
        /// Guarantees the final non-zero slice terminates at exactly 1.0f with no floating-point gap.
        /// </summary>
        public static float[] ComputeNormalizedSlices(int[] counts)
        {
            if (counts == null || counts.Length == 0)
            {
                return new float[0];
            }

            float[] ends = new float[counts.Length];
            long total = 0;
            int lastNonZero = -1;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0)
                {
                    total += counts[i];
                    lastNonZero = i;
                }
            }

            if (total <= 0)
            {
                return ends;
            }

            long running = 0;
            for (int i = 0; i < counts.Length; i++)
            {
                if (counts[i] > 0)
                {
                    running += counts[i];
                }
                ends[i] = i >= lastNonZero ? 1f : (float)(running / (double)total);
            }

            return ends;
        }

        public static int ComputeRoundedLandValue(long landValueSum, int sampleCount)
        {
            if (sampleCount <= 0 || landValueSum <= 0)
            {
                return 0;
            }

            return (int)((landValueSum + (sampleCount / 2)) / sampleCount);
        }

        public static string FormatPopulation(int count)
        {
            int safe = count < 0 ? 0 : count;
            return safe.ToString("#,##0", CultureInfo.InvariantCulture);
        }

        public static string FormatLandValue(int value, string currencySymbol)
        {
            int safe = value < 0 ? 0 : value;
            string sym = string.IsNullOrEmpty(currencySymbol) ? "\u20A1" : currencySymbol;
            return sym + safe.ToString("#,##0", CultureInfo.InvariantCulture) + "/m\u00B2";
        }

        public static string FormatPercent(float percent)
        {
            if (float.IsNaN(percent) || float.IsInfinity(percent) || percent <= 0f)
            {
                return "0%";
            }

            if (percent < 0.1f)
            {
                return "<0.1%";
            }

            if (percent >= 99.95f)
            {
                return "100%";
            }

            return percent.ToString("0.0", CultureInfo.InvariantCulture) + "%";
        }
    }
}
