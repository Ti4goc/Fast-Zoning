// Modified for Fast Zoning: leveling runs in Leveling.cs.
using Game.Simulation;
using Unity.Mathematics;
using Colossal.Collections;
using HarmonyLib;

namespace FastZoningLocal
{
    // Super Fast Building
    [HarmonyPatch(typeof(ZoneSpawnSystem), "OnUpdate")]
    public class ZoneSpawnSystemPatch
    {
        static void Prefix(ZoneSpawnSystem __instance)
        {
            if (!FastZoningLocal.Ready)
                return;

            bool target = FastZoningLocal.m_Setting.EnableSuperFastBuild &&
                !(FastZoningLocal.m_Setting.LowDemandEnabled || FastZoningLocal.m_Setting.MediumDemandEnabled ||
                  FastZoningLocal.m_Setting.HighDemandEnabled || FastZoningLocal.m_Setting.EnableCustomCommercialDemand ||
                  FastZoningLocal.m_Setting.EnableCustomIndustrialDemand || FastZoningLocal.m_Setting.EnableCustomOfficeDemand);
            if (__instance.debugFastSpawn != target)
            {
                FastZoningLocal.log.Info($"[{nameof(FastZoningLocal)}] Fast Building update: {__instance.debugFastSpawn} → {target}");
                __instance.debugFastSpawn = target;
            }
        }
    }

    // Fast Area-Prop Spawning
    [HarmonyPatch(typeof(AreaSpawnSystem), "OnUpdate")]
    public class AreaSpawnSystemPatch
    {
        static void Prefix(AreaSpawnSystem __instance)
        {
            if (!FastZoningLocal.Ready)
                return;

            bool target = FastZoningLocal.m_Setting.EnableSuperFastAreaPropSpawning;
            if (__instance.debugFastSpawn != target)
            {
                FastZoningLocal.log.Info($"[{nameof(FastZoningLocal)}] Fast Area-Prop update: {__instance.debugFastSpawn} → {target}");
                __instance.debugFastSpawn = target;
            }
        }
    }


}
