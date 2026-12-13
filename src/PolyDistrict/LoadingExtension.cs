using System;
using ICities;
using PolyDistrict.Managers;
using PolyDistrict.Rendering;
using PolyDistrict.Tools;
using PolyDistrict.UI;

namespace PolyDistrict
{
    public sealed class LoadingExtension : LoadingExtensionBase
    {
        private bool _zonesSubscribed;

        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame && mode != LoadMode.NewGameFromScenario)
            {
                return;
            }

            if (!_zonesSubscribed)
            {
                _zonesSubscribed = true;
                CustomZoneManager.Instance.OnZonesChanged += OnZonesChanged;
            }

            VirtualPolicySlotManager.Instance.RebuildFromZones();
            ZoneBuildingRegistry.Instance.RebuildAll();

            CustomZoneRenderer.EnsureRegistered();
            CustomPolygonTool.Install();
            CustomZoneLabelOverlay.Install();
            CustomDistrictsUI.Install();
            DistrictStatsModal.Install();
            BuildingInfoPolicyOverlay.Install();
        }

        public override void OnLevelUnloading()
        {
            base.OnLevelUnloading();

            if (_zonesSubscribed)
            {
                _zonesSubscribed = false;
                CustomZoneManager.Instance.OnZonesChanged -= OnZonesChanged;
            }

            BuildingInfoPolicyOverlay.Uninstall();
            DistrictStatsModal.Uninstall();
            CustomDistrictsUI.Uninstall();
            CustomPolygonTool.Uninstall();
            CustomZoneLabelOverlay.Uninstall();
            GameFontCatalog.CleanupWrappedFonts();
            CustomZoneRenderer.Instance.ClearTextureCache();

            ParkPolicySyncManager.Instance.ClearAll();
            VirtualPolicySlotManager.Instance.ClearAll();
            ZoneBuildingRegistry.Instance.Clear();
            CustomZoneManager.Instance.ClearAll();
        }

        private static void OnZonesChanged()
        {
            VirtualPolicySlotManager.Instance.RebuildFromZones();
            ZoneBuildingRegistry.Instance.RebuildAll();
        }
    }
}
