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
        const string StreakLeaderboardId = "daily-win-streak";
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
        enum RankingCategory { Classic, Daily, Streak, ArrowSwitch, ArrowWorkshop, ArrowChameleon }
        RankingCategory? rankingMode;
        readonly Dictionary<string, int> streakDisplayRanks = new Dictionary<string, int>();
        readonly Dictionary<string, (string period, double score, string name, int avatar)> rankingSubmissions =
            new Dictionary<string, (string, double, string, int)>();
        static readonly GameMode?[] RankedModes =
        {
            null, GameMode.Classic, GameMode.Daily, GameMode.ArrowSwitch, GameMode.ArrowWorkshop, GameMode.ArrowChameleon
        };

        [Serializable]
        sealed class StarRaceProfile
        {
            public string name;
            public int avatar;
            public int streakDays;
            public string lastWinDate;
            public long streakReachedAtUtcTicks;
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

        void OpenRankings(RankingCategory? mode)
        {
            Play("rank_open", .4f);
            cupRewardsOpen = false;
            starRaceOpen = true;
            SelectRanking(mode);
        }

        void SelectRanking(RankingCategory? mode)
        {
            rankingMode = mode;
            streakDisplayRanks.Clear();
            starRacePlayerEntry = null;
            starRaceEntries = Array.Empty<LeaderboardEntry>();
            rankingScroll = Vector2.zero;
            rankingDragging = false;
            _ = RefreshStarRaceAsync();
        }

        static RankingCategory RankingForMode(GameMode mode) => mode switch
        {
            GameMode.Classic => RankingCategory.Classic,
            GameMode.Daily => RankingCategory.Daily,
            GameMode.ArrowSwitch => RankingCategory.ArrowSwitch,
            GameMode.ArrowWorkshop => RankingCategory.ArrowWorkshop,
            GameMode.ArrowChameleon => RankingCategory.ArrowChameleon,
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        static GameMode RankingGameMode(RankingCategory category) => category switch
        {
            RankingCategory.Classic => GameMode.Classic,
            RankingCategory.Daily => GameMode.Daily,
            RankingCategory.ArrowSwitch => GameMode.ArrowSwitch,
            RankingCategory.ArrowWorkshop => GameMode.ArrowWorkshop,
            RankingCategory.ArrowChameleon => GameMode.ArrowChameleon,
            _ => throw new ArgumentOutOfRangeException(nameof(category))
        };

        static string RankingId(RankingCategory? mode) => mode switch
        {
            null => StarRaceLeaderboardId,
            RankingCategory.Classic => "classic-all-time",
            RankingCategory.Daily => "daily-fastest",
            RankingCategory.Streak => StreakLeaderboardId,
            RankingCategory.ArrowSwitch => "arrow-switch-all-time",
            RankingCategory.ArrowWorkshop => "arrow-workshop-all-time",
            RankingCategory.ArrowChameleon => "arrow-chameleon-all-time",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        static string RankingPeriod(RankingCategory? mode, DateTime utc) => mode switch
        {
            null => StarRace.WeekKey(utc),
            RankingCategory.Daily or RankingCategory.Streak => utc.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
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

        double RankingScore(RankingCategory? mode, string period) => mode switch
        {
            null => CurrentStarRaceStars(period),
            RankingCategory.Daily => Progress.rankedDailyDate == period ? Progress.rankedDailyMilliseconds : 0,
            RankingCategory.Streak => CurrentStreakScore(),
            RankingCategory value => Progress.rankedLevels[(int)RankingGameMode(value)]
        };

        double CurrentStreakScore()
        {
            var utc = DateTime.UtcNow;
            DailyWin.Ensure(Progress, utc);
            var streak = Progress.dailyWin;
            return DailyWinRanking.IsCurrent(streak.streakDays, streak.lastWinDate, streak.streakReachedAtUtcTicks, utc)
                ? DailyWinRanking.Score(streak.streakDays, streak.streakReachedAtUtcTicks) : 0;
        }

        async Task SyncRankedWinAsync(GameMode mode, bool syncWeekly = true)
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId) || Array.IndexOf(RankedModes, (GameMode?)mode) < 0) return;
            await SyncRankingAsync(RankingForMode(mode));
            if (this && (mode == GameMode.Classic || mode == GameMode.Daily))
                await SyncRankingAsync(RankingCategory.Streak);
            if (this && syncWeekly && mode == GameMode.Classic && FeatureUnlocks.StarRaceUnlocked(Progress))
                await SyncRankingAsync(null);
        }

        async Task SyncRankingAsync(RankingCategory? mode)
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

        async Task SubmitRankingScoreAsync(RankingCategory? mode, CancellationToken cancellation)
        {
            string period = RankingPeriod(mode, DateTime.UtcNow);
            double score = RankingScore(mode, period);
            if (score <= 0 && mode != RankingCategory.Streak) return;
            if (mode == RankingCategory.Streak && score <= 0 && Progress.dailyWin.bestStreak <= 0) return;
            var profile = new StarRaceProfile { name = NormalizeProfileName(Progress.playerName), avatar = Progress.avatarIndex };
            if (mode == RankingCategory.Streak)
            {
                profile.streakDays = DailyWinRanking.Days(score);
                profile.lastWinDate = Progress.dailyWin.lastWinDate;
                profile.streakReachedAtUtcTicks = Progress.dailyWin.streakReachedAtUtcTicks;
                SaveStore.Save(Progress); // Persist migrated achievement times before uploading.
            }
            string name = profile.name;
            int avatar = profile.avatar;
            await ConnectStarRaceAsync(cancellation);
            if (!this || period != RankingPeriod(mode, DateTime.UtcNow)) return;
            string id = RankingId(mode);
            string key = AuthenticationService.Instance.PlayerId + "/" + id;
            var snapshot = (period, score, name, avatar);
            if (rankingSubmissions.TryGetValue(key, out var submitted) && snapshot == submitted) return;
            cancellation.ThrowIfCancellationRequested();
            await AwaitRankingRequest(LeaderboardsService.Instance.AddPlayerScoreAsync(id, score,
                new AddPlayerScoreOptions { Metadata = profile }), cancellation);
            rankingSubmissions[key] = snapshot;
        }

        async Task RefreshStarRaceAsync()
        {
            if (starRaceLoading) return;
            starRaceLoading = true;
            starRaceError = null;
            starRacePlayerEntry = null;
            streakDisplayRanks.Clear();
            starRaceEntries = Array.Empty<LeaderboardEntry>();
            var mode = rankingMode;
            string period = RankingPeriod(mode, DateTime.UtcNow);
            bool CurrentRequest() => this && rankingMode == mode && period == RankingPeriod(mode, DateTime.UtcNow);
            using var timeout = new CancellationTokenSource(RankingRequestTimeout);
            bool entered = false;
            try
            {
                await starRaceRequests.WaitAsync(timeout.Token);
                entered = true;
                if (!CurrentRequest()) return;
                if (string.IsNullOrEmpty(Application.cloudProjectId))
                {
                    starRaceError = "Online rankings are not configured yet.";
                    return;
                }
                await ConnectStarRaceAsync(timeout.Token);
                if (!CurrentRequest()) return;
                string id = RankingId(mode);
                try
                {
                    await SubmitRankingScoreAsync(mode, timeout.Token);
                }
                catch (Exception error) when (!timeout.IsCancellationRequested)
                {
                    Debug.LogWarning("Ranking score not synced: " + error.Message);
                }
                if (!CurrentRequest()) return;

                try
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    var playerEntry = await AwaitRankingRequest(LeaderboardsService.Instance.GetPlayerScoreAsync(id,
                        new GetPlayerScoreOptions { IncludeMetadata = mode == RankingCategory.Streak }), timeout.Token);
                    if (!CurrentRequest()) return;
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
                if (!CurrentRequest()) return;

                var entries = new List<LeaderboardEntry>(RankingLimit);
                int offset = 0;
                var seen = new HashSet<string>();
                var utc = DateTime.UtcNow;
                while (true)
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    var page = await AwaitRankingRequest(LeaderboardsService.Instance.GetScoresAsync(id,
                        new GetScoresOptions { Offset = offset, Limit = RankingFetchSize, IncludeMetadata = true }), timeout.Token);
                    if (!CurrentRequest()) return;
                    foreach (var entry in page.Results)
                        if (seen.Add(entry.PlayerId) && (mode != RankingCategory.Streak || IsCurrentStreakEntry(entry, utc)))
                            entries.Add(entry);
                    offset += page.Results.Count;
                    if (page.Results.Count < RankingFetchSize || offset >= page.Total) break;
                    if (mode == RankingCategory.Streak && page.Results[page.Results.Count - 1].Score <= 0) break;
                    if (entries.Count >= RankingLimit)
                    {
                        if (mode != RankingCategory.Streak) break;
                        entries.Sort(CompareStreakEntries);
                        // Include the entire boundary tie, even across page 100, before
                        // ordering by exact achievement time. Expired players consume no slots.
                        if (page.Results[page.Results.Count - 1].Score < entries[RankingLimit - 1].Score) break;
                    }
                }
                if (!CurrentRequest()) return;
                if (mode == RankingCategory.Streak)
                {
                    entries.Sort(CompareStreakEntries);
                    if (entries.Count > RankingLimit) entries.RemoveRange(RankingLimit, entries.Count - RankingLimit);
                    for (int i = 0; i < entries.Count; i++) streakDisplayRanks[entries[i].PlayerId] = i + 1;
                    if (starRacePlayerEntry != null && !IsCurrentStreakEntry(starRacePlayerEntry, utc)) starRacePlayerEntry = null;
                }
                starRaceEntries = entries;
                if (starRacePlayerEntry == null)
                {
                    string playerId = AuthenticationService.Instance.PlayerId;
                    starRacePlayerEntry = entries.Find(entry => entry.PlayerId == playerId);
                }
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                if (CurrentRequest())
                {
                    starRaceError = "Connection timed out. Tap Refresh to try again.";
                    if (mode == RankingCategory.Streak) starRacePlayerEntry = null;
                }
            }
            catch (Exception error)
            {
                if (CurrentRequest())
                {
                    starRaceError = "Could not load rankings. Tap Refresh to try again.";
                    if (mode == RankingCategory.Streak) starRacePlayerEntry = null;
                    Debug.LogWarning("Star Race rankings: " + error.Message);
                }
            }
            finally
            {
                timeout.Cancel();
                starRaceLoading = false;
                if (entered) starRaceRequests.Release();
                if (this && starRaceOpen && !CurrentRequest()) _ = RefreshStarRaceAsync();
            }
        }

        static StarRaceProfile RankingProfile(LeaderboardEntry entry)
        {
            if (string.IsNullOrEmpty(entry?.Metadata)) return null;
            try { return JsonUtility.FromJson<StarRaceProfile>(entry.Metadata); }
            catch (ArgumentException) { return null; }
        }

        static bool IsCurrentStreakEntry(LeaderboardEntry entry, DateTime utc)
        {
            var profile = RankingProfile(entry);
            return profile != null && DailyWinRanking.Days(entry.Score) == profile.streakDays &&
                DailyWinRanking.IsCurrent(profile.streakDays, profile.lastWinDate, profile.streakReachedAtUtcTicks, utc);
        }

        static int CompareStreakEntries(LeaderboardEntry a, LeaderboardEntry b)
        {
            int order = b.Score.CompareTo(a.Score);
            if (order != 0) return order;
            order = RankingProfile(a).streakReachedAtUtcTicks.CompareTo(RankingProfile(b).streakReachedAtUtcTicks);
            return order != 0 ? order : string.CompareOrdinal(a.PlayerId, b.PlayerId);
        }

        int RankingPosition(LeaderboardEntry entry) => rankingMode == RankingCategory.Streak
            ? streakDisplayRanks.TryGetValue(entry.PlayerId, out int rank) ? rank : 0
            : entry.Rank + 1;
    }
}
