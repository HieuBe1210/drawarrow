using System;
using UnityEngine;

namespace DrawArrow
{
    public sealed class StarRaceStanding
    {
        public string id, name;
        public int position, stars, avatar;
    }

    // A result snapshot is frozen when the animation starts. Late network replies
    // must never restart the animation or delay the Win popup.
    public sealed class StarRaceVictory
    {
        public const float MaxWait = 2.5f, MoveStart = .55f, MoveDuration = 1.8f, Duration = 3.8f;
        public readonly int previousStars, stars;
        public StarRaceStanding[] Before { get; private set; } = Array.Empty<StarRaceStanding>();
        public StarRaceStanding[] After { get; private set; } = Array.Empty<StarRaceStanding>();
        public string PlayerId { get; private set; }
        public int BeforeRank { get; private set; }
        public int AfterRank { get; private set; }
        public float Elapsed { get; private set; }
        public bool Waiting { get; private set; } = true;
        public bool Finished { get; private set; }
        bool ready;
        float waited;

        public StarRaceVictory(int previousStars, int stars)
        {
            this.previousStars = previousStars;
            this.stars = stars;
        }

        public static bool Eligible(GameMode mode, ProgressData progress, bool testWin) =>
            !testWin && mode == GameMode.Classic && FeatureUnlocks.StarRaceUnlocked(progress);

        public void SetRankings(string playerId, StarRaceStanding[] before, StarRaceStanding[] after)
        {
            if (!Waiting || Finished || ready) return;
            PlayerId = playerId;
            Before = before ?? Array.Empty<StarRaceStanding>();
            After = after ?? Array.Empty<StarRaceStanding>();
            BeforeRank = Array.Find(Before, item => item.id == playerId)?.position ?? 0;
            AfterRank = Array.Find(After, item => item.id == playerId)?.position ?? 0;
            ready = true;
        }

        public void Tick(float delta)
        {
            if (Finished) return;
            delta = Mathf.Max(0, delta);
            if (Waiting)
            {
                waited += delta;
                if (!ready && waited < MaxWait) return;
                Waiting = false;
                return;
            }
            Elapsed += delta;
            if (Elapsed >= Duration) Finished = true;
        }

        public float Movement => Mathf.SmoothStep(0, 1, Mathf.Clamp01((Elapsed - MoveStart) / MoveDuration));
        public int DisplayRank => AfterRank <= 0 ? 0 : BeforeRank <= 0 ? AfterRank :
            Mathf.RoundToInt(Mathf.Lerp(BeforeRank, AfterRank, Movement));
        public int DisplayStars => Mathf.RoundToInt(Mathf.Lerp(previousStars, stars, Mathf.Clamp01(Elapsed / .7f)));
        public bool CanContinue => !Waiting && Elapsed >= MoveStart + MoveDuration;
        public void Continue() { if (CanContinue) Finished = true; }
    }
}
