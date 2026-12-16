using System;
using System.Collections.Generic;
using Game.Areas;
using Game.Buildings;
using Game.Common;
using Game.Objects;
using Game.Prefabs;
using Game.Simulation;
using Game.Tools;
using Unity.Collections;
using Unity.Entities;

namespace FastZoningLocal
{
    internal static class DistrictDowngrading
    {
        private static uint lastFrame = uint.MaxValue;

        // Use the same UnderConstruction replacement used by the game's upgrade job.
        // Only compatible prefabs are considered. Buildings without a match are left alone.
        internal static void Update(BuildingUpkeepSystem system, uint frame)
        {
            uint interval = frame >> 10;
            if (interval == lastFrame) return;
            lastFrame = interval;
            var manager = system.EntityManager;
            system.CheckedStateRef.CompleteDependency();
            using (var districts = manager.CreateEntityQuery(ComponentType.ReadOnly<DistrictDowngrade>()))
            using (var rules = districts.ToComponentDataArray<DistrictDowngrade>(Allocator.Temp))
            {
                bool enabled = false;
                foreach (var rule in rules) if (rule.Enabled) { enabled = true; break; }
                if (!enabled) return;
            }
            using (var buildings = manager.CreateEntityQuery(new EntityQueryDesc {
                All = new[] { ComponentType.ReadOnly<Building>(), ComponentType.ReadOnly<PrefabRef>(),
                    ComponentType.ReadOnly<CurrentDistrict>() },
                None = new[] { ComponentType.ReadOnly<UnderConstruction>(), ComponentType.ReadOnly<Abandoned>(),
                    ComponentType.ReadOnly<Destroyed>(), ComponentType.ReadOnly<Deleted>(), ComponentType.ReadOnly<Temp>() }
            }))
            using (var entities = buildings.ToEntityArray(Allocator.Temp))
            {
                var candidates = new List<(Entity building, Entity prefab, int limit)>();
                foreach (var building in entities)
                {
                    if ((manager.GetComponentData<Building>(building).m_Flags & Game.Buildings.BuildingFlags.Historical) != 0)
                        continue;
                    var district = manager.GetComponentData<CurrentDistrict>(building).m_District;
                    if (!manager.HasComponent<DistrictDowngrade>(district) ||
                        !manager.GetComponentData<DistrictDowngrade>(district).Enabled ||
                        !manager.HasComponent<DistrictLevelLimits>(district)) continue;
                    var prefab = manager.GetComponentData<PrefabRef>(building).m_Prefab;
                    int category = LevelRules.Category(manager, prefab);
                    if (category < 0 || category > 5) continue;
                    int limit = manager.GetComponentData<DistrictLevelLimits>(district).Get(category);
                    if (limit > 0 && manager.GetComponentData<SpawnableBuildingData>(prefab).m_Level > limit)
                        candidates.Add((building, prefab, limit));
                }
                if (candidates.Count == 0) return;
                using (var prefabs = manager.CreateEntityQuery(ComponentType.ReadOnly<SpawnableBuildingData>(),
                    ComponentType.ReadOnly<BuildingData>(), ComponentType.ReadOnly<ObjectGeometryData>()))
                using (var options = prefabs.ToEntityArray(Allocator.Temp))
                {
                    var matches = new Dictionary<(Entity, int), Entity>();
                    int changed = 0;
                    foreach (var candidate in candidates)
                    {
                        var key = (candidate.prefab, candidate.limit);
                        if (!matches.TryGetValue(key, out var replacement))
                        {
                            replacement = Find(manager, options, candidate.prefab, candidate.limit);
                            matches[key] = replacement;
                        }
                        if (replacement == Entity.Null) continue;
                        manager.AddComponentData(candidate.building, new UnderConstruction {
                            m_NewPrefab = replacement, m_Progress = byte.MaxValue
                        });
                        if (++changed >= 16) break;
                    }
                }
            }
        }

        private static Entity Find(EntityManager manager, NativeArray<Entity> options, Entity source, int limit)
        {
            if (!manager.HasComponent<BuildingData>(source) || !manager.HasComponent<ObjectGeometryData>(source))
                return Entity.Null;
            var spawn = manager.GetComponentData<SpawnableBuildingData>(source);
            var building = manager.GetComponentData<BuildingData>(source);
            float height = manager.GetComponentData<ObjectGeometryData>(source).m_Size.y;
            var access = Game.Prefabs.BuildingFlags.LeftAccess | Game.Prefabs.BuildingFlags.RightAccess;
            Entity best = Entity.Null;
            int bestLevel = 0;
            Entity fallback = Entity.Null;
            int fallbackLevel = 0;
            foreach (var option in options)
            {
                var next = manager.GetComponentData<SpawnableBuildingData>(option);
                if (next.m_ZonePrefab != spawn.m_ZonePrefab || next.m_Level > limit || next.m_Level <= bestLevel) continue;
                var data = manager.GetComponentData<BuildingData>(option);
                if (!data.m_LotSize.Equals(building.m_LotSize) || (data.m_Flags & access) != (building.m_Flags & access) ||
                    next.m_Level <= fallbackLevel) continue;
                fallback = option;
                fallbackLevel = next.m_Level;
                if (manager.GetComponentData<ObjectGeometryData>(option).m_Size.y <= height)
                {
                    best = option;
                    bestLevel = next.m_Level;
                }
            }
            return best != Entity.Null ? best : fallback;
        }
    }
}
