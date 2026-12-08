using System;
using HarmonyLib;
using UnityEngine;

namespace PolyDistrict
{
    public static class Patcher
    {
        private const string HarmonyId = "com.polydistrict.csl1";
        private static bool _patched;

        public static void PatchAll()
        {
            if (_patched) return;
            try
            {
                var harmony = new Harmony(HarmonyId);
                harmony.PatchAll(typeof(Patcher).Assembly);
                _patched = true;
                Debug.Log("[PolyDistrict] Harmony patches applied.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[PolyDistrict] Failed to apply Harmony patches: " + ex);
            }
        }

        public static void UnpatchAll()
        {
            if (!_patched) return;
            try
            {
                var harmony = new Harmony(HarmonyId);
                harmony.UnpatchAll(HarmonyId);
                _patched = false;
                Debug.Log("[PolyDistrict] Harmony patches removed.");
            }
            catch (Exception ex)
            {
                Debug.LogError("[PolyDistrict] Failed to remove Harmony patches: " + ex);
            }
        }
    }
}
