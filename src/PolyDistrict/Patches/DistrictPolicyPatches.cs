using System;
using ColossalFramework;
using ColossalFramework.IO;
using HarmonyLib;
using PolyDistrict.Managers;
using PolyDistrict.UI;
using UnityEngine;

namespace PolyDistrict.Patches
{
    /// <summary>
    /// Harmony patches wiring standalone custom zone policies into Cities: Skylines simulation
    /// without altering native m_districtGrid or vanilla DistrictManager serialization.
    /// </summary>
    public static class DistrictPolicyPatches
    {
        [ThreadStatic]
        private static bool _inGetDistrict;

        [HarmonyPatch(typeof(DistrictManager), "GetDistrict", new[] { typeof(Vector3) })]
        private static class DistrictManager_GetDistrict_Patch
        {
            [HarmonyPrefix]
            private static bool Prefix(DistrictManager __instance, Vector3 worldPos, ref byte __result)
            {
                if (_inGetDistrict || !VirtualPolicySlotManager.Instance.HasActivePolicies)
                {
                    return true;
                }

                byte baseNative;
                _inGetDistrict = true;
                try
                {
                    baseNative = __instance.GetDistrict(worldPos);
                }
                finally
                {
                    _inGetDistrict = false;
                }

                if (VirtualPolicySlotManager.Instance.TryResolveVirtualSlot(__instance, worldPos, baseNative, out byte vSlot))
                {
                    __result = vSlot;
                    return false;
                }

                __result = baseNative;
                return false;
            }
        }

        [HarmonyPatch(typeof(DistrictManager.Data), "Serialize", new[] { typeof(DataSerializer) })]
        private static class DistrictManager_Data_Serialize_Patch
        {
            [HarmonyPrefix]
            private static void Prefix()
            {
                DistrictManager dm = Singleton<DistrictManager>.exists ? Singleton<DistrictManager>.instance : null;
                VirtualPolicySlotManager.Instance.SuspendForSerialization(dm);
                ParkPolicySyncManager.Instance.SuspendForSerialization(dm);
            }

            [HarmonyFinalizer]
            private static void Finalizer()
            {
                DistrictManager dm = Singleton<DistrictManager>.exists ? Singleton<DistrictManager>.instance : null;
                VirtualPolicySlotManager.Instance.RestoreAfterSerialization(dm);
                ParkPolicySyncManager.Instance.RestoreAfterSerialization(dm);
            }
        }

        [HarmonyPatch(typeof(DistrictManager), "CreateDistrict")]
        private static class DistrictManager_CreateDistrict_Patch
        {
            [HarmonyPrefix]
            private static void Prefix(DistrictManager __instance)
            {
                VirtualPolicySlotManager.Instance.OnBeforeNativeCreateDistrict(__instance);
            }

            [HarmonyPostfix]
            private static void Postfix(bool __result, byte district)
            {
                if (__result)
                {
                    VirtualPolicySlotManager.Instance.OnAfterNativeCreateDistrict(district);
                }
            }
        }

        [HarmonyPatch(typeof(DistrictManager), "SimulationStepImpl", new[] { typeof(int) })]
        private static class DistrictManager_SimulationStepImpl_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(DistrictManager __instance, int subStep)
            {
                VirtualPolicySlotManager.Instance.StepVirtualSlots(__instance, subStep);
            }
        }

        [HarmonyPatch(typeof(BuildingManager), "CreateBuilding")]
        private static class BuildingManager_CreateBuilding_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(bool __result, ushort building, Vector3 position)
            {
                if (__result && building != 0)
                {
                    ZoneBuildingRegistry.Instance.OnBuildingCreated(building, position);
                }
            }
        }

        [HarmonyPatch(typeof(BuildingManager), "ReleaseBuilding", new[] { typeof(ushort) })]
        private static class BuildingManager_ReleaseBuilding_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(ushort building)
            {
                if (building != 0)
                {
                    ZoneBuildingRegistry.Instance.OnBuildingReleased(building);
                }
            }
        }

        [HarmonyPatch(typeof(WorldInfoPanel), "SetTarget", new[] { typeof(Vector3), typeof(InstanceID) })]
        private static class WorldInfoPanel_SetTargetPos_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(WorldInfoPanel __instance, InstanceID id)
            {
                if (__instance is BuildingWorldInfoPanel bp && id.Building != 0)
                {
                    BuildingInfoPolicyOverlay.OnBuildingPanelTarget(bp, id.Building);
                }
            }
        }

        [HarmonyPatch(typeof(WorldInfoPanel), "SetTarget", new[] { typeof(InstanceID) })]
        private static class WorldInfoPanel_SetTarget_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(WorldInfoPanel __instance, InstanceID id)
            {
                if (__instance is BuildingWorldInfoPanel bp && id.Building != 0)
                {
                    BuildingInfoPolicyOverlay.OnBuildingPanelTarget(bp, id.Building);
                }
            }
        }

        [HarmonyPatch(typeof(WorldInfoPanel), "OnHide")]
        private static class WorldInfoPanel_OnHide_Patch
        {
            [HarmonyPostfix]
            private static void Postfix(WorldInfoPanel __instance)
            {
                if (__instance is BuildingWorldInfoPanel bp)
                {
                    BuildingInfoPolicyOverlay.OnBuildingPanelHidden(bp);
                }
            }
        }
    }
}
