using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp : MonoBehaviour
    {
        public const float Width=1080,Height=1920;
        public ProgressData Progress;public GameMode Mode;public int LevelIndex;
        int ActiveMainLevel => Mathf.Clamp(Progress.SelectedClassicIndex, 0, ActiveMainLevelCount - 1);
        int ActiveMainLevelCount => CircuitLevels.MainSetCount;
        int AdsLevel => page == Page.Game && Mode == GameMode.Classic ? LevelIndex + 1 : ActiveMainLevel + 1;
        bool FinishedLevelSet => Mode != GameMode.Daily && won && LevelIndex == CircuitLevels.LevelCount(Mode) - 1;
        public ArrowBoard Arrows;public OctaBoard Octa;public OneLineBoard OneLine;public LinkBoard Links;public SchulteBoard Schulte;public LevelData Level;
        MatchTray tray=new MatchTray();readonly Stack<ArrowRunMove> history=new Stack<ArrowRunMove>();
        enum Page { Home, Game }
        Page page;bool paused,won,failed,modalHelp;int hearts,moves,hint=-1;float hintUntil,elapsed,timeLeft,botProgress;
        float yaw=-35,pitch=22,roll,zoom=1;Vector2 pan,lastPointer;bool draggingBoard;string toast="";float toastUntil;int urgentIndex=-1,countdownDeadline;
        AudioSource audioSource;readonly Dictionary<string,AudioClip> sounds=new Dictionary<string,AudioClip>();
        AudioSource praiseSource;
        AudioSource musicSource;
        bool musicStarted, musicPaused, appPaused;
        const double PraiseInterval = 2.0;
        double nextPraiseTime;
        int comboVoiceIndex;
        static readonly string[] ComboVoices =
        {
            "voice_good", "voice_nice", "voice_great", "voice_eagle_eyes", "voice_awesome", "voice_amazing",
            "voice_fantastic", "voice_incredible", "voice_perfect"
        };
        readonly List<FlyingArrow> flying=new List<FlyingArrow>();
        readonly HashSet<int> rainbowArrows = new HashSet<int>();
        readonly HashSet<int> cupArrows = new HashSet<int>();
        int cupArrowCount;
        const float CupFlightDuration = .55f, CupHoldDuration = .52f;
        readonly List<(int id, Vector2 start, float size, float age)> cupFlights = new();
        float cupSlide, cupHold;
        const float ArrowComboWindow = 2.5f;
        int arrowCombo;
        float lastComboClear;
        float arrowComboHorizontalOffset;
        const int ConfettiInterval = 10;
        const float SideConfettiDuration = 1.25f;
        int nextConfettiClear;
        readonly List<float> sideConfettiAges = new List<float>(2);

        void CheckClearMilestone(int cleared)
        {
            if (cleared < nextConfettiClear) return;
            nextConfettiClear += ConfettiInterval;
            sideConfettiAges.Add(0);
        }
        const float ArrowLikeWait = 3f;
        const float ArrowLikeDuration = 1f;
        float arrowThinkingTime;
        const float MoveNoticeDelay = 5f, MoveNoticeDuration = 6f;
        float arrowIdleSeconds;
        int idleMoveCount;

        void ResetMoveNotice()
        {
            arrowIdleSeconds = 0;
            idleMoveCount = 0;
        }

        void UpdateMoveNotice(float delta)
        {
            if (arrowPress.Arrow >= 0 || TeachingFirstTap || TeachingZoom || TeachingArrowSwitch ||
                TeachingWorkshop || TeachingFreeze || TeachingKeyLock || CaptureHudHidden) return;
            if (arrowIdleSeconds >= MoveNoticeDelay + MoveNoticeDuration) return;
            bool checkedMoves = arrowIdleSeconds >= MoveNoticeDelay;
            arrowIdleSeconds += delta;
            if (checkedMoves || arrowIdleSeconds < MoveNoticeDelay) return;

            // The board can still be crowded even when only one arrow has a clear path.
            int count = 0;
            for (int i = 0; i < Arrows.Active.Length; i++)
                if (Arrows.CanExit(i) && ++count > 3) return;
            idleMoveCount = count;
        }
        float arrowLikeElapsed = -1;
        int pendingArrowLike = -1;
        Vector2 arrowLikePosition;
        const float HeartBreakDuration = .44f;
        readonly float[] heartBreakStarted = { float.NegativeInfinity, float.NegativeInfinity, float.NegativeInfinity };
        float HeartBreakProgress(int index) => Mathf.Clamp01((Time.unscaledTime - heartBreakStarted[index]) / HeartBreakDuration);
        enum VictoryPhase { None, Flight, Rescue, Confetti, CupRank }
        float rescueElapsed;
        Vector2 rescuePan;
        float rescueZoom;
        const float VictoryConfettiDuration = 1.5f;
        VictoryPhase victoryPhase;
        int victoryFinalArrow = -1;
        float victoryConfettiElapsed;
        bool AutoAdvanceAfterWin => Mode == GameMode.Classic && LevelIndex >= 0 && LevelIndex < 4;
        bool WinPopupVisible => won && !AutoAdvanceAfterWin && victoryPhase == VictoryPhase.None;
        int newlyUnlockedFeatureLevel;
        const string RateUsShownKey = "arrow_tidy_rate_us_shown";
        const string HardLevelRateSeedKey = "arrow.hard_level_rate_seed";
        bool rateUsPending;
        bool winMonthlyCupEarned;
        readonly Dictionary<string, float> lastSoundAt = new Dictionary<string, float>();
        int hardLevelClearRate;
        sealed class FlyingArrow{public int id;public float elapsed;public Color color;}
        readonly HashSet<int> collidedArrows=new HashSet<int>();
        readonly Dictionary<int,BlockedFlight> blockedFlights=new Dictionary<int,BlockedFlight>();
        readonly Dictionary<int, float> immobileShakeStarted = new Dictionary<int, float>();
        readonly Dictionary<int, float> iceBreakStarted = new Dictionary<int, float>();
        readonly Dictionary<int, float> keyUnlockStarted = new Dictionary<int, float>();
        int freezeTutorialStarter = -1, freezeTutorialFrozen = -1;
        const float MechanicTutorialFocusDuration = 1.5f;
        float freezeIntroUntil, freezeCountRevealAt;
        bool FreezeTutorialPending => freezeTutorialStarter >= 0 && Arrows != null &&
            Arrows.Active[freezeTutorialFrozen] && !CaptureHudHidden;
        bool TeachingFreeze => FreezeTutorialPending && CanInteract;
        bool ShowingFreezeIntro => FreezeTutorialPending && Arrows.Active[freezeTutorialStarter] &&
            Time.unscaledTime < freezeIntroUntil;
        bool ShowingFreezeCountdown => FreezeTutorialPending && !Arrows.Active[freezeTutorialStarter] &&
            Time.unscaledTime < freezeCountRevealAt;
        int FreezeTutorialArrow => !ShowingFreezeIntro && Arrows.Active[freezeTutorialStarter]
            ? freezeTutorialStarter : freezeTutorialFrozen;
        int keyTutorialKey = -1, keyTutorialLock = -1;
        float keyTutorialIntroUntil;
        bool KeyTutorialPending => keyTutorialKey >= 0 && Arrows != null &&
            Arrows.Active[keyTutorialLock] && !CaptureHudHidden;
        bool TeachingKeyLock => KeyTutorialPending && CanInteract;
        bool ShowingKeyLockIntro => KeyTutorialPending && Time.unscaledTime < keyTutorialIntroUntil;
        bool WaitingForTutorialKey => KeyTutorialPending && !Arrows.Active[keyTutorialKey] && Arrows.IsLocked(keyTutorialLock);
        int KeyTutorialArrow => !ShowingKeyLockIntro && Arrows.Active[keyTutorialKey] ? keyTutorialKey : keyTutorialLock;
        sealed class BlockedFlight
        {
            public float elapsed,distance;
            public float ImpactTime=>Mathf.Clamp(.14f+distance*.035f,.18f,.48f);
            public float Duration=>ImpactTime+.28f;
            public float Offset => OffsetAt(elapsed);
            public float OffsetAt(float time) => time < ImpactTime
                ? distance * Mathf.SmoothStep(0, 1, time / ImpactTime)
                : distance * (1 - Mathf.SmoothStep(0, 1, (time - ImpactTime) / .28f));
        }
        int screenshotFrames;string capturePath;bool captureStarted;
        bool hintTutorialPending, hintTutorialSuspended;
        float hintTutorialRevealRemaining;
        bool HintAvailable => FeatureUnlocks.HintUnlocked(Progress) ||
            Mode == GameMode.Classic && LevelIndex + 1 >= FeatureUnlocks.HintLevel;
        bool HintTutorialActive => page == Page.Game && hintTutorialPending && !won && !failed && !CapturePlaying;
        bool HintTutorialAwaitingClick => HintTutorialActive && hintTutorialRevealRemaining <= 0;

        void UpdateHintTutorial(float delta)
        {
            if (!HintTutorialActive || paused || hintTutorialSuspended || hintTutorialRevealRemaining <= 0) return;
            hintTutorialRevealRemaining = Mathf.Max(0, hintTutorialRevealRemaining - Mathf.Min(delta, .1f));
            if (hintTutorialRevealRemaining > 0) return;
            hintTutorialPending = false;
            // Restore input while the normal hint pulse finishes.
            Progress.hintTutorialCompleted = true;
            SaveStore.Save(Progress);
        }

        bool hintAdPending;int hintRequestVersion,winHintReward;
        const int ContinueLives = 3;
        bool FreeContinue => AdsLevel <= 5;
        bool continueAdPending, continueAdFailed;
        bool RewardAdPending => hintAdPending || continueAdPending;
        DateTime dailyDate;
        string DailyDateKey => dailyDate.ToString("yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture);
        AdsController ads;
        public void SetNoAdsEntitlement(bool owned) => ads.SetNoAds(owned);
        readonly LevelResultTransition resultTransition=new LevelResultTransition();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Bootstrap(){if(FindFirstObjectByType<GameApp>()==null)new GameObject("Draw Arrow").AddComponent<GameApp>();}
        void Awake()
        {
            ApplyFrameRateTarget();
            Screen.sleepTimeout=SleepTimeout.NeverSleep;Progress=SaveStore.Load();
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;
            praiseSource = gameObject.AddComponent<AudioSource>();
            praiseSource.playOnAwake = false;
            praiseSource.spatialBlend = 0;
            praiseSource.volume = .65f;
            musicSource = gameObject.AddComponent<AudioSource>();
            musicSource.playOnAwake = false;
            musicSource.spatialBlend = 0;
            musicSource.loop = true;
            musicSource.volume = .8f;
            musicSource.clip = Resources.Load<AudioClip>("Audio/background_loop");
            Ink.Clicked=PlayUiClick;
            var camera = Camera.main;if(!camera){camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";}if(FindFirstObjectByType<AudioListener>()==null)camera.gameObject.AddComponent<AudioListener>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Ink.Paper;
            OpenInitialPage();
            ClaimCupLoginRewards();
            ads = gameObject.AddComponent<AdsController>();
            ads.Begin(AdsLevel, page == Page.Game);
            LoadNoAdsOffer();
            var args=Environment.GetCommandLineArgs();for(int i=0;i<args.Length;i++)
            {
                if(args[i]=="--mode"&&i+1<args.Length&&Enum.TryParse(args[i+1],out GameMode m))StartGame(m);
                if(args[i]=="--capture"&&i+1<args.Length)capturePath=args[i+1];
                if(args[i]=="--art-theme"&&i+1<args.Length&&int.TryParse(args[i+1],out int theme))CircuitStyle.Theme=theme;
                if(args[i]=="--smoke-dir"&&i+1<args.Length)StartCoroutine(SmokeAll(args[i+1]));
#if UNITY_EDITOR || DEVELOPMENT_BUILD
                if(args[i]=="--interaction-smoke-dir"&&i+1<args.Length)StartCoroutine(InteractionSmoke(args[i+1]));
#endif
            }
            AppAnalytics.Attach(gameObject);
        }

        const int FrameRateTarget = 60;
#if UNITY_ANDROID && !UNITY_EDITOR
        int lastDisplayHz;
        float nextDisplayCheck;

        static int DisplayModePriority(float hz)
        {
            // Treat 59.94 Hz and 119.88 Hz as their nominal rates.
            int rate = Mathf.RoundToInt(hz);
            if (rate <= 0 || rate % FrameRateTarget != 0) return int.MaxValue;
            return rate / FrameRateTarget;
        }

        static int FindCompatibleMode(AndroidJavaObject display, AndroidJavaObject current)
        {
            int width = current.Call<int>("getPhysicalWidth");
            int height = current.Call<int>("getPhysicalHeight");
            int bestId = 0, bestPriority = int.MaxValue;
            var modes = display.Call<AndroidJavaObject[]>("getSupportedModes");
            try
            {
                foreach (var mode in modes)
                {
                    if (mode.Call<int>("getPhysicalWidth") != width ||
                        mode.Call<int>("getPhysicalHeight") != height) continue;
                    int priority = DisplayModePriority(mode.Call<float>("getRefreshRate"));
                    if (priority >= bestPriority) continue;
                    bestPriority = priority;
                    bestId = mode.Call<int>("getModeId");
                }
            }
            finally
            {
                foreach (var mode in modes) mode.Dispose();
            }
            return bestId;
        }
#endif

        void ApplyFrameRateTarget()
        {
            Application.targetFrameRate = FrameRateTarget;

#if UNITY_ANDROID && !UNITY_EDITOR
            lastDisplayHz = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
            nextDisplayCheck = Time.unscaledTime + 1;
            using var unityPlayer = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
            using var activity = unityPlayer.GetStatic<AndroidJavaObject>("currentActivity");
            activity?.Call("runOnUiThread", new AndroidJavaRunnable(() =>
            {
                try
                {
                    using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                    using var currentActivity = player.GetStatic<AndroidJavaObject>("currentActivity");
                    using var window = currentActivity?.Call<AndroidJavaObject>("getWindow");
                    using var attributes = window?.Call<AndroidJavaObject>("getAttributes");
                    if (attributes == null) return;
                    using var decor = window.Call<AndroidJavaObject>("getDecorView");
                    using var display = decor?.Call<AndroidJavaObject>("getDisplay");
                    using var current = display?.Call<AndroidJavaObject>("getMode");
                    int modeId = 0;
                    if (current != null)
                    {
                        if (DisplayModePriority(display.Call<float>("getRefreshRate")) != int.MaxValue) return;
                        modeId = FindCompatibleMode(display, current);
                    }
                    // A specific mode takes precedence over the rate hint. If the
                    // display offers no suitable mode, leave the choice to Android.
                    float rate = modeId == 0 ? FrameRateTarget : 0;
                    if (attributes.Get<int>("preferredDisplayModeId") == modeId &&
                        Mathf.Approximately(attributes.Get<float>("preferredRefreshRate"), rate)) return;
                    attributes.Set("preferredDisplayModeId", modeId);
                    attributes.Set("preferredRefreshRate", rate);
                    window.Call("setAttributes", attributes);
                }
                catch (AndroidJavaException exception)
                {
                    Debug.LogWarning($"Could not request a 60 Hz Android display refresh rate: {exception.Message}");
                }
            }));
#endif
        }
        void OpenInitialPage()
        {
            page=Page.Home;
            if(TryResumeSavedRun())
            {
                Progress.hasStartedGame=true;SaveStore.Save(Progress);
                return;
            }
            if(Progress.hasStartedGame)return;
            StartGame(GameMode.Classic,0);
            Progress.hasStartedGame=true;SaveStore.Save(Progress);
        }
        void Update()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if (Time.unscaledTime >= nextDisplayCheck && Application.isFocused)
            {
                nextDisplayCheck = Time.unscaledTime + 1;
                int hz = Mathf.RoundToInt((float)Screen.currentResolution.refreshRateRatio.value);
                if (hz != lastDisplayHz || Application.targetFrameRate != FrameRateTarget)
                    ApplyFrameRateTarget();
            }
#endif
#if DEVELOPMENT_BUILD
            SampleGameplayFps();
#endif
            bool playing = page == Page.Game && CanInteract;
            ads.Tick(AdsLevel, playing && !CaptureHudHidden, paused || failed || won || modalHelp || profileOpen || dailyChallengeOpen || dailyWinOpen || settingsOpen || CaptureHudHidden);
            UpdateMusic();
            if (ads.Blocking) { StopPraise(); return; }
            if (!Progress.sound || paused || failed || CapturePlaying || CaptureHudHidden || LevelToolsOpen)
                StopPraise();
            // Count only time available to play, not menus, ads or time in the background.
            if (Application.isFocused && !CapturePlaying)
            {
                if (playing && Arrows != null)
                {
                    arrowThinkingTime += Time.unscaledDeltaTime;
                    UpdateMoveNotice(Time.unscaledDeltaTime);
                }
                if (page == Page.Game && !paused && !modalHelp && !LevelToolsOpen && arrowLikeElapsed >= 0)
                {
                    arrowLikeElapsed += Time.unscaledDeltaTime;
                    if (arrowLikeElapsed >= ArrowLikeDuration) arrowLikeElapsed = -1;
                }
            }
            UpdateHintTutorial(Time.unscaledDeltaTime);
            LaunchPendingMoreGame();
            if(resultTransition.Take(out var nextMode,out int nextIndex))
            {
                void Advance()
                {
                    if(nextMode!=GameMode.Daily&&nextIndex>=CircuitLevels.LevelCount(nextMode))
                        ReturnHome();
                    else if (nextMode == GameMode.Daily) StartDailyChallenge(dailyDate, restart: true);
                    else StartGame(nextMode,nextIndex,restart: failed);
                }
                if (!won || !ads.TryLevelEnd(AdsLevel, Advance)) Advance();
                return;
            }
            if(page==Page.Game&&CanInteract)arrowPress.Tick(Time.unscaledTime);
            if (page == Page.Game && TeachingFreeze && float.IsPositiveInfinity(freezeIntroUntil))
                freezeIntroUntil = Time.unscaledTime + MechanicTutorialFocusDuration;
            if (page == Page.Game && TeachingKeyLock && float.IsPositiveInfinity(keyTutorialIntroUntil))
                keyTutorialIntroUntil = Time.unscaledTime + MechanicTutorialFocusDuration;
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            UpdateCapturePlayback();
#endif
            if(page==Page.Game&&!paused&&!modalHelp&&!LevelToolsOpen)
                foreach(var arrow in flying)
                {
                    arrow.elapsed+=Time.unscaledDeltaTime;
                    if (arrow.id == pendingArrowLike && arrow.elapsed > 0)
                    {
                        pendingArrowLike = -1;
                        arrowLikeElapsed = 0;
                    }
                }
            for (int i = flying.Count - 1; i >= 0; i--)
            {
                var arrow = flying[i];
                if (arrow.elapsed < FlightDuration(arrow.id)) continue;
                if (Arrows.CollectExitedKey(arrow.id))
                {
                    keyUnlockStarted[Level.arrows[arrow.id].KeyID] = Time.unscaledTime;
                    Play("key_unlock", .55f);
                }
                CompleteArrowGridTrace(arrow.id);
                flying.RemoveAt(i);
            }
            if (page == Page.Game && !paused && !modalHelp && !LevelToolsOpen && !failed)
            {
                UpdateCupCounter(Time.unscaledDeltaTime);
                for (int i = sideConfettiAges.Count - 1; i >= 0; i--)
                {
                    sideConfettiAges[i] += Time.unscaledDeltaTime;
                    if (sideConfettiAges[i] >= SideConfettiDuration) sideConfettiAges.RemoveAt(i);
                }
            }
            UpdateArrowSwitchTutorial();
            if (page == Page.Game && !paused)
                UpdateVictory(Time.unscaledDeltaTime);
            if(page==Page.Game&&!paused&&!modalHelp&&!LevelToolsOpen&&blockedFlights.Count>0)
            {
                var finished=new List<int>();
                foreach(var pair in blockedFlights)
                {
                    pair.Value.elapsed+=Time.unscaledDeltaTime;
                    if(pair.Value.elapsed>=pair.Value.ImpactTime)collidedArrows.Add(pair.Key);
                    if(pair.Value.elapsed>=pair.Value.Duration)finished.Add(pair.Key);
                }
                foreach(int id in finished)blockedFlights.Remove(id);
            }
            if(!Progress.sound&&audioSource.isPlaying)audioSource.Stop();
            if(page==Page.Game&&!paused&&!won&&!failed&&!LevelToolsOpen&&hardLevelClearRate==0&&!ArrowsAreAppearing)
            {
                elapsed+=Time.unscaledDeltaTime;
                if(Modes.IsTimed(Mode))
                {
                    timeLeft-=Time.unscaledDeltaTime;
                    if(Mode==GameMode.Battle){botProgress=Mathf.Clamp01(botProgress+Time.unscaledDeltaTime/Mathf.Max(30,Arrows.Active.Length*2.8f));if(botProgress>=1)Lose("The local opponent finished first.");}
                    if(timeLeft<=0)Lose(Mode==GameMode.SharkRush?"The shark caught up. Try again!":"Time is up. Try a different route.");
                }
            }
            TickRunSave();
            if(!string.IsNullOrEmpty(capturePath)&&!captureStarted&&++screenshotFrames>35){captureStarted=true;StartCoroutine(Capture());}
            if (!HintTutorialActive && Input.GetKeyDown(KeyCode.Escape))
            {
                if (GetActiveOverlay() == Overlay.DailyWin) CloseDailyWin();
                else if (rateUsPending && WinPopupVisible) rateUsPending = false;
                else if (modalHelp) modalHelp = false;
                else if (settingsOpen) settingsOpen = false;
                else if (starRaceOpen) starRaceOpen = false;
                else if (dailyChallengeOpen)
                {
                    if (dailyCollectionOpen) dailyCollectionOpen = false;
                    else dailyChallengeOpen = false;
                }
                else if (moreGamesOpen) moreGamesOpen = false;
                else if (noAdsOfferOpen) CloseNoAdsOffer();
                else if (renameOpen) CloseProfileRename();
                else if (profileOpen) CloseHomeProfile();
                else if (LevelToolsOpen) CloseLevelTestTools();
                else ReturnHome();
            }
        }
        void ReturnHome()
        {
            StopPraise();
            CloseDailyWin();
            CancelStarRaceVictory();
            SaveCurrentRun();
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            ResetCaptureTools();
#endif
            newlyUnlockedFeatureLevel = 0;
            hardLevelClearRate = 0;
            resultTransition.Clear();
            hintRequestVersion++;
            CloseLevelTestTools();
            CancelArrowPress();paused=won=failed=modalHelp=false;
            victoryPhase = VictoryPhase.None;
            victoryFinalArrow = -1;
            page=Page.Home;SaveStore.Save(Progress);
        }
        IEnumerator Capture(){yield return null;ScreenCapture.CaptureScreenshot(capturePath);yield return new WaitForSeconds(1);Application.Quit();}
        IEnumerator SmokeAll(string directory)
        {
            Directory.CreateDirectory(directory);yield return null;
            page=Page.Home;yield return new WaitForSecondsRealtime(1.6f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"00-Home.png"));yield return null;
            int checkedModes=0;
            foreach(GameMode mode in Enum.GetValues(typeof(GameMode)))
            {
                if (!CircuitLevels.SupportsMode(mode) || (mode == GameMode.Daily && !FeatureUnlocks.DailyUnlocked(Progress))) continue;
                if (mode != GameMode.Classic && mode != GameMode.Daily && !FeatureUnlocks.MoreGamesUnlocked(Progress)) continue;
                StartGame(mode,0);for(int f=0;f<4;f++)yield return null;
                ScreenCapture.CaptureScreenshot(Path.Combine(directory,((int)mode+1).ToString("00")+"-"+mode+".png"));yield return null;
                if(Arrows!=null){int i=Arrows.Hint();if(i>=0){int before=Arrows.Remaining;TapArrow(i);if(Arrows.Remaining!=before-1)throw new Exception("Smoke removal "+mode);Undo();if(Arrows.Remaining!=before)throw new Exception("Smoke undo "+mode);}}
                if(OneLine!=null){foreach(int n in Level.solution)if(!OneLine.Visit(n))throw new Exception("Smoke Euler path");}
                if(Schulte!=null){for(int n=1;n<=Schulte.Numbers.Length;n++)if(!Schulte.Tap(Array.IndexOf(Schulte.Numbers,n)))throw new Exception("Smoke Schulte");}
                checkedModes++;Debug.Log("DRAW_ARROW_MODE_SMOKE "+mode);
            }
            foreach(int theme in new[]{0,1,2})
            {
                CircuitStyle.Theme=theme;page=Page.Home;yield return new WaitForSecondsRealtime(1.6f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Theme-"+theme+"-Home.png"));yield return null;
                settingsOpen=true;yield return new WaitForSecondsRealtime(.5f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Theme-"+theme+"-Settings.png"));yield return null;settingsOpen=false;
                StartGame(GameMode.Classic,0);paused=true;yield return new WaitForSecondsRealtime(1.6f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Theme-"+theme+"-Pause.png"));yield return null;paused=false;
            }
            CircuitStyle.Theme=0;StartGame(GameMode.Classic,0);paused=true;yield return new WaitForSecondsRealtime(1.6f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Modal-Pause.png"));yield return null;
            paused=false;foreach(int i in Arrows.Solve())Arrows.Remove(i);won=true;yield return new WaitForSecondsRealtime(1.6f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Modal-Win.png"));yield return null;
            won=false;failed=true;toast="No hearts left.";yield return new WaitForSecondsRealtime(1.6f);ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Modal-Fail.png"));yield return null;
            File.WriteAllText(Path.Combine(directory,"smoke.json"),"{\"passed\":true,\"modes\":"+checkedModes+",\"artThemes\":3}");yield return new WaitForSeconds(1);Application.Quit();
        }
        static int GetHardLevelClearRate(int index)
        {
            if (!PlayerPrefs.HasKey(HardLevelRateSeedKey))
            {
                PlayerPrefs.SetInt(HardLevelRateSeedKey, BitConverter.ToInt32(Guid.NewGuid().ToByteArray(), 0));
                PlayerPrefs.Save();
            }

            unchecked
            {
                uint value = (uint)PlayerPrefs.GetInt(HardLevelRateSeedKey) + (uint)index * 0x9E3779B9u;
                value = (value ^ (value >> 16)) * 0x7FEB352Du;
                value = (value ^ (value >> 15)) * 0x846CA68Bu;
                return 80 + (int)((value ^ (value >> 16)) % 11);
            }
        }

        public void StartGame(GameMode mode,int index=-1) => StartGame(mode,index,restart: false);

        void RememberMoreGameLevel(GameMode mode, int levelIndex)
        {
            if (Progress == null || mode == GameMode.Classic || mode == GameMode.Daily ||
                !CircuitLevels.SupportsMode(mode) || (uint)(int)mode >= (uint)Progress.levels.Length)
                return;

            int levelCount = CircuitLevels.LevelCount(mode);
            if (levelCount <= 0) return;
            int currentLevel = Mathf.Clamp(levelIndex, 0, levelCount - 1);
            if (Progress.levels[(int)mode] < currentLevel)
            {
                // Keep the level being played so More Games resumes here after a loss.
                Progress.levels[(int)mode] = currentLevel;
                SaveStore.Save(Progress);
            }
        }

        void StartGame(GameMode mode,int index,bool restart)
        {
            if (!CircuitLevels.SupportsMode(mode)) { Notify("Coming soon"); return; }
            if(mode==GameMode.Daily&&!FeatureUnlocks.DailyUnlocked(Progress))
            {Notify("Unlock at level "+FeatureUnlocks.DailyLevel);return;}
            if(mode!=GameMode.Classic&&mode!=GameMode.Daily&&!FeatureUnlocks.MoreGamesUnlocked(Progress))
            {Notify("Unlock at level "+FeatureUnlocks.MoreGamesLevel);return;}
            StopPraise();
            dailyWinOpen = settingsOpen = false;
            continueAdPending = continueAdFailed = false;
            dailyWinJustEarned = false;
            SaveCurrentRun();
            PrepareDailyChallenge(mode, restart);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            ResetCaptureTools();
#endif
            hintTutorialPending = false;
            hintTutorialRevealRemaining = 0;
            zoomTutorialComplete = false;
            newlyUnlockedFeatureLevel = 0;
            rateUsPending = false;
            CloseLevelTestTools();
            hintRequestVersion++;winHintReward=0;
            resultTransition.Clear();
            CancelArrowPress();
            arrowCombo = 0;
            arrowAppearanceStart = float.PositiveInfinity;
            arrowThinkingTime = 0;
            ResetMoveNotice();
            arrowLikeElapsed = -1;
            pendingArrowLike = -1;
            var previousBoard = restart && mode == Mode && index == LevelIndex ? Arrows : null;
            Mode=mode;LevelIndex=index<0?(mode==GameMode.Classic?ActiveMainLevel:Progress.levels[(int)mode]):index;
            if(mode!=GameMode.Daily)LevelIndex=Mathf.Clamp(LevelIndex,0,CircuitLevels.LevelCount(mode)-1);
            if (mode == GameMode.Daily)
            {
                LevelIndex = dailyRunToRestore?.levelIndex ?? CircuitLevels.DailyLevelIndex(dailyDate);
            }
            RememberMoreGameLevel(mode, LevelIndex);
            hardLevelClearRate = mode == GameMode.Classic && CircuitLevels.IsHardMainLevel(LevelIndex)
                ? GetHardLevelClearRate(LevelIndex)
                : 0;
            Arrows=null;Octa=null;OneLine=null;Links=null;Schulte=null;history.Clear();flying.Clear();blockedFlights.Clear();collidedArrows.Clear();motionPaths.Clear();rainbowArrows.Clear();cupArrows.Clear();cupArrowCount=0;cupFlights.Clear();cupSlide=cupHold=0;tray.Colors.Clear();
            projectedArrows.Clear();
            dotGlowEnd.Clear();
            tracedGridDots.Clear();
            immobileShakeStarted.Clear();
            iceBreakStarted.Clear();
            keyUnlockStarted.Clear();
            freezeTutorialStarter = freezeTutorialFrozen = -1;
            keyTutorialKey = keyTutorialLock = -1;
            freezeIntroUntil = float.PositiveInfinity;
            keyTutorialIntroUntil = float.PositiveInfinity;
            freezeCountRevealAt = 0;
            CancelStarRaceVictory();
            won=failed=paused=false;hearts=mode==GameMode.OneLife?1:3;moves=0;elapsed=0;timeLeft=mode==GameMode.SharkRush?22:mode==GameMode.Battle?150:90;botProgress=0;hint=-1;zoom=1;pan=Vector2.zero;
            for (int i = 0; i < heartBreakStarted.Length; i++)
                heartBreakStarted[i] = float.NegativeInfinity;
            victoryPhase = VictoryPhase.None;
            victoryFinalArrow = -1;
            if(mode==GameMode.Schulte){Schulte=new SchulteBoard(3+Mathf.Min(LevelIndex/3,3),137+LevelIndex);Level=null;}
            else
            {
                Level=mode == GameMode.Daily && dailyRunToRestore != null
                    ? dailyRunToRestore.level : CircuitLevels.Load(mode,LevelIndex);
                if(mode==GameMode.OctaArrows)Octa=new OctaBoard(Level);
                else if(mode==GameMode.LinkDots)Links=new LinkBoard(Level);
                else if(mode==GameMode.OneLine)OneLine=new OneLineBoard(Level);
                else
                {
                    Arrows=mode == GameMode.Daily ? CreateDailyBoard()
                        : new ArrowBoard(Level,mode==GameMode.Arrows3D,fitInitialGaps:true);
                    bool teachFreeze = Arrows.HasIce && mode == GameMode.Classic &&
                        LevelIndex + 1 == CircuitLevels.FirstFreezeLevel;
                    if (mode != GameMode.Daily && previousBoard != null && previousBoard.Level.id == Level.id)
                        Arrows.RelocateIceForRestart(previousBoard, teachFreeze);
                    if (teachFreeze)
                        Arrows.FindFirstThaw(out freezeTutorialStarter, out freezeTutorialFrozen);
                    if (Arrows.HasKeyLocks && mode == GameMode.Classic && LevelIndex + 1 == CircuitLevels.FirstKeyLockLevel)
                        Arrows.FindFirstKeyUnlock(out keyTutorialKey, out keyTutorialLock);
                }
                if(mode==GameMode.Arrows3D){var view=Level.initialView;yaw=view!=null&&view.Length>=3?view[1]:-45;pitch=view!=null&&view.Length>=3?-view[0]:18;roll=view!=null&&view.Length>=3?view[2]:18;}
            }
            SetupCupArrows();
            SetupHardRainbowArrows();
            urgentIndex=Arrows!=null?Arrows.Hint():-1;countdownDeadline=8;page=Page.Game;
            switchTutorial = mode == GameMode.ArrowSwitch && LevelIndex == 0
                ? SwitchTutorialStep.OpenGate : SwitchTutorialStep.Complete;
            workshopTutorial = mode == GameMode.ArrowWorkshop && LevelIndex == 0
                ? WorkshopTutorialStep.ChooseTool : WorkshopTutorialStep.Complete;
            workshopRotateSelected = false;
            gameScreenVersion++;
            hintTutorialPending = mode == GameMode.Classic && LevelIndex + 1 == FeatureUnlocks.HintLevel &&
                !Progress.hintTutorialCompleted && !CapturePlaying;
            CaptureWinPreview();
            RestoreCurrentRun(restart);
            sideConfettiAges.Clear();
            int cleared = Arrows == null ? 0 : Arrows.TargetCount - Arrows.Remaining;
            nextConfettiClear = (cleared / ConfettiInterval + 1) * ConfettiInterval;
            if (ads) ads.LevelChanged(AdsLevel);
            winMonthlyCupEarned = false;
            if (!CapturePlaying) Play("level_start", .38f);
        }
        void TapArrow(int i)
        {
            if(paused||won||failed||HintTutorialActive||hardLevelClearRate!=0)return;
            if(i<0||i>=Arrows.Active.Length||!Arrows.Active[i]||blockedFlights.ContainsKey(i))return;
            ResetMoveNotice();
            if (FreezeTutorialPending && !CapturePlaying &&
                (ShowingFreezeIntro || ShowingFreezeCountdown || i != FreezeTutorialArrow)) return;
            if (KeyTutorialPending && !CapturePlaying &&
                (ShowingKeyLockIntro || WaitingForTutorialKey || i != KeyTutorialArrow)) return;
            if (Arrows.IceCount(i) > 0 || Arrows.IsLocked(i))
            {
                immobileShakeStarted[i] = Time.unscaledTime;
                Play("arrow_click", .48f);
                return;
            }
            if (Mode == GameMode.ArrowWorkshop && workshopRotateSelected)
            {
                TurnWorkshopArrow(i);
                return;
            }
            Play("arrow_click",.48f);
            if(Arrows.CanExit(i))
            {
                RecordArrowUndo(i);
                var originalColor = ArrowColor(i, feedback: false);
                Arrows.Remove(i, deferKey: true);moves++;hint=-1;flying.Add(new FlyingArrow{id=i,elapsed=0,color=originalColor});Play("arrow_out_soft",.55f);
                CollectCupArrow(i);
                if (IsRainbowArrow(i)) ClearRainbowBonusArrows();
                // A rainbow tap can cross a multiple of ten without landing exactly on it.
                CheckClearMilestone(Arrows.TargetCount - Arrows.Remaining);
                arrowThinkingTime = 0;
                if (Mode == GameMode.Daily) dailyRemovedArrows.Add(i);
                float now = Time.unscaledTime;
                if (i == freezeTutorialStarter && FreezeTutorialPending && !CapturePlaying)
                    freezeCountRevealAt = now + MechanicTutorialFocusDuration;
                bool brokeIce = false;
                if (Arrows.HasIce)
                    for (int arrow = 0; arrow < Arrows.Active.Length; arrow++)
                        if (Arrows.IceJustBroke(arrow))
                        {
                            iceBreakStarted[arrow] = arrow == freezeTutorialFrozen ? Mathf.Max(now, freezeCountRevealAt) : now;
                            brokeIce = true;
                        }
                if (brokeIce) Play("ice_break", .45f);
                arrowCombo = now - lastComboClear <= ArrowComboWindow ? arrowCombo + 1 : 1;
                lastComboClear = now;
                if (arrowCombo >= 3 && arrowCombo % 3 == 0) Play("combo", .24f);
                if (arrowCombo >= 2)
                    arrowComboHorizontalOffset = UnityEngine.Random.Range(-.07f, .07f);
                AdvanceArrowSwitchAfterTap(i);
                if (TeachingWorkshop && workshopTutorial == WorkshopTutorialStep.ClearArrow && i == WorkshopTutorialArrow)
                    workshopTutorial = WorkshopTutorialStep.Complete;
                if(Mode==GameMode.ArrowClash){if(tray.Add(Level.arrows[i].color))Play("arrow_collect");if(tray.Full){Lose("The seven slots are full. Match three of a color.");return;}}
                if(Mode==GameMode.SharkRush)timeLeft=Mathf.Min(35,timeLeft+2.5f);
                if(Mode==GameMode.Countdown&&i==urgentIndex){urgentIndex=Arrows.Hint();countdownDeadline=moves+8;}
                if(Mode==GameMode.Countdown&&moves>=countdownDeadline)
                {
                    int urgent=UrgentArrow();if(urgent>=0&&Arrows.Active[urgent]){Lose("The marked arrow ran out of moves.");return;}
                }
                if(Arrows.Remaining==0)
                {
                    if(Mode==GameMode.ArrowClash&&tray.Colors.Count>0){Lose("No arrows remain, but the tray still has unmatched colors.");return;}
                    Win();
                }
                else if (arrowCombo >= 2 && RequestPraise(ComboVoices[comboVoiceIndex]))
                    comboVoiceIndex = (comboVoiceIndex + 1) % ComboVoices.Length;
            }
            else
            {
                arrowCombo = 0;
                if(!Arrows.Cube)blockedFlights[i]=new BlockedFlight{distance=Arrows.BlockedTravel(i)};
                if (Mode != GameMode.Daily || dailyDeductedArrows.Add(i))
                {
                    hearts--;
                    heartBreakStarted[hearts] = Time.unscaledTime;
                }
                Play("arrow_back");Notify(Arrows.ChameleonGateLocked(i)
                    ? "The arrow must match its gate." : "This arrow is blocked. Clear its path first.");
                Vibrate();if(hearts<=0)Lose("No hearts left. Every puzzle has another way.");
            }
            SaveCurrentRun();
        }
        void SetupHardRainbowArrows()
        {
            if (Mode != GameMode.Classic || Level == null || !CircuitLevels.IsHardMainLevel(LevelIndex) ||
                Level.solution == null || Level.solution.Length < 4) return;
            int count = Mathf.Min(3, Mathf.Max(1, Level.solution.Length / 45));
            for (int n = 1; n <= count; n++)
            {
                int solutionIndex = Mathf.Clamp(Level.solution.Length * n / (count + 1), 0, Level.solution.Length - 1);
                for (int offset = 0; offset < Level.solution.Length; offset++)
                {
                    int arrow = Level.solution[(solutionIndex + offset) % Level.solution.Length];
                    if ((uint)arrow >= (uint)Level.arrows.Length || IsCupArrow(arrow) || Level.arrows[arrow].KeyID > 0 ||
                        Level.arrows[arrow].special != 0 || Level.arrows[arrow].IceCount > 0)
                        continue;
                    if (rainbowArrows.Add(arrow)) break;
                }
            }
        }
        void SetupCupArrows()
        {
            if (Mode != GameMode.Classic || !FeatureUnlocks.StarRaceUnlocked(Progress) ||
                Level == null || Level.arrows == null || Level.arrows.Length == 0)
                return;
            Progress.classicCupArrowCounts ??= new byte[CircuitLevels.MainSetCount];
            if (Progress.classicCupArrowCounts.Length != CircuitLevels.MainSetCount)
                Array.Resize(ref Progress.classicCupArrowCounts, CircuitLevels.MainSetCount);
            cupArrowCount = Progress.classicCupArrowCounts[LevelIndex];
            if (cupArrowCount < 2 || cupArrowCount > 6)
            {
                cupArrowCount = UnityEngine.Random.Range(2, 7);
                Progress.classicCupArrowCounts[LevelIndex] = (byte)cupArrowCount;
                SaveStore.Save(Progress);
            }
            int target = Mathf.Min(cupArrowCount, Level.arrows.Length);
            if (target <= 0) return;
            int[] order = Level.solution != null && Level.solution.Length > 0 ? Level.solution : null;
            if (order == null)
            {
                order = new int[Level.arrows.Length];
                for (int index = 0; index < order.Length; index++) order[index] = index;
            }
            for (int n = 0; cupArrows.Count < target && n < order.Length * 2; n++)
            {
                int arrow = order[(n * order.Length / target) % order.Length];
                if ((uint)arrow < (uint)Level.arrows.Length) cupArrows.Add(arrow);
            }
            for (int arrow = 0; cupArrows.Count < target && arrow < Level.arrows.Length; arrow++)
                cupArrows.Add(arrow);
            cupArrowCount = cupArrows.Count;
        }
        void CollectCupArrow(int id)
        {
            if (!IsCupArrow(id)) return;
            float age = cupFlights.Count == 0 ? 0 : Mathf.Min(0, cupFlights[cupFlights.Count - 1].age - .10f);
            cupFlights.Add((id, Project(Arrows.Head(id)), boardCell, age));
        }

        void UpdateCupCounter(float delta)
        {
            cupHold = Mathf.Max(0, cupHold - delta);
            for (int i = cupFlights.Count - 1; i >= 0; i--)
            {
                var token = cupFlights[i];
                token.age += delta;
                if (token.age < CupFlightDuration) cupFlights[i] = token;
                else
                {
                    cupFlights.RemoveAt(i);
                    cupHold = CupHoldDuration;
                }
            }
            bool visible = cupFlights.Count > 0 || cupHold > 0;
            cupSlide = Mathf.MoveTowards(cupSlide, visible ? 1 : 0, delta / (visible ? .19f : .23f));
        }

        bool IsCupArrow(int arrow) => cupArrows.Contains(arrow);
        bool IsRainbowArrow(int arrow) => rainbowArrows.Contains(arrow);
        int FindRainbowBonusArrow()
        {
            for (int arrow = 0; arrow < Arrows.Active.Length; arrow++)
                if (!IsRainbowArrow(arrow) && Arrows.Active[arrow] && Arrows.CanExit(arrow)) return arrow;
            return -1;
        }
        void ClearRainbowBonusArrows()
        {
            int bonusCount = 2 + (LevelIndex % 2);
            for (int bonus = 0; bonus < bonusCount; bonus++)
            {
                int arrow = FindRainbowBonusArrow();
                if (arrow < 0) break;
                RecordArrowUndo(arrow);
                var originalColor = ArrowColor(arrow, feedback: false);
                if (!Arrows.Remove(arrow, deferKey: true)) break;
                moves++;
                flying.Add(new FlyingArrow { id = arrow, elapsed = 0, color = originalColor });
                CollectCupArrow(arrow);
            }
        }
        int UrgentArrow()=>urgentIndex;
        void Win() => CompleteWin(isTestWin: CapturePlaying);

        void CompleteWin(bool isTestWin)
        {
            if (won) return;
            won = true;
            if (Mode != GameMode.Daily) ArrowRunProgress.Clear(Progress, Mode, LevelIndex);
            var winUtc = DateTime.UtcNow;
            string cupWeek = StarRace.WeekKey(winUtc);
            int previousCupStars = CurrentStarRaceStars(cupWeek);
#if UNITY_ANDROID && !UNITY_EDITOR
            rateUsPending = Mode == GameMode.Classic && LevelIndex == 5 &&
                PlayerPrefs.GetInt(RateUsShownKey, 0) == 0;
#endif
            resultTransition.Begin(Mode,LevelIndex,true);
            bool firstDailyWin = Mode == GameMode.Daily &&
                DailyChallengeResults.RecordWin(Progress, DailyDateKey, Mathf.Max(1, Mathf.RoundToInt(elapsed * 1000)));
            winMonthlyCupEarned = firstDailyWin && DailyChallengeProgress.HasMonthCup(Progress, dailyDate.Year, dailyDate.Month);
            winHintReward = Mode == GameMode.Daily ? (firstDailyWin ? 1 : 0)
                : HintEconomy.RewardWin(Progress, Mode, LevelIndex + 1);
            if (Mode != GameMode.Daily || firstDailyWin)
            {
                Progress.wins++;
                if (Mode != GameMode.Daily)
                {
                    Progress.streak++;
                    Progress.bestStreak = Mathf.Max(Progress.streak, Progress.bestStreak);
                }
                Progress.coins += 50 + hearts * 10;
            }
            bool unlockingDailyWin = Mode == GameMode.Classic && !FeatureUnlocks.DailyWinUnlocked(Progress) &&
                LevelIndex + 1 >= FeatureUnlocks.DailyWinRequiredLevel - 1;
            if(Mode==GameMode.Classic)
            {
                newlyUnlockedFeatureLevel = FeatureUnlocks.NewlyUnlockedLevel(Progress, LevelIndex + 1);
                Progress.SelectedClassicIndex=Mathf.Max(Progress.SelectedClassicIndex,LevelIndex+1);
                FeatureUnlocks.RecordMainWin(Progress,LevelIndex+1);
                if (!isTestWin && cupArrowCount > 0)
                    winHintReward += StarRace.RecordClassicWin(Progress,cupArrowCount,winUtc);
            }
            else if (Mode != GameMode.Daily)
                Progress.levels[(int)Mode]=Mathf.Max(Progress.levels[(int)Mode],LevelIndex+1);
            if (!isTestWin || (unlockingDailyWin && !CapturePlaying))
            {
                dailyWinJustEarned = DailyWin.RecordClear(Progress, Mode, winUtc, dailyDate) ||
                    (unlockingDailyWin && DailyWin.AvailableHints(Progress, winUtc) > 0);
                if (dailyWinJustEarned) Play("daily_progress", .28f);
            }
            if (!isTestWin) RecordRankedWin();
            SaveStore.Save(Progress);
            if (!AutoAdvanceAfterWin && cupArrowCount > 0) PrepareStarRaceVictory(previousCupStars, cupWeek, isTestWin);
            if (!isTestWin) _ = SyncRankedWinAsync(Mode, syncWeekly: starRaceVictory == null);
            if (Arrows != null && !Arrows.Cube && flying.Count > 0)
            {
                victoryFinalArrow = flying[flying.Count - 1].id;
                victoryPhase = VictoryPhase.Flight;
            }
            else BeginVictoryConfetti();
        }

        void BeginVictoryConfetti()
        {
            victoryPhase = VictoryPhase.Confetti;
            victoryConfettiElapsed = 0;
            victoryWord = VictoryWords[UnityEngine.Random.Range(0, VictoryWords.Length)];
            victoryLetters = Array.ConvertAll(victoryWord.Text.ToCharArray(), letter => letter.ToString());
            victoryLetterWidths = null;
            Play("result_fireworks", .4f);
            Play(winMonthlyCupEarned ? "cup_earned" : "result_pass", .52f);
            RequestPraise(victoryWord.Text == "Victory" || victoryWord.Text == "Clear!" ? "voice_victory" : "voice_well_done");
        }

        void UpdateVictory(float delta)
        {
            if (victoryPhase == VictoryPhase.Flight && flying.Count == 0)
            {
                if (!Arrows.CageUnlocked) { BeginVictoryConfetti(); return; }
                rescueElapsed = 0;
                rescuePan = pan;
                rescueZoom = zoom;
                CancelArrowPress();
                victoryPhase = VictoryPhase.Rescue;
            }
            else if (victoryPhase == VictoryPhase.Rescue)
            {
                float before = rescueElapsed;
                rescueElapsed += delta;
                float focus = Mathf.SmoothStep(0, 1, rescueElapsed / .32f);
                pan = Vector2.Lerp(rescuePan, Vector2.zero, focus);
                zoom = Mathf.Lerp(rescueZoom, 1f, focus);
                if (before < .32f && rescueElapsed >= .32f) Play("key_unlock", .7f);
                if (rescueElapsed >= 1.65f) BeginVictoryConfetti();
            }
            else if (victoryPhase == VictoryPhase.Confetti)
            {
                victoryConfettiElapsed += delta;
                if (victoryConfettiElapsed >= VictoryConfettiDuration)
                {
                    if (AutoAdvanceAfterWin)
                    {
                        victoryPhase = VictoryPhase.None;
                        resultTransition.Request();
                    }
                    else victoryPhase = starRaceVictory != null ? VictoryPhase.CupRank : VictoryPhase.None;
                }
            }
            else if (victoryPhase == VictoryPhase.CupRank) UpdateStarRaceVictory(delta);
        }
        void Lose(string reason){if(failed||won)return;failed=true;resultTransition.Begin(Mode,LevelIndex,false);toast=reason;if(Mode!=GameMode.Daily)Progress.streak=0;SaveCurrentRun();SaveStore.Save(Progress);Play("result_fail",.6f);}

        void RequestContinue()
        {
            if (!failed || won || RewardAdPending || resultTransition.Pending) return;
            if (FreeContinue)
            {
                ResumeWithLives();
                return;
            }

            int version = gameScreenVersion;
            continueAdFailed = false;
            continueAdPending = true;
            if (ads) ads.Show(rewarded => FinishContinueAd(version, rewarded));
            else FinishContinueAd(version, false);
        }

        void FinishContinueAd(int version, bool rewarded)
        {
            if (!this || version != gameScreenVersion || !continueAdPending) return;
            continueAdPending = false;
            if (page != Page.Game || !failed || won || resultTransition.Pending) return;
            continueAdFailed = !rewarded;
            if (rewarded) ResumeWithLives();
        }

        void ResumeWithLives()
        {
            CancelArrowPress();
            ResetMoveNotice();
            failed = paused = false;
            resultTransition.Clear();
            toastUntil = 0;
            hearts = ContinueLives;
            if (Modes.IsTimed(Mode)) timeLeft = Mathf.Max(timeLeft, 15);
            if (Mode == GameMode.Battle && botProgress >= 1) botProgress = .75f;
            if (Mode == GameMode.Countdown) countdownDeadline = moves + 8;
            if (Octa != null && Octa.MovesLeft <= 0) Octa.MovesLeft = 5;
            if (Mode == GameMode.ArrowClash && (tray.Full || Arrows.Remaining == 0))
            {
                tray.Colors.Clear();
                if (Arrows.Remaining == 0) Win();
            }
            SaveCurrentRun();
        }
        void Notify(string text){toast=text;toastUntil=Time.unscaledTime+3;}
        void RecordArrowUndo(int arrow, bool rotation = false)
        {
            history.Push(new ArrowRunMove{arrow=arrow,rotation=rotation,colors=new List<int>(tray.Colors),
                hearts=hearts,moves=moves,urgent=urgentIndex,deadline=countdownDeadline});
        }

        void TurnWorkshopArrow(int arrow)
        {
            if (!Arrows.RotateWorkshopArrow(arrow))
            {
                Notify(Arrows.WorkshopTurnsRemaining > 0 ? "This arrow needs more room to turn." : "No turns left. Undo a move to try again.");
                return;
            }
            RecordArrowUndo(arrow, rotation: true);
            InvalidateWorkshopPath(arrow);
            workshopRotateSelected = false;
            moves++;
            hint = -1;
            if (TeachingWorkshop && workshopTutorial == WorkshopTutorialStep.TurnArrow)
                workshopTutorial = WorkshopTutorialStep.ClearArrow;
            Play("arrow_tap");
            SaveCurrentRun();
        }

        void InvalidateWorkshopPath(int arrow)
        {
            motionPaths.Remove(arrow);
            projectedArrows.Remove(arrow);
            collidedArrows.Remove(arrow);
        }

        void Undo()
        {
            if (HintTutorialActive) return;
            if(OneLine!=null){OneLine.Undo();hint=-1;return;}
            if(history.Count==0){Notify("No move to undo.");return;}
            var state=history.Peek();
            if (state.rotation)
            {
                if (!Arrows.RotateWorkshopArrow(state.arrow, undo: true)) return;
                InvalidateWorkshopPath(state.arrow);
                workshopRotateSelected = false;
            }
            else
            {
                Arrows.Restore(state.arrow);
                if (IsCupArrow(state.arrow)) cupFlights.RemoveAll(token => token.id == state.arrow);
                if (Mode == GameMode.Daily) dailyRemovedArrows.Remove(state.arrow);
            }
            history.Pop();
            ResetMoveNotice();
            pendingArrowLike = -1;
            arrowLikeElapsed = -1;
            immobileShakeStarted.Clear();
            iceBreakStarted.Clear();
            keyUnlockStarted.Clear();
            foreach (var arrow in flying) Arrows.CollectExitedKey(arrow.id);
            arrowCombo = 0;
            hint=-1;tray.Colors.Clear();tray.Colors.AddRange(state.colors);hearts=state.hearts;moves=state.moves;urgentIndex=state.urgent;countdownDeadline=state.deadline;failed=false;flying.Clear();blockedFlights.Clear();Play("arrow_tap");
            dotGlowEnd.Clear();
            tracedGridDots.Clear();
            SaveCurrentRun();
        }
        void Hint()
        {
            if (!HintAvailable) return;
            if (HintTutorialActive)
            {
                if (!HintTutorialAwaitingClick || paused || hintTutorialSuspended || ArrowsAreAppearing ||
                    hardLevelClearRate != 0 || ads && ads.Blocking) return;
                int target = KeyTutorialPending && Arrows.CanExit(keyTutorialKey) ? keyTutorialKey : FindHint();
                if (target < 0) return;
                CancelArrowPress();
                ApplyHint(target);
                hintTutorialRevealRemaining = 2f;
                return;
            }
            if(!CanInteract)return;
            if(Links!=null){Notify("Connect two matching dots. Draw around the other paths.");return;}
            int found=FindHint();
            if(found<0)
            {
                Notify(Mode == GameMode.ArrowWorkshop && Arrows.WorkshopTurnsRemaining > 0
                    ? "Try Rotate to open a new path." : "No simple hint on this board. Undo a move or restart.");
                return;
            }
            // Repeated taps on the currently highlighted target do not spend again.
            if(found==hint&&Time.unscaledTime<hintUntil)return;
            if(HintEconomy.SpendFree(Progress,Mode,LevelIndex)){ApplyHint(found);return;}
            int request=++hintRequestVersion;
            hintAdPending=true;paused=true;CancelArrowPress();
            ads.Show(rewarded=>
            {
                if(!this)return;
                hintAdPending=false;
                if(request!=hintRequestVersion)
                {if(rewarded){Progress.freeHints++;SaveStore.Save(Progress);}return;}
                paused=false;
                if(!rewarded){Notify("Ad not completed or unavailable. Try again.");return;}
                int target=FindHint();
                if(target<0||won||failed||page!=Page.Game)
                {Progress.freeHints++;SaveStore.Save(Progress);return;}
                ApplyHint(target);
            });
        }
        int FindHint()
        {
            if(Arrows!=null)
            {for(int i=0;i<Arrows.Active.Length;i++)if(!blockedFlights.ContainsKey(i)&&Arrows.CanExit(i))return i;return -1;}
            if(Octa!=null)return Octa.Hint();
            if(OneLine!=null)return OneLine.NextHint();
            if(Schulte!=null)return Array.IndexOf(Schulte.Numbers,Schulte.Next);
            return -1;
        }
        void ApplyHint(int target)
        {Progress.hintsUsed++;SaveStore.Save(Progress);hint=target;hintUntil=Time.unscaledTime+HintDuration;Play("hint_reveal");}
        void StopPraise()
        {
            if (praiseSource && praiseSource.isPlaying) praiseSource.Stop();
        }

        bool RequestPraise(string cue)
        {
            // Combo and victory share the same cooldown, including across level changes.
            if (!praiseSource || !Progress.sound || paused || failed || CapturePlaying || CaptureHudHidden ||
                LevelToolsOpen || praiseSource.isPlaying || AudioSettings.dspTime < nextPraiseTime) return false;
            if (!sounds.TryGetValue(cue, out var clip))
                sounds[cue] = clip = Resources.Load<AudioClip>("Audio/Designed/" + cue);
            if (!clip) return false;
            praiseSource.clip = clip;
            praiseSource.Play();
            nextPraiseTime = AudioSettings.dspTime + PraiseInterval;
            return true;
        }

        void PlayUiClick()=>Play("common_click_soft",.42f);
        void OnDestroy(){CancelStarRaceVictory();DetachNoAdsStore();if(Ink.Clicked==PlayUiClick)Ink.Clicked=null;}
        void Play(string name,float volume=.55f)
        {
            if (Progress == null || !Progress.sound || !audioSource || CapturePlaying) return;
            float now = Time.unscaledTime;
            if (lastSoundAt.TryGetValue(name, out float last) && now - last < .055f) return;
            lastSoundAt[name] = now;
            if (!sounds.TryGetValue(name, out var clip)) { clip = CircuitAudio.Create(name); sounds[name] = clip; }
            if (clip) audioSource.PlayOneShot(clip, volume);
        }
        void Vibrate()
        {
#if UNITY_ANDROID && !UNITY_EDITOR
            if(Progress.vibration)Handheld.Vibrate();
#endif
        }
        void UpdateMusic()
        {
            if (!musicSource || !musicSource.clip || Progress == null) return;
            bool audible = Progress.sound && !appPaused && !CapturePlaying && !CaptureHudHidden &&
                !(ads && (ads.Blocking || ads.OverlayOpen));
            if (!audible)
            {
                if (musicStarted && !musicPaused)
                {
                    musicSource.Pause();
                    musicPaused = true;
                }
                return;
            }
            if (!musicStarted)
            {
                musicSource.Play();
                musicStarted = true;
            }
            else if (musicPaused)
            {
                musicSource.UnPause();
                musicPaused = false;
            }
        }

        void OnApplicationPause(bool isPaused)
        {
            appPaused = isPaused;
            UpdateMusic();
            hintTutorialSuspended = isPaused;
            if (isPaused) CancelArrowPress();
            else
            {
                ClaimCupLoginRewards();
            }
            SaveCurrentRun();
            if (Progress != null) SaveStore.Save(Progress);
        }
        void OnApplicationQuit(){SaveCurrentRun();if(Progress!=null)SaveStore.Save(Progress);}
    }
}
