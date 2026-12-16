// Modified for Fast Zoning: separate defaults from persistence and use an independent settings file.
using Colossal;
using Colossal.IO.AssetDatabase;
using Game.Modding;
using Game.Settings;
using Game.UI;
using System.Collections.Generic;

namespace FastZoningLocal
{
    [FileLocation(nameof(FastZoningLocal))]
    [SettingsUITabOrder(GeneralSettingsTab, LegacySettingsTab, InfoTab)]
    [SettingsUIGroupOrder(GeneralSettingsGroup, ResidentialSettingsGroup, CommercialSettingsGroup, IndustrialSettingsGroup, OfficeSettingsGroup, InfoGroup)]
    [SettingsUIShowGroupName(ResidentialSettingsGroup, CommercialSettingsGroup, IndustrialSettingsGroup, OfficeSettingsGroup)]
    public class FastZoningSettings : ModSetting
    {
        public const string GeneralSettingsTab = "GeneralSettingsTab";
        public const string GeneralSettingsGroup = "GeneralSettingsGroup";
        public const string LegacySettingsTab = "LegacySettingsTab";
        public const string ResidentialSettingsGroup = "ResidentialSettingsGroup";
        public const string CommercialSettingsGroup = "CommercialSettingsGroup";
        public const string IndustrialSettingsGroup = "IndustrialSettingsGroup";
        public const string OfficeSettingsGroup = "OfficeSettingsGroup";
        public const string InfoTab = "InfoTab";
        public const string InfoGroup = "InfoGroup";

        public FastZoningSettings(IMod mod) : base(mod)
        {
            SetDefaults();
        }

        [SettingsUIHidden] public bool SplitResidentialDemand { get; set; }
        [SettingsUIHidden] public bool LowDemandEnabled { get; set; }
        [SettingsUIHidden] public bool MediumDemandEnabled { get; set; }
        [SettingsUIHidden] public bool HighDemandEnabled { get; set; }
        [SettingsUIHidden] public int LowDemand { get; set; } = 100;
        [SettingsUIHidden] public int MediumDemand { get; set; } = 100;
        [SettingsUIHidden] public int HighDemand { get; set; } = 100;
        [SettingsUIHidden] public int BuildSpeed { get; set; } = 5;
        [SettingsUIHidden] public bool InstantConstruction { get; set; }

        public void MigrateInstantConstruction()
        {
            if (!InstantConstruction && BuildSpeed <= 10) return;
            if (InstantConstruction) EnableSuperFastBuild = true;
            BuildSpeed = 10;
            InstantConstruction = false;
            ApplyAndSave();
        }
        [SettingsUIHidden] public int LevelSpeed { get; set; } = 3;

        public void MigrateResidentialDemand()
        {
            if (SplitResidentialDemand) return;
            LowDemandEnabled = MediumDemandEnabled = HighDemandEnabled = EnableCustomResidentialDemand;
            LowDemand = MediumDemand = HighDemand = HomeBuildingDemand;
            SplitResidentialDemand = true;
        }

        public override void Apply()
        {
            log.Info($"[{nameof(FastZoningLocal)}] Applying settings.");
            base.Apply();
        }

        [SettingsUISection(GeneralSettingsTab, GeneralSettingsGroup)]
        public bool EnableSuperFastBuild { get; set; }

        [SettingsUISection(GeneralSettingsTab, GeneralSettingsGroup)]
        public bool EnableSuperFastLeveling { get; set; }

        [SettingsUISection(GeneralSettingsTab, GeneralSettingsGroup)]
        public bool EnableSuperFastAreaPropSpawning { get; set; }

        [SettingsUISection(LegacySettingsTab, ResidentialSettingsGroup)]
        public bool EnableCustomResidentialDemand { get; set; }

        [SettingsUISlider(min = 0, max = 100, step = 1, scalarMultiplier = 1, unit = Unit.kPercentage)]
        [SettingsUISection(LegacySettingsTab, ResidentialSettingsGroup)]
        public int HomeBuildingDemand { get; set; }



        [SettingsUISection(LegacySettingsTab, CommercialSettingsGroup)]
        public bool EnableCustomCommercialDemand { get; set; }

        [SettingsUISlider(min = 0, max = 100, step = 1, scalarMultiplier = 1, unit = Unit.kPercentage)]
        [SettingsUISection(LegacySettingsTab, CommercialSettingsGroup)]
        public int CommercialBuildingDemand { get; set; }



        [SettingsUISection(LegacySettingsTab, IndustrialSettingsGroup)]
        public bool EnableCustomIndustrialDemand { get; set; }

        [SettingsUISlider(min = 0, max = 100, step = 1, scalarMultiplier = 1, unit = Unit.kPercentage)]
        [SettingsUISection(LegacySettingsTab, IndustrialSettingsGroup)]
        public int IndustrialBuildingDemand { get; set; }



        [SettingsUISection(LegacySettingsTab, OfficeSettingsGroup)]
        public bool EnableCustomOfficeDemand { get; set; }

        [SettingsUISlider(min = 0, max = 100, step = 1, scalarMultiplier = 1, unit = Unit.kPercentage)]
        [SettingsUISection(LegacySettingsTab, OfficeSettingsGroup)]
        public int OfficeBuildingDemand { get; set; }


        [SettingsUISection(InfoTab, InfoGroup)]
        public string Mod => "Fast Zoning";

