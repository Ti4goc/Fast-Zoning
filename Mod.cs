// Modified for Fast Zoning: independent identity and owner-scoped teardown.
using Colossal.IO.AssetDatabase;
using Colossal.Logging;
using Game;
using Game.Modding;
using Game.Simulation;
using Game.SceneFlow;
using HarmonyLib;

namespace FastZoningLocal
{
    public class FastZoningLocal : IMod
    {

        private Harmony m_Harmony;
        private LocalizationRegistration m_Localization;
        public static ILog log = LogManager.GetLogger($"{nameof(FastZoningLocal)}.{nameof(FastZoningLocal)}").SetShowsErrorsInUI(false);
        public static FastZoningSettings m_Setting;
        public static bool Ready = false;

        public void OnLoad(UpdateSystem updateSystem)
        {
            log.Info("Fast Zoning 2.4.30 loading");


            if (GameManager.instance.modManager.TryGetExecutableAsset(this, out var asset))
                log.Info($"Current mod asset at {asset.path}");

            log.Info($"[{nameof(FastZoningLocal)}] {nameof(OnLoad)} Injecting Harmony Patches.");
            m_Harmony = new Harmony("local.csii.fastzoning");
            m_Harmony.PatchAll();

            var defaults = new FastZoningSettings(this);
            m_Setting = new FastZoningSettings(this);
            
            AssetDatabase.global.LoadSettings(nameof(FastZoningLocal), m_Setting, defaults);
            m_Setting.MigrateResidentialDemand();
            m_Setting.MigrateInstantConstruction();
            m_Setting.RegisterInOptionsUI();
            log.Info($"[{nameof(FastZoningLocal)}] {nameof(OnLoad)} finished loading settings.");

            m_Localization = new LocalizationRegistration(m_Setting);
            m_Localization.Register();

            Unity.Entities.World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<Game.UI.InGame.SelectedInfoUISystem>()
                .AddMiddleSection(Unity.Entities.World.DefaultGameObjectInjectionWorld.GetOrCreateSystemManaged<DistrictLevelSection>());
            updateSystem.UpdateAt<ToolbarUISystem>(SystemUpdatePhase.UIUpdate);
            updateSystem.UpdateAt<FreeParkExperienceSystem>(SystemUpdatePhase.GameSimulation);
            updateSystem.UpdateAfter<FreeParkExperienceSystem, AreaVisitorEventSystem>(
                SystemUpdatePhase.GameSimulation);
            Ready = true;

        }

        public void OnDispose()
        {
            log.Info(nameof(OnDispose));
            Ready = false;
            m_Localization?.Unregister();
            m_Harmony.UnpatchAll(m_Harmony.Id);
            if (m_Setting != null)
            {
                m_Setting.UnregisterInOptionsUI();
                m_Setting = null;
            }
        }
    }
}




