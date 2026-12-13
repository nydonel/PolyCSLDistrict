using System;
using System.Collections.Generic;
using System.Reflection;
using ColossalFramework;
using ColossalFramework.Plugins;
using ColossalFramework.UI;
using UnityEngine;

namespace PolyDistrict.UI
{
    /// <summary>
    /// Zero-dependency reflection bridge for UnifiedUI (UUI / UUI 2.2+).
    /// Registers PolyDistrict's icon inside the UnifiedUI container ONLY when UnifiedUI
    /// is installed and enabled; returns false otherwise so CustomDistrictsUI falls back
    /// to its standalone floating button.
    /// </summary>
    public static class UnifiedUIIntegration
    {
        private const string ButtonName = "PolyDistrict";
        private const string ButtonTooltip = "Custom Districts — Draw & manage custom polygon zones and policies";

        private static UIComponent _uuiButton;
        private static PropertyInfo _isActiveProp;
        private static Texture2D _standaloneIconTexture;
        private static bool _suppressToggleCallback;

        public static bool IsRegistered => _uuiButton != null;

        public static bool TryRegister(Action<bool> onToggle)
        {
            Unregister();

            if (!TryFindEnabledUuiApi(out Type apiType))
            {
                return false;
            }

            try
            {
                MethodInfo registerMethod = apiType.GetMethod(
                    "Register",
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[]
                    {
                        typeof(string),
                        typeof(string),
                        typeof(string),
                        typeof(Texture2D),
                        typeof(Action<bool>),
                        typeof(Action<ToolBase>),
                        typeof(SavedInputKey),
                        typeof(Dictionary<SavedInputKey, Func<bool>>)
                    },
                    null);

                if (registerMethod == null)
                {
                    Debug.LogWarning("[PolyDistrict] UnifiedUI detected, but expected UUIAPI.Register(Texture2D) overload was not found.");
                    return false;
                }

                _standaloneIconTexture = ProceduralAtlas.BuildStandaloneIconTexture();
                Action<bool> guardedToggle = isOn =>
                {
                    if (_suppressToggleCallback) return;
                    if (onToggle != null) onToggle(isOn);
                };

                object result = registerMethod.Invoke(null, new object[]
                {
                    ButtonName,
                    null,
                    ButtonTooltip,
                    _standaloneIconTexture,
                    guardedToggle,
                    null,
                    null,
                    null
                });

                _uuiButton = result as UIComponent;
                if (_uuiButton == null)
                {
                    CleanupTexture();
                    Debug.LogWarning("[PolyDistrict] UnifiedUI registration returned null button; falling back to floating button.");
                    return false;
                }

                _isActiveProp = _uuiButton.GetType().GetProperty("IsActive", BindingFlags.Public | BindingFlags.Instance);
                Debug.Log("[PolyDistrict] Registered Custom Districts icon with UnifiedUI (" + apiType.Assembly.GetName().FullName + ").");
                return true;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PolyDistrict] UnifiedUI registration failed, falling back to floating button: " + ex);
                Unregister();
                return false;
            }
        }

        public static void SetPressed(bool active)
        {
            if (_uuiButton == null || _isActiveProp == null || !_isActiveProp.CanWrite) return;
            try
            {
                if (_isActiveProp.CanRead)
                {
                    object current = _isActiveProp.GetValue(_uuiButton, null);
                    if (current is bool curBool && curBool == active) return;
                }

                _suppressToggleCallback = true;
                try
                {
                    _isActiveProp.SetValue(_uuiButton, active, null);
                }
                finally
                {
                    _suppressToggleCallback = false;
                }
            }
            catch
            {
            }
        }

        public static void Unregister()
        {
            if (_uuiButton != null)
            {
                try
                {
                    UnityEngine.Object.Destroy(_uuiButton.gameObject);
                }
                catch
                {
                }
                _uuiButton = null;
            }

            _isActiveProp = null;
            _suppressToggleCallback = false;
            CleanupTexture();
        }

        private static void CleanupTexture()
        {
            if (_standaloneIconTexture != null)
            {
                UnityEngine.Object.Destroy(_standaloneIconTexture);
                _standaloneIconTexture = null;
            }
        }

