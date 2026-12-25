using System;
using System.Reflection;
using UnityEngine;
namespace DrawArrow.Editor
{
    public static class AudioSuiteValidation
    {
        public static void Run()
        {
            var music = Resources.Load<AudioClip>("Audio/background_loop");
            if (!music || music.channels != 1 || music.frequency != 44100 || music.length < 32)
                throw new Exception("Missing or invalid background music loop");
            string[] cues = { "common_click_soft", "arrow_click", "arrow_out_soft", "arrow_back", "arrow_tap", "arrow_collect",
                "result_pass", "result_fireworks", "result_fail", "level_start", "hint_reveal", "ice_break", "key_unlock", "combo",
                "daily_open", "daily_progress", "daily_claim", "daily_page", "cup_earned", "rank_open", "rank_rise", "rank_land",
                "rank_top3", "weekly_reward", "daily_calendar",
                "voice_good", "voice_eagle_eyes", "voice_nice", "voice_great", "voice_awesome", "voice_amazing", "voice_fantastic",
                "voice_incredible", "voice_perfect", "voice_well_done", "voice_victory" };
            var create = typeof(GameApp).Assembly.GetType("DrawArrow.CircuitAudio").GetMethod("Create", BindingFlags.NonPublic | BindingFlags.Static);
            foreach (string cue in cues)
            {
                var clip = Resources.Load<AudioClip>(cue == "arrow_out_soft" ? "Audio/arrow_release" : "Audio/Designed/" + cue);
                if (clip == null || clip.channels != 1 || clip.frequency != 44100 || clip.samples < 100)
                    throw new Exception("Invalid clip: " + cue);
                if (!ReferenceEquals(create.Invoke(null, new object[] { cue }), clip)) throw new Exception("Cue not routed: " + cue);
                clip.LoadAudioData();
                var samples = new float[clip.samples];
                if (!clip.GetData(samples, 0)) throw new Exception("Cannot decode: " + cue);
                float peak = 0;
                foreach (float sample in samples)
                {
                    if (float.IsNaN(sample) || float.IsInfinity(sample) || Math.Abs(sample) >= .99f) throw new Exception("Clipped/invalid: " + cue);
                    peak = Math.Max(peak, Math.Abs(sample));
                }
                if (peak < .01f) throw new Exception("Silent: " + cue);
            }
            DailyWinValidation.Run();
            StarRaceVictoryValidation.Run();
            Debug.Log("AUDIO_SUITE_VALIDATION_PASSED cues=" + cues.Length);
        }
    }
}
