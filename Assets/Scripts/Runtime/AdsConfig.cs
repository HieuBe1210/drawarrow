using System;
using System.Collections.Generic;

namespace DrawArrow
{
    sealed class AdsConfig
    {
        static readonly Dictionary<string, object> defaults = new Dictionary<string, object>
        {
            // Remote Config keys and defaults from the base project's FirebaseManager.
            { "ads_aoa_show", true },
            { "ads_aoa_resume_game", true },
            { "ads_aoa_open_count", 1 },
            { "ads_aoa_type", 1 },
            { "ads_aoa_duration", 10 },
            { "ads_aoa_id_admob", "" },
            { "ads_aoa_id_max", "" },
            { "ads_aoa_start_level", 1 },
            { "ads_inter_shown_on_level_end", true },
            { "ads_inter_ad_break_time", 60 },
            { "ads_inter_ad_break_id_admob", "" },
            { "ads_inter_ad_break_id_max", "" },
            { "ads_inter_start_level", 1 },
            { "ads_inter_level_range", 1 },
            { "ads_inter_type", 1 },
            { "ads_inter_duration", 60 },
            { "ads_inter_first_show", 60 },
            { "ads_inter_id_admob", "" },
            { "ads_inter_id_max", "" },
            { "ads_banner_show", true },
            { "ads_banner_type", 1 },
            { "ads_banner_id_admob", "" },
            { "ads_banner_id_max", "" },
            { "ads_reward_type", 1 },
            { "ads_reward_id_admob", "" },
            { "ads_reward_id_max", "" },
            { "ads_mrec_show", true },
            { "ads_mrec_id_max", "" },
            { "ads_collapse_show", true },
            { "ads_collapse_duration", 0 },
            { "ads_collapse_start_level", 1 },
            { "ads_collapse_id_admob", "" },

            // Arrow extensions. MAX IDs above are kept separate from AdMob IDs.
            { "ads_banner_admob_type", 2 }, // 1: Banner (320x50), 2: Large Banner (320x100).
            { "ads_mrec_id", "" },
            { "ads_native_show", false },
            { "ads_native_id", "" },
        };
        readonly Dictionary<string, object> values = new Dictionary<string, object>(defaults);

        public event Action Changed;
        public Dictionary<string, object> Defaults => new Dictionary<string, object>(defaults);
        public bool Flag(string key) => (bool)values["ads_" + key];
        public int Count(string key) => (int)values["ads_" + key];
        public string Text(string key)
        {
            string value = (string)values["ads_" + key];
#if UNITY_ANDROID && !UNITY_EDITOR && !DEVELOPMENT_BUILD
            if (IsDemoUnit(value)) return "";
#endif
            return value;
        }

        internal static bool IsDemoUnit(string value) =>
            value.TrimStart().StartsWith("ca-app-pub-3940256099942544/", StringComparison.Ordinal);

        public string Unit(string format) => Text(format + "_id_admob").Trim();

        public void Apply(Func<string, object, object> read)
        {
            bool changed = false;
            foreach (var entry in defaults)
            {
                object value = read(entry.Key, entry.Value);
                if (Equals(value, values[entry.Key])) continue;
                values[entry.Key] = value;
                changed = true;
            }
            if (changed) Changed?.Invoke();
        }
    }
}
