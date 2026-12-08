using ColossalFramework;
using PolyDistrict.Geometry;
using PolyDistrict.Managers;
using UnityEngine;

namespace PolyDistrict.Rendering
{
    /// <summary>
    /// Draws floating world-projected zone names and optional district-type subtitles
    /// using any built-in game font chosen by the user.
    /// </summary>
    public sealed class CustomZoneLabelOverlay : MonoBehaviour
    {
        private static GameObject _hostObject;

        private GUIStyle _labelStyle;
        private GUIStyle _shadowStyle;
        private GUIStyle _subLabelStyle;
        private GUIStyle _subShadowStyle;
        private string _appliedFontName;
        private int _appliedFontSize;

        public static void Install()
        {
            if (_hostObject != null) return;
            _hostObject = new GameObject("PolyDistrictLabelOverlay");
            _hostObject.AddComponent<CustomZoneLabelOverlay>();
        }

        public static void Uninstall()
        {
            if (_hostObject != null)
            {
                Destroy(_hostObject);
                _hostObject = null;
            }
        }

        private void OnGUI()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return;
            if (!CustomZoneRenderer.LayerActiveFromTool && !ModSettings.Current.AlwaysShowLayer) return;
            if (!ModSettings.Current.ShowLabels) return;

            Camera cam = Camera.main;
            if (cam == null) return;

            CustomZoneData[] zones = CustomZoneManager.Instance.ZonesSnapshot;
            if (zones.Length == 0) return;

            EnsureStyles();
            bool hasTerrain = Singleton<TerrainManager>.exists;
            bool showTypeSub = ModSettings.Current.ShowTypeSubLabel;

            for (int i = 0; i < zones.Length; i++)
            {
                CustomZoneData zone = zones[i];
                if (!zone.Visible || string.IsNullOrEmpty(zone.Name)) continue;

                float y = hasTerrain
                    ? Singleton<TerrainManager>.instance.SampleRawHeightSmooth(new Vector3(zone.LabelAnchor.X, 0f, zone.LabelAnchor.Z)) + 4f
                    : 20f;
                Vector3 screen = cam.WorldToScreenPoint(new Vector3(zone.LabelAnchor.X, y, zone.LabelAnchor.Z));
                if (screen.z <= 1f || screen.z > 4500f) continue;

                float guiX = screen.x;
                float guiY = Screen.height - screen.y;
                if (guiX < -120f || guiX > Screen.width + 120f || guiY < -50f || guiY > Screen.height + 50f)
                {
                    continue;
                }

                GUIContent content = new GUIContent(zone.Name);
                Vector2 size = _labelStyle.CalcSize(content);
                Rect rect = new Rect(guiX - size.x * 0.5f, guiY - size.y * 0.5f, size.x + 10f, size.y + 4f);
                Rect shadowRect = new Rect(rect.x + 1.5f, rect.y + 1.5f, rect.width, rect.height);

                GUI.Label(shadowRect, content, _shadowStyle);
                GUI.Label(rect, content, _labelStyle);

                if (showTypeSub)
                {
                    string typeLabel = CustomDistrictTypeInfo.GetDisplayName(zone.DistrictType);
                    GUIContent subContent = new GUIContent(typeLabel);
                    Vector2 subSize = _subLabelStyle.CalcSize(subContent);
                    Rect subRect = new Rect(guiX - subSize.x * 0.5f, rect.yMax - 2f, subSize.x + 8f, subSize.y + 2f);
                    Rect subShadowRect = new Rect(subRect.x + 1f, subRect.y + 1f, subRect.width, subRect.height);

                    GUI.Label(subShadowRect, subContent, _subShadowStyle);
                    GUI.Label(subRect, subContent, _subLabelStyle);
                }
            }
        }

        private void EnsureStyles()
        {
            ModSettings settings = ModSettings.Current;
            int targetSize = Mathf.Clamp(settings.LabelFontSize, 10, 28);
            string targetFont = settings.LabelFontName ?? string.Empty;

            if (_labelStyle != null && _appliedFontName == targetFont && _appliedFontSize == targetSize)
            {
                return;
            }

            Font resolved = GameFontCatalog.ResolveFont(targetFont);
            _appliedFontName = targetFont;
            _appliedFontSize = targetSize;

            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = targetSize,
                fontStyle = FontStyle.Bold,
                font = resolved,
                wordWrap = false
            };
            _labelStyle.normal.textColor = new Color(1f, 1f, 1f, 0.96f);

            _shadowStyle = new GUIStyle(_labelStyle);
            _shadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.80f);

            int subSize = Mathf.Max(9, targetSize - 4);
            _subLabelStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = subSize,
                fontStyle = FontStyle.Normal,
                font = resolved,
                wordWrap = false
            };
            _subLabelStyle.normal.textColor = new Color(0.88f, 0.93f, 0.98f, 0.88f);

            _subShadowStyle = new GUIStyle(_subLabelStyle);
            _subShadowStyle.normal.textColor = new Color(0f, 0f, 0f, 0.75f);
        }
    }
}
