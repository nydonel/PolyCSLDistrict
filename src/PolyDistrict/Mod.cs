using CitiesHarmony.API;
using ICities;
using UnityEngine;

namespace PolyDistrict
{
    public sealed class Mod : IUserMod
    {
        public string Name => "PolyDistrict";
        public string Description => "Draw custom colored polygon zones on a standalone map layer with a movable 'Custom Districts' UI button.";

        public void OnEnabled()
        {
            HarmonyHelper.DoOnHarmonyReady(() => Patcher.PatchAll());
        }

        public void OnDisabled()
        {
            if (HarmonyHelper.IsHarmonyInstalled)
            {
                Patcher.UnpatchAll();
            }
        }

        public void OnSettingsUI(UIHelperBase helper)
        {
            ModSettings settings = ModSettings.Current;

            UIHelperBase displayGroup = helper.AddGroup("Custom Polygon Layer");
            displayGroup.AddCheckbox(
                "Always Show Custom Layer (even when other tools are active)",
                settings.AlwaysShowLayer,
                val =>
                {
                    settings.AlwaysShowLayer = val;
                    settings.Save();
                });

            displayGroup.AddCheckbox(
                "Show Zone Name Labels",
                settings.ShowLabels,
                val =>
                {
                    settings.ShowLabels = val;
                    settings.Save();
                });

            displayGroup.AddCheckbox(
                "Show Vertex & Area Tooltip while Drawing",
                settings.ShowAreaTooltip,
                val =>
                {
                    settings.ShowAreaTooltip = val;
                    settings.Save();
                });

            displayGroup.AddSlider(
                "Default Infill Opacity",
                0.10f,
                0.85f,
                0.05f,
                settings.DefaultOpacity,
                val =>
                {
                    settings.DefaultOpacity = Mathf.Clamp(val, 0.10f, 0.85f);
                    settings.Save();
                });

            UIHelperBase snapGroup = helper.AddGroup("Snapping");
            snapGroup.AddCheckbox(
                "Enable Snapping (hold Alt to bypass temporarily)",
                settings.EnableSnapping,
                val =>
                {
                    settings.EnableSnapping = val;
                    settings.Save();
                });

            snapGroup.AddCheckbox(
                "Snap to Road Nodes & Centerlines",
                settings.SnapToRoads,
                val =>
                {
                    settings.SnapToRoads = val;
                    settings.Save();
                });

            snapGroup.AddCheckbox(
                "Snap to Existing Polygon Vertices & Edges",
                settings.SnapToPolygons,
                val =>
                {
                    settings.SnapToPolygons = val;
                    settings.Save();
                });

            snapGroup.AddCheckbox(
                "Snap to 8m Zoning Grid",
                settings.SnapToGrid,
                val =>
                {
                    settings.SnapToGrid = val;
                    settings.Save();
                });

            snapGroup.AddSlider(
                "Snap Radius (meters)",
                4f,
                32f,
                1f,
                settings.SnapRadius,
                val =>
                {
                    settings.SnapRadius = Mathf.Clamp(val, 4f, 32f);
                    settings.Save();
                });
        }
    }
}
