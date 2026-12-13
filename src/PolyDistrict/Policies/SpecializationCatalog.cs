using System.Collections.Generic;
using System.Text;
using ColossalFramework;
using ColossalFramework.Globalization;
using PolyDistrict.Geometry;

namespace PolyDistrict.Policies
{
    public sealed class SpecializationDefinition
    {
        public readonly SpecializationCategory Category;
        public readonly DistrictPolicies.Policies PolicyEnum;
        public readonly uint BitMask;
        public readonly string EnumName;
        public readonly string FallbackDisplayName;
        public readonly string RequiredDlc;
        public readonly string MechanicSummary;

        public bool IsGeneric => BitMask == 0u;
        public string IconNormal => IsGeneric ? string.Empty : ("IconPolicy" + EnumName);
        public string IconDisabled => IsGeneric ? string.Empty : ("IconPolicy" + EnumName + "Disabled");
        public string IconFocused => IsGeneric ? string.Empty : ("IconPolicy" + EnumName + "Focused");

        public SpecializationDefinition(
            SpecializationCategory category,
            DistrictPolicies.Policies policyEnum,
            uint bitMask,
            string enumName,
            string fallbackDisplayName,
            string requiredDlc,
            string mechanicSummary)
        {
            Category = category;
            PolicyEnum = policyEnum;
            BitMask = bitMask;
            EnumName = enumName ?? string.Empty;
            FallbackDisplayName = fallbackDisplayName ?? string.Empty;
            RequiredDlc = requiredDlc ?? string.Empty;
            MechanicSummary = mechanicSummary ?? string.Empty;
        }
    }

    /// <summary>
    /// Complete catalog of Cities: Skylines district specializations across Industrial, Commercial,
    /// Office, and Residential zones, plus Leisure's linked district policies (NIMBY / Tax Relief for Leisure).
    /// </summary>
    public static class SpecializationCatalog
    {
        public static readonly SpecializationCategory[] AllCategories =
        {
            SpecializationCategory.Industrial,
            SpecializationCategory.Commercial,
            SpecializationCategory.Office,
            SpecializationCategory.Residential
        };

        public static readonly SpecializationDefinition[] IndustrialOptions;
        public static readonly SpecializationDefinition[] CommercialOptions;
        public static readonly SpecializationDefinition[] OfficeOptions;
        public static readonly SpecializationDefinition[] ResidentialOptions;
        public static readonly SpecializationDefinition[] AllSpecializations;
        public static readonly PolicyDefinition[] LeisurePolicies;

        private static readonly Dictionary<SpecializationCategory, SpecializationDefinition[]> ByCategory;

