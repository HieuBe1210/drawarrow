using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class StarRaceVictoryValidation
    {
        [UnityEditor.MenuItem("Draw Arrow/Validate Cup Rank Animation")]
        public static void Run()
        {
            int checks = 0;
            void Check(bool value, string label) { if (!value) throw new Exception("Cup rank: " + label); checks++; }
            StarRaceStanding[] At(int rank) => new[] { new StarRaceStanding { id = "you", position = rank, stars = 20 } };
            var p = new ProgressData();
            Check(!StarRaceVictory.Eligible(GameMode.Classic, p, false), "Locked event bypasses result.");
            p.SelectedClassicIndex = 20;
            FeatureUnlocks.RecordMainWin(p, 20);
            Check(StarRaceVictory.Eligible(GameMode.Classic, p, false), "Classic clear enters event result.");
            Check(!StarRaceVictory.Eligible(GameMode.Daily, p, false), "Daily does not award weekly stars.");
            Check(!StarRaceVictory.Eligible(GameMode.ArrowSwitch, p, false), "Side modes excluded.");
            Check(!StarRaceVictory.Eligible(GameMode.Classic, p, true), "Capture/test wins excluded.");
            var result = new StarRaceVictory(17, 20);
            result.SetRankings("you", At(12331), At(12273));
            result.Tick(.1f);
            Check(!result.Waiting && !result.Finished && !result.CanContinue, "Wait ends without skipping animation.");
            result.Continue();
            Check(!result.Finished, "Early continue cannot bypass movement.");
            Check(result.DisplayRank == 12331 && result.DisplayStars == 17, "Starts from old rank/score.");
            int previousRank = result.DisplayRank;
            for (int i = 0; i < 12; i++)
            {
                result.Tick(.2f);
                Check(result.DisplayRank <= previousRank && result.DisplayRank >= 12273, "Rank counter moves monotonically to actual result.");
                previousRank = result.DisplayRank;
            }
            Check(result.DisplayRank == 12273 && result.DisplayStars == 20 && result.CanContinue,
                "Exact score and rank reached before continue.");
            result.Continue(); Check(result.Finished, "Continue finishes sequence.");
            result.SetRankings("you", At(80), At(1));
            Check(result.AfterRank == 12273, "Late data cannot replace frozen result.");
            var slow = new StarRaceVictory(20, 23);
            slow.Tick(StarRaceVictory.MaxWait - .1f);
            Check(slow.Waiting && !slow.Finished, "Bounded loading interval.");
            slow.Tick(.2f); Check(!slow.Waiting && slow.DisplayRank == 0, "Timeout uses local score, no fake rank.");
            slow.SetRankings("you", At(5), At(2));
            Check(slow.AfterRank == 0, "Response after timeout cannot restart UI.");
            slow.Tick(StarRaceVictory.Duration);
            Check(slow.Finished && slow.DisplayStars == 23, "Offline result automatically releases Win.");
            foreach (int target in new[] { 1, 3, 8, 12 })
            {
                var sample = new StarRaceVictory(20, 20);
                sample.SetRankings("you", At(8), At(target)); sample.Tick(0); sample.Tick(StarRaceVictory.Duration);
                Check(sample.DisplayRank == target && sample.Finished, "Podium, unchanged and falling ranks finish honestly.");
            }
            var first = new StarRaceVictory(0, 3);
            first.SetRankings("you", null, At(500)); first.Tick(0); first.Tick(3.8f);
            Check(first.BeforeRank == 0 && first.DisplayRank == 500 && first.Finished, "First entry has no invented previous rank.");
            var utc = new DateTime(2026, 12, 10);
            int hints = p.freeHints;
            StarRace.RecordClassicWin(p, 20, 3, utc);
            StarRace.RecordClassicWin(p, 20, 3, utc);
            Check(p.starRaceWeeks[0].stars == 3 && p.freeHints == hints, "Animation preserves best-score and reward rules.");
            // Exercise the actual GameApp result phases without a live leaderboard submission.
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            const string saveKey = "drawarrow.progress.v1";
            bool hadSave = PlayerPrefs.HasKey(saveKey); string saved = PlayerPrefs.GetString(saveKey);
            var host = new GameObject("Cup rank flow validation");
            try
            {
                var app = host.AddComponent<GameApp>(); app.Progress = p; p.sound = false;
                void Call(string name, params object[] args) => typeof(GameApp).GetMethod(name, flags).Invoke(app, args);
                bool WinVisible() => (bool)typeof(GameApp).GetProperty("WinPopupVisible", flags).GetValue(app);
                var cupField = typeof(GameApp).GetField("starRaceVictory", flags);
                app.StartGame(GameMode.Classic, 20);
                Call("CompleteWin", true);
                var flow = new StarRaceVictory(17, 20); flow.SetRankings("you", At(8), At(2)); cupField.SetValue(app, flow);
                Check(!WinVisible(), "Win hidden during celebration.");
                Call("UpdateVictory", 1.5f);
                Check(!WinVisible(), "Confetti leads to Cup before Win.");
                Call("UpdateVictory", 0f); Call("UpdateVictory", 2f);
                Check(!WinVisible(), "Win remains hidden throughout rank movement.");
                Call("UpdateVictory", 2f); Check(WinVisible(), "Finished Cup reveals Win.");
                app.StartGame(GameMode.Classic, 21);
                Check(cupField.GetValue(app) == null && !WinVisible(), "Next level clears previous sequence.");
                Call("CompleteWin", true); Call("UpdateVictory", 1.5f);
                Check(WinVisible(), "Ineligible result retains ordinary Win timing.");
                cupField.SetValue(app, new StarRaceVictory(20, 23)); Call("ReturnHome");
                Check(cupField.GetValue(app) == null && !WinVisible(), "Home cancels sequence without a stale popup.");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                if (hadSave) PlayerPrefs.SetString(saveKey, saved); else PlayerPrefs.DeleteKey(saveKey);
                PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/cup-rank-animation.json", "{\"passed\":true,\"checks\":" + checks + "}");
            Debug.Log("CUP_RANK_ANIMATION_VALIDATION_PASSED checks=" + checks);
        }
    }
}
