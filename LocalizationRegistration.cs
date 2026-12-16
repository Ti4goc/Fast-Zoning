using System.Collections.Generic;
using Colossal;
using Colossal.Localization;
using Game.SceneFlow;

namespace FastZoningLocal
{
    internal sealed class LocalizationRegistration
    {
        private sealed class Source : IDictionarySource
        {
            private readonly string locale;
            private readonly LocaleEN english;
            public Source(string locale, FastZoningSettings settings)
            {
                this.locale = locale;
                english = new LocaleEN(settings);
            }
            public IEnumerable<KeyValuePair<string, string>> ReadEntries(IList<IDictionaryEntryError> errors, Dictionary<string, int> indexCounts)
            {
                foreach (var entry in english.ReadEntries(errors, indexCounts))
                    yield return new KeyValuePair<string, string>(entry.Key, LocaleCatalog.Translate(locale, entry.Value));
            }
            public void Unload() { }
        }

        private readonly Dictionary<string, Source> sources = new Dictionary<string, Source>();
        private readonly FastZoningSettings settings;
        private LocalizationManager manager;
        public LocalizationRegistration(FastZoningSettings settings) { this.settings = settings; }
        public void Register()
        {
            manager = GameManager.instance.localizationManager;
            manager.onSupportedLocalesChanged += AddSupported;
            AddSupported();
        }
        private void AddSupported()
        {
            foreach (var locale in manager.GetSupportedLocales())
            {
                if (sources.ContainsKey(locale)) continue;
                var source = new Source(locale, settings);
                sources.Add(locale, source);
                manager.AddSource(locale, source);
            }
        }
        public void Unregister()
        {
            if (manager == null) return;
            manager.onSupportedLocalesChanged -= AddSupported;
            foreach (var entry in sources) manager.RemoveSource(entry.Key, entry.Value);
            sources.Clear();
        }
    }
}