        static SpecializationCatalog()
        {
            IndustrialOptions = new[]
            {
                Generic(
                    SpecializationCategory.Industrial,
                    "Generic",
                    "Standard zoned manufacturing that processes raw/processed materials into commercial goods."),
                Spec(
                    SpecializationCategory.Industrial,
                    DistrictPolicies.Policies.Farming,
                    DistrictPolicies.Specialization.Farming,
                    "Farming",
                    "Farming",
                    string.Empty,
                    "No ground pollution; spawns extractors on fertile land and processors elsewhere. Higher water usage."),
                Spec(
                    SpecializationCategory.Industrial,
                    DistrictPolicies.Policies.Forest,
                    DistrictPolicies.Specialization.Forest,
                    "Forest",
                    "Forestry",
                    string.Empty,
                    "No ground pollution; spawns extractors on forested land and processors elsewhere. Higher noise."),
                Spec(
                    SpecializationCategory.Industrial,
                    DistrictPolicies.Policies.Oil,
                    DistrictPolicies.Specialization.Oil,
                    "Oil",
                    "Oil",
                    string.Empty,
                    "High tax revenue and pollution; spawns oil extractors on oil deposits (depletable) and refineries elsewhere."),
                Spec(
                    SpecializationCategory.Industrial,
                    DistrictPolicies.Policies.Ore,
                    DistrictPolicies.Specialization.Ore,
                    "Ore",
                    "Ore",
                    string.Empty,
                    "High tax revenue and pollution; spawns mines on ore deposits (depletable) and processors elsewhere.")
            };

            CommercialOptions = new[]
            {
                Generic(
                    SpecializationCategory.Commercial,
                    "Generic",
                    "Standard low- and high-density commercial shops selling goods produced by industry or imported."),
                Spec(
                    SpecializationCategory.Commercial,
                    DistrictPolicies.Policies.Tourist,
                    DistrictPolicies.Specialization.Tourist,
                    "Tourist",
                    "Tourism",
                    "After Dark",
                    "Hotels, souvenir shops, and beachfront venues near water that attract tourists and increase tax income."),
                Spec(
                    SpecializationCategory.Commercial,
                    DistrictPolicies.Policies.Leisure,
                    DistrictPolicies.Specialization.Leisure,
                    "Leisure",
                    "Leisure",
                    "After Dark",
                    "24/7 nightlife and entertainment venues with higher noise and crime. Unlocks NIMBY and Tax Relief for Leisure policies."),
                Spec(
                    SpecializationCategory.Commercial,
                    DistrictPolicies.Policies.Organic,
                    DistrictPolicies.Specialization.Organic,
                    "Organic",
                    "Organic and Local Produce",
                    "Green Cities",
                    "Eco-friendly shops producing half of their goods locally with zero pollution, fewer cargo trucks, and electric delivery vans."),
                Spec(
                    SpecializationCategory.Commercial,
                    DistrictPolicies.Policies.CommercialWallToWall,
                    DistrictPolicies.Specialization.CommercialWallToWall,
                    "CommercialWallToWall",
                    "Commercial Wall-to-Wall",
                    "Plazas & Promenades",
                    "Dense wall-to-wall commercial row buildings designed for walkable city centers and pedestrian areas.")
            };

            OfficeOptions = new[]
            {
                Generic(
                    SpecializationCategory.Office,
                    "Generic",
                    "Standard office buildings providing quiet, pollution-free jobs for educated citizens."),
                Spec(
                    SpecializationCategory.Office,
                    DistrictPolicies.Policies.Financial,
                    DistrictPolicies.Specialization.Financial,
                    "Financial",
                    "Financial Offices",
                    "Financial Districts",
                    "High-yield financial offices generating extra tax revenue (boosted further near the Stock Exchange)."),
                Spec(
                    SpecializationCategory.Office,
                    DistrictPolicies.Policies.Hightech,
                    DistrictPolicies.Specialization.Hightech,
                    "Hightech",
                    "IT Cluster",
                    "Green Cities",
                    "High-tech towers with 50% fewer workers, +30% electricity usage, +30% tax revenue, and virtual goods delivered without freight trucks."),
                Spec(
                    SpecializationCategory.Office,
                    DistrictPolicies.Policies.OfficeWallToWall,
                    DistrictPolicies.Specialization.OfficeWallToWall,
                    "OfficeWallToWall",
                    "Office Wall-to-Wall",
                    "Plazas & Promenades",
                    "Contiguous wall-to-wall office blocks suited for dense downtowns and pedestrian areas.")
            };

            ResidentialOptions = new[]
            {
                Generic(
                    SpecializationCategory.Residential,
                    "Generic",
                    "Standard low- and high-density residential housing."),
                Spec(
                    SpecializationCategory.Residential,
                    DistrictPolicies.Policies.Selfsufficient,
                    DistrictPolicies.Specialization.Selfsufficient,
                    "Selfsufficient",
                    "Self-Sufficient Buildings",
                    "Green Cities",
                    "Eco-friendly homes that consume less electricity and water, generate less garbage, and yield slightly lower taxes."),
                Spec(
                    SpecializationCategory.Residential,
                    DistrictPolicies.Policies.ResidentialWallToWall,
                    DistrictPolicies.Specialization.ResidentialWallToWall,
                    "ResidentialWallToWall",
                    "Residential Wall-to-Wall",
                    "Plazas & Promenades",
                    "Connected high-density wall-to-wall residential blocks for compact urban neighborhoods.")
            };

            ByCategory = new Dictionary<SpecializationCategory, SpecializationDefinition[]>
            {
                { SpecializationCategory.Industrial, IndustrialOptions },
                { SpecializationCategory.Commercial, CommercialOptions },
                { SpecializationCategory.Office, OfficeOptions },
                { SpecializationCategory.Residential, ResidentialOptions }
            };

            var nonGeneric = new List<SpecializationDefinition>(13);
            AppendNonGeneric(nonGeneric, IndustrialOptions);
            AppendNonGeneric(nonGeneric, CommercialOptions);
            AppendNonGeneric(nonGeneric, OfficeOptions);
            AppendNonGeneric(nonGeneric, ResidentialOptions);
            AllSpecializations = nonGeneric.ToArray();

            LeisurePolicies = FindLeisurePolicies();
        }

