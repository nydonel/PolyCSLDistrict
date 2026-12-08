using System;
using System.Collections.Generic;
using System.Text;
using ColossalFramework;
using ColossalFramework.Globalization;
using PolyDistrict.Geometry;

namespace PolyDistrict.Policies
{
    public sealed class PolicyDefinition
    {
        public readonly PolicyCategory Category;
        public readonly DistrictPolicies.Policies PolicyEnum;
        public readonly uint BitMask;
        public readonly string EnumName;
        public readonly string SubGroup;

        public string IconNormal => "IconPolicy" + EnumName;
        public string IconDisabled => "IconPolicy" + EnumName + "Disabled";
        public string IconFocused => "IconPolicy" + EnumName + "Focused";

        public PolicyDefinition(
            PolicyCategory category,
            DistrictPolicies.Policies policyEnum,
            uint bitMask,
            string enumName,
            string subGroup)
        {
            Category = category;
            PolicyEnum = policyEnum;
            BitMask = bitMask;
            EnumName = enumName;
            SubGroup = subGroup ?? string.Empty;
        }
    }

    /// <summary>
    /// Complete catalog of Cities: Skylines district and area policies grouped by the 4 categories,
    /// using the game's exact DistrictPolicies bitmasks, Locale text, and IconPolicy* atlas sprites.
    /// </summary>
    public static class PolicyCatalog
    {
        public static readonly PolicyDefinition[] ServicesPolicies;
        public static readonly PolicyDefinition[] TaxationPolicies;
        public static readonly PolicyDefinition[] CityPlanningPolicies;
        public static readonly PolicyDefinition[] AreaParkPolicies;
        public static readonly PolicyDefinition[] AllPolicies;

        private static readonly Dictionary<PolicyCategory, PolicyDefinition[]> ByCategory;

