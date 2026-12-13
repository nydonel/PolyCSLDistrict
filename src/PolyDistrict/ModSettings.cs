using System;
using System.IO;
using System.Xml.Serialization;
using ColossalFramework.IO;
using PolyDistrict.Geometry;
using UnityEngine;

namespace PolyDistrict
{
    [XmlRoot("PolyDistrictSettings")]
    public sealed class ModSettings
    {
        private static ModSettings _current;

        public bool AlwaysShowLayer = true;
        public bool ShowFillsLayer = true;
        public bool ShowOutlinesLayer = true;
        public bool ShowLabels = true;
        public bool ShowTypeSubLabel = true;
        public bool ShowPolicyIcons = true;
        public float PolicyIconOpacity = 1.0f;
        public bool EnableSnapping = true;
        public bool SnapToRoads = true;
        public bool SnapToPolygons = true;
        public bool SnapToGrid = false;
        public float SnapRadius = 12f;
        public float DefaultOpacity = 0.38f;
        public bool ShowAreaTooltip = true;

        // Active creation defaults
        public int SelectedDistrictType = (int)CustomDistrictType.SuburbsNeighbourhoods;
        public byte ActiveColorR = 244;
        public byte ActiveColorG = 176;
        public byte ActiveColorB = 58;

        // Active outline defaults (on by default)
        public bool DefaultShowOutline = true;
        public byte OutlineColorR = 255;
        public byte OutlineColorG = 221;
        public byte OutlineColorB = 103;
        public float DefaultOutlineThickness = 3.0f;
        public float DefaultOutlineDash = 0.0f;

        // Built-in game font customization
        public string LabelFontName = string.Empty;
        public int LabelFontSize = 15;

        // Default policies for newly drawn zones
        public uint DefaultPolicyServices = 0u;
        public uint DefaultPolicyTaxation = 0u;
        public uint DefaultPolicyCityPlanning = 0u;
        public uint DefaultPolicyPark = 0u;
        public uint DefaultPolicySpecialization = 0u;

        // Saved screen coordinates (-1 = use default screen-relative position)
        public float ButtonPosX = -1f;
        public float ButtonPosY = -1f;
        public float PanelPosX = -1f;
        public float PanelPosY = -1f;

        public static ModSettings Current
        {
            get
            {
                if (_current == null)
                {
                    _current = Load();
                }
                return _current;
            }
        }

        public CustomDistrictType ActiveDistrictType
        {
            get
            {
                if (SelectedDistrictType < 0 || SelectedDistrictType >= CustomDistrictTypeInfo.AllTypes.Length)
                {
                    return CustomDistrictType.SuburbsNeighbourhoods;
                }
                return (CustomDistrictType)SelectedDistrictType;
            }
            set => SelectedDistrictType = (int)value;
        }

        public Color32 ActiveColor
        {
            get => new Color32(ActiveColorR, ActiveColorG, ActiveColorB, 255);
            set
            {
                ActiveColorR = value.r;
                ActiveColorG = value.g;
                ActiveColorB = value.b;
            }
        }

        public Color32 ActiveOutlineColor
        {
            get => new Color32(OutlineColorR, OutlineColorG, OutlineColorB, 235);
            set
            {
                OutlineColorR = value.r;
                OutlineColorG = value.g;
                OutlineColorB = value.b;
            }
        }

        [XmlIgnore]
        public PolicySet ActivePolicies
        {
            get => new PolicySet(
                DefaultPolicyServices,
                DefaultPolicyTaxation,
                DefaultPolicyCityPlanning,
                DefaultPolicyPark,
                DefaultPolicySpecialization);
            set
            {
                DefaultPolicyServices = value.Services;
                DefaultPolicyTaxation = value.Taxation;
                DefaultPolicyCityPlanning = value.CityPlanning;
                DefaultPolicyPark = value.Park;
                DefaultPolicySpecialization = value.Specialization;
            }
        }

        private static string SettingsFilePath => Path.Combine(DataLocation.localApplicationData, "PolyDistrict.xml");

        public static ModSettings Load()
        {
            try
            {
                string path = SettingsFilePath;
                if (File.Exists(path))
                {
                    var serializer = new XmlSerializer(typeof(ModSettings));
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                    {
                        if (serializer.Deserialize(fs) is ModSettings loaded)
                        {
                            loaded.SnapRadius = Mathf.Clamp(loaded.SnapRadius, 4f, 32f);
                            loaded.DefaultOpacity = Mathf.Clamp(loaded.DefaultOpacity, 0.10f, 0.85f);
                            loaded.LabelFontSize = Mathf.Clamp(loaded.LabelFontSize, 10, 28);
                            loaded.PolicyIconOpacity = Mathf.Clamp(loaded.PolicyIconOpacity, 0.10f, 1.0f);
                            loaded.DefaultOutlineThickness = CustomZoneData.ClampThickness(loaded.DefaultOutlineThickness);
                            loaded.DefaultOutlineDash = CustomZoneData.ClampDash(loaded.DefaultOutlineDash);
                            if (loaded.SelectedDistrictType < 0 || loaded.SelectedDistrictType >= CustomDistrictTypeInfo.AllTypes.Length)
                            {
                                loaded.SelectedDistrictType = 0;
                            }
                            return loaded;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PolyDistrict] Failed to load settings: " + ex.Message);
            }
            return new ModSettings();
        }

        public void Save()
        {
            try
            {
                string path = SettingsFilePath;
                var serializer = new XmlSerializer(typeof(ModSettings));
                using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
                {
                    serializer.Serialize(fs, this);
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PolyDistrict] Failed to save settings: " + ex.Message);
            }
        }
    }
}
