using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using Game;
using Game.Buildings;
using Game.Common;
using Game.Objects;
using Game.Prefabs;
using Game.Zones;
using Game.Simulation;
using HarmonyLib;
using Unity.Collections;
using Unity.Entities;
using Unity.Jobs;

namespace FastZoningLocal
{
    [HarmonyPatch(typeof(BuildingUpkeepSystem), "OnUpdate")]
    internal static class DistrictLevelGuard
    {
        private static readonly AccessTools.FieldRef<BuildingUpkeepSystem, NativeQueue<Entity>> Queue =
            AccessTools.FieldRefAccess<BuildingUpkeepSystem, NativeQueue<Entity>>("m_LevelupQueue");

        // Insert between resource delivery completion and the game's level-up job.
        // This covers both natural and mod-requested upgrades before prefab replacement.
        private static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> instructions)
        {
            int matches = 0;
            foreach (var instruction in instructions)
            {
                var method = instruction.operand as MethodInfo;
                if (method != null && method.IsGenericMethod && method.Name == "Schedule" &&
                    method.GetGenericArguments()[0].Name == "LevelupJob")
                {
                    yield return new CodeInstruction(OpCodes.Ldarg_0);
                    instruction.operand = typeof(DistrictLevelGuard).GetMethod(nameof(Schedule),
                        BindingFlags.Static | BindingFlags.NonPublic).MakeGenericMethod(method.GetGenericArguments()[0]);
                    matches++;
                }
                yield return instruction;
            }
            if (matches != 1) throw new InvalidOperationException("District limits: level-up scheduling point changed.");
        }

        private static JobHandle Schedule<T>(T job, JobHandle dependencies, BuildingUpkeepSystem system)
            where T : struct, IJob
        {
            dependencies.Complete();
            var queue = Queue(system);
            int count = queue.Count;
            for (int i = 0; i < count; i++)
            {
                Entity building = queue.Dequeue();
                if (system.EntityManager.Exists(building) && !LevelRules.AtLimit(system.EntityManager, building))
                    queue.Enqueue(building);
            }
            return job.Schedule(dependencies);
        }
    }

    [HarmonyPatch(typeof(BuildingConstructionSystem), "OnUpdate")]
    internal static class ConstructionSpeed
    {
        private static void Prefix(BuildingConstructionSystem __instance, ZoneSpawnSystem ___m_ZoneSpawnSystem,
            SimulationSystem ___m_SimulationSystem, out bool __state)
        {
            __state = ___m_ZoneSpawnSystem.debugFastSpawn;
            if (!FastZoningLocal.Ready) return;
            var settings = FastZoningLocal.m_Setting;
            if (!settings.EnableSuperFastBuild) return;
            bool instant = settings.BuildSpeed >= 10;
            // Keep the game's cranes, completion and prefab replacement pipeline.
            ___m_ZoneSpawnSystem.debugFastSpawn = false;
            int extra = Math.Max(1, Math.Min(10, FastZoningLocal.m_Setting.BuildSpeed)) - 1;
            if (extra == 0 && !instant) return;
            var manager = __instance.EntityManager;
            __instance.CheckedStateRef.CompleteDependency();
            using (var query = manager.CreateEntityQuery(new EntityQueryDesc {
                All = new[] { ComponentType.ReadWrite<UnderConstruction>(), ComponentType.ReadOnly<Building>() },
                None = new[] { ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Game.Tools.Temp>() }
            }))
            using (var entities = query.ToEntityArray(Allocator.Temp))
            {
                uint frame = ___m_SimulationSystem.frameIndex;
                foreach (var entity in entities)
                {
                    var data = manager.GetComponentData<UnderConstruction>(entity);
                    if (instant && manager.HasComponent<PrefabRef>(entity))
                    {
                        var prefab = manager.GetComponentData<PrefabRef>(entity).m_Prefab;
                        if (manager.HasComponent<SpawnableBuildingData>(prefab) &&
                            manager.HasComponent<ZoneData>(manager.GetComponentData<SpawnableBuildingData>(prefab).m_ZonePrefab))
                        {
                            if (data.m_Progress < 100)
                            {
                                data.m_Progress = 100;
                                manager.SetComponentData(entity, data);
                            }
                            continue;
                        }
                    }
                    if (!settings.EnableSuperFastBuild) continue;
                    if (data.m_Progress == 0 || data.m_Progress >= 100 || data.m_Speed == 0) continue;
                    uint phase = (frame >> 6) + data.m_Speed;
                    uint step = (uint)((((ulong)phase + 1) * data.m_Speed) >> 7) - (uint)(((ulong)phase * data.m_Speed) >> 7);
                    data.m_Progress = (byte)Math.Min(100, data.m_Progress + step * extra);
                    manager.SetComponentData(entity, data);
                }
            }
        }
        private static Exception Finalizer(Exception __exception, ZoneSpawnSystem ___m_ZoneSpawnSystem, bool __state)
        {
            ___m_ZoneSpawnSystem.debugFastSpawn = __state;
            return __exception;
        }
    }
}