        static PolicyCatalog()
        {
            ServicesPolicies = new[]
            {
                Svc("PowerSaving", DistrictPolicies.Policies.PowerSaving, DistrictPolicies.Services.PowerSaving),
                Svc("WaterSaving", DistrictPolicies.Policies.WaterSaving, DistrictPolicies.Services.WaterSaving),
                Svc("SmokeDetectors", DistrictPolicies.Policies.SmokeDetectors, DistrictPolicies.Services.SmokeDetectors),
                Svc("RecreationBoost", DistrictPolicies.Policies.RecreationBoost, DistrictPolicies.Services.RecreationBoost),
                Svc("PetBan", DistrictPolicies.Policies.PetBan, DistrictPolicies.Services.PetBan),
                Svc("Recycling", DistrictPolicies.Policies.Recycling, DistrictPolicies.Services.Recycling),
                Svc("SmokingBan", DistrictPolicies.Policies.SmokingBan, DistrictPolicies.Services.SmokingBan),
                Svc("EducationBoost", DistrictPolicies.Policies.EducationBoost, DistrictPolicies.Services.EducationBoost),
                Svc("RecreationalUse", DistrictPolicies.Policies.RecreationalUse, DistrictPolicies.Services.RecreationalUse),
                Svc("FreeTransport", DistrictPolicies.Policies.FreeTransport, DistrictPolicies.Services.FreeTransport),
                Svc("SchoolsOut", DistrictPolicies.Policies.SchoolsOut, DistrictPolicies.Services.SchoolsOut),
                Svc("DoubleSentences", DistrictPolicies.Policies.DoubleSentences, DistrictPolicies.Services.DoubleSentences),
                Svc("ExtraInsulation", DistrictPolicies.Policies.ExtraInsulation, DistrictPolicies.Services.ExtraInsulation),
                Svc("NoElectricity", DistrictPolicies.Policies.NoElectricity, DistrictPolicies.Services.NoElectricity),
                Svc("OnlyElectricity", DistrictPolicies.Policies.OnlyElectricity, DistrictPolicies.Services.OnlyElectricity),
                Svc("HelicopterPriority", DistrictPolicies.Policies.HelicopterPriority, DistrictPolicies.Services.HelicopterPriority),
                Svc("PreferFerries", DistrictPolicies.Policies.PreferFerries, DistrictPolicies.Services.PreferFerries),
                Svc("HighTicketPrices", DistrictPolicies.Policies.HighTicketPrices, DistrictPolicies.Services.HighTicketPrices),
                Svc("EducationalBlimps", DistrictPolicies.Policies.EducationalBlimps, DistrictPolicies.Services.EducationalBlimps),
                Svc("RecyclePlastic", DistrictPolicies.Policies.RecyclePlastic, DistrictPolicies.Services.RecyclePlastic),
                Svc("PreferParks", DistrictPolicies.Policies.PreferParks, DistrictPolicies.Services.PreferParks),
                Svc("ParkMaintenanceBoost", DistrictPolicies.Policies.ParkMaintenanceBoost, DistrictPolicies.Services.ParkMaintenanceBoost),
                Svc("AutomatedSorting", DistrictPolicies.Policies.AutomatedSorting, DistrictPolicies.Services.AutomatedSorting),
                Svc("FreeWifi", DistrictPolicies.Policies.FreeWifi, DistrictPolicies.Services.FreeWifi),
                Svc("ForProfitEducation", DistrictPolicies.Policies.ForProfitEducation, DistrictPolicies.Services.ForProfitEducation),
                Svc("BookFair", DistrictPolicies.Policies.BookFair, DistrictPolicies.Services.BookFair),
                Svc("FishingLicense", DistrictPolicies.Policies.FishingLicense, DistrictPolicies.Services.FishingLicense),
                Svc("TouristTravelCard", DistrictPolicies.Policies.TouristTravelCard, DistrictPolicies.Services.TouristTravelCard),
                Svc("AlgaeBasedWaterFiltering", DistrictPolicies.Policies.AlgaeBasedWaterFiltering, DistrictPolicies.Services.AlgaeBasedWaterFiltering)
            };

            TaxationPolicies = new[]
            {
                Tax("TaxRaiseResLow", DistrictPolicies.Policies.TaxRaiseResLow, DistrictPolicies.Taxation.TaxRaiseResLow),
                Tax("TaxLowerResLow", DistrictPolicies.Policies.TaxLowerResLow, DistrictPolicies.Taxation.TaxLowerResLow),
                Tax("TaxRaiseResHigh", DistrictPolicies.Policies.TaxRaiseResHigh, DistrictPolicies.Taxation.TaxRaiseResHigh),
                Tax("TaxLowerResHigh", DistrictPolicies.Policies.TaxLowerResHigh, DistrictPolicies.Taxation.TaxLowerResHigh),
                Tax("TaxRaiseComLow", DistrictPolicies.Policies.TaxRaiseComLow, DistrictPolicies.Taxation.TaxRaiseComLow),
                Tax("TaxLowerComLow", DistrictPolicies.Policies.TaxLowerComLow, DistrictPolicies.Taxation.TaxLowerComLow),
                Tax("TaxRaiseComHigh", DistrictPolicies.Policies.TaxRaiseComHigh, DistrictPolicies.Taxation.TaxRaiseComHigh),
                Tax("TaxLowerComHigh", DistrictPolicies.Policies.TaxLowerComHigh, DistrictPolicies.Taxation.TaxLowerComHigh),
                Tax("TaxRaiseOffice", DistrictPolicies.Policies.TaxRaiseOffice, DistrictPolicies.Taxation.TaxRaiseOffice),
                Tax("TaxLowerOffice", DistrictPolicies.Policies.TaxLowerOffice, DistrictPolicies.Taxation.TaxLowerOffice),
                Tax("DontTaxLeisure", DistrictPolicies.Policies.DontTaxLeisure, DistrictPolicies.Taxation.DontTaxLeisure)
            };

            CityPlanningPolicies = new[]
            {
                Cp("SmallBusiness", DistrictPolicies.Policies.SmallBusiness, DistrictPolicies.CityPlanning.SmallBusiness),
                Cp("BigBusiness", DistrictPolicies.Policies.BigBusiness, DistrictPolicies.CityPlanning.BigBusiness),
                Cp("IndustrySpace", DistrictPolicies.Policies.IndustrySpace, DistrictPolicies.CityPlanning.IndustrySpace),
                Cp("HighTechHousing", DistrictPolicies.Policies.HighTechHousing, DistrictPolicies.CityPlanning.HighTechHousing),
                Cp("HighriseBan", DistrictPolicies.Policies.HighriseBan, DistrictPolicies.CityPlanning.HighriseBan),
                Cp("HeavyTrafficBan", DistrictPolicies.Policies.HeavyTrafficBan, DistrictPolicies.CityPlanning.HeavyTrafficBan),
                Cp("EncourageBiking", DistrictPolicies.Policies.EncourageBiking, DistrictPolicies.CityPlanning.EncourageBiking),
                Cp("BikeBan", DistrictPolicies.Policies.BikeBan, DistrictPolicies.CityPlanning.BikeBan),
                Cp("NoLoudNoises", DistrictPolicies.Policies.NoLoudNoises, DistrictPolicies.CityPlanning.NoLoudNoises),
                Cp("OldTown", DistrictPolicies.Policies.OldTown, DistrictPolicies.CityPlanning.OldTown),
                Cp("StuddedTires", DistrictPolicies.Policies.StuddedTires, DistrictPolicies.CityPlanning.StuddedTires),
                Cp("AntiSlip", DistrictPolicies.Policies.AntiSlip, DistrictPolicies.CityPlanning.AntiSlip),
                Cp("LightningRods", DistrictPolicies.Policies.LightningRods, DistrictPolicies.CityPlanning.LightningRods),
                Cp("FastRecovery", DistrictPolicies.Policies.FastRecovery, DistrictPolicies.CityPlanning.FastRecovery),
                Cp("NoRebuild", DistrictPolicies.Policies.NoRebuild, DistrictPolicies.CityPlanning.NoRebuild),
                Cp("VIPArea", DistrictPolicies.Policies.VIPArea, DistrictPolicies.CityPlanning.VIPArea),
                Cp("CombustionEngineBan", DistrictPolicies.Policies.CombustionEngineBan, DistrictPolicies.CityPlanning.CombustionEngineBan),
                Cp("ElectricCars", DistrictPolicies.Policies.ElectricCars, DistrictPolicies.CityPlanning.ElectricCars),
                Cp("FilterIndustrialWaste", DistrictPolicies.Policies.FilterIndustrialWaste, DistrictPolicies.CityPlanning.FilterIndustrialWaste),
                Cp("BoostConnections", DistrictPolicies.Policies.BoostConnections, DistrictPolicies.CityPlanning.BoostConnections),
                Cp("WorkersUnion", DistrictPolicies.Policies.WorkersUnion, DistrictPolicies.CityPlanning.WorkersUnion),
                Cp("AutomatedToll", DistrictPolicies.Policies.AutomatedToll, DistrictPolicies.CityPlanning.AutomatedToll),
                Cp("Industry4point0", DistrictPolicies.Policies.Industry4point0, DistrictPolicies.CityPlanning.Industry4point0),
                Cp("SustainableFishing", DistrictPolicies.Policies.SustainableFishing, DistrictPolicies.CityPlanning.SustainableFishing),
                Cp("DolphinSafeTuna", DistrictPolicies.Policies.DolphinSafeTuna, DistrictPolicies.CityPlanning.DolphinSafeTuna),
                Cp("AirplaneTours", DistrictPolicies.Policies.AirplaneTours, DistrictPolicies.CityPlanning.AirplaneTours),
                Cp("FitnessIncentive", DistrictPolicies.Policies.FitnessIncentive, DistrictPolicies.CityPlanning.FitnessIncentive)
            };

            AreaParkPolicies = new[]
            {
                // Parklife
                Park("AnimalEthics", DistrictPolicies.Policies.AnimalEthics, DistrictPolicies.Park.AnimalEthics, "Parklife"),
                Park("ParkAdvertisement", DistrictPolicies.Policies.ParkAdvertisement, DistrictPolicies.Park.ParkAdvertisement, "Parklife"),
                Park("MainPark", DistrictPolicies.Policies.MainPark, DistrictPolicies.Park.MainPark, "Parklife"),
                Park("FireworksBan", DistrictPolicies.Policies.FireworksBan, DistrictPolicies.Park.FireworksBan, "Parklife"),
                Park("FireworksBoost", DistrictPolicies.Policies.FireworksBoost, DistrictPolicies.Park.FireworksBoost, "Parklife"),
                Park("NightTours", DistrictPolicies.Policies.NightTours, DistrictPolicies.Park.NightTours, "Parklife"),
                Park("EvenMoreFun", DistrictPolicies.Policies.EvenMoreFun, DistrictPolicies.Park.EvenMoreFun, "Parklife"),
                Park("NatureRecycle", DistrictPolicies.Policies.NatureRecycle, DistrictPolicies.Park.NatureRecycle, "Parklife"),

                // Industries
                Park("ImprovedLogistics", DistrictPolicies.Policies.ImprovedLogistics, DistrictPolicies.Park.ImprovedLogistics, "Industries"),
                Park("WorkSafety", DistrictPolicies.Policies.WorkSafety, DistrictPolicies.Park.WorkSafety, "Industries"),
                Park("AdvancedAutomation", DistrictPolicies.Policies.AdvancedAutomation, DistrictPolicies.Park.AdvancedAutomation, "Industries"),

                // Campus
                Park("StudentHealthcare", DistrictPolicies.Policies.StudentHealthcare, DistrictPolicies.Park.StudentHealthcare, "Campus"),
                Park("FreeLunch", DistrictPolicies.Policies.FreeLunch, DistrictPolicies.Park.FreeLunch, "Campus"),
                Park("VisitingScholars", DistrictPolicies.Policies.VisitingScholars, DistrictPolicies.Park.VisitingScholars, "Campus"),
                Park("UniversalEducation", DistrictPolicies.Policies.UniversalEducation, DistrictPolicies.Park.UniversalEducation, "Campus"),
                Park("FreeFanMerchandise", DistrictPolicies.Policies.FreeFanMerchandise, DistrictPolicies.Park.FreeFanMerchandise, "Campus"),
                Park("VarsitySportsAds", DistrictPolicies.Policies.VarsitySportsAds, DistrictPolicies.Park.VarsitySportsAds, "Campus"),
                Park("SponsorshipDeal", DistrictPolicies.Policies.SponsorshipDeal, DistrictPolicies.Park.SponsorshipDeal, "Campus"),

                // Airports
                Park("HotelDiscounts", DistrictPolicies.Policies.HotelDiscounts, DistrictPolicies.Park.HotelDiscounts, "Airports"),
                Park("GreatMaintenance", DistrictPolicies.Policies.GreatMaintenance, DistrictPolicies.Park.GreatMaintenance, "Airports"),
                Park("CarRentals", DistrictPolicies.Policies.CarRentals, DistrictPolicies.Park.CarRentals, "Airports"),

                // Plazas & Promenades (Pedestrian Areas)
                Park("SlowDriving", DistrictPolicies.Policies.SlowDriving, DistrictPolicies.Park.SlowDriving, "Pedestrian Area"),
                Park("SugarBan", DistrictPolicies.Policies.SugarBan, DistrictPolicies.Park.SugarBan, "Pedestrian Area"),
                Park("StreetMusic", DistrictPolicies.Policies.StreetMusic, DistrictPolicies.Park.StreetMusic, "Pedestrian Area"),
                Park("ForceServicePoint", DistrictPolicies.Policies.ForceServicePoint, DistrictPolicies.Park.ForceServicePoint, "Pedestrian Area")
            };

            ByCategory = new Dictionary<PolicyCategory, PolicyDefinition[]>
            {
                { PolicyCategory.Services, ServicesPolicies },
                { PolicyCategory.Taxation, TaxationPolicies },
                { PolicyCategory.CityPlanning, CityPlanningPolicies },
                { PolicyCategory.AreaPark, AreaParkPolicies }
            };

            var all = new List<PolicyDefinition>(
                ServicesPolicies.Length + TaxationPolicies.Length + CityPlanningPolicies.Length + AreaParkPolicies.Length);
            all.AddRange(ServicesPolicies);
            all.AddRange(TaxationPolicies);
            all.AddRange(CityPlanningPolicies);
            all.AddRange(AreaParkPolicies);
            AllPolicies = all.ToArray();
        }