        [SettingsUISection(InfoTab, InfoGroup)]
        public string Version => "2.1.0";

        [SettingsUISection(InfoTab, InfoGroup)]
        public string Developer => "TitanGod_";

        [SettingsUIButton]
        [SettingsUISection(InfoTab, InfoGroup)]
        public bool Button
        {
            set
            {
                SetDefaults();
                ApplyAndSave();
            }
        }


        public override void SetDefaults()
        {
            log.Info($"[{nameof(FastZoningLocal)}] FastZoningSettings default values.");
            SplitResidentialDemand = false;
            LowDemandEnabled = MediumDemandEnabled = HighDemandEnabled = false;
            LowDemand = MediumDemand = HighDemand = 100;
            BuildSpeed = 5;
            InstantConstruction = false;
            LevelSpeed = 3;
            CommercialBuildingDemand = 100;
            IndustrialBuildingDemand = 100;
            OfficeBuildingDemand = 100;
            HomeBuildingDemand = 100;

            EnableCustomResidentialDemand = false;
            EnableCustomCommercialDemand = false;
            EnableCustomOfficeDemand = false;
            EnableCustomIndustrialDemand = false;
            EnableSuperFastBuild = true;
            EnableSuperFastLeveling = false;
            EnableSuperFastAreaPropSpawning = false;
            
        }


    }

    public class LocaleEN : IDictionarySource
    {
        private readonly FastZoningSettings m_Setting;
        public LocaleEN(FastZoningSettings setting)
        {
            m_Setting = setting;
        }
        public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
        {
            return new Dictionary<string, string>
            {
                { m_Setting.GetSettingsLocaleID(), "Fast Zoning" },

                { m_Setting.GetOptionTabLocaleID(nameof(FastZoningSettings.GeneralSettingsTab)), "General Settings" },
                { m_Setting.GetOptionTabLocaleID(nameof(FastZoningSettings.LegacySettingsTab)), "Legacy Settings" },
                { m_Setting.GetOptionTabLocaleID(nameof(FastZoningSettings.InfoTab)), "Info" },

                { m_Setting.GetOptionGroupLocaleID(nameof(FastZoningSettings.GeneralSettingsGroup)), "General Settings" },
                { m_Setting.GetOptionGroupLocaleID(nameof(FastZoningSettings.ResidentialSettingsGroup)), "Residential Settings" },
                { m_Setting.GetOptionGroupLocaleID(nameof(FastZoningSettings.CommercialSettingsGroup)), "Commercial Settings" },
                { m_Setting.GetOptionGroupLocaleID(nameof(FastZoningSettings.IndustrialSettingsGroup)), "Industrial Settings" },
                { m_Setting.GetOptionGroupLocaleID(nameof(FastZoningSettings.OfficeSettingsGroup)), "Office Settings" },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.EnableSuperFastBuild)), "Use Super Fast Building" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.EnableSuperFastBuild)), "All types of zoned property will be built almost instantly. Disable to return to regular gameplay building speed." },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.EnableSuperFastLeveling)), "Use Fast Leveling" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.EnableSuperFastLeveling)), "Periodically upgrade eligible zoned buildings in small batches. A matching next-level building must exist. Buildings already waiting for materials finish their current delivery normally." },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.EnableSuperFastAreaPropSpawning)), "Use Fast Area-Prop Spawning" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.EnableSuperFastAreaPropSpawning)), "Specialized industry areas will spawn props at a faster rate (The game supports area-props in vegetable, livestock, stone, coal, ore, & oil industry areas). Disable to return to regular gameplay spawning speed." },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.EnableCustomResidentialDemand)), "Use Custom Household Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.EnableCustomResidentialDemand)), "Sets the zone's demand level to your selected percentage. Turn off to use game calculations." },
                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.HomeBuildingDemand)), "Household Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.HomeBuildingDemand)), "Adjust the demand percentage for Household Buildings" },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.EnableCustomCommercialDemand)), "Use Custom Commercial Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.EnableCustomCommercialDemand)), "Sets the zone's demand level to your selected percentage. Turn off to use game calculations." },
                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.CommercialBuildingDemand)), "Commercial Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.CommercialBuildingDemand)), "Adjust the demand percentage for Commercial Buildings" },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.EnableCustomOfficeDemand)), "Use Custom Office Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.EnableCustomOfficeDemand)), "Sets the zone's demand level to your selected percentage. Turn off to use game calculations." },
                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.OfficeBuildingDemand)), "Office Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.OfficeBuildingDemand)), "Adjust the demand percentage for Office Buildings" },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.EnableCustomIndustrialDemand)), "Use Custom Industrial Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.EnableCustomIndustrialDemand)), "Sets the zone's demand level to your selected percentage. Turn off to use game calculations." },
                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.IndustrialBuildingDemand)), "Industrial Building Demand" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.IndustrialBuildingDemand)), "Adjust the demand percentage for Industrial Buildings" },

                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.Mod)), "Mod" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.Mod)), "" },
                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.Version)), "Version" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.Version)), "" },
                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.Developer)), "Developer" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.Developer)), "" },
                { m_Setting.GetOptionLabelLocaleID(nameof(FastZoningSettings.Button)), "Reset All" },
                { m_Setting.GetOptionDescLocaleID(nameof(FastZoningSettings.Button)), "Reset all settings to default values." },


            };
        }

        public void Unload()
        {

        }
    }
}








