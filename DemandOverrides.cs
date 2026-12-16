using System;
using Colossal.Collections;
using Game.Economy;
using Game.Simulation;
using HarmonyLib;
using Unity.Collections;
using Unity.Mathematics;

namespace FastZoningLocal
{
    // Override after the demand job completes, including the values used by spawning.
    // Writing NativeValues in a prefix raced the producer job and omitted resource demands.
    [HarmonyPatch(typeof(ResidentialDemandSystem), "OnUpdate")]
    internal static class ResidentialOverride
    {
        private static void Postfix(ResidentialDemandSystem __instance, NativeValue<int3> ___m_BuildingDemand,
            ref int3 ___m_LastBuildingDemand)
        {
            var s = FastZoningLocal.m_Setting;
            if (!FastZoningLocal.Ready || !(s.LowDemandEnabled || s.MediumDemandEnabled || s.HighDemandEnabled)) return;
            __instance.CheckedStateRef.CompleteDependency();
            int3 value = ___m_BuildingDemand.value;
            if (s.LowDemandEnabled) value.x = math.clamp(s.LowDemand, 0, 100);
            if (s.MediumDemandEnabled) value.y = math.clamp(s.MediumDemand, 0, 100);
            if (s.HighDemandEnabled) value.z = math.clamp(s.HighDemand, 0, 100);
            ___m_BuildingDemand.value = value;
            ___m_LastBuildingDemand = value;
        }
    }
    [HarmonyPatch(typeof(CommercialDemandSystem), "OnUpdate")]
    internal static class CommercialOverride
    {
        private static void Postfix(CommercialDemandSystem __instance, NativeValue<int> ___m_BuildingDemand,
            NativeArray<int> ___m_BuildingDemands, ref int ___m_LastBuildingDemand)
        {
            if (!FastZoningLocal.Ready || !FastZoningLocal.m_Setting.EnableCustomCommercialDemand) return;
            __instance.CheckedStateRef.CompleteDependency();
            int value = math.clamp(FastZoningLocal.m_Setting.CommercialBuildingDemand, 0, 100);
            ___m_BuildingDemand.value = value;
            ___m_LastBuildingDemand = value;
            for (int i = 0; i < ___m_BuildingDemands.Length; i++) ___m_BuildingDemands[i] = value;
        }
    }
    [HarmonyPatch(typeof(IndustrialDemandSystem), "OnUpdate")]
    internal static class IndustrialOverride
    {
        private static void Postfix(IndustrialDemandSystem __instance,
            NativeValue<int> ___m_IndustrialBuildingDemand, NativeValue<int> ___m_StorageBuildingDemand,
            NativeValue<int> ___m_OfficeBuildingDemand, NativeArray<int> ___m_IndustrialBuildingDemands,
            NativeArray<int> ___m_StorageBuildingDemands, ref int ___m_LastIndustrialBuildingDemand,
            ref int ___m_LastStorageBuildingDemand, ref int ___m_LastOfficeBuildingDemand)
        {
            var s = FastZoningLocal.m_Setting;
            if (!FastZoningLocal.Ready || !(s.EnableCustomIndustrialDemand || s.EnableCustomOfficeDemand)) return;
            __instance.CheckedStateRef.CompleteDependency();
            int industrial = math.clamp(s.IndustrialBuildingDemand, 0, 100);
            int office = math.clamp(s.OfficeBuildingDemand, 0, 100);
            if (s.EnableCustomIndustrialDemand)
            {
                ___m_IndustrialBuildingDemand.value = ___m_LastIndustrialBuildingDemand = industrial;
                ___m_StorageBuildingDemand.value = ___m_LastStorageBuildingDemand = industrial;
                for (int i = 0; i < ___m_StorageBuildingDemands.Length; i++) ___m_StorageBuildingDemands[i] = industrial;
            }
            if (s.EnableCustomOfficeDemand)
                ___m_OfficeBuildingDemand.value = ___m_LastOfficeBuildingDemand = office;
            var resources = ResourceIterator.GetIterator();
            while (resources.Next())
            {
                bool isOffice = EconomyUtils.IsOfficeResource(resources.resource);
                if (!(isOffice ? s.EnableCustomOfficeDemand : s.EnableCustomIndustrialDemand)) continue;
                int index = EconomyUtils.GetResourceIndex(resources.resource);
                if (index >= 0 && index < ___m_IndustrialBuildingDemands.Length)
                    ___m_IndustrialBuildingDemands[index] = isOffice ? office : industrial;
            }
        }
    }
}
