using Colossal.Serialization.Entities;
using Game.Areas;
using Game.Buildings;
using Game.Prefabs;
using Game.Zones;
using Unity.Entities;

namespace FastZoningLocal
{
    // Kept separate from DistrictLevelLimits so older saves retain their limits.
    public struct DistrictDowngrade : IComponentData, ISerializable
    {
        public bool Enabled;
        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        { writer.Write(Enabled); }
        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        { reader.Read(out Enabled); }
    }

    // Entity-owned data is serialized with the city, so renamed and deleted districts
    // cannot inherit another city's rules.
    public struct DistrictLevelLimits : IComponentData, ISerializable
    {
        public int Low, Medium, High, Commercial, Industrial, Office;
        public static DistrictLevelLimits Default => new DistrictLevelLimits
            { Low = 5, Medium = 5, High = 5, Commercial = 5, Industrial = 5, Office = 5 };
        public int Get(int category)
        {
            switch (category)
            {
                case 0: return Low;
                case 1: return Medium;
                case 2: return High;
                case 3: return Commercial;
                case 4: return Industrial;
                default: return Office;
            }
        }
        public void Set(int category, int value)
        {
            switch (category)
            {
                case 0: Low = value; break;
                case 1: Medium = value; break;
                case 2: High = value; break;
                case 3: Commercial = value; break;
                case 4: Industrial = value; break;
                case 5: Office = value; break;
            }
        }
        public void Serialize<TWriter>(TWriter writer) where TWriter : IWriter
        {
            writer.Write(Low); writer.Write(Medium); writer.Write(High);
            writer.Write(Commercial); writer.Write(Industrial); writer.Write(Office);
        }
        public void Deserialize<TReader>(TReader reader) where TReader : IReader
        {
            reader.Read(out Low); reader.Read(out Medium); reader.Read(out High);
            reader.Read(out Commercial); reader.Read(out Industrial); reader.Read(out Office);
        }
    }

    internal static class LevelRules
    {
        public static int Category(EntityManager manager, Entity prefab)
        {
            if (!manager.HasComponent<SpawnableBuildingData>(prefab)) return -1;
            var zone = manager.GetComponentData<SpawnableBuildingData>(prefab).m_ZonePrefab;
            if (!manager.HasComponent<ZoneData>(zone)) return -1;
            var data = manager.GetComponentData<ZoneData>(zone);
            if (data.IsOffice()) return 5;
            if (data.m_AreaType == Game.Zones.AreaType.Commercial) return 3;
            if (data.m_AreaType == Game.Zones.AreaType.Industrial) return 4;
            if (data.m_AreaType != Game.Zones.AreaType.Residential || !manager.HasComponent<ZonePropertiesData>(zone)) return -1;
            return (int)PropertyUtils.GetZoneDensity(data, manager.GetComponentData<ZonePropertiesData>(zone));
        }

        public static bool AtLimit(EntityManager manager, Entity building)
        {
            if (!manager.HasComponent<CurrentDistrict>(building) || !manager.HasComponent<PrefabRef>(building))
                return false;
            var district = manager.GetComponentData<CurrentDistrict>(building).m_District;
            if (!manager.HasComponent<DistrictLevelLimits>(district)) return false;
            var prefab = manager.GetComponentData<PrefabRef>(building).m_Prefab;
            int category = Category(manager, prefab);
            if (category < 0 || category > 5) return false;
            int limit = manager.GetComponentData<DistrictLevelLimits>(district).Get(category);
            return limit > 0 && manager.GetComponentData<SpawnableBuildingData>(prefab).m_Level >= limit;
        }
    }
}


