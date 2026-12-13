using System;
using System.Collections.Generic;
using System.Text;
using ColossalFramework;
using ColossalFramework.UI;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using PolyDistrict.Policies;
using PolyDistrict.Rendering;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Attaches a transparent container of active custom-zone policy icons to any open
    /// BuildingWorldInfoPanel popup (residential, commercial, industrial, office, service, etc.).
    /// </summary>
    public static class BuildingInfoPolicyOverlay
    {
        private const string ContainerName = "PolyDistrictBuildingPoliciesContainer";
        private const float IconSize = 26f;
        private const float IconGap = 4f;

        private static BuildingWorldInfoPanel _activePanel;
        private static ushort _activeBuildingId;
        private static bool _eventsSubscribed;

        private static readonly Dictionary<UIComponent, UIPanel> Containers = new Dictionary<UIComponent, UIPanel>();
        private static readonly List<SpecializationDefinition> ActiveSpecsScratch = new List<SpecializationDefinition>(4);
        private static readonly List<PolicyDefinition> ActiveScratch = new List<PolicyDefinition>(16);

        public static void Install()
        {
            if (!_eventsSubscribed)
            {
                _eventsSubscribed = true;
                CustomZoneManager.Instance.OnZonesChanged += RefreshActivePanel;
                ZoneBuildingRegistry.Instance.OnRegistryChanged += RefreshActivePanel;
            }
        }

        public static void Uninstall()
        {
            if (_eventsSubscribed)
            {
                _eventsSubscribed = false;
                CustomZoneManager.Instance.OnZonesChanged -= RefreshActivePanel;
                ZoneBuildingRegistry.Instance.OnRegistryChanged -= RefreshActivePanel;
            }

            foreach (KeyValuePair<UIComponent, UIPanel> kv in Containers)
            {
                if (kv.Value != null)
                {
                    UnityEngine.Object.Destroy(kv.Value.gameObject);
                }
            }
            Containers.Clear();
            _activePanel = null;
            _activeBuildingId = 0;
        }

        public static void OnBuildingPanelTarget(BuildingWorldInfoPanel panel, ushort buildingId)
        {
            if (panel == null || buildingId == 0) return;
            _activePanel = panel;
            _activeBuildingId = buildingId;
            UpdatePanel(panel, buildingId);
        }

        public static void OnBuildingPanelHidden(BuildingWorldInfoPanel panel)
        {
            if (panel == null) return;
            if (_activePanel == panel)
            {
                _activePanel = null;
                _activeBuildingId = 0;
            }
            if (panel.component != null && Containers.TryGetValue(panel.component, out UIPanel container) && container != null)
            {
                container.isVisible = false;
            }
        }

        public static void RefreshActivePanel()
        {
            if (_activePanel != null && _activeBuildingId != 0 && _activePanel.component != null && _activePanel.component.isVisible)
            {
                UpdatePanel(_activePanel, _activeBuildingId);
            }
        }

        private static void UpdatePanel(BuildingWorldInfoPanel panel, ushort buildingId)
        {
            UIComponent host = panel != null ? panel.component : null;
            if (host == null) return;

            ResolveBuildingPolicies(buildingId, out PolicySet effectivePolicies, out string zoneNames);
            SpecializationCatalog.CollectActiveSpecializations(effectivePolicies, ActiveSpecsScratch);
            PolicyCatalog.CollectActiveDefinitions(effectivePolicies, ActiveScratch);

            int totalIcons = ActiveSpecsScratch.Count + ActiveScratch.Count;
            if (totalIcons == 0)
            {
                if (Containers.TryGetValue(host, out UIPanel existingContainer) && existingContainer != null)
                {
                    existingContainer.isVisible = false;
                }
                return;
            }

            UIView view = UIView.GetAView();
            UITextureAtlas atlas = view != null ? view.defaultAtlas : null;
            if (atlas == null) return;

            UIPanel container = GetOrCreateContainer(host);
            if (container == null) return;

            float width = Mathf.Max(120f, host.width);
            container.width = width;
            container.relativePosition = new Vector3(4f, host.height + 4f);

            int cols = Mathf.Max(1, Mathf.FloorToInt((width - 8f) / (IconSize + IconGap)));
            int rows = (totalIcons + cols - 1) / cols;
            container.height = rows * (IconSize + IconGap);

            IList<UIComponent> children = container.components;
            for (int i = 0; i < totalIcons; i++)
            {
                string spriteName;
                string tooltip;
                if (i < ActiveSpecsScratch.Count)
                {
                    SpecializationDefinition sDef = ActiveSpecsScratch[i];
                    spriteName = CustomZoneLabelOverlay.ResolveSpecializationIconSpriteName(atlas, sDef);
                    tooltip = SpecializationCatalog.GetTooltip(sDef, true) + "\nApplied by: " + zoneNames;
                }
                else
                {
                    PolicyDefinition def = ActiveScratch[i - ActiveSpecsScratch.Count];
                    spriteName = CustomZoneLabelOverlay.ResolveIconSpriteName(atlas, def);
                    tooltip = PolicyCatalog.GetTooltip(def, true) + "\nApplied by: " + zoneNames;
                }

                UISprite sprite;
                if (i < children.Count && children[i] is UISprite existingSprite)
                {
                    sprite = existingSprite;
                }
                else
                {
                    sprite = container.AddUIComponent<UISprite>();
                }

                int col = i % cols;
                int row = i / cols;

                sprite.atlas = atlas;
                sprite.spriteName = spriteName;
                sprite.size = new Vector2(IconSize, IconSize);
                sprite.relativePosition = new Vector3(col * (IconSize + IconGap), row * (IconSize + IconGap));
                sprite.color = new Color32(255, 255, 255, 255);
                sprite.opacity = 1f;
                sprite.isInteractive = true;
                sprite.isVisible = !string.IsNullOrEmpty(spriteName);
                sprite.tooltip = tooltip;
            }

            for (int i = totalIcons; i < children.Count; i++)
            {
                children[i].isVisible = false;
            }

            container.isVisible = true;
        }

        private static UIPanel GetOrCreateContainer(UIComponent host)
        {
            if (Containers.TryGetValue(host, out UIPanel existing) && existing != null)
            {
                return existing;
            }

            UIComponent old = host.Find<UIPanel>(ContainerName);
            if (old != null) UnityEngine.Object.Destroy(old.gameObject);

            UIPanel container = host.AddUIComponent<UIPanel>();
            if (container == null) return null;

            container.name = ContainerName;
            container.backgroundSprite = string.Empty;
            container.isInteractive = false;
            container.clipChildren = false;
            container.isVisible = false;
            Containers[host] = container;
            return container;
        }

        private static void ResolveBuildingPolicies(ushort buildingId, out PolicySet merged, out string zoneNamesCsv)
        {
            merged = PolicySet.Empty;
            var namesSb = new StringBuilder();

            int[] zoneIds = ZoneBuildingRegistry.Instance.GetBuildingZones(buildingId);
            if (zoneIds.Length > 0)
            {
                for (int i = 0; i < zoneIds.Length; i++)
                {
                    CustomZoneData z = CustomZoneManager.Instance.FindById(zoneIds[i]);
                    if (z == null || !z.Visible || z.Policies.IsEmpty) continue;
                    merged = PolicyMerger.ApplyLayer(merged, z.Policies);
                    if (namesSb.Length > 0) namesSb.Append(", ");
                    namesSb.Append(z.Name);
                }
                zoneNamesCsv = namesSb.ToString();
                return;
            }

            // Fallback positional check if registry hasn't rebuilt yet
            if (!Singleton<BuildingManager>.exists)
            {
                zoneNamesCsv = string.Empty;
                return;
            }

            Building[] buildings = Singleton<BuildingManager>.instance.m_buildings.m_buffer;
            if (buildingId >= buildings.Length)
            {
                zoneNamesCsv = string.Empty;
                return;
            }

            Vector3 pos = buildings[buildingId].m_position;
            CustomZoneData[] zones = CustomZoneManager.Instance.ZonesSnapshot;
            for (int i = 0; i < zones.Length; i++)
            {
                CustomZoneData z = zones[i];
                if (!z.Visible || z.Policies.IsEmpty || !z.Polygon.Contains(pos.x, pos.z)) continue;
                merged = PolicyMerger.ApplyLayer(merged, z.Policies);
                if (namesSb.Length > 0) namesSb.Append(", ");
                namesSb.Append(z.Name);
            }
            zoneNamesCsv = namesSb.ToString();
        }
    }
}