        public static SpecializationDefinition[] GetOptions(SpecializationCategory category)
        {
            if (ByCategory.TryGetValue(category, out SpecializationDefinition[] list))
            {
                return list;
            }
            return new SpecializationDefinition[0];
        }

        public static string GetCategoryTitle(SpecializationCategory category)
        {
            switch (category)
            {
                case SpecializationCategory.Industrial: return "INDUSTRIAL";
                case SpecializationCategory.Commercial: return "COMMERCIAL";
                case SpecializationCategory.Office: return "OFFICE";
                case SpecializationCategory.Residential: return "RESIDENTIAL";
                default: return category.ToString().ToUpperInvariant();
            }
        }

        public static string GetCategoryShortName(SpecializationCategory category)
        {
            switch (category)
            {
                case SpecializationCategory.Industrial: return "Industrial";
                case SpecializationCategory.Commercial: return "Commercial";
                case SpecializationCategory.Office: return "Office";
                case SpecializationCategory.Residential: return "Residential";
                default: return category.ToString();
            }
        }

        public static bool IsLoaded(SpecializationDefinition def)
        {
            if (def == null) return false;
            if (def.IsGeneric) return true;
            if (!Singleton<DistrictManager>.exists) return true;
            return Singleton<DistrictManager>.instance.IsPolicyLoaded(def.PolicyEnum);
        }

        public static string GetDisplayName(SpecializationDefinition def)
        {
            if (def == null) return string.Empty;
            if (def.IsGeneric) return def.FallbackDisplayName;

            if (!string.IsNullOrEmpty(def.EnumName) && Locale.Exists("POLICIES", def.EnumName))
            {
                string localized = Locale.Get("POLICIES", def.EnumName);
                if (!string.IsNullOrEmpty(localized)) return localized;
            }

            return def.FallbackDisplayName;
        }

        public static string GetTooltip(SpecializationDefinition def, bool isLoaded)
        {
            if (def == null) return string.Empty;

            var sb = new StringBuilder();
            sb.Append(GetCategoryShortName(def.Category)).Append(": ").Append(GetDisplayName(def));
            if (!string.IsNullOrEmpty(def.RequiredDlc))
            {
                sb.Append(" [").Append(def.RequiredDlc).Append("]");
            }

            if (!def.IsGeneric && !string.IsNullOrEmpty(def.EnumName) && Locale.Exists("POLICIES_DETAIL", def.EnumName))
            {
                string detail = Locale.Get("POLICIES_DETAIL", def.EnumName);
                if (!string.IsNullOrEmpty(detail))
                {
                    sb.Append("\n").Append(detail);
                }
            }

            if (!string.IsNullOrEmpty(def.MechanicSummary))
            {
                sb.Append("\n").Append(def.MechanicSummary);
            }

            if (!isLoaded)
            {
                sb.Append("\n(Unavailable: required DLC");
                if (!string.IsNullOrEmpty(def.RequiredDlc))
                {
                    sb.Append(" — ").Append(def.RequiredDlc);
                }
                sb.Append(" is not active)");
            }

            return sb.ToString();
        }