        private static bool TryFindEnabledUuiApi(out Type apiType)
        {
            apiType = null;
            if (!Singleton<PluginManager>.exists) return false;

            try
            {
                bool isUuiEnabled = false;
                Assembly legacyModApiAssembly = null;

                foreach (PluginManager.PluginInfo plugin in Singleton<PluginManager>.instance.GetPluginsInfo())
                {
                    if (plugin == null || !plugin.isEnabled || plugin.userModInstance == null) continue;

                    Type modType = plugin.userModInstance.GetType();
                    bool hasApiInModAssembly = modType.Assembly.GetType("UnifiedUI.API.UUIAPI", false) != null;
                    bool isUuiNamespace =
                        modType.Namespace != null &&
                        modType.Namespace.StartsWith("UnifiedUI", StringComparison.OrdinalIgnoreCase);

                    if (!isUuiNamespace && !hasApiInModAssembly) continue;

                    isUuiEnabled = true;

                    // Matches UUIHelpers.IsUUIMod: only legacy single-assembly UUI mods define UUIAPI inside
                    // userModInstance.GetType().Assembly. Modern UUI 2.2+ splits UnifiedUIMod.dll and
                    // UnifiedUILib.dll, so UUIHelpers.GetUUILib() selects the highest-version UnifiedUILib
                    // across AppDomain.CurrentDomain.
                    if (hasApiInModAssembly && legacyModApiAssembly == null)
                    {
                        legacyModApiAssembly = modType.Assembly;
                    }
                }

                if (!isUuiEnabled)
                {
                    return false;
                }

                // 1. If a UnifiedUI MainPanel is already alive in the scene (created by another mod),
                //    bind to that exact assembly so we never spawn a second duplicate UUI button/panel
                //    on top of the active one.
                apiType = FindApiTypeFromLiveMainPanel();
                if (apiType != null)
                {
                    return true;
                }

                // 2. Match UUIHelpers.GetUUILib(): if a legacy single-assembly UUI mod is active, use it.
                if (legacyModApiAssembly != null)
                {
                    apiType = legacyModApiAssembly.GetType("UnifiedUI.API.UUIAPI", false);
                    if (apiType != null)
                    {
                        return true;
                    }
                }

                // 3. Match UUIHelpers.GetUUILib(): select the highest-version UnifiedUILib assembly loaded
                //    in AppDomain.CurrentDomain rather than the first arbitrary match (which can be an
                //    older UnifiedUILib.dll bundled by another mod).
                apiType = FindLatestLoadedUuiApiType();
                return apiType != null;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PolyDistrict] Error checking UnifiedUI plugin state: " + ex.Message);
            }

            return false;
        }

        private static Type FindApiTypeFromLiveMainPanel()
        {
            UIView view = UIView.GetAView();
            if (view == null) return null;

            UIPanel[] panels = view.GetComponentsInChildren<UIPanel>(true);
            if (panels == null) return null;

            Type bestType = null;
            Version bestVersion = null;

            for (int i = 0; i < panels.Length; i++)
            {
                UIPanel panel = panels[i];
                if (panel == null) continue;

                Type panelType = panel.GetType();
                if (!string.Equals(panelType.FullName, "UnifiedUI.GUI.MainPanel", StringComparison.Ordinal))
                {
                    continue;
                }

                Assembly asm = panelType.Assembly;
                Type candidate;
                try
                {
                    candidate = asm.GetType("UnifiedUI.API.UUIAPI", false);
                }
                catch
                {
                    continue;
                }

                if (candidate == null) continue;

                AssemblyName asmName = asm.GetName();
                Version version = asmName != null ? asmName.Version : null;
                if (bestType == null || CompareVersions(version, bestVersion) > 0)
                {
                    bestType = candidate;
                    bestVersion = version;
                }
            }

            return bestType;
        }

        private static Type FindLatestLoadedUuiApiType()
        {
            Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
            Type bestType = null;
            Version bestVersion = null;
            bool bestIsUuiLibName = false;

            for (int i = 0; i < loaded.Length; i++)
            {
                Assembly asm = loaded[i];
                if (asm == null) continue;

                Type candidate;
                try
                {
                    candidate = asm.GetType("UnifiedUI.API.UUIAPI", false);
                }
                catch
                {
                    continue;
                }

                if (candidate == null) continue;

                AssemblyName asmName = asm.GetName();
                bool isUuiLibName = asmName != null && string.Equals(asmName.Name, "UnifiedUILib", StringComparison.Ordinal);
                Version version = asmName != null ? asmName.Version : null;

                if (bestType == null ||
                    (isUuiLibName && !bestIsUuiLibName) ||
                    (isUuiLibName == bestIsUuiLibName && CompareVersions(version, bestVersion) > 0))
                {
                    bestType = candidate;
                    bestVersion = version;
                    bestIsUuiLibName = isUuiLibName;
                }
            }

            return bestType;
        }

        private static int CompareVersions(Version a, Version b)
        {
            if (ReferenceEquals(a, b)) return 0;
            if (a == null) return -1;
            if (b == null) return 1;
            return a.CompareTo(b);
        }
    }
}
