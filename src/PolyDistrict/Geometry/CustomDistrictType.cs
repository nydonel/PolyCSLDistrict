namespace PolyDistrict.Geometry
{
    /// <summary>
    /// Supported standalone custom district categories.
    /// </summary>
    public enum CustomDistrictType : byte
    {
        SuburbsNeighbourhoods = 0,
        OfficeParks = 1,
        Farm = 2,
        IndustrialSite = 3,
        Bushland = 4,
        NaturePark = 5,
        Park = 6,
        CommercialZones = 7
    }

    public static class CustomDistrictTypeInfo
    {
        public static readonly CustomDistrictType[] AllTypes = new[]
        {
            CustomDistrictType.SuburbsNeighbourhoods,
            CustomDistrictType.OfficeParks,
            CustomDistrictType.Farm,
            CustomDistrictType.IndustrialSite,
            CustomDistrictType.Bushland,
            CustomDistrictType.NaturePark,
            CustomDistrictType.Park,
            CustomDistrictType.CommercialZones
        };

        public static readonly string[] DisplayNames = new[]
        {
            "Suburbs / Neighbourhoods",
            "Office Parks",
            "Farm",
            "Industrial Site",
            "Bushland",
            "Nature Park",
            "Park",
            "Commercial Zones"
        };

        public static string GetDisplayName(CustomDistrictType type)
        {
            int idx = (int)type;
            if (idx < 0 || idx >= DisplayNames.Length) return DisplayNames[0];
            return DisplayNames[idx];
        }

        public static string GetDefaultNamePrefix(CustomDistrictType type)
        {
            switch (type)
            {
                case CustomDistrictType.OfficeParks: return "Office Park";
                case CustomDistrictType.Farm: return "Farm";
                case CustomDistrictType.IndustrialSite: return "Industrial Site";
                case CustomDistrictType.Bushland: return "Bushland";
                case CustomDistrictType.NaturePark: return "Nature Park";
                case CustomDistrictType.Park: return "Park";
                case CustomDistrictType.CommercialZones: return "Commercial";
                default: return "Suburb";
            }
        }

        public static void GetDefaultColor(CustomDistrictType type, out byte r, out byte g, out byte b)
        {
            switch (type)
            {
                case CustomDistrictType.OfficeParks:
                    r = 52; g = 180; b = 240; // Crisp Cyan-Blue
                    return;
                case CustomDistrictType.Farm:
                    r = 226; g = 204; b = 62; // Golden Wheat
                    return;
                case CustomDistrictType.IndustrialSite:
                    r = 232; g = 114; b = 42; // Industrial Rust Orange
                    return;
                case CustomDistrictType.Bushland:
                    r = 96; g = 148; b = 72;  // Eucalyptus Olive
                    return;
                case CustomDistrictType.NaturePark:
                    r = 40; g = 168; b = 96;  // Deep Forest Emerald
                    return;
                case CustomDistrictType.Park:
                    r = 122; g = 212; b = 76; // Bright Park Green
                    return;
                case CustomDistrictType.CommercialZones:
                    r = 56; g = 118; b = 232; // Commercial Royal Blue
                    return;
                default: // Suburbs / Neighbourhoods
                    r = 244; g = 176; b = 58; // Warm Neighbourhood Amber
                    return;
            }
        }
    }
}