        public static PolicyDefinition[] GetByCategory(PolicyCategory category)
        {
            if (ByCategory.TryGetValue(category, out PolicyDefinition[] list))
            {
                return list;
            }
            return new PolicyDefinition[0];
        }

        public static void CollectActiveDefinitions(PolicySet set, List<PolicyDefinition> results)
        {
            if (results == null) return;
            results.Clear();
            if (set.IsEmpty) return;

            for (int i = 0; i < AllPolicies.Length; i++)
            {
                PolicyDefinition def = AllPolicies[i];
                if (set.HasBit(def.Category, def.BitMask))
                {
                    results.Add(def);
                }
            }
        }

        public static string GetCategoryTitle(PolicyCategory category)
        {
            switch (category)
            {
                case PolicyCategory.Services: return "Services";
                case PolicyCategory.Taxation: return "Taxation";
                case PolicyCategory.CityPlanning: return "City Planning";
                case PolicyCategory.AreaPark: return "Area / DLC";
                default: return category.ToString();
            }
        }

        public static bool IsLoaded(PolicyDefinition def)
        {
            if (def == null) return false;
            if (!Singleton<DistrictManager>.exists) return true;
            return Singleton<DistrictManager>.instance.IsPolicyLoaded(def.PolicyEnum);
        }

