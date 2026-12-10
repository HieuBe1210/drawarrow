using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Unity.Services.Authentication;
using Unity.Services.Core;
using Unity.Services.Leaderboards;
using Unity.Services.Leaderboards.Exceptions;
using Unity.Services.Leaderboards.Models;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        const string StarRaceLeaderboardId = "star-race-weekly";
        const int RankingLimit = 100;
        const int RankingFetchSize = 50;
        static readonly TimeSpan RankingRequestTimeout = TimeSpan.FromSeconds(12);
        readonly SemaphoreSlim starRaceRequests = new SemaphoreSlim(1);
        IReadOnlyList<LeaderboardEntry> starRaceEntries = Array.Empty<LeaderboardEntry>();
        LeaderboardEntry starRacePlayerEntry;
        Vector2 rankingScroll;
        bool rankingDragging;
        bool starRaceLoading;
        string starRaceError;
        GameMode? rankingMode;
        readonly Dictionary<string, (string period, int score, string name, int avatar)> rankingSubmissions =
            new Dictionary<string, (string, int, string, int)>();
        static readonly GameMode?[] RankedModes =
        {
            null, GameMode.Classic, GameMode.Daily, GameMode.ArrowSwitch, GameMode.ArrowWorkshop, GameMode.ArrowChameleon
        };

        [Serializable]
        sealed class StarRaceProfile
        {
            public string name;
            public int avatar;
        }

        void OpenStarRace()
        {
            if (!FeatureUnlocks.StarRaceUnlocked(Progress))
            {
                Notify("Unlock at level " + FeatureUnlocks.StarRaceLevel);
                return;
            }
            OpenRankings(null);
        }

        void OpenRankings(GameMode? mode)
        {
            Play("rank_open", .4f);
            cupRewardsOpen = false;
            starRaceOpen = true;
            SelectRanking(Array.IndexOf(RankedModes, mode) >= 0 ? mode : GameMode.Classic);
        }

        void SelectRanking(GameMode? mode)
        {
            rankingMode = mode;
            starRacePlayerEntry = null;
            starRaceEntries = Array.Empty<LeaderboardEntry>();
            rankingScroll = Vector2.zero;
            rankingDragging = false;
            _ = RefreshStarRaceAsync();
        }

        static string RankingId(GameMode? mode) => mode switch
        {
            null => StarRaceLeaderboardId,
            GameMode.Classic => "classic-all-time",
            GameMode.Daily => "daily-fastest",
            GameMode.ArrowSwitch => "arrow-switch-all-time",
            GameMode.ArrowWorkshop => "arrow-workshop-all-time",
            GameMode.ArrowChameleon => "arrow-chameleon-all-time",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        static string RankingPeriod(GameMode? mode, DateTime utc) => mode switch
        {
            null => StarRace.WeekKey(utc),
            GameMode.Daily => utc.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
            _ => ""
        };

        void RecordRankedWin()
        {
            if (Mode == GameMode.Daily)
            {
                // A puzzle started before midnight belongs to the previous board.
                if (dailyDate != DateTime.UtcNow.Date) return;
                int time = Mathf.Max(1, Mathf.RoundToInt(elapsed * 1000));
                if (Progress.rankedDailyDate != DailyDateKey || time < Progress.rankedDailyMilliseconds)
                {
                    Progress.rankedDailyDate = DailyDateKey;
                    Progress.rankedDailyMilliseconds = time;
                }
            }
            else if (Array.IndexOf(RankedModes, (GameMode?)Mode) >= 0)
                Progress.rankedLevels[(int)Mode] = Mathf.Max(Progress.rankedLevels[(int)Mode], LevelIndex + 1);
        }

        int RankingScore(GameMode? mode, string period) => mode switch
        {
            null => CurrentStarRaceStars(period),
            GameMode.Daily => Progress.rankedDailyDate == period ? Progress.rankedDailyMilliseconds : 0,
            GameMode value => Progress.rankedLevels[(int)value]
        };

        async Task SyncRankedWinAsync(GameMode mode, bool syncWeekly = true)
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId) || Array.IndexOf(RankedModes, (GameMode?)mode) < 0) return;
            await SyncRankingAsync(mode);
            if (this && syncWeekly && mode == GameMode.Classic && FeatureUnlocks.StarRaceUnlocked(Progress))
                await SyncRankingAsync(null);
        }

        async Task SyncRankingAsync(GameMode? mode)
        {
            using var timeout = new CancellationTokenSource(RankingRequestTimeout);
            bool entered = false;
            try
            {
                await starRaceRequests.WaitAsync(timeout.Token);
                entered = true;
                if (this) await SubmitRankingScoreAsync(mode, timeout.Token);
            }
            catch (Exception error)
            {
                Debug.LogWarning("Ranking score not synced: " + error.Message);
            }
            finally
            {
                timeout.Cancel();
                if (entered) starRaceRequests.Release();
            }
        }

        static async Task AwaitRankingRequest(Task operation, CancellationToken cancellation)
        {
            if (await Task.WhenAny(operation, Task.Delay(Timeout.Infinite, cancellation)) != operation)
            {
                // Unity's API may still complete after the menu stops waiting.
                _ = operation.ContinueWith(faulted => { _ = faulted.Exception; }, CancellationToken.None,
                    TaskContinuationOptions.OnlyOnFaulted | TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
                cancellation.ThrowIfCancellationRequested();
            }
            await operation;
        }

        static async Task<T> AwaitRankingRequest<T>(Task<T> operation, CancellationToken cancellation)
        {
            await AwaitRankingRequest((Task)operation, cancellation);
            return await operation;
        }

        static async Task ConnectStarRaceAsync(CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await AwaitRankingRequest(UnityServices.InitializeAsync(), cancellation);
            cancellation.ThrowIfCancellationRequested();
            if (!AuthenticationService.Instance.IsSignedIn)
                await AwaitRankingRequest(AuthenticationService.Instance.SignInAnonymouslyAsync(), cancellation);
        }

        async Task SubmitRankingScoreAsync(GameMode? mode, CancellationToken cancellation)
        {
            string period = RankingPeriod(mode, DateTime.UtcNow);
            int score = RankingScore(mode, period);
            if (score <= 0) return;
            string name = NormalizeProfileName(Progress.playerName);
            int avatar = Progress.avatarIndex;
            await ConnectStarRaceAsync(cancellation);
            if (!this || period != RankingPeriod(mode, DateTime.UtcNow)) return;
            string id = RankingId(mode);
            string key = AuthenticationService.Instance.PlayerId + "/" + id;
            var snapshot = (period, score, name, avatar);
            if (rankingSubmissions.TryGetValue(key, out var submitted) && snapshot == submitted) return;
            cancellation.ThrowIfCancellationRequested();
            await AwaitRankingRequest(LeaderboardsService.Instance.AddPlayerScoreAsync(id, score,
                new AddPlayerScoreOptions { Metadata = new StarRaceProfile { name = name, avatar = avatar } }), cancellation);
            rankingSubmissions[key] = snapshot;
        }

        async Task RefreshStarRaceAsync()
        {
            if (rankingMode == null) { RefreshLocalCup(); return; }
            if (starRaceLoading) return;
            starRaceLoading = true;
            starRaceError = null;
            var mode = rankingMode;
            using var timeout = new CancellationTokenSource(RankingRequestTimeout);
            bool entered = false;
            try
            {
                await starRaceRequests.WaitAsync(timeout.Token);
                entered = true;
                if (!this) return;
                if (string.IsNullOrEmpty(Application.cloudProjectId))
                {
                    starRaceError = "Online rankings are not configured yet.";
                    return;
                }
                await ConnectStarRaceAsync(timeout.Token);
                string id = RankingId(mode);
                try
                {
                    await SubmitRankingScoreAsync(mode, timeout.Token);
                }
                catch (Exception error) when (!timeout.IsCancellationRequested)
                {
                    Debug.LogWarning("Ranking score not synced: " + error.Message);
                }

                try
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    var playerEntry = await AwaitRankingRequest(LeaderboardsService.Instance.GetPlayerScoreAsync(id), timeout.Token);
                    if (!this || rankingMode != mode) return;
                    starRacePlayerEntry = playerEntry;
                }
                catch (LeaderboardsException error) when (error.Reason == LeaderboardsExceptionReason.EntryNotFound ||
                    error.Reason == LeaderboardsExceptionReason.ScoreSubmissionRequired)
                {
                    // The player can browse the leaderboard before submitting a score.
                }
                catch (Exception error) when (!timeout.IsCancellationRequested)
                {
                    Debug.LogWarning("Could not load player rank: " + error.Message);
                }
                if (!this || rankingMode != mode) return;

                var entries = new List<LeaderboardEntry>(RankingLimit);
                while (entries.Count < RankingLimit)
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    var page = await AwaitRankingRequest(LeaderboardsService.Instance.GetScoresAsync(id,
                        new GetScoresOptions { Offset = entries.Count, Limit = RankingFetchSize, IncludeMetadata = true }), timeout.Token);
                    if (!this || rankingMode != mode) return;
                    entries.AddRange(page.Results);
                    if (page.Results.Count < RankingFetchSize || entries.Count >= page.Total) break;
                }
                if (!this || rankingMode != mode) return;
                starRaceEntries = entries;
                if (starRacePlayerEntry == null)
                {
                    string playerId = AuthenticationService.Instance.PlayerId;
                    starRacePlayerEntry = entries.Find(entry => entry.PlayerId == playerId);
                }
                if (mode == GameMode.Classic) AddCupBotsToClassicRanking();
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                if (this && rankingMode == mode)
                    starRaceError = "Connection timed out. Tap Refresh to try again.";
            }
            catch (Exception error)
            {
                if (this && rankingMode == mode)
                {
                    starRaceError = "Could not load rankings. Tap Refresh to try again.";
                    Debug.LogWarning("Star Race rankings: " + error.Message);
                }
            }
            finally
            {
                timeout.Cancel();
                starRaceLoading = false;
                if (entered) starRaceRequests.Release();
                if (this && starRaceOpen && rankingMode != mode) _ = RefreshStarRaceAsync();
            }
        }
    }
}
