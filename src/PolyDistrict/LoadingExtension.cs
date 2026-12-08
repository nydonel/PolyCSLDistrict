using ICities;
using PolyDistrict.Managers;
using PolyDistrict.Rendering;
using PolyDistrict.Tools;
using PolyDistrict.UI;

namespace PolyDistrict
{
    public sealed class LoadingExtension : LoadingExtensionBase
    {
        public override void OnLevelLoaded(LoadMode mode)
        {
            base.OnLevelLoaded(mode);
            if (mode != LoadMode.LoadGame && mode != LoadMode.NewGame && mode != LoadMode.NewGameFromScenario)
            {
                return;
            }

            CustomZoneRenderer.EnsureRegistered();
            CustomPolygonTool.Install();
            CustomZoneLabelOverlay.Install();
            CustomDistrictsUI.Install();
        }

        public override void OnLevelUnloading()
        {
            base.OnLevelUnloading();
            CustomDistrictsUI.Uninstall();
            CustomPolygonTool.Uninstall();
            CustomZoneLabelOverlay.Uninstall();
            CustomZoneRenderer.Instance.ClearTextureCache();
            CustomZoneManager.Instance.ClearAll();
        }
    }
}
