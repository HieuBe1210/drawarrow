using System;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        StarRaceVictory starRaceVictory;

        void CancelStarRaceVictory()
        {
            starRaceVictory = null;
        }

        void PrepareStarRaceVictory(int previousStars, string week, bool testWin)
        {
            CancelStarRaceVictory();
            if (!StarRaceVictory.Eligible(Mode, Progress, testWin)) return;
            starRaceVictory = new StarRaceVictory(previousStars, CurrentStarRaceStars(week));
            var utc = DateTime.UtcNow;
            StarRaceCup.Enter(Progress, utc);
            starRaceVictory.SetRankings(StarRaceCup.PlayerId,
                StarRaceCup.Board(Progress, week, previousStars, utc),
                StarRaceCup.Board(Progress, week, CurrentStarRaceStars(week), utc));
            SaveStore.Save(Progress);
        }

        void UpdateStarRaceVictory(float delta)
        {
            if (starRaceVictory == null) { victoryPhase = VictoryPhase.None; return; }
            float previous = starRaceVictory.Elapsed;
            starRaceVictory.Tick(delta);
            bool climbed = starRaceVictory.BeforeRank > starRaceVictory.AfterRank && starRaceVictory.AfterRank > 0;
            if (climbed && previous < StarRaceVictory.MoveStart && starRaceVictory.Elapsed >= StarRaceVictory.MoveStart)
                Play("rank_rise", .4f);
            float landed = StarRaceVictory.MoveStart + StarRaceVictory.MoveDuration;
            if (climbed && previous < landed && starRaceVictory.Elapsed >= landed)
                Play(starRaceVictory.AfterRank <= 3 ? "rank_top3" : "rank_land", .55f);
            if (starRaceVictory.Finished) victoryPhase = VictoryPhase.None;
        }
    }
}