        public static string GetDisplayName(PolicyDefinition def)
        {
            if (def == null) return string.Empty;
            if (Locale.Exists("POLICIES", def.EnumName))
            {
                string localized = Locale.Get("POLICIES", def.EnumName);
                if (!string.IsNullOrEmpty(localized)) return localized;
            }
            return FormatCamelCase(def.EnumName);
        }

        public static string GetTooltip(PolicyDefinition def, bool isLoaded)
        {
            if (def == null) return string.Empty;

            var sb = new StringBuilder();
            sb.Append(GetDisplayName(def));
            if (!string.IsNullOrEmpty(def.SubGroup))
            {
                sb.Append(" [").Append(def.SubGroup).Append("]");
            }

            if (Locale.Exists("POLICIES_DETAIL", def.EnumName))
            {
                string detail = Locale.Get("POLICIES_DETAIL", def.EnumName);
                if (!string.IsNullOrEmpty(detail))
                {
                    sb.Append("\n").Append(detail);
                }
            }

            if (def.Category == PolicyCategory.AreaPark)
            {
                sb.Append("\nApplies to overlapping Park / Industry / Campus / Airport / Pedestrian areas.");
            }

            if (!isLoaded)
            {
                sb.Append("\n(Unavailable: required DLC/expansion is not active)");
            }

            return sb.ToString();
        }

