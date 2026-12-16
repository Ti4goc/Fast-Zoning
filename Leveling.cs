using Game.Buildings;
using Game.Common;
using Game.Objects;
using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;

namespace FastZoningLocal
{
    [HarmonyPatch(typeof(BuildingUpkeepSystem), "OnUpdate")]
    internal static class Leveling
    {
        

        // Feed the same queue as the game's DebugLevelUp command. The game selects
        // a matching prefab and performs the replacement, notifications and statistics.
        private static void Prefix(BuildingUpkeepSystem __instance, SimulationSystem ___m_SimulationSystem,
            NativeQueue<Entity> ___m_LevelupQueue)
        {
            if (FastZoningLocal.Ready)
                DistrictDowngrading.Update(__instance, ___m_SimulationSystem.frameIndex);
            if (!FastZoningLocal.Ready || !FastZoningLocal.m_Setting.EnableSuperFastLeveling)
                return;

            int batchSize = 2 * System.Math.Max(1, System.Math.Min(10, FastZoningLocal.m_Setting.LevelSpeed));
            var manager = __instance.EntityManager;
            uint frame = ___m_SimulationSystem.frameIndex;
            uint upkeepGroup = SimulationUtils.GetUpdateFrame(frame, BuildingUpkeepSystem.kUpdatesPerDay, 16);
            using (var query = manager.CreateEntityQuery(new EntityQueryDesc
            {
                All = new[] { ComponentType.ReadOnly<Building>(), ComponentType.ReadOnly<BuildingCondition>(),
                    ComponentType.ReadOnly<PrefabRef>(), ComponentType.ReadOnly<UpdateFrame>() },
                None = new[] { ComponentType.ReadOnly<ResourceNeeding>(), ComponentType.ReadOnly<UnderConstruction>(),
                    ComponentType.ReadOnly<Abandoned>(), ComponentType.ReadOnly<Destroyed>(),
                    ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() }
            }))
            {
                // Pick a different group from normal upkeep to avoid simultaneous upgrades.
                query.SetSharedComponentFilter(new UpdateFrame((upkeepGroup + 8) % 16));
                using (var entities = query.ToEntityArray(Allocator.Temp))
                {
                    if (entities.Length == 0)
                        return;
                    __instance.CheckedStateRef.CompleteDependency();
                    int start = (int)(((ulong)frame / (262144u / (uint)BuildingUpkeepSystem.kUpdatesPerDay) * (uint)batchSize) % (uint)entities.Length);
                    int queued = 0;
                    for (int i = 0; i < entities.Length && queued < batchSize; i++)
                    {
                        Entity entity = entities[(start + i) % entities.Length];
                        if ((manager.GetComponentData<Building>(entity).m_Flags & Game.Buildings.BuildingFlags.Historical) != 0)
                            continue;
                        Entity prefab = manager.GetComponentData<PrefabRef>(entity).m_Prefab;
                        if (!manager.HasComponent<SpawnableBuildingData>(prefab) ||
                            !manager.HasComponent<BuildingPropertyData>(prefab))
                            continue;
                        var spawnable = manager.GetComponentData<SpawnableBuildingData>(prefab);
                        if (spawnable.m_Level >= 5 || !manager.HasComponent<ZoneData>(spawnable.m_ZonePrefab))
                            continue;
                        if (LevelRules.AtLimit(manager, entity)) continue;
                        ___m_LevelupQueue.Enqueue(entity);
                        queued++;
                    }
                }
            }
        }
    }
}


