using System;
using System.Linq;
using System.Threading;
using Unity.Services.Authentication;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        long cupDisplayHour = -1;
        bool cupRewardClaimRunning;

        async void ClaimCupLoginRewards()
        {
            if (Progress?.starRaceWeeks == null || cupRewardClaimRunning ||
                string.IsNullOrEmpty(Application.cloudProjectId)) return;
            var utc = DateTime.UtcNow;
            var pending = Progress.starRaceWeeks.Where(week => StarRaceCup.CanClaim(week, utc))
                .OrderByDescending(week => week.monday, StringComparer.Ordinal).ToArray();
            if (pending.Length == 0) return;

            cupRewardClaimRunning = true;
            using var timeout = new CancellationTokenSource(RankingRequestTimeout);
            bool entered = false;
            int total = 0;
            try
            {
                await starRaceRequests.WaitAsync(timeout.Token);
                entered = true;
                if (!this) return;
                await ConnectStarRaceAsync(timeout.Token);
                string playerId = AuthenticationService.Instance.PlayerId;
                var archives = await AwaitRankingRequest(
                    LeaderboardsService.Instance.GetVersionsAsync(StarRaceLeaderboardId), timeout.Token);
                foreach (var week in pending)
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    if (!this || !AuthenticationService.Instance.IsSignedIn ||
                        AuthenticationService.Instance.PlayerId != playerId) return;
                    var archive = archives.Results?.FirstOrDefault(version =>
                        !string.IsNullOrEmpty(version.Id) && StarRaceCup.MatchesWeek(week.monday, version.Start, version.End));
                    if (archive == null) continue;
                    try
                    {
                        var result = await AwaitRankingRequest(LeaderboardsService.Instance.GetVersionPlayerScoreAsync(
                            StarRaceLeaderboardId, archive.Id), timeout.Token);
                        if (!this || !AuthenticationService.Instance.IsSignedIn ||
                            AuthenticationService.Instance.PlayerId != playerId) return;
                        if (result.PlayerId != playerId || StarRace.GoldArrows(result.Score) == 0 ||
                            result.Rank < 0 || result.Rank == int.MaxValue) continue;
                        if (result.Version != null && (result.Version.Id != archive.Id ||
                            !StarRaceCup.MatchesWeek(week.monday, result.Version.Start, result.Version.End))) continue;
                        if (!StarRaceCup.TryClaim(Progress, week.monday, result.Rank + 1, DateTime.UtcNow, out int hints)) continue;
                        // Save each confirmed result before querying another week.
                        SaveStore.Save(Progress);
                        total += hints;
                    }
                    catch (LeaderboardsException error) when (error.Reason == LeaderboardsExceptionReason.EntryNotFound ||
                        error.Reason == LeaderboardsExceptionReason.ScoreSubmissionRequired)
                    {
                        // No online participation: never infer a rank from local stars.
                    }
                }
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                Debug.LogWarning("Weekly rewards will retry on the next login: rankings timed out.");
            }
            catch (Exception error)
            {
                Debug.LogWarning("Weekly rewards will retry on the next login: " + error.Message);
            }
            finally
            {
                timeout.Cancel();
                if (entered) starRaceRequests.Release();
                cupRewardClaimRunning = false;
                if (this && total > 0)
                {
                    Play("weekly_reward", .5f);
                    Notify("Event Cup: +" + total + " Hints from finished weekly rankings!");
                }
            }
        }
    }
}
