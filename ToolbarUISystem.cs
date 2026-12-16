using System;
using Colossal.UI.Binding;
using Game.UI;
using Game.Simulation;
using Unity.Entities;

namespace FastZoningLocal
{
    public partial class ToolbarUISystem : UISystemBase
    {
        private const string Group = nameof(FastZoningLocal);
        private ValueBinding<bool> panelOpen;

        protected override void OnCreate()
        {
            base.OnCreate();
            AddBinding(new ValueBinding<int>(Group, "districtProtocol", 225));
            AddBinding(panelOpen = new ValueBinding<bool>(Group, "panelOpen", false));
            AddBinding(new TriggerBinding<bool>(Group, "setPanelOpen", open => panelOpen.Update(open)));
            AddBinding(new TriggerBinding<Entity, int, int>(Group, "setDistrictLimit",
                (district, category, value) => World.GetExistingSystemManaged<DistrictLevelSection>()?.SetLimit(district, category, value)));
            AddBinding(new TriggerBinding<Entity, bool>(Group, "setDistrictDowngrade",
                (district, enabled) => World.GetExistingSystemManaged<DistrictLevelSection>()?.SetDowngrade(district, enabled)));

            Bind("build", s => s.EnableSuperFastBuild, (s, v) => s.EnableSuperFastBuild = v);
            Bind("level", s => s.EnableSuperFastLeveling, (s, v) => s.EnableSuperFastLeveling = v);
            Bind("props", s => s.EnableSuperFastAreaPropSpawning, (s, v) => s.EnableSuperFastAreaPropSpawning = v);
            Bind("low", s => s.LowDemandEnabled, (s, v) => s.LowDemandEnabled = v);
            Bind("medium", s => s.MediumDemandEnabled, (s, v) => s.MediumDemandEnabled = v);
            Bind("high", s => s.HighDemandEnabled, (s, v) => s.HighDemandEnabled = v);
            Bind<int>("buildSpeed", s => s.BuildSpeed, (s, v) => s.BuildSpeed = Math.Max(1, Math.Min(10, v)));
            Bind<int>("levelSpeed", s => s.LevelSpeed, (s, v) => s.LevelSpeed = Math.Max(1, Math.Min(10, v)));
            Bind("shops", s => s.EnableCustomCommercialDemand, (s, v) => s.EnableCustomCommercialDemand = v);
            Bind("industry", s => s.EnableCustomIndustrialDemand, (s, v) => s.EnableCustomIndustrialDemand = v);
            Bind("offices", s => s.EnableCustomOfficeDemand, (s, v) => s.EnableCustomOfficeDemand = v);
            BindDemand("lowValue", s => s.LowDemand, (s, v) => s.LowDemand = v);
            BindDemand("mediumValue", s => s.MediumDemand, (s, v) => s.MediumDemand = v);
            BindDemand("highValue", s => s.HighDemand, (s, v) => s.HighDemand = v);
            BindDemand("shopsValue", s => s.CommercialBuildingDemand, (s, v) => s.CommercialBuildingDemand = v);
            BindDemand("industryValue", s => s.IndustrialBuildingDemand, (s, v) => s.IndustrialBuildingDemand = v);
            BindDemand("officesValue", s => s.OfficeBuildingDemand, (s, v) => s.OfficeBuildingDemand = v);
            string[] categories = { "low", "medium", "high", "shops", "industry", "offices" };
            for (int i = 0; i < categories.Length; i++)
            {
                int category = i;
                AddUpdateBinding(new GetterValueBinding<int>(Group, categories[i] + "Auto", () => ReadAutoDemand(category)));
            }
        }

        private int ReadAutoDemand(int category)
        {
            if (!FastZoningLocal.Ready || !panelOpen.value || !World.IsCreated) return 0;
            int value;
            if (category < 3)
            {
                var residential = World.GetExistingSystemManaged<ResidentialDemandSystem>();
                if (residential == null) return 0;
                var demand = residential.buildingDemand;
                value = category == 0 ? demand.x : category == 1 ? demand.y : demand.z;
            }
            else if (category == 3)
            {
                var commercial = World.GetExistingSystemManaged<CommercialDemandSystem>();
                if (commercial == null) return 0;
                value = commercial.buildingDemand;
            }
            else
            {
                var industrial = World.GetExistingSystemManaged<IndustrialDemandSystem>();
                if (industrial == null) return 0;
                value = category == 4 ? industrial.industrialBuildingDemand : industrial.officeBuildingDemand;
            }
            return Math.Max(0, Math.Min(100, value));
        }

        private void Bind<T>(string key, Func<FastZoningSettings, T> read, Action<FastZoningSettings, T> write)
        {
            AddUpdateBinding(new GetterValueBinding<T>(Group, key, () => read(FastZoningLocal.m_Setting)));
            AddBinding(new TriggerBinding<T>(Group, "set." + key, value =>
            {
                var settings = FastZoningLocal.m_Setting;
                if (!FastZoningLocal.Ready || Equals(read(settings), value))
                    return;
                write(settings, value);
                settings.ApplyAndSave();
            }));
        }

        private void BindDemand(string key, Func<FastZoningSettings, int> read, Action<FastZoningSettings, int> write)
        {
            Bind<int>(key, read, (settings, value) => write(settings, Math.Max(0, Math.Min(100, value))));
        }
    }
}
