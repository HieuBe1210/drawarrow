using System;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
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
            var result = starRaceVictory = new StarRaceVictory(previousStars, CurrentStarRaceStars(week));
            _ = UpdateStarRaceVictoryRankingsAsync(result, week);
        }

        async Task UpdateStarRaceVictoryRankingsAsync(StarRaceVictory result, string week)
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId))
            {
                result.SetRankings(null, null, null);
                return;
            }

            using var timeout = new CancellationTokenSource(RankingRequestTimeout);
            bool entered = false;
            try
            {
                await starRaceRequests.WaitAsync(timeout.Token);
                entered = true;
                if (!this || week != StarRace.WeekKey(DateTime.UtcNow)) return;
                await ConnectStarRaceAsync(timeout.Token);
                if (!this || week != StarRace.WeekKey(DateTime.UtcNow)) return;
                string playerId = AuthenticationService.Instance.PlayerId;
                var before = Array.Empty<StarRaceStanding>();
                if (starRaceVictory == result && result.Waiting)
                {
                    // A slow optional snapshot must not consume the score-sync budget.
                    using var beforeTimeout = CancellationTokenSource.CreateLinkedTokenSource(timeout.Token);
                    beforeTimeout.CancelAfter(TimeSpan.FromSeconds(1));
                    try { before = await ReadStarRaceVictoryStandingsAsync(beforeTimeout.Token); }
                    catch (OperationCanceledException) when (!timeout.IsCancellationRequested) { }
                    catch (Exception error) when (!timeout.IsCancellationRequested)
                    {
                        Debug.LogWarning("Previous weekly rank unavailable: " + error.Message);
                    }
                }

                if (!this || week != StarRace.WeekKey(DateTime.UtcNow)) return;
                // This task owns the weekly submission for this win. Continue syncing
                // earned stars even if the player has already closed the animation.
                await SubmitRankingScoreAsync(null, timeout.Token);
                if (!this || starRaceVictory != result || !result.Waiting ||
                    week != StarRace.WeekKey(DateTime.UtcNow)) return;
                var after = await ReadStarRaceVictoryStandingsAsync(timeout.Token);
                if (this && starRaceVictory == result && week == StarRace.WeekKey(DateTime.UtcNow))
                    result.SetRankings(playerId, before, after);
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                Debug.LogWarning("Weekly ranking update timed out; stars remain saved locally.");
            }
            catch (Exception error)
            {
                Debug.LogWarning("Weekly ranking update failed: " + error.Message);
            }
            finally
            {
                timeout.Cancel();
                if (entered) starRaceRequests.Release();
                // Empty snapshots let the existing animation show saved stars without
                // inventing an offline rank. SetRankings ignores late/frozen results.
                if (this && starRaceVictory == result)
                    result.SetRankings(null, null, null);
            }
        }

        static async Task<StarRaceStanding[]> ReadStarRaceVictoryStandingsAsync(CancellationToken cancellation)
        {
            try
            {
                var snapshot = await AwaitRankingRequest(LeaderboardsService.Instance.GetPlayerRangeAsync(
                    StarRaceLeaderboardId, new GetPlayerRangeOptions { RangeLimit = 3, IncludeMetadata = true }), cancellation);
                var rows = snapshot.Results;
                if (rows == null || rows.Count == 0) return Array.Empty<StarRaceStanding>();
                var result = new System.Collections.Generic.List<StarRaceStanding>(rows.Count);
                for (int i = 0; i < rows.Count; i++)
                {
                    var row = rows[i];
                    int arrows = StarRace.GoldArrows(row.Score);
                    if (arrows == 0) continue;
                    StarRaceProfile profile = null;
                    if (!string.IsNullOrEmpty(row.Metadata))
                    {
                        try { profile = JsonUtility.FromJson<StarRaceProfile>(row.Metadata); }
                        catch (ArgumentException) { }
                    }
                    string name = ProfileNames.Normalize(profile?.name ?? row.PlayerName);
                    result.Add(new StarRaceStanding
                    {
                        id = row.PlayerId,
                        name = string.IsNullOrEmpty(name) ? "Player" : name,
                        avatar = profile?.avatar ?? 0,
                        position = row.Rank + 1,
                        stars = arrows
                    });
                }
                return result.ToArray();
            }
            catch (LeaderboardsException error) when (error.Reason == LeaderboardsExceptionReason.EntryNotFound ||
                error.Reason == LeaderboardsExceptionReason.ScoreSubmissionRequired)
            {
                return Array.Empty<StarRaceStanding>();
            }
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
