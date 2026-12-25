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
        [NonSerialized] bool starRaceLoading;
        Task rankingConnection;
        string starRaceError;
        readonly Dictionary<string, (string period, string player, float time,
            IReadOnlyList<LeaderboardEntry> rows, LeaderboardEntry own)> rankingCache = new();
        enum RankingCategory { Classic, Daily, ArrowSwitch, ArrowWorkshop, ArrowChameleon }
        RankingCategory? rankingMode;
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
            if (rankingMode != mode)
            {
                starRaceEntries = Array.Empty<LeaderboardEntry>();
                starRacePlayerEntry = null;
                starRaceError = null;
            }
            rankingMode = mode;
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
            RankingCategory.ArrowSwitch => "arrow-switch-all-time",
            RankingCategory.ArrowWorkshop => "arrow-workshop-all-time",
            RankingCategory.ArrowChameleon => "arrow-chameleon-all-time",
            _ => throw new ArgumentOutOfRangeException(nameof(mode))
        };

        static string RankingPeriod(RankingCategory? mode, DateTime utc) => mode switch
        {
            null => StarRace.WeekKey(utc),
            RankingCategory.Daily => utc.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture),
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
            RankingCategory value => Progress.rankedLevels[(int)RankingGameMode(value)]
        };

        async Task SyncRankedWinAsync(GameMode mode, bool syncWeekly = true)
        {
            if (string.IsNullOrEmpty(Application.cloudProjectId) || Array.IndexOf(RankedModes, (GameMode?)mode) < 0) return;
            await SyncRankingAsync(RankingForMode(mode));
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
                Debug.LogWarning($"[{RankingId(mode)}] Ranking score not synced: {error.Message}");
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

        static bool TemporaryRankingFailure(Exception error) => error is TimeoutException ||
            error is RequestFailedException { ErrorCode: CommonErrorCodes.TransportError or
                CommonErrorCodes.Timeout or CommonErrorCodes.ServiceUnavailable } ||
            error is LeaderboardsException { Reason: LeaderboardsExceptionReason.NoInternetConnection or
                LeaderboardsExceptionReason.ServiceUnavailable };

        static async Task<T> ReadRankingPageAsync<T>(Func<Task<T>> read, CancellationToken token)
        {
            try { return await AwaitRankingRequest(read(), token); }
            catch (Exception e) when (!token.IsCancellationRequested && TemporaryRankingFailure(e))
            {
                await Task.Delay(750, token);
                return await AwaitRankingRequest(read(), token);
            }
        }

        Task ConnectStarRaceAsync(CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            // The SDK can still be signing in after an individual caller times out.
            if (rankingConnection == null || rankingConnection.IsCompleted)
                rankingConnection = LoginWithRetryAsync();
            return AwaitRankingRequest(rankingConnection, cancellation);
        }

        static async Task LoginWithRetryAsync()
        {
            try { await EnsureRankingLoginAsync(); }
            catch (Exception e) when (TemporaryRankingFailure(e))
            {
                await Task.Delay(750);
                if (Application.isPlaying) await EnsureRankingLoginAsync();
                else throw;
            }
        }

#if UNITY_EDITOR
        // A script reload in Play Mode clears SDK statics without running the scene
        // startup callbacks. InitializeAsync otherwise waits forever for Instance.
        static void RestoreRankingServicesAfterReload()
        {
            if (!Application.isPlaying || UnityServices.Instance != null) return;
            var callbacks = new List<(RuntimeInitializeLoadType phase, System.Reflection.MethodInfo method)>();
            foreach (var method in UnityEditor.TypeCache.GetMethodsWithAttribute<RuntimeInitializeOnLoadMethodAttribute>())
            {
                string assembly = method.DeclaringType.Assembly.GetName().Name;
                if (assembly is not ("Unity.Services.Core" or "Unity.Services.Core.Internal" or
                    "Unity.Services.Core.Configuration" or "Unity.Services.Core.Registration" or
                    "Unity.Services.Authentication" or "Unity.Services.Leaderboards")) continue;
                if (!method.IsStatic || method.ContainsGenericParameters || method.GetParameters().Length != 0) continue;
                var attr = (RuntimeInitializeOnLoadMethodAttribute)Attribute.GetCustomAttribute(method,
                    typeof(RuntimeInitializeOnLoadMethodAttribute));
                callbacks.Add((attr.loadType, method));
            }
            foreach (var phase in new[] { RuntimeInitializeLoadType.SubsystemRegistration,
                RuntimeInitializeLoadType.AfterAssembliesLoaded, RuntimeInitializeLoadType.BeforeSplashScreen,
                RuntimeInitializeLoadType.BeforeSceneLoad, RuntimeInitializeLoadType.AfterSceneLoad })
                foreach (var callback in callbacks)
                    if (callback.phase == phase) callback.method.Invoke(null, null);
            if (UnityServices.Instance == null)
                throw new InvalidOperationException("Unity Services did not restart after script reload. Restart Play Mode.");
        }
#endif

        static async Task EnsureRankingLoginAsync()
        {
#if UNITY_EDITOR
            RestoreRankingServicesAfterReload();
#endif
            if (UnityServices.State != ServicesInitializationState.Initialized)
                await UnityServices.InitializeAsync();
            if (!AuthenticationService.Instance.IsAuthorized)
                await AuthenticationService.Instance.SignInAnonymouslyAsync();
        }

        async Task SubmitRankingScoreAsync(RankingCategory? mode, CancellationToken cancellation)
        {
            var owner = Progress;
            string period = RankingPeriod(mode, DateTime.UtcNow);
            double score = RankingScore(mode, period);
            if (score <= 0) return;
            var profile = new StarRaceProfile { name = ProfileNames.Normalize(Progress.playerName), avatar = Progress.avatarIndex };
            string name = profile.name;
            int avatar = profile.avatar;
            await ConnectStarRaceAsync(cancellation);
            if (!this || Progress != owner || period != RankingPeriod(mode, DateTime.UtcNow)) return;
            string id = RankingId(mode);
            string key = AuthenticationService.Instance.PlayerId + "/" + id;
            var snapshot = (period, score, name, avatar);
            if (rankingSubmissions.TryGetValue(key, out var submitted) && snapshot == submitted) return;
            cancellation.ThrowIfCancellationRequested();
            double onlineScore = mode == null ? StarRace.OnlineGoldScore((int)score) : score;
            await AwaitRankingRequest(LeaderboardsService.Instance.AddPlayerScoreAsync(id, onlineScore,
                new AddPlayerScoreOptions { Metadata = profile }), cancellation);
            if (this && Progress == owner) rankingSubmissions[key] = snapshot;
        }

        async Task RefreshStarRaceAsync()
        {
            if (starRaceLoading) return;
            starRaceLoading = true;
            starRaceError = null;
            starRacePlayerEntry = null;
            starRaceEntries = Array.Empty<LeaderboardEntry>();
            var mode = rankingMode;
            string period = RankingPeriod(mode, DateTime.UtcNow);
            var owner = Progress;
            bool CurrentRequest() => this && Progress == owner && rankingMode == mode && period == RankingPeriod(mode, DateTime.UtcNow);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(25));
            string id = RankingId(mode);
            string stage = "sign-in";
            try
            {
                if (rankingCache.TryGetValue(id, out var cached) && cached.period == period &&
                    Time.realtimeSinceStartup - cached.time < 300 &&
                    UnityServices.State == ServicesInitializationState.Initialized &&
                    AuthenticationService.Instance.PlayerId == cached.player)
                {
                    starRaceEntries = cached.rows;
                    starRacePlayerEntry = cached.own;
                }
                if (string.IsNullOrEmpty(Application.cloudProjectId))
                {
                    starRaceError = "Online rankings are not configured yet.";
                    return;
                }
                await ConnectStarRaceAsync(timeout.Token);
                if (!CurrentRequest()) return;
                string playerId = AuthenticationService.Instance.PlayerId;
                if (cached.player != playerId)
                {
                    starRaceEntries = Array.Empty<LeaderboardEntry>();
                    starRacePlayerEntry = null;
                }

                // Give pending writes a head start without blocking reads on the rewards queue.
                stage = "score sync";
                var sync = SyncRankingAsync(mode);
                await Task.WhenAny(sync, Task.Delay(2500, timeout.Token));
                if (!CurrentRequest()) return;
                timeout.Token.ThrowIfCancellationRequested();
                timeout.CancelAfter(RankingRequestTimeout);
                stage = "scores";
                var entries = new List<LeaderboardEntry>(RankingLimit);
                int offset = 0;
                var seen = new HashSet<string>();
                while (entries.Count < RankingLimit)
                {
                    timeout.Token.ThrowIfCancellationRequested();
                    var page = await ReadRankingPageAsync(() => LeaderboardsService.Instance.GetScoresAsync(id,
                        new GetScoresOptions { Offset = offset, Limit = RankingFetchSize, IncludeMetadata = true }), timeout.Token);
                    if (!CurrentRequest()) return;
                    bool endOfGold = false;
                    foreach (var entry in page.Results)
                    {
                        // All legacy scores follow the gold entries on this descending board.
                        if (mode == null && StarRace.GoldArrows(entry.Score) == 0)
                        {
                            endOfGold = true;
                            break;
                        }
                        if (seen.Add(entry.PlayerId))
                            entries.Add(entry);
                    }
                    offset += page.Results.Count;
                    if (endOfGold || page.Results.Count < RankingFetchSize || offset >= page.Total) break;
                    if (starRaceEntries.Count == 0)
                    {
                        starRaceEntries = entries;
                        starRacePlayerEntry = entries.Find(entry => entry.PlayerId == playerId);
                    }
                }
                if (!CurrentRequest()) return;
                if (entries.Count > RankingLimit) entries.RemoveRange(RankingLimit, entries.Count - RankingLimit);
                starRaceEntries = entries;
                starRacePlayerEntry = entries.Find(entry => entry.PlayerId == playerId);
                if (starRacePlayerEntry == null && entries.Count > 0)
                {
                    // A personal rank outside the top 100 is optional. Keep the list usable.
                    stage = "player rank";
                    timeout.CancelAfter(TimeSpan.FromSeconds(3));
                    try
                    {
                        var own = await AwaitRankingRequest(LeaderboardsService.Instance.GetPlayerScoreAsync(id,
                            new GetPlayerScoreOptions()), timeout.Token);
                        if (CurrentRequest() && (mode.HasValue || StarRace.GoldArrows(own.Score) > 0))
                            starRacePlayerEntry = own;
                    }
                    catch (LeaderboardsException e) when (e.Reason == LeaderboardsExceptionReason.EntryNotFound ||
                        e.Reason == LeaderboardsExceptionReason.ScoreSubmissionRequired) { }
                    catch (Exception error) { Debug.LogWarning($"[{id}] Could not load player rank: {error.Message}"); }
                }
                if (CurrentRequest())
                    rankingCache[id] = (period, playerId, Time.realtimeSinceStartup, entries, starRacePlayerEntry);
            }
            catch (LeaderboardsException error) when (error.Reason == LeaderboardsExceptionReason.LeaderboardNotFound)
            {
                if (CurrentRequest()) starRaceError = "This leaderboard is not configured yet.";
                Debug.LogWarning($"[{id}] Leaderboard not found during {stage}.");
            }
            catch (OperationCanceledException) when (timeout.IsCancellationRequested)
            {
                if (CurrentRequest())
                {
                    starRaceError = stage == "sign-in" ? "Sign-in timed out. Tap Refresh to retry." :
                        "Connection timed out. Tap Refresh to try again.";
                    Debug.LogWarning($"[{id}] Timed out during {stage}.");
                }
            }
            catch (Exception error)
            {
                if (CurrentRequest())
                {
                    starRaceError = "Could not load rankings. Tap Refresh to try again.";
                    Debug.LogWarning($"[{id}] {stage}: {error.Message}");
                }
            }
            finally
            {
                timeout.Cancel();
                starRaceLoading = false;
                if (this && starRaceOpen && !CurrentRequest()) _ = RefreshStarRaceAsync();
            }
        }

        static int RankingPosition(LeaderboardEntry entry) => entry.Rank + 1;
    }
}