        public static void CollectActiveSpecializations(PolicySet set, List<SpecializationDefinition> results)
        {
            if (results == null) return;
            results.Clear();
            if (!set.HasSpecializations) return;

            for (int i = 0; i < AllSpecializations.Length; i++)
            {
                SpecializationDefinition def = AllSpecializations[i];
                if (set.HasSpecializationBit(def.BitMask))
                {
                    results.Add(def);
                }
            }
        }

        public static string BuildSummaryTooltip(PolicySet set)
        {
            var sb = new StringBuilder();
            sb.Append("District Specializations (").Append(set.SpecializationCount).Append("/4 active)");

            for (int c = 0; c < AllCategories.Length; c++)
            {
                SpecializationCategory cat = AllCategories[c];
                uint activeBit = set.GetSpecialization(cat);
                string activeName = "Generic";
                if (activeBit != 0u)
                {
                    SpecializationDefinition[] opts = GetOptions(cat);
                    for (int i = 0; i < opts.Length; i++)
                    {
                        if (opts[i].BitMask == activeBit)
                        {
                            activeName = GetDisplayName(opts[i]);
                            break;
                        }
                    }
                }
                sb.Append("\n").Append(GetCategoryShortName(cat)).Append(": ").Append(activeName);
            }

            if (set.HasSpecializationBit(SpecializationMasks.Leisure))
            {
                bool nimby = set.HasBit(PolicyCategory.CityPlanning, SpecializationMasks.CityPlanningNoLoudNoises);
                bool noTax = set.HasBit(PolicyCategory.Taxation, SpecializationMasks.TaxationDontTaxLeisure);
                if (nimby || noTax)
                {
                    sb.Append("\nLeisure Policies: ");
                    if (nimby) sb.Append("NIMBY");
                    if (nimby && noTax) sb.Append(", ");
                    if (noTax) sb.Append("Tax Relief for Leisure");
                }
            }

            return sb.ToString();
        }

        private static SpecializationDefinition Generic(
            SpecializationCategory category,
            string displayName,
            string summary)
        {
            return new SpecializationDefinition(
                category,
                DistrictPolicies.Policies.None,
                0u,
                string.Empty,
                displayName,
                string.Empty,
                summary);
        }

        private static SpecializationDefinition Spec(
            SpecializationCategory category,
            DistrictPolicies.Policies policyEnum,
            DistrictPolicies.Specialization specFlag,
            string enumName,
            string fallbackName,
            string requiredDlc,
            string summary)
        {
            return new SpecializationDefinition(
                category,
                policyEnum,
                (uint)specFlag,
                enumName,
                fallbackName,
                requiredDlc,
                summary);
        }

        private static void AppendNonGeneric(List<SpecializationDefinition> target, SpecializationDefinition[] source)
        {
            for (int i = 0; i < source.Length; i++)
            {
                if (!source[i].IsGeneric) target.Add(source[i]);
            }
        }

        private static PolicyDefinition[] FindLeisurePolicies()
        {
            var found = new List<PolicyDefinition>(2);
            for (int i = 0; i < PolicyCatalog.AllPolicies.Length; i++)
            {
                PolicyDefinition p = PolicyCatalog.AllPolicies[i];
                if (p.PolicyEnum == DistrictPolicies.Policies.NoLoudNoises
                    || p.PolicyEnum == DistrictPolicies.Policies.DontTaxLeisure)
                {
                    found.Add(p);
                }
            }
            return found.ToArray();
        }
    }
}
