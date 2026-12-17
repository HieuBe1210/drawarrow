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
        enum Page { Home, Game, Settings }
        Page page;bool paused,won,failed,modalHelp;int hearts,moves,hint=-1;float hintUntil,elapsed,timeLeft,botProgress;
        float yaw=-35,pitch=22,roll,zoom=1;Vector2 pan,lastPointer;bool draggingBoard;string toast="";float toastUntil;int urgentIndex=-1,countdownDeadline;
        AudioSource audioSource;readonly Dictionary<string,AudioClip> sounds=new Dictionary<string,AudioClip>();
        readonly List<FlyingArrow> flying=new List<FlyingArrow>();
        const float ArrowComboWindow = 2.5f;
        int arrowCombo;
        float lastComboClear;
        float arrowComboHorizontalOffset;
        const float ArrowLikeWait = 3f;
        const float ArrowLikeDuration = 1f;
        float arrowThinkingTime;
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
            hint = -1;
            hintUntil = 0;
            Progress.hintTutorialCompleted = true;
            SaveStore.Save(Progress);
        }

        bool hintAdPending;int hintRequestVersion,winHintReward;
        bool continueAdPending;
        string continueAdError = "";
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
            Ink.Clicked=PlayUiClick;
            var camera = Camera.main;if(!camera){camera=new GameObject("Main Camera").AddComponent<Camera>();camera.tag="MainCamera";}if(FindFirstObjectByType<AudioListener>()==null)camera.gameObject.AddComponent<AudioListener>();camera.clearFlags=CameraClearFlags.SolidColor;camera.backgroundColor=Ink.Paper;
            OpenInitialPage();
            ClaimCupLoginRewards();
            if (!string.IsNullOrEmpty(Application.cloudProjectId)) _ = SyncRankingAsync(RankingCategory.Streak);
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

        static void ApplyFrameRateTarget()
        {
            const int targetFrameRate = 60;
            Application.targetFrameRate = targetFrameRate;

#if UNITY_ANDROID && !UNITY_EDITOR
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
                    if (attributes == null || Mathf.Approximately(attributes.Get<float>("preferredRefreshRate"), targetFrameRate))
                        return;

                    attributes.Set("preferredRefreshRate", (float)targetFrameRate);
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
#if DEVELOPMENT_BUILD
            SampleGameplayFps();
#endif
            bool playing = page == Page.Game && CanInteract;
            ads.Tick(AdsLevel, playing && !CaptureHudHidden, paused || failed || won || modalHelp || profileOpen || dailyChallengeOpen || dailyWinOpen || CaptureHudHidden);
            if (ads.Blocking) return;
            // Count only time available to play, not menus, ads or time in the background.
            if (Application.isFocused && !CapturePlaying)
            {
                if (playing && Arrows != null) arrowThinkingTime += Time.unscaledDeltaTime;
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
            if(!HintTutorialActive && Input.GetKeyDown(KeyCode.Escape)){if(rateUsPending && WinPopupVisible)rateUsPending=false;else if(starRaceOpen)starRaceOpen=false;else if(dailyWinOpen)dailyWinOpen=false;else if(dailyChallengeOpen){if(dailyCollectionOpen)dailyCollectionOpen=false;else dailyChallengeOpen=false;}else if(moreGamesOpen)moreGamesOpen=false;else if(noAdsOfferOpen)CloseNoAdsOffer();else if(renameOpen)CloseProfileRename();else if(profileOpen)CloseHomeProfile();else if(LevelToolsOpen)CloseLevelTestTools();else ReturnHome();}
        }
        void ReturnHome()
        {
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
                page=Page.Settings;for(int f=0;f<3;f++)yield return null;ScreenCapture.CaptureScreenshot(Path.Combine(directory,"Theme-"+theme+"-Settings.png"));yield return null;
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

        void StartGame(GameMode mode,int index,bool restart)
        {
            if (!CircuitLevels.SupportsMode(mode)) { Notify("Coming soon"); return; }
            if(mode==GameMode.Daily&&!FeatureUnlocks.DailyUnlocked(Progress))
            {Notify("Unlock at level "+FeatureUnlocks.DailyLevel);return;}
            if(mode!=GameMode.Classic&&mode!=GameMode.Daily&&!FeatureUnlocks.MoreGamesUnlocked(Progress))
            {Notify("Unlock at level "+FeatureUnlocks.MoreGamesLevel);return;}
            dailyWinOpen = false;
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
            arrowLikeElapsed = -1;
            pendingArrowLike = -1;
            var previousBoard = restart && mode == Mode && index == LevelIndex ? Arrows : null;
            Mode=mode;LevelIndex=index<0?(mode==GameMode.Classic?ActiveMainLevel:Progress.levels[(int)mode]):index;
            if(mode!=GameMode.Daily)LevelIndex=Mathf.Clamp(LevelIndex,0,CircuitLevels.LevelCount(mode)-1);
            if (mode == GameMode.Daily)
            {
                LevelIndex = dailyRunToRestore?.levelIndex ?? CircuitLevels.DailyLevelIndex(dailyDate);
            }
            hardLevelClearRate = mode == GameMode.Classic && CircuitLevels.IsHardMainLevel(LevelIndex)
                ? GetHardLevelClearRate(LevelIndex)
                : 0;
            Arrows=null;Octa=null;OneLine=null;Links=null;Schulte=null;history.Clear();flying.Clear();blockedFlights.Clear();collidedArrows.Clear();motionPaths.Clear();tray.Colors.Clear();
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
            if (ads) ads.LevelChanged(AdsLevel);
            winMonthlyCupEarned = false;
            if (!CapturePlaying) Play("level_start", .38f);
        }
        void TapArrow(int i)
        {
            if(paused||won||failed||HintTutorialActive||hardLevelClearRate!=0)return;
            if(i<0||i>=Arrows.Active.Length||!Arrows.Active[i]||blockedFlights.ContainsKey(i))return;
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
                if (arrowCombo >= 3 && arrowCombo % 3 == 0) Play("combo", .3f);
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
            if(Mode==GameMode.Classic)
            {
                newlyUnlockedFeatureLevel = FeatureUnlocks.NewlyUnlockedLevel(Progress, LevelIndex + 1);
                Progress.SelectedClassicIndex=Mathf.Max(Progress.SelectedClassicIndex,LevelIndex+1);
                FeatureUnlocks.RecordMainWin(Progress,LevelIndex+1);
                if (!isTestWin)
                    winHintReward += StarRace.RecordClassicWin(Progress,LevelIndex,StarRace.StarsFromHearts(hearts),winUtc);
            }
            else if (Mode != GameMode.Daily)
                Progress.levels[(int)Mode]=Mathf.Max(Progress.levels[(int)Mode],LevelIndex+1);
            if (!isTestWin)
            {
                dailyWinJustEarned = DailyWin.RecordClear(Progress, Mode, DateTime.UtcNow, dailyDate);
                if (dailyWinJustEarned) Play("daily_progress", .28f);
                RecordRankedWin();
            }
            SaveStore.Save(Progress);
            if (!AutoAdvanceAfterWin) PrepareStarRaceVictory(previousCupStars, cupWeek, isTestWin);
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
            Play(winMonthlyCupEarned ? "cup_earned" : "result_pass", .8f);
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
        void Lose(string reason){if(failed||won)return;failed=true;continueAdError="";resultTransition.Begin(Mode,LevelIndex,false);toast=reason;if(Mode!=GameMode.Daily)Progress.streak=0;SaveCurrentRun();SaveStore.Save(Progress);Play("result_fail",.6f);}

        void RequestRewardedContinue()
        {
            if (!failed || RewardAdPending || resultTransition.Pending) return;

            int version = gameScreenVersion;
            continueAdPending = true;
            continueAdError = "";
            CancelArrowPress();
            ads.Show(rewarded =>
            {
                if (!this) return;
                continueAdPending = false;
                if (version != gameScreenVersion || page != Page.Game || !failed) return;
                if (rewarded) ResumeAfterRewardedContinue();
                else continueAdError = "Ad unavailable or not completed. Try again.";
            });
        }

        void ResumeAfterRewardedContinue()
        {
            failed = paused = false;
            resultTransition.Clear();
            toastUntil = 0;
            hearts = 1;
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
                if (Mode == GameMode.Daily) dailyRemovedArrows.Remove(state.arrow);
            }
            history.Pop();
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
        {Progress.hintsUsed++;SaveStore.Save(Progress);hint=target;hintUntil=Time.unscaledTime+4;Play("hint_reveal");}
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
        void OnApplicationPause(bool isPaused)
        {
            hintTutorialSuspended = isPaused;
            if (isPaused) CancelArrowPress();
            else
            {
                ClaimCupLoginRewards();
                if (!string.IsNullOrEmpty(Application.cloudProjectId)) _ = SyncRankingAsync(RankingCategory.Streak);
            }
            SaveCurrentRun();
            if (Progress != null) SaveStore.Save(Progress);
        }
        void OnApplicationQuit(){SaveCurrentRun();if(Progress!=null)SaveStore.Save(Progress);}
    }
}
