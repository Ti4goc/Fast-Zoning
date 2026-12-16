using System;
using Colossal.UI.Binding;
using Game.Areas;
using Game.Common;
using Game.UI.InGame;
using Unity.Entities;

namespace FastZoningLocal
{
    public partial class DistrictLevelSection : InfoSectionBase
    {
        protected override string group => "FastZoningDistrict";
        protected override void Reset() { }
        protected override void OnProcess() { }
        protected override void OnUpdate()
        {
            visible = EntityManager.HasComponent<District>(selectedEntity) &&
                      !EntityManager.HasComponent<Deleted>(selectedEntity);
        }
        protected override void OnCreate()
        {
            base.OnCreate();
        }
        internal void SetDowngrade(Entity district, bool enabled)
        {
            if (district != selectedEntity || !EntityManager.HasComponent<District>(district) ||
                EntityManager.HasComponent<Deleted>(district)) return;
            var data = new DistrictDowngrade { Enabled = enabled };
            if (EntityManager.HasComponent<DistrictDowngrade>(district)) EntityManager.SetComponentData(district, data);
            else EntityManager.AddComponentData(district, data);
            FastZoningLocal.log.Info($"District {district.Index}:{district.Version} downgrade set to {enabled}");
            RequestUpdate();
            m_InfoUISystem.RequestUpdate();
            m_InfoUISystem.SetDirty();
        }
        internal void SetLimit(Entity district, int category, int value)
        {
            if (district != selectedEntity || !EntityManager.HasComponent<District>(district) ||
                EntityManager.HasComponent<Deleted>(district) || category < 0 || category > 5)
                return;
            var limits = EntityManager.HasComponent<DistrictLevelLimits>(district)
                ? EntityManager.GetComponentData<DistrictLevelLimits>(district) : DistrictLevelLimits.Default;
            limits.Set(category, Math.Max(0, Math.Min(5, value)));
            if (!EntityManager.HasComponent<DistrictLevelLimits>(district))
                EntityManager.AddComponentData(district, limits);
            else EntityManager.SetComponentData(district, limits);
            RequestUpdate();
            m_InfoUISystem.RequestUpdate();
            m_InfoUISystem.SetDirty();
        }
        public override void OnWriteProperties(IJsonWriter writer)
        {
            var limits = EntityManager.HasComponent<DistrictLevelLimits>(selectedEntity)
                ? EntityManager.GetComponentData<DistrictLevelLimits>(selectedEntity) : DistrictLevelLimits.Default;
            writer.PropertyName("district");
            writer.Write(selectedEntity);
            writer.PropertyName("limits");
            writer.ArrayBegin(6);
            for (int i = 0; i < 6; i++) writer.Write(Math.Max(0, Math.Min(5, limits.Get(i))));
            writer.ArrayEnd();
            writer.PropertyName("downgrade");
            writer.Write(EntityManager.HasComponent<DistrictDowngrade>(selectedEntity) &&
                EntityManager.GetComponentData<DistrictDowngrade>(selectedEntity).Enabled);
        }
    }
}
