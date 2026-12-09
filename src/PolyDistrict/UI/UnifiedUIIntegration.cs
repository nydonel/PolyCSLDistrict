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
                Debug.Log("[PolyDistrict] Registered Custom Districts icon with UnifiedUI.");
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
                foreach (PluginManager.PluginInfo plugin in Singleton<PluginManager>.instance.GetPluginsInfo())
                {
                    if (plugin == null || !plugin.isEnabled || plugin.userModInstance == null) continue;

                    Type modType = plugin.userModInstance.GetType();
                    bool isUuiPlugin =
                        (modType.Namespace != null && modType.Namespace.StartsWith("UnifiedUI", StringComparison.OrdinalIgnoreCase)) ||
                        modType.Assembly.GetType("UnifiedUI.API.UUIAPI") != null;

                    if (!isUuiPlugin) continue;

                    // Locate UnifiedUI.API.UUIAPI inside this enabled UnifiedUI plugin's assemblies
                    foreach (Assembly asm in plugin.GetAssemblies())
                    {
                        if (asm == null) continue;
                        Type candidate = asm.GetType("UnifiedUI.API.UUIAPI");
                        if (candidate != null)
                        {
                            apiType = candidate;
                            return true;
                        }
                    }

                    // Fallback: UUI mod is confirmed enabled, search already-loaded assemblies
                    Assembly[] loaded = AppDomain.CurrentDomain.GetAssemblies();
                    for (int i = 0; i < loaded.Length; i++)
                    {
                        Type candidate = loaded[i] != null ? loaded[i].GetType("UnifiedUI.API.UUIAPI") : null;
                        if (candidate != null)
                        {
                            apiType = candidate;
                            return true;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[PolyDistrict] Error checking UnifiedUI plugin state: " + ex.Message);
            }

            return false;
        }
    }
}