        private static PolicyDefinition Svc(string name, DistrictPolicies.Policies p, DistrictPolicies.Services mask)
        {
            return new PolicyDefinition(PolicyCategory.Services, p, (uint)mask, name, string.Empty);
        }

        private static PolicyDefinition Tax(string name, DistrictPolicies.Policies p, DistrictPolicies.Taxation mask)
        {
            return new PolicyDefinition(PolicyCategory.Taxation, p, (uint)mask, name, string.Empty);
        }

        private static PolicyDefinition Cp(string name, DistrictPolicies.Policies p, DistrictPolicies.CityPlanning mask)
        {
            return new PolicyDefinition(PolicyCategory.CityPlanning, p, (uint)mask, name, string.Empty);
        }

        private static PolicyDefinition Park(string name, DistrictPolicies.Policies p, DistrictPolicies.Park mask, string subGroup)
        {
            return new PolicyDefinition(PolicyCategory.AreaPark, p, (uint)mask, name, subGroup);
        }

        private static string FormatCamelCase(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return string.Empty;
            var sb = new StringBuilder(raw.Length + 6);
            for (int i = 0; i < raw.Length; i++)
            {
                char c = raw[i];
                if (i > 0 && char.IsUpper(c) && !char.IsUpper(raw[i - 1]))
                {
                    sb.Append(' ');
                }
                sb.Append(c);
            }
            return sb.ToString();
        }
    }
}
