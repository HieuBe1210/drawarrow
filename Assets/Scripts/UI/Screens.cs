using System;
using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        const float HardLevelPopupHeight = 246;
        const float HomeContentBottom = Height * .875f;
        const float GameBannerReserve = .125f;
        const float HomeLevelRowTop = 1260;
        const float HomePlayPanelHeight = 198;
        const float HomePlayPanelTop = 1396;
        const float HomeHeaderButtonTop = 58;
        const float GameHeaderDividerY = 170;
        const float HeaderControlScale = 1.1f;
        const float HeaderButtonBaseSize = 94;
        const float GameHeaderButtonSize = HeaderButtonBaseSize * HeaderControlScale;
        const float GameHeaderButtonTop = GameHeaderDividerY - 17.2f - GameHeaderButtonSize;
        const float GameHintTop = GameHeaderDividerY + 20.8f;
        const float GameHeartTop = GameHeaderDividerY + 23.6f;
        const float GameStatsTop = GameHeaderDividerY + 28;
        const float ScreenTransitionDuration = .26f;
        enum Overlay { None, Profile, NoAds, MoreGames, Rankings, DailyChallenge, DailyWin, Settings, TestTools, Help, Pause, Loss, Win, Unlock, RateUs, HardLevel, CupRank }
        Overlay displayedOverlay;
        int displayedOverlayView;
        bool overlayEntering;
        float overlayStartedAt;
        float overlayShadeOpacity = 1;
        Rect gameViewport;float scale;Vector2 screenOffset;
        Rect popupSafeArea, popupArea;
        float dailyCalendarScale;
        int popupScreenWidth, popupScreenHeight;
        // The ad slot is measured once during startup and remains part of the
        // layout even when the banner is hidden, loading, or unavailable.
        bool fixedAdLayoutReady;
        float fixedBannerInset;
        Page displayedPage;
        int gameScreenVersion, displayedGameVersion;
        bool hasDisplayedPage;
        float screenTransitionStart = float.NegativeInfinity;
        Vector2 screenTransitionOffset;
        bool moreGamesOpen;
        bool settingsOpen;
        [NonSerialized] bool starRaceOpen;
        bool cupRewardsOpen;
        Vector2 featurePress;
        float featureOffset, featurePressOffset;
        const float FeatureAutoInterval = 3f;
        float featureAutoAt, featureSlideStart, featureSlideFrom, featureSlideTo;
        bool featureAutoSliding;
        bool featureTracking, featureDragging;
        (GameMode mode, int level)? pendingMoreGame;
        float moreGameLaunchAt;
        Vector2 moreGamesScroll, moreGamesPress;
        bool moreGamesTracking;
        static readonly GameMode[] MoreGameModes = Array.FindAll((GameMode[])Enum.GetValues(typeof(GameMode)),
            mode => mode != GameMode.Classic && mode != GameMode.Daily && CircuitLevels.SupportsMode(mode));
        bool zoomTutorialComplete;
        bool TeachingFirstTap => !CaptureHudHidden && CanInteract && Mode == GameMode.Classic && LevelIndex == 0 &&
            moves == 0 && Arrows != null && !Arrows.Cube;
        bool TeachingZoom => !CaptureHudHidden && CanInteract && Mode == GameMode.Classic && LevelIndex == 4 &&
            Arrows != null && !Arrows.Cube && !zoomTutorialComplete;
        enum SwitchTutorialStep { OpenGate, LockedGate, PurpleSwitch, ClearRoute, TapSwitch, WatchSwitch, Swapped, Complete }
        SwitchTutorialStep switchTutorial = SwitchTutorialStep.Complete;
        bool TeachingArrowSwitch => CanInteract && Mode == GameMode.ArrowSwitch && LevelIndex == 0 &&
            switchTutorial != SwitchTutorialStep.Complete;
        int SwitchTutorialArrow => switchTutorial switch
        {
            SwitchTutorialStep.ClearRoute => ((ArrowSwitchLevelData)Level).tutorialClearArrow,
            SwitchTutorialStep.TapSwitch => ((ArrowSwitchLevelData)Level).tutorialSwitchArrow,
            _ => -1
        };
        enum WorkshopTutorialStep { ChooseTool, TurnArrow, ClearArrow, Complete }
        WorkshopTutorialStep workshopTutorial = WorkshopTutorialStep.Complete;
        bool workshopRotateSelected;
        bool TeachingWorkshop => CanInteract && Mode == GameMode.ArrowWorkshop && LevelIndex == 0 &&
            workshopTutorial != WorkshopTutorialStep.Complete;
        int WorkshopTutorialArrow => ((ArrowWorkshopLevelData)Level).tutorialArrow;

        Color FG=>CircuitStyle.Foreground;

        void OnGUI()
        {
            Ink.Init();GUI.depth=0;
            PreparePopupLayout();
            if (ads && ads.StartupLoading)
            {
                DrawStartupLoading(ads.StartupProgress);
                ads.DrawNativeFrame();
                ads.DrawEditorAds();
                return;
            }
            if (GetActiveOverlay() == Overlay.None) displayedOverlay = Overlay.None;
            GUI.matrix=Matrix4x4.identity;Ink.Rect(new Rect(0,0,Screen.width,Screen.height),CircuitStyle.Background);
            if (ads && !CaptureHudHidden) ads.DrawNativeFrame();
            var mainCamera=Camera.main;if(mainCamera)mainCamera.backgroundColor=CircuitStyle.Background;
            if(ads && ads.Blocking)
            {
                Ink.TextAt(new Rect(0, 0, Screen.width, Screen.height), "Loading…", 30, FG, TextAnchor.MiddleCenter);
                ads.DrawEditorAds();
                return;
            }
            float transition = GetScreenTransitionProgress();
            var usable = AdsSafeArea(page == Page.Game);
            scale=Mathf.Min(usable.width/Width,usable.height/Height);
            screenOffset=new Vector2(usable.x+(usable.width-Width*scale)*.5f,Screen.height-usable.yMax+(usable.height-Height*scale)*.5f);
            if(page==Page.Game) gameViewport=BoardLayout.Viewport(usable,Screen.height,screenOffset,scale);

            float remaining = 1 - transition;
            float slide = remaining * remaining * remaining;
            var drawOffset = screenOffset + screenTransitionOffset * (slide * scale);
            GUI.matrix=Matrix4x4.TRS(drawOffset,Quaternion.identity,new Vector3(scale,scale,1));Ink.Rect(page==Page.Game?gameViewport:new Rect(0,0,Width,Height),CircuitStyle.Background);
            if (transition < 1)
            {
                var pointer = Event.current;
                if (pointer.isMouse || pointer.isKey || pointer.type == EventType.ScrollWheel)
                    pointer.Use();
            }
            GUI.enabled=!LevelToolsOpen&&!profileOpen&&!noAdsOfferOpen&&!moreGamesOpen&&!starRaceOpen&&!dailyChallengeOpen&&!dailyWinOpen&&!settingsOpen&&!modalHelp;
            if(page==Page.Game)DrawGame();else DrawHome();
#if DEVELOPMENT_BUILD
            if (page == Page.Game && !CaptureHudHidden && Event.current.type == EventType.Repaint)
                DrawGameplayFps();
#endif
            if (CaptureHudHidden)
            {
                GUI.enabled = true;
                GUI.matrix = Matrix4x4.identity;
                return;
            }
            if (Time.unscaledTime < toastUntil && !failed && !won)
            {
                float toastY = page == Page.Home ? (Height - 130) * .5f : 1520;
                CircuitStyle.Draw("Toast_bg", new Rect(105, toastY, 870, 130),
                    Ink.WithAlpha(Color.black, .85f), false, true);
                Ink.TextAt(new Rect(135, toastY + 10, 810, 110),
                    toast, 31, Color.white, TextAnchor.MiddleCenter);
            }
            GUI.enabled=true;
            if(modalHelp&&!won)DrawAnimatedOverlay(Overlay.Help, DrawHelp);
            else if (page == Page.Home && settingsOpen) DrawAnimatedOverlay(Overlay.Settings, DrawSettings);
            else if (page == Page.Home && profileOpen) DrawAnimatedOverlay(Overlay.Profile, DrawHomeProfile);
            else if (page == Page.Home && noAdsOfferOpen) DrawAnimatedOverlay(Overlay.NoAds, DrawNoAdsOffer);
            else if (page == Page.Home && moreGamesOpen) DrawAnimatedOverlay(Overlay.MoreGames, DrawMoreGames);
            else if (page == Page.Home && starRaceOpen) DrawAnimatedOverlay(Overlay.Rankings, DrawStarRace);
            else if (page == Page.Home && dailyWinOpen) DrawAnimatedOverlay(Overlay.DailyWin, DrawDailyWin);
            else if (page == Page.Home && dailyChallengeOpen) DrawAnimatedOverlay(Overlay.DailyChallenge, DrawDailyChallenge);
            else if (LevelToolsOpen) DrawAnimatedOverlay(Overlay.TestTools, DrawLevelTestTools);
            else if (page == Page.Home) DrawLevelTestTools();
            if (transition < 1 && Event.current.type == EventType.Repaint)
            {
                GUI.matrix = Matrix4x4.identity;
                Ink.Rect(new Rect(0, 0, Screen.width, Screen.height),
                    Ink.WithAlpha(CircuitStyle.Background, remaining * remaining * .82f));
            }
            GUI.matrix = Matrix4x4.identity;
            if (ads) ads.DrawEditorAds();
        }

        Overlay GetActiveOverlay()
        {
            if (modalHelp && !won) return Overlay.Help;
            if (page == Page.Home)
            {
                if (settingsOpen) return Overlay.Settings;
                if (profileOpen) return Overlay.Profile;
                if (noAdsOfferOpen) return Overlay.NoAds;
                if (moreGamesOpen) return Overlay.MoreGames;
                if (starRaceOpen) return Overlay.Rankings;
                if (dailyWinOpen) return Overlay.DailyWin;
                if (dailyChallengeOpen) return Overlay.DailyChallenge;
                if (LevelToolsOpen) return Overlay.TestTools;
            }
            if (page == Page.Game)
            {
                if (victoryPhase == VictoryPhase.CupRank) return Overlay.CupRank;
                if (hardLevelClearRate != 0) return Overlay.HardLevel;
                if (WinPopupVisible)
                    return newlyUnlockedFeatureLevel != 0 ? Overlay.Unlock :
                        dailyWinJustEarned ? Overlay.DailyWin :
                        rateUsPending ? Overlay.RateUs : Overlay.Win;
                if (failed) return Overlay.Loss;
                if (paused) return Overlay.Pause;
            }
            return Overlay.None;
        }

        void PreparePopupLayout()
        {
            var safe = Screen.safeArea;
            if (safe.width <= 0 || safe.height <= 0) safe = new Rect(0, 0, Screen.width, Screen.height);
            if (!fixedAdLayoutReady)
            {
                fixedBannerInset = Mathf.Min(AdsController.PopupBannerHeight(safe), safe.height * .3f);
                fixedAdLayoutReady = true;
            }
            if (popupScreenWidth == Screen.width && popupScreenHeight == Screen.height && popupSafeArea == safe)
                return;
            popupScreenWidth = Screen.width;
            popupScreenHeight = Screen.height;
            popupSafeArea = safe;
            safe.yMin += fixedBannerInset;
            // The calendar originally shared Home's 1080 x 1920 design scale.
            dailyCalendarScale = Mathf.Min(safe.width / Width, safe.height / Height);
            popupArea = CenteredPopupArea(safe);
        }

        // Mirror the larger inset on each axis so asymmetric cutouts and ad slots
        // limit the size of the card without moving its center.
        static Rect CenteredPopupArea(Rect safe)
        {
            float x = Mathf.Max(safe.xMin, Screen.width - safe.xMax);
            float y = Mathf.Max(safe.yMin, Screen.height - safe.yMax);
            return new Rect(x, y, Screen.width - 2 * x, Screen.height - 2 * y);
        }

        const float PopupMargin = 24;
        const float ExpandedMargin = 12;
        float WinControlsHeight => winHintReward > 0 ? 980 : 870;
        Rect overlayPanel;

        // Grow each axis independently up to twice the previous on-screen size.
        // Reflow the contents instead of stretching fonts, icons or tap targets.
        static Rect ExpandedPopup(Rect area, float oldWidth, float oldHeight, float oldMargin,
            float minWidth, float minHeight)
        {
            float oldFit = Mathf.Min(area.width / (oldWidth + 2 * oldMargin),
                area.height / (oldHeight + 2 * oldMargin));
            float fit = Mathf.Min(area.width / (minWidth + 2 * ExpandedMargin),
                area.height / (minHeight + 2 * ExpandedMargin));
            float w = Mathf.Max(minWidth, Mathf.Min(oldWidth * oldFit * 2 / fit, area.width / fit - 2 * ExpandedMargin));
            float h = Mathf.Max(minHeight, Mathf.Min(oldHeight * oldFit * 2 / fit, area.height / fit - 2 * ExpandedMargin));
            return new Rect((Width - w) * .5f, (Height - h) * .5f, w, h);
        }

        Rect PopupBounds(Overlay overlay, Rect area)
        {
            Rect Centered(float w, float h) => new Rect((Width - w) * .5f, (Height - h) * .5f, w, h);
            switch (overlay)
            {
                case Overlay.Win:
                    float available = area.height * (900 + 2 * PopupMargin) / Mathf.Max(1, area.width) - 2 * PopupMargin;
                    float oldHeight = WinControlsHeight + Mathf.Clamp(available - WinControlsHeight, 260, 600);
                    bool split = area.width >= area.height * 1.2f;
                    return ExpandedPopup(area, 900, oldHeight, PopupMargin,
                        split ? 1300 : 900, WinControlsHeight + (split ? 0 : 260));
                case Overlay.Loss: return Centered(876, 960);
                case Overlay.Pause: return Centered(940, SupportsPurchaseRestore ? 960 : 860);
                case Overlay.Unlock: return Centered(840, 780);
                case Overlay.RateUs: return Centered(840, 740);
                case Overlay.CupRank: return Centered(880, 1240);
                case Overlay.HardLevel: return Centered(820, HardLevelPopupHeight);
                case Overlay.Settings: return Centered(SettingsWidth, SettingsHeight);
                case Overlay.MoreGames: return Centered(828, 1314);
                case Overlay.Rankings: return Centered(868, !rankingMode.HasValue && cupRewardsOpen ? 1020 : 1158);
                case Overlay.Profile:
                    float ratio = area.width / area.height;
                    return ExpandedPopup(area, Mathf.Clamp(940 * ratio, 960, 1160),
                        Mathf.Clamp(960 / ratio, 940, 1200), 14, 960, 940);
                case Overlay.DailyWin: return new Rect(70, 190, 940, 1500);
                case Overlay.DailyChallenge: return new Rect(44, 112, 992, 1660);
                case Overlay.NoAds: return new Rect(143, 574, 794, 590);
                case Overlay.Help: return new Rect(85, 300, 910, 1270);
                case Overlay.TestTools: return new Rect(80, 550, 920, 930);
                default: return Centered(Width, Height);
            }
        }

        void DrawAnimatedOverlay(Overlay overlay, Action draw)
        {
            float now = Time.unscaledTime;
            int view = OverlayView(overlay);
            if (displayedOverlay != overlay || displayedOverlayView != view)
            {
                overlayEntering = displayedOverlay != overlay;
                displayedOverlay = overlay;
                displayedOverlayView = view;
                overlayStartedAt = now;
                Ink.CancelButtonAnimation();
            }
            bool fromTop = overlay == Overlay.HardLevel;
            float duration = fromTop ? .43f : ScreenTransitionDuration;
            float progress = Mathf.Clamp01((now - overlayStartedAt) / duration);
            var area = popupArea;
            if (area.width <= 0 || area.height <= 0) return;
            var panel = PopupBounds(overlay, area);
            float margin = overlay is Overlay.Profile or Overlay.Win ? ExpandedMargin : PopupMargin;
            float fit = Mathf.Min(area.width / (panel.width + 2 * margin),
                area.height / (panel.height + 2 * margin));
            if (overlay == Overlay.DailyChallenge) fit = Mathf.Min(fit, dailyCalendarScale);
            var origin = new Vector2(Screen.width * .5f - panel.center.x * fit,
                Screen.height * .5f - panel.center.y * fit);
            var previousPanel = overlayPanel;
            overlayPanel = panel;
            var previousMatrix = GUI.matrix;
            var previousViewport = gameViewport;
            GUI.matrix = Matrix4x4.TRS(origin, Quaternion.identity, new Vector3(fit, fit, 1));
            gameViewport = BoardLayout.Viewport(area, Screen.height, origin, fit);
            try { DrawOverlayEntry(draw, progress, fromTop, overlayEntering, panel.center); }
            finally
            {
                overlayPanel = previousPanel;
                gameViewport = previousViewport;
                GUI.matrix = previousMatrix;
            }
        }

        // Only navigation changes the view key; score refreshes and selections
        // within a view must not restart its entrance animation.
        int OverlayView(Overlay overlay) => overlay switch
        {
            Overlay.Rankings => rankingMode.HasValue ? (int)rankingMode.Value + 1 : cupRewardsOpen ? -1 : 0,
            Overlay.DailyChallenge => dailyCollectionOpen ? -dailyCollectionYear
                : dailyCalendarMonth.Year * 12 + dailyCalendarMonth.Month,
            _ => 0
        };

        void DrawOverlayEntry(Action draw, float progress, bool fromTop = false, bool fadeShade = true,
            Vector2? pivot = null)
        {
            float remaining = 1 - progress;
            var matrix = GUI.matrix;
            float previousShade = overlayShadeOpacity;
            overlayShadeOpacity = fadeShade ? 1 - remaining * remaining : 1;
            float easedRemaining = remaining * remaining * remaining;
            float offset = fromTop ? -(gameViewport.height + HardLevelPopupHeight) * .5f : 0;
            var center = pivot ?? (page == Page.Game ? gameViewport.center : new Vector2(Width * .5f, Height * .5f));
            float zoom = fromTop ? 1 : 1 - .018f * easedRemaining;
            GUI.matrix = matrix * Matrix4x4.Translate(Vector3.up * (offset * easedRemaining)) *
                Matrix4x4.Translate(center) * Matrix4x4.Scale(new Vector3(zoom, zoom, 1)) *
                Matrix4x4.Translate(-center);
            if (progress < 1)
            {
                var input = Event.current;
                if (input.isMouse || input.isKey || input.type == EventType.ScrollWheel) input.Use();
            }
            try { draw(); }
            finally
            {
                GUI.matrix = matrix;
                overlayShadeOpacity = previousShade;
            }
        }

        void DrawOverlayShade(float opacity)
        {
            var matrix = GUI.matrix;
            GUI.matrix = Matrix4x4.identity;
            Ink.Rect(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, opacity * overlayShadeOpacity));
            GUI.matrix = matrix;
        }

        Rect AdsSafeArea(bool deviceSafeArea)
        {
            // Reserve the startup-measured ad slot permanently. Ad SDK state
            // must never move the Home, Game, or popup content after startup.
            var area = deviceSafeArea ? Screen.safeArea : new Rect(0, 0, Screen.width, Screen.height);
            float top = 0;
            float bottom = fixedAdLayoutReady ? fixedBannerInset :
                Mathf.Min(AdsController.PopupBannerHeight(area), area.height * .3f);
            area.yMax -= Mathf.Clamp(top, 0, area.height * .5f);
            area.yMin += Mathf.Clamp(bottom, 0, area.height * .5f);
            return area;
        }

        float GetScreenTransitionProgress()
        {
            float now = Time.unscaledTime;
            bool newGame = page == Page.Game && gameScreenVersion != displayedGameVersion;
            if (!hasDisplayedPage || displayedPage != page || newGame)
            {
                screenTransitionStart = now;
                screenTransitionOffset = !hasDisplayedPage || page == Page.Game ? new Vector2(0, 32)
                    : page == Page.Home ? new Vector2(-36, 0) : new Vector2(36, 0);
                Ink.CancelButtonAnimation();
            }
            displayedPage = page;
            displayedGameVersion = gameScreenVersion;
            hasDisplayedPage = true;
            return CaptureHudHidden ? 1 : Mathf.Clamp01((now - screenTransitionStart) / ScreenTransitionDuration);
        }
        void DrawHome()
        {
            const float featureGap = 24;
            const float featureTop = 428;
            const float featureHeight = 570;
            const float featureLeft = 56;
            const float panelWidth = Width - featureLeft * 2;
            const float featureWidth = (panelWidth - featureGap) * .5f;
            var accent = CircuitStyle.Accent;
            var safe = AdsSafeArea(true);
            float gameScale = Mathf.Min(safe.width / Width, safe.height / Height);
            float settingsTop = (Screen.height - safe.yMax + HomeHeaderButtonTop * gameScale - screenOffset.y) / scale;
            float baseSize = HeaderButtonBaseSize * gameScale / scale;
            float settingsSize = baseSize * HeaderControlScale;
            float settingsX = 940 + baseSize - settingsSize;
            if (DrawSettingsIconButton(new Rect(settingsX, settingsTop, settingsSize, settingsSize), CircuitStyle.SoftControl))
                settingsOpen = true;
            var avatar = new Rect(Width - settingsX - settingsSize, settingsTop, settingsSize, settingsSize);
            if (DrawHomeAvatar(avatar))
                OpenHomeProfile();
            string playerName = string.IsNullOrWhiteSpace(Progress.playerName) ? "Player" : Progress.playerName;
            var rank = new Rect(916 - settingsSize, settingsTop, settingsSize, settingsSize);
            if (DrawRankIcon(rank)) OpenRankings(RankingCategory.Classic);
            DrawNoAdsStoreIcon(new Rect(settingsX, settingsTop + settingsSize + 18, settingsSize, settingsSize));
            float nameWidth = Mathf.Clamp(Ink.Measure(playerName, 36, bold: true).x + 72,
                300, rank.xMin - avatar.xMax - 56);
            var nameFrame = new Rect(avatar.xMax + 28, avatar.center.y - 42, nameWidth, 84);
            DrawInsetNameFrame(nameFrame);
            Ink.TextAt(nameFrame, playerName, 36, FG, TextAnchor.MiddleCenter, true);

            const int titleSize = 93;
            Ink.TextAt(new Rect(featureLeft + 26, 220, panelWidth - 26, 112),
                $"Tidy <color=#{ColorUtility.ToHtmlStringRGB(accent)}>Arrow</color>", titleSize,
                FG, TextAnchor.MiddleLeft, true);
            var line = new Vector2(featureLeft + 28, 366);
            Ink.Line(line, line + Vector2.right * 310, 9, accent);
            CircuitStyle.ArrowHead(line + Vector2.right * 310, Vector2.right, 25, 9, accent);

            DrawHomeFeatureCards(new Rect(featureLeft, featureTop, panelWidth, featureHeight), featureWidth, featureGap);

            DrawDailyWinEntry(new Rect(featureLeft, featureTop + featureHeight + 74, panelWidth, 104));

            const float levelRowY = HomeLevelRowTop;
            DrawHomeRouteIcon(new Rect(featureLeft, levelRowY, 94, 88), accent);
            DrawHomeLevelStrip(new Rect(featureLeft + 116, levelRowY, panelWidth - 116, 88), accent);

            float panelTop = Mathf.Min(HomePlayPanelTop, HomeContentBottom - HomePlayPanelHeight);
            var card = new Rect(featureLeft, panelTop, panelWidth, HomePlayPanelHeight);
            var play = card;
            var playMatrix = Ink.BeginButtonVisual(play);
            CircuitStyle.RaisedCard(play, accent, play.height * .5f);
            DrawContinuePattern(play);
            Ink.TextAt(new Rect(play.x, play.y + 23, play.width, 78),
                "Continue", 65, Color.white, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(play.x, play.y + 107, play.width, 54),
                "Level " + (ActiveMainLevel + 1), 43, Ink.WithAlpha(Color.white, .84f), TextAnchor.MiddleCenter);
            GUI.matrix = playMatrix;
            if (Ink.HitButton(play, GUIContent.none, GUIStyle.none)) StartGame(GameMode.Classic);
        }

        void DrawHomeFeatureCards(Rect viewport, float cardWidth, float gap)
        {
            float stride = cardWidth + gap;
            var pointer = Event.current;
            float now = Time.unscaledTime;
            if (!GUI.enabled)
            {
                featureTracking = featureDragging = featureAutoSliding = false;
                featureAutoAt = now + FeatureAutoInterval;
            }
            if (GUI.enabled && pointer.type == EventType.MouseDown && pointer.button == 0 &&
                viewport.Contains(pointer.mousePosition))
            {
                featureAutoSliding = false;
                featureTracking = true;
                featureDragging = false;
                featurePress = pointer.mousePosition;
                featurePressOffset = featureOffset;
            }
            else if (featureTracking && pointer.type == EventType.MouseDrag)
            {
                var delta = pointer.mousePosition - featurePress;
                if (featureDragging || (Mathf.Abs(delta.x) > 14 && Mathf.Abs(delta.x) > Mathf.Abs(delta.y)))
                {
                    if (!featureDragging) Ink.CancelButtonAnimation();
                    featureDragging = true;
                    featureOffset = Mathf.Clamp(featurePressOffset - delta.x, 0, stride);
                    pointer.Use();
                }
            }
            else if (featureTracking && (pointer.rawType == EventType.MouseUp || pointer.type == EventType.Ignore))
            {
                featureTracking = false;
                if (featureDragging && pointer.type != EventType.Used) pointer.Use();
                featureDragging = false;
                featureAutoAt = now + FeatureAutoInterval;
            }
            else if (GUI.enabled && pointer.type == EventType.ScrollWheel && viewport.Contains(pointer.mousePosition))
            {
                float delta = Mathf.Abs(pointer.delta.x) > Mathf.Abs(pointer.delta.y) ? pointer.delta.x : pointer.delta.y;
                featureOffset = Mathf.Clamp(featureOffset + delta * 34, 0, stride);
                featureAutoSliding = false;
                featureAutoAt = now + FeatureAutoInterval;
                pointer.Use();
            }
            if (GUI.enabled && !featureTracking && pointer.type == EventType.Repaint)
                AnimateHomeFeatureCards(stride, now);

            GUI.BeginGroup(viewport);
            var daily = new Rect(-featureOffset, 0, cardWidth, viewport.height);
            int unlockLevel = FeatureUnlocks.DailyLevel;
            bool unlocked = FeatureUnlocks.DailyUnlocked(Progress);
            if (DrawHomeFeatureCard(daily, unlocked ? "Play" : "Unlock at level " + unlockLevel,
                CircuitStyle.Accent, unlocked, true))
            {
                if (unlocked) OpenDailyChallenge();
                else Notify("Unlock at level " + unlockLevel);
            }

            var starRace = new Rect(daily.x + stride, daily.y, daily.width, daily.height);
            DrawStarRaceCard(starRace);
            var moreGames = new Rect(starRace.x + stride, daily.y, daily.width, daily.height);
            bool moreGamesUnlocked = FeatureUnlocks.MoreGamesUnlocked(Progress);
            string moreGamesUnlockMessage = "Unlock at level " + FeatureUnlocks.MoreGamesLevel;
            if (DrawHomeFeatureCard(moreGames, moreGamesUnlocked ? "Browse" : moreGamesUnlockMessage,
                CircuitStyle.Teal, moreGamesUnlocked, false))
            {
                if (!moreGamesUnlocked) Notify(moreGamesUnlockMessage);
                else
                {
                    OpenMoreGames();
                }
            }
            GUI.EndGroup();
        }

        void OpenMoreGames()
        {
            moreGamesScroll = Vector2.zero;
            moreGamesTracking = false;
            pendingMoreGame = null;
            moreGamesOpen = true;
        }

        void AnimateHomeFeatureCards(float stride, float now)
        {
            if (featureAutoAt == 0) featureAutoAt = now + FeatureAutoInterval;
            if (!featureAutoSliding && now >= featureAutoAt)
            {
                featureSlideFrom = featureOffset;
                featureSlideTo = featureOffset >= stride - .5f ? 0 : stride;
                featureSlideStart = now;
                featureAutoAt = now + FeatureAutoInterval;
                featureAutoSliding = true;
            }
            if (!featureAutoSliding) return;
            float progress = Mathf.Clamp01((now - featureSlideStart) / .38f);
            featureOffset = Mathf.SmoothStep(featureSlideFrom, featureSlideTo, progress);
            featureAutoSliding = progress < 1;
        }

        int CurrentStarRaceStars(string week) => Progress.starRaceWeeks.Find(item => item.monday == week)?.stars ?? 0;

        static Color StarRaceAccent => CircuitStyle.Beige ? Ink.Hex("865017") : Ink.Hex("16766F");

        void DrawStarRaceCard(Rect card)
        {
            var fill = StarRaceAccent;
            var matrix = Ink.BeginButtonVisual(card, Ink.ButtonCompression * HomePlayPanelHeight / card.height);
            CircuitStyle.RaisedCard(card, fill, 42);
            Ink.TextAt(new Rect(card.x + 12, card.y + 38, card.width - 24, 137), "Arrow\nGold",
                46, Color.white, TextAnchor.MiddleCenter, true);
            var center = new Vector2(card.center.x, card.y + 301);
            DrawStarRaceBackdrop(center, card.width * .36f, .65f, animate: true);
            DrawStarRaceTrophy(center, fill);
            var footer = new Rect(card.x + 19, card.yMax - 104, card.width - 38, 78);
            Ink.Card(footer, Color.Lerp(fill, Color.black, .28f), 18);
            if (FeatureUnlocks.StarRaceUnlocked(Progress))
                DrawGoldScore(footer, CurrentStarRaceStars(StarRace.WeekKey(DateTime.UtcNow)).ToString(), 30, Color.white);
            else Ink.TextAt(footer, "Unlock at level " + FeatureUnlocks.StarRaceLevel,
                30, Color.white, TextAnchor.MiddleCenter, true);
            GUI.matrix = matrix;
            if (Ink.HitButton(card, GUIContent.none, GUIStyle.none)) OpenStarRace();
        }

        static void DrawStarRaceBackdrop(Vector2 center, float span, float opacity, bool animate = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            float time = Time.unscaledTime;
            if (animate)
            {
                var glow = CircuitStyle.Beige ? Ink.Hex("FFE5A2") : Ink.Hex("ACF4E1");
                float pulse = Mathf.Sin(time * 1.8f);
                Ink.Circle(center, span * (.81f + .055f * pulse), Ink.WithAlpha(glow, (.16f + .05f * pulse) * opacity));
                Ink.Circle(center, span * (.64f + .04f * Mathf.Sin(time * 1.8f + .8f)), Ink.WithAlpha(glow, .16f * opacity));
            }
            for (int side = -1; side <= 1; side += 2)
            {
                float phase = time * 1.65f + side * 1.2f;
                float drift = animate ? Mathf.Sin(phase) * 13 : 0;
                float shine = animate ? Mathf.Sin(phase * 1.6f) : 0;
                var gold = Ink.WithAlpha(Ink.Gold, opacity * (1 + .4f * shine));
                var sparkle = center + new Vector2(side * span * .86f, -44 + side * 22 + drift);
                float size = 1 + .36f * shine;
                Ink.Line(sparkle - Vector2.up * (12 * size), sparkle + Vector2.up * (12 * size), 3, gold);
                Ink.Line(sparkle - Vector2.right * (8 * size), sparkle + Vector2.right * (8 * size), 3, gold);
                Ink.Circle(center + new Vector2(side * span * .89f, 43 - drift), 4 - shine, gold);
                Ink.Circle(center + new Vector2(side * span * .66f, 82 + drift), 3 + shine, gold);
            }
        }

        static void DrawStarRaceTrophy(Vector2 center, Color fill)
        {
            for (int side = -1; side <= 1; side += 2)
                Ink.Curve(center + new Vector2(side * 55, -62), center + new Vector2(side * 136, -75),
                    center + new Vector2(side * 60, 19), 12, Ink.Gold);
            Ink.Card(new Rect(center.x - 68, center.y - 84, 136, 112), Ink.Gold, 42);
            Ink.Card(new Rect(center.x - 11, center.y + 18, 22, 53), Ink.Gold, 8);
            Ink.Card(new Rect(center.x - 54, center.y + 61, 108, 23), Ink.Gold, 9);
            Ink.Card(new Rect(center.x - 34, center.y - 65, 68, 68), fill, 34);
            DrawCupToken(center + new Vector2(0, -31), new Vector2(1, -1).normalized, 47);
        }

        static void DrawGoldScore(Rect rect, string value, int size, Color color, string suffix = "", bool right = false)
        {
            float number = Ink.Measure(value, size, bold: true).x;
            float tail = Ink.Measure(suffix, size, bold: true).x;
            float slot = size * 1.35f;
            float width = number + slot + tail;
            if (width > rect.width && size > 1)
            {
                DrawGoldScore(rect, value, Mathf.Max(1, Mathf.FloorToInt(size * rect.width / width)), color, suffix, right);
                return;
            }
            float x = right ? rect.xMax - width : rect.center.x - width * .5f;
            Ink.TextAt(new Rect(x, rect.y, number + 2, rect.height), value, size, color, TextAnchor.MiddleLeft, true);
            DrawCupToken(new Vector2(x + number + slot * .5f, rect.center.y), new Vector2(1, -1).normalized, size * 1.08f);
            if (tail > 0) Ink.TextAt(new Rect(x + number + slot, rect.y, tail + 2, rect.height),
                suffix, size, color, TextAnchor.MiddleLeft, true);
        }

        const float LeaderboardTabTop = 578;
        const float LeaderboardTabHeight = 92;
        static readonly RankingCategory[] LeaderboardTabs = { RankingCategory.Classic, RankingCategory.Daily };

        void DrawStarRace()
        {
            var utc = DateTime.UtcNow;
            long hour = utc.Ticks / TimeSpan.TicksPerHour;
            if (rankingMode == null && cupDisplayHour != hour)
            {
                cupDisplayHour = hour;
                _ = RefreshStarRaceAsync();
            }
            var remaining = StarRace.WeekStart(utc).AddDays(7) - utc;
            string week = StarRace.WeekKey(utc);
            int stars = CurrentStarRaceStars(week);
            var headerColor = rankingMode.HasValue ? (CircuitStyle.Beige ? CircuitStyle.ArrowInk : Ink.Hex("75459A")) : StarRaceAccent;
            var actionColor = rankingMode.HasValue ? CircuitStyle.Accent : StarRaceAccent;
            float originalHeight = overlayPanel.height;
            var safe = gameViewport;
            if (rankingMode == null && cupRewardsOpen)
            {
                DrawCupWeeklyRewards(safe);
                return;
            }
            float height = Mathf.Clamp(safe.height - 72, originalHeight, originalHeight * 1.5f);
            float topOffset = safe.center.y - height * .5f - 381;
            float extraHeight = height - originalHeight;
            const float statsTop = 692;
            float listOffset = rankingMode.HasValue
                ? topOffset + LeaderboardTabTop + LeaderboardTabHeight + 16 - statsTop
                : topOffset;
            DrawOverlayShade(.45f);
            Ink.Card(new Rect(106, 381 + topOffset, 868, height), CircuitStyle.Panel, 38);
            Ink.Card(new Rect(130, 403 + topOffset, 820, 168), headerColor, 28);
            DrawStarRaceBackdrop(new Vector2(540, 463 + topOffset), 420, .65f);
            Ink.TextAt(new Rect(150, 420 + topOffset, 780, 85), rankingMode.HasValue ? "Leaderboards" : "Arrow Gold",
                59, Color.white, TextAnchor.MiddleCenter, true);
            if (rankingMode == null && Ink.Button(new Rect(854, 425 + topOffset, 70, 70), "!",
                Color.white, StarRaceAccent, 42)) cupRewardsOpen = true;
            string subtitle = rankingMode switch
            {
                null => $"this week · {remaining.Days}d {remaining.Hours}h left",
                RankingCategory.Daily => $"Daily Challenge · {utc:MMM dd} UTC",
                RankingCategory mode => $"{Modes.Name(RankingGameMode(mode))} · All time"
            };
            var subtitleRect = new Rect(150, 508 + topOffset, 780, 56);
            if (rankingMode == null) DrawGoldScore(subtitleRect, stars.ToString(), 31, Color.white, subtitle);
            else Ink.TextAt(subtitleRect, subtitle, 31, Color.white, TextAnchor.MiddleCenter, true);
            if (rankingMode.HasValue) DrawRankingTabs(topOffset);
            else Ink.TextAt(new Rect(148, 578 + topOffset, 784, 92), "Mon–Sun (UTC) · Connect next week to collect ranking rewards.",
                29, FG, TextAnchor.MiddleCenter);
            float width = 236;
            for (int i = 0; rankingMode == null && i < StarRace.Milestones.Length; i++)
            {
                int milestone = StarRace.Milestones[i];
                var badge = new Rect(168 + i * 254, 685 + topOffset, width, 74);
                Ink.Card(badge, stars >= milestone ? actionColor : CircuitStyle.SoftControl, 16);
                DrawGoldScore(badge, milestone.ToString(), 25, stars >= milestone ? Color.white : CircuitStyle.ControlInk,
                    stars >= milestone ? "· Earned" : "· +1 Hint");
            }
            if (rankingMode.HasValue)
            {
                double score = starRacePlayerEntry != null ? starRacePlayerEntry.Score :
                    RankingScore(rankingMode, RankingPeriod(rankingMode, utc));
                string best = score > 0 ? FormatRankingScore(score) : "—";
                string rank = starRacePlayerEntry != null ? $"#{RankingPosition(starRacePlayerEntry)}" :
                    starRaceLoading ? "Loading…" : score <= 0 && starRaceError == null ? "Unranked" : "Unavailable";
                var rankBadge = new Rect(541, statsTop + listOffset, 376, 68);
                Ink.Card(rankBadge, CircuitStyle.SoftControl, 16);
                Ink.TextAt(rankBadge, $"Your rank: {rank}", 29, CircuitStyle.ControlInk, TextAnchor.MiddleCenter, true);
                Ink.TextAt(new Rect(163, 697 + listOffset, 362, 62), $"Your best: {best}",
                    27, FG, TextAnchor.MiddleLeft);
            }
            string heading = rankingMode switch
            {
                null => "Weekly gold arrows",
                RankingCategory.Daily => "Fastest today",
                _ => "Highest level cleared"
            };
            Ink.TextAt(new Rect(163, 774 + listOffset, 754, 62), $"Top {RankingLimit} · {heading}", 37, FG, TextAnchor.MiddleLeft, true);
            string yourRank = starRacePlayerEntry == null ? "Your rank: —" :
                $"Your rank: #{starRacePlayerEntry.Rank + 1}";
            if (!rankingMode.HasValue)
                Ink.TextAt(new Rect(163, 837 + topOffset, 754, 42), yourRank, 27, FG, TextAnchor.MiddleLeft, true);
            if (starRaceEntries.Count == 0)
            {
                string status = starRaceLoading ? "Loading rankings…" : starRaceError ?? "No scores yet.";
                Ink.TextAt(new Rect(163, 928 + listOffset + extraHeight * .35f, 754, 100), status, 29, FG, TextAnchor.MiddleCenter);
            }
            else
            {
                float listTop = (rankingMode.HasValue ? 841 : 885) + listOffset;
                var viewport = Rect.MinMaxRect(163, listTop, 917, 1368 + topOffset + extraHeight);
                const float rowGap = 10;
                const float rowHeight = 132;
                const float rowStride = rowHeight + rowGap;
                float contentHeight = starRaceEntries.Count * rowStride;
                float maxScroll = Mathf.Max(0, contentHeight - viewport.height);
                float rowWidth = viewport.width;
                var pointer = Event.current;
                if (pointer.type == EventType.MouseDown && pointer.button == 0 && GUI.enabled &&
                    viewport.Contains(pointer.mousePosition) && pointer.mousePosition.x < viewport.x + rowWidth)
                    rankingDragging = true;
                else if (pointer.rawType == EventType.MouseUp || pointer.type == EventType.Ignore)
                    rankingDragging = false;
                else if (rankingDragging && pointer.type == EventType.MouseDrag)
                {
                    rankingScroll.y -= pointer.delta.y;
                    pointer.Use();
                }
                rankingScroll.y = Mathf.Clamp(rankingScroll.y, 0, maxScroll);
                rankingScroll = GUI.BeginScrollView(viewport, rankingScroll,
                    new Rect(0, 0, rowWidth, Mathf.Max(viewport.height, contentHeight)), false, false, GUIStyle.none, GUIStyle.none);
                int first = Mathf.FloorToInt(rankingScroll.y / rowStride);
                int last = Mathf.Min(starRaceEntries.Count, Mathf.CeilToInt((rankingScroll.y + viewport.height) / rowStride));
                for (int i = first; Event.current.type == EventType.Repaint && i < last; i++)
                {
                    var entry = starRaceEntries[i];
                    var row = new Rect(0, i * rowStride, rowWidth, rowHeight);
                    StarRaceProfile profile = null;
                    if (!string.IsNullOrEmpty(entry.Metadata))
                    {
                        try { profile = JsonUtility.FromJson<StarRaceProfile>(entry.Metadata); }
                        catch (ArgumentException) { }
                    }
                    string playerName = ProfileNames.Normalize(profile?.name);
                    if (string.IsNullOrEmpty(playerName)) playerName = "Player";
                    int position = RankingPosition(entry);
                    bool isPlayer = !string.IsNullOrEmpty(starRacePlayerEntry?.PlayerId) &&
                        entry.PlayerId == starRacePlayerEntry.PlayerId && position >= 1 && position <= RankingLimit;
                    DrawRankingRow(row, position, playerName, profile?.avatar ?? 0,
                        FormatRankingScore(entry.Score), Time.unscaledTime, isPlayer, rankingMode == null);
                }
                GUI.EndScrollView();
            }
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !starRaceLoading;
            if (starRaceError != null && starRaceEntries.Count > 0)
                Ink.TextAt(new Rect(156, 1390 + topOffset + extraHeight, 246, 82),
                    "Refresh failed", 24, FG, TextAnchor.MiddleCenter, true);
            if (Ink.Button(new Rect(408, 1390 + topOffset + extraHeight, 257, 82), "Refresh", actionColor, Color.white, 32))
                _ = RefreshStarRaceAsync();
            GUI.enabled = enabled;
            if (Ink.Button(new Rect(686, 1390 + topOffset + extraHeight, 231, 82), "Close", CircuitStyle.SoftControl, CircuitStyle.ControlInk, 32))
                starRaceOpen = false;
        }

        void DrawCupWeeklyRewards(Rect safe)
        {
            float top = safe.center.y - 510;
            DrawOverlayShade(.55f);
            Ink.Card(overlayPanel, CircuitStyle.Panel, 38);
            Ink.Card(new Rect(130, top + 22, 820, 130), StarRaceAccent, 28);
            Ink.TextAt(new Rect(154, top + 42, 772, 86), "Weekly Rewards", 52, Color.white, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(154, top + 173, 772, 72), "Event Cup · Monday–Sunday (UTC)", 29, FG, TextAnchor.MiddleCenter);
            string[] labels = { "1", "2–3", "4", "5–10", "11–100" };
            int[] ranks = { 1, 2, 4, 5, 11 };
            for (int i = 0; i < labels.Length; i++)
            {
                var row = new Rect(166, top + 266 + i * 102, 748, 88);
                Ink.Card(row, CircuitStyle.SoftControl, 18);
                Ink.TextAt(new Rect(row.x + 30, row.y, 360, row.height), "Top " + labels[i], 33, FG, TextAnchor.MiddleLeft, true);
                int reward = StarRaceCup.Reward(ranks[i]);
                Ink.TextAt(new Rect(row.xMax - 290, row.y, 260, row.height), reward + (reward == 1 ? " Hint" : " Hints"),
                    33, FG, TextAnchor.MiddleRight, true);
            }
            Ink.TextAt(new Rect(154, top + 790, 772, 92), "Rewards use your final weekly rank.\nConnect next week to collect them.", 29, FG, TextAnchor.MiddleCenter);
            if (Ink.Button(new Rect(340, top + 910, 400, 78), "Back", StarRaceAccent, Color.white, 34)) cupRewardsOpen = false;
        }

        void DrawRankingProfile(Rect row, float scoreLeft, int avatar, string playerName, bool isPlayer)
        {
            float size = Mathf.Round(row.height * .68f);
            var portrait = new Rect(row.x + 150, row.center.y - size * .5f, size, size);
            DrawFramedAvatar(portrait, avatar);
            float left = portrait.xMax + 24;
            float height = Mathf.Min(84, row.height * .65f);
            var frame = new Rect(left, row.center.y - height * .5f - (isPlayer ? 9 : 0),
                scoreLeft - left - 10, height);
            DrawInsetNameFrame(frame);
            var label = new Rect(frame.x + 14, frame.y + 1, frame.width - 28, frame.height);
            int sizeMax = Mathf.Min(36, Mathf.RoundToInt(row.height * .32f));
            float width = Ink.Measure(playerName, sizeMax, bold: true).x;
            int fontSize = width > label.width ? Mathf.Max(1, Mathf.FloorToInt(sizeMax * label.width / width)) : sizeMax;
            Ink.TextAt(label, playerName, fontSize, FG, TextAnchor.MiddleCenter, true);
            if (!isPlayer) return;
            var badge = new Rect(frame.center.x - 39, frame.yMax - 10, 78, 30);
            Ink.Card(badge, CircuitStyle.Beige ? Ink.Hex("A05A20") : Ink.Hex("149B78"), 10);
            Ink.TextAt(badge, "YOU", 19, Color.white, TextAnchor.MiddleCenter, true);
        }

        void DrawRankingRow(Rect row, int position, string playerName, int avatar, string score, float time, bool isPlayer = false, bool gold = false)
        {
            const float rankWidth = 128;
            var rankRect = new Rect(row.x + 12, row.y, rankWidth, row.height);
            float avatarSize = Mathf.Round(row.height * .68f);
            var scoreRect = new Rect(row.xMax - 194, row.y, 175, row.height);
            bool podium = RankPodiumArt.IsPodium(position);
            var textColor = isPlayer ? (CircuitStyle.Beige ? FG : Ink.Hex("123F36")) : CircuitStyle.ControlInk;
            if (isPlayer)
            {
                Ink.Card(row, CircuitStyle.Beige ? Ink.Hex("A05A20") : Ink.Hex("149B78"), 22);
                Ink.Card(new Rect(row.x + 4, row.y + 4, row.width - 8, row.height - 8), CircuitStyle.Beige ? Ink.Hex("FCE5BC") : Ink.Hex("D5F8E8"), 18);
            }
            else RankPodiumArt.DrawFrame(row, position, time);
            if (podium)
            {
                RankPodiumArt.DrawBadge(new Rect(rankRect.center.x - avatarSize * .55f, row.center.y - avatarSize * .6f, avatarSize * 1.1f, avatarSize * 1.2f), position, time);
            }
            else Ink.TextAt(rankRect, position.ToString(), 32, textColor, TextAnchor.MiddleCenter, true);
            DrawRankingProfile(row, scoreRect.xMin, avatar, playerName, isPlayer);
            if (gold)
            {
                DrawGoldScore(scoreRect, score, 32, textColor, right: true);
                return;
            }
            float scoreWidth = Ink.Measure(score, 32, bold: true).x;
            int scoreSize = scoreWidth > scoreRect.width ? Mathf.FloorToInt(32 * scoreRect.width / scoreWidth) : 32;
            Ink.TextAt(scoreRect, score, scoreSize, textColor, TextAnchor.MiddleRight, true);
        }

        void DrawRankingTabs(float topOffset)
        {
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !starRaceLoading;
            const float tabGap = 18;
            float tabWidth = (754 - tabGap * (LeaderboardTabs.Length - 1)) / LeaderboardTabs.Length;
            for (int i = 0; i < LeaderboardTabs.Length; i++)
            {
                var mode = LeaderboardTabs[i];
                string label = mode.ToString();
                bool selected = mode == rankingMode;
                if (Ink.Button(new Rect(163 + i * (tabWidth + tabGap), LeaderboardTabTop + topOffset, tabWidth, LeaderboardTabHeight), label,
                    selected ? CircuitStyle.Accent : CircuitStyle.SoftControl,
                    selected ? Color.white : CircuitStyle.ControlInk, 38) && !selected)
                    SelectRanking(mode);
            }
            GUI.enabled = enabled;
        }

        static bool DrawRankIcon(Rect rect)
        {
            var matrix = Ink.BeginButtonVisual(rect);
            Ink.Card(rect, CircuitStyle.SoftControl, 24);
            var center = rect.center;
            GUIUtility.ScaleAroundPivot(Vector2.one * (rect.width / HeaderButtonBaseSize), center);
            var ink = CircuitStyle.ControlInk;
            Ink.Card(new Rect(center.x - 27, center.y + 1, 16, 22), ink, 4);
            Ink.Card(new Rect(center.x - 8, center.y - 21, 16, 44), ink, 4);
            Ink.Card(new Rect(center.x + 11, center.y - 7, 16, 30), ink, 4);
            GUI.matrix = matrix;
            return Ink.HitButton(rect, new GUIContent(string.Empty, "Leaderboards"), GUIStyle.none);
        }

        string FormatRankingScore(double score) => rankingMode switch
        {
            null => StarRace.GoldArrows(score).ToString(),
            RankingCategory.Daily => $"{(int)score / 60000:00}:{(int)score / 1000 % 60:00}.{(int)score % 1000:000}",
            _ => $"Level {(int)score}"
        };

        void LaunchPendingMoreGame()
        {
            if (page != Page.Home || !moreGamesOpen || !pendingMoreGame.HasValue ||
                Time.unscaledTime < moreGameLaunchAt) return;
            var (mode, level) = pendingMoreGame.Value;
            pendingMoreGame = null;
            moreGamesOpen = false;
            StartGame(mode, level);
        }

        void DrawMoreGames()
        {
            const float rowHeight = 138;
            const float rowGap = 16;
            float listHeight = Mathf.Max(0, MoreGameModes.Length * (rowHeight + rowGap) - rowGap);
            var panel = overlayPanel;
            var close = new Rect(panel.center.x - 160, panel.yMax - 118, 320, 80);
            var viewport = Rect.MinMaxRect(panel.x + 48, panel.y + 132, panel.xMax - 48, close.yMin - 24);
            float visibleHeight = viewport.height;
            DrawOverlayShade(.45f);
            Ink.Card(panel, CircuitStyle.Panel, 38);
            Ink.TextAt(new Rect(viewport.x, panel.y + 24, viewport.width, 90),
                "More Games", 60, FG, TextAnchor.MiddleCenter, true);

            bool scrollable = listHeight > visibleHeight;
            float rowWidth = viewport.width - (scrollable ? 24 : 0);
            if (scrollable && !pendingMoreGame.HasValue) ReadMoreGamesDrag(viewport, listHeight - visibleHeight);
            moreGamesScroll = GUI.BeginScrollView(viewport, moreGamesScroll,
                new Rect(0, 0, rowWidth, Mathf.Max(visibleHeight, listHeight)), false, scrollable);
            for (int i = 0; i < MoreGameModes.Length; i++)
            {
                var mode = MoreGameModes[i];
                var row = new Rect(0, i * (rowHeight + rowGap), rowWidth, rowHeight);
                int savedLevel = Mathf.Clamp(Progress.levels[(int)mode], 0, CircuitLevels.LevelCount(mode) - 1);
                var matrix = Ink.BeginButtonVisual(row, compression: .012f);
                Ink.Card(row, CircuitStyle.SoftControl, 24);
                var title = new Rect(28, row.y + 9, row.width - 110, 56);
                string name = Modes.Name(mode);
                Ink.TextAt(title, name, 39,
                    FG, TextAnchor.MiddleLeft, true);
                if (mode is GameMode.ArrowSwitch or GameMode.ArrowWorkshop or GameMode.ArrowChameleon)
                {
                    var icon = new Rect(title.x + Ink.Measure(name, 39, bold: true).x + 18, title.center.y - 21, 54, 42);
                    if (mode == GameMode.ArrowSwitch) DrawArrowSwitchListIcon(icon);
                    else if (mode == GameMode.ArrowWorkshop) DrawArrowWorkshopListIcon(icon);
                    else
                    {
                        Ink.Card(icon, CircuitStyle.Beige ? Ink.Hex("543B28") : Ink.Hex("23374A"), 12);
                        for (int color = 0; color < ChameleonPalette.Length; color++)
                            Ink.Circle(icon.center + Vector2.right * (color - 1) * 14, 5, ChameleonPalette[color]);
                    }
                }
                float descriptionWidth = row.width - (savedLevel > 0 ? 276 : 110);
                Ink.TextAt(new Rect(28, row.y + 65, descriptionWidth, 60), Modes.Descriptions[(int)mode],
                    25, FG, TextAnchor.MiddleLeft);
                var end = new Vector2(row.xMax - 29, row.center.y);
                Ink.Arrow(end - Vector2.right * 34, end, 5, CircuitStyle.Accent);
                GUI.matrix = matrix;
                bool resume = savedLevel > 0 && Ink.Button(new Rect(row.xMax - 255, row.y + 41, 170, 57),
                    "Level " + (savedLevel + 1), CircuitStyle.Accent, Color.white, 25);
                bool start = Ink.HitButton(row, GUIContent.none, GUIStyle.none);
                if ((resume || start) && !pendingMoreGame.HasValue)
                {
                    pendingMoreGame = (mode, resume ? savedLevel : 0);
                    moreGameLaunchAt = Time.unscaledTime + .16f;
                }
            }
            GUI.EndScrollView();
            if (Ink.Button(close, "Close", CircuitStyle.SoftControl, FG, 34))
                moreGamesOpen = false;
        }

        static void DrawArrowSwitchListIcon(Rect rect)
        {
            Ink.Card(rect, CircuitStyle.Beige ? Ink.Hex("543B28") : Ink.Hex("23374A"), 12);
            var top = rect.center - Vector2.up * 8;
            var bottom = rect.center + Vector2.up * 8;
            Ink.Arrow(top - Vector2.right * 13, top + Vector2.right * 13, 3.5f, Ink.Hex("83E8BE"));
            Ink.Arrow(bottom + Vector2.right * 13, bottom - Vector2.right * 13, 3.5f, Ink.Hex("FF969C"));
        }

        static void DrawArrowWorkshopListIcon(Rect rect)
        {
            Ink.Card(rect, CircuitStyle.Beige ? Ink.Hex("684530") : Ink.Hex("3E3160"), 12);
            var center = rect.center;
            var light = Ink.Hex("F6D2AB");
            var tip = center + new Vector2(14, 1);
            Ink.Curve(center + new Vector2(-12, 6), center + new Vector2(-20, -10),
                center + new Vector2(0, -12), 3.5f, light);
            Ink.Curve(center + new Vector2(0, -12), center + new Vector2(15, -13), tip, 3.5f, light);
            Ink.Line(tip, tip + new Vector2(-8, -5), 3.5f, light);
            Ink.Line(tip, tip + new Vector2(7, -5), 3.5f, light);
        }

        void ReadMoreGamesDrag(Rect viewport, float maxScroll)
        {
            var pointer = Event.current;
            if (pointer.type == EventType.MouseDown && pointer.button == 0 &&
                viewport.Contains(pointer.mousePosition) && pointer.mousePosition.x < viewport.xMax - 24)
            {
                moreGamesTracking = true;
                moreGamesPress = pointer.mousePosition;
            }
            else if (moreGamesTracking && pointer.type == EventType.MouseDrag &&
                Mathf.Abs(pointer.mousePosition.y - moreGamesPress.y) > 12)
            {
                GUIUtility.hotControl = 0;
                Ink.CancelButtonAnimation();
                moreGamesScroll.y = Mathf.Clamp(moreGamesScroll.y - pointer.delta.y, 0, maxScroll);
                pointer.Use();
            }
            else if (pointer.rawType == EventType.MouseUp || pointer.type == EventType.Ignore)
                moreGamesTracking = false;
        }

        void DrawHomeLevelStrip(Rect strip, Color accent)
        {
            const int nodeCount = 5;
            int current = ActiveMainLevel;
            int first = Mathf.Min(current, ActiveMainLevelCount - nodeCount);
            const float inset = 45;
            float spacing = (strip.width - inset * 2) / (nodeCount - 1);
            float y = strip.center.y;
            var upcomingInk = CircuitStyle.SoftControl;

            for (int i = 0; i < nodeCount - 1; i++)
            {
                int level = first + i;
                float radius = level == current ? 44 : 35;
                float nextRadius = level + 1 == current ? 44 : 35;
                float x = strip.x + inset + i * spacing + radius + 5;
                float end = strip.x + inset + (i + 1) * spacing - nextRadius - 5;
                bool solid = level <= current;
                var color = solid ? accent : Ink.WithAlpha(CircuitStyle.ControlInk, .62f);
                if (solid)
                    Ink.Line(new Vector2(x, y), new Vector2(end, y), 4, color);
                else
                    for (float dash = x; dash < end - 8; dash += 11)
                        Ink.Line(new Vector2(dash, y), new Vector2(Mathf.Min(dash + 5, end - 8), y), 4, color);
                CircuitStyle.ArrowHead(new Vector2(end, y), Vector2.right, 9, 4, color);
            }

            for (int i = 0; i < nodeCount; i++)
            {
                int level = first + i;
                bool active = level == current;
                float radius = active ? 44 : 35;
                var center = new Vector2(strip.x + inset + i * spacing, y);
                bool upcoming = level > current;
                bool hard = CircuitLevels.IsHardMainLevel(level);
                Ink.Circle(center, radius, hard ? HomeHardLevelColor : upcoming ? upcomingInk : accent);
                Ink.TextAt(new Rect(center.x - radius, y - radius, radius * 2, radius * 2),
                    (level + 1).ToString(), active ? 32 : 26, upcoming && !hard ? FG : Color.white,
                    TextAnchor.MiddleCenter, true);
            }
        }

        static Color HomeHardLevelColor => Ink.Hex(CircuitStyle.Beige ? "96362C" : "AD4F2D");
        bool DrawSettingsIconButton(Rect rect, Color fill)
        {
            var matrix = Ink.BeginButtonVisual(rect);
            Ink.Card(rect, fill, 24);
            var icon = fill == CircuitStyle.SoftControl ? CircuitStyle.ControlInk : Color.white;
            var center = rect.center;
            GUIUtility.ScaleAroundPivot(Vector2.one * (rect.width / HeaderButtonBaseSize), center);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * Mathf.PI / 4;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Ink.Line(center + direction * 20, center + direction * 31, 10, icon);
            }
            Ink.Circle(center, 24, icon);
            Ink.Circle(center, 9, fill);
            GUI.matrix = matrix;
            return Ink.HitButton(rect, new GUIContent(string.Empty, "Settings"), GUIStyle.none);
        }

        static void DrawHomeRouteIcon(Rect rect, Color fill)
        {
            Ink.Card(rect, fill, 24);
            var center = rect.center;
            var left = center + new Vector2(-26, 14);
            var middle = center + new Vector2(0, -12);
            var right = center + new Vector2(26, 4);
            Ink.Line(left, middle, 5, Color.white);
            Ink.Line(middle, right, 5, Color.white);
            Ink.Circle(left, 8, Color.white);
            Ink.Circle(middle, 8, Color.white);
            Ink.Circle(right, 8, Color.white);
        }

        bool DrawHomeFeatureCard(Rect card, string action, Color fill, bool unlocked, bool daily)
        {
            float compression = Ink.ButtonCompression * HomePlayPanelHeight / card.height;
            var matrix = Ink.BeginButtonVisual(card, compression);
            CircuitStyle.RaisedCard(card, fill, 42);
            DrawHomeFeaturePattern(card, daily);
            Ink.TextAt(new Rect(card.x + 18, card.y + 38, card.width - 36, 137),
                daily ? "Daily\nChallenge" : "More\nGames", 53, Color.white, TextAnchor.MiddleCenter, true);

            var center = new Vector2(card.center.x, card.y + 301);
            var icon = Ink.WithAlpha(Color.white, .95f);
            if (daily) DrawHomeDeskCalendar(center, fill, icon);
            else
            {
                for (int y = 0; y < 2; y++)
                    for (int x = 0; x < 2; x++)
                        Ink.Card(new Rect(center.x - 82 + x * 89, center.y - 82 + y * 89, 76, 76), icon, 20);
            }

            var footer = new Rect(card.x + 25, card.yMax - 104, card.width - 50, 78);
            Ink.Card(footer, Color.Lerp(fill, Color.black, unlocked ? .28f : .4f), 18);
            var caption = footer;
            if (!unlocked)
            {
                var origin = new Vector2(footer.x + 28, footer.center.y);
                Ink.Circle(origin + new Vector2(0, -9), 11, icon);
                Ink.Circle(origin + new Vector2(0, -9), 6, Color.Lerp(fill, Color.black, .4f));
                Ink.Card(new Rect(origin.x - 14, origin.y - 5, 28, 22), icon, 5);
                caption.xMin += 44;
            }
            Ink.TextAt(caption, action, 30, Color.white, TextAnchor.MiddleCenter, true);
            GUI.matrix = matrix;
            return Ink.HitButton(card, GUIContent.none, GUIStyle.none);
        }

        static void DrawHomeDeskCalendar(Vector2 center, Color fill, Color icon)
        {
            var leg = Ink.WithAlpha(icon, .6f);
            Ink.Line(center + new Vector2(58, -49), center + new Vector2(111, 78), 12, leg);
            Ink.Line(center + new Vector2(-89, 78), center + new Vector2(111, 78), 12, leg);
            Ink.Card(new Rect(center.x - 94, center.y - 72, 176, 140), icon, 22);
            Ink.Card(new Rect(center.x - 79, center.y - 42, 146, 7), Ink.WithAlpha(fill, .55f), 3);
            for (int side = -1; side <= 1; side += 2)
            {
                var ring = center + new Vector2(-6 + side * 49, -68);
                Ink.Line(ring + Vector2.down * 15, ring + Vector2.up * 14, 18, icon);
                Ink.Line(ring + Vector2.down * 7, ring + Vector2.up * 8, 8, fill);
            }
            for (int row = 0; row < 2; row++)
                for (int column = 0; column < 3; column++)
                {
                    var day = new Rect(center.x - 63 + column * 39, center.y - 20 + row * 34, 27, 22);
                    Ink.Card(day, row == 1 && column == 1 ? fill : Ink.WithAlpha(fill, .27f), 6);
                }
        }

        static void DrawContinuePattern(Rect rect)
        {
            var ink = Ink.WithAlpha(Color.white, .94f);
            DrawChevron(rect.xMax - 137, rect.center.y, ink);
            DrawChevron(rect.xMax - 102, rect.center.y, ink);
        }

        static void DrawChevron(float x, float y, Color color)
        {
            var tip = new Vector2(x + 23, y);
            Ink.Line(new Vector2(x, y - 23), tip, 5, color);
            Ink.Line(tip, new Vector2(x, y + 23), 5, color);
        }

        static void DrawHomeFeaturePattern(Rect rect, bool daily)
        {
            if (Event.current.type != EventType.Repaint) return;
            float time = Time.unscaledTime;
            if (daily)
            {
                void FloatDiamond(float x, float y, float radius, float phase)
                {
                    float angle = time * 1.45f + phase;
                    var point = new Vector2(x + 5 * Mathf.Cos(angle), y + 14 * Mathf.Sin(angle));
                    DrawCardSparkle(point, radius, Ink.WithAlpha(Color.white, .25f + .13f * Mathf.Sin(time * 2.3f + phase)));
                }
                FloatDiamond(rect.x + 57, rect.y + 133, 15, 0);
                FloatDiamond(rect.xMax - 56, rect.y + 157, 22, 2.5f);
                FloatDiamond(rect.x + 73, rect.y + 254, 23, 4);
                FloatDiamond(rect.xMax - 66, rect.y + 281, 13, 1.3f);
                float drift = Mathf.Sin(time * 1.8f);
                Ink.Circle(new Vector2(rect.x + 39, rect.y + 200 + 10 * drift), 4 + drift, Ink.WithAlpha(Color.white, .25f));
                Ink.Circle(new Vector2(rect.xMax - 42, rect.y + 221 - 10 * drift), 5 - drift, Ink.WithAlpha(Color.white, .25f));
                return;
            }

            for (int row = 0; row < 4; row++)
                for (int column = 0; column < 2; column++)
                {
                    float inset = 34 + column * 31 + (row % 2) * 9;
                    float y = rect.y + 115 + row * 48 + column * 12;
                    float width = (row + column) % 2 == 0 ? 17 : 10;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        float wave = Mathf.Sin(time * 2.2f + row * .95f + column * .5f + side);
                        float size = width * (1 + .22f * wave);
                        float x = rect.center.x + side * (rect.width * .5f - inset - width * .5f);
                        float cy = y + (side > 0 ? 17 : 0) + width * .5f + 9 * wave;
                        Ink.Card(new Rect(x - size * .5f, cy - size * .5f, size, size),
                            Ink.WithAlpha(Color.white, .19f + .1f * wave), 4);
                    }
                }
        }

        static void DrawCardSparkle(Vector2 center, float radius, Color color)
        {
            var top = center - Vector2.up * radius;
            var bottom = center + Vector2.up * radius;
            var left = center - Vector2.right * radius * .65f;
            var right = center + Vector2.right * radius * .65f;
            Ink.Line(top, right, 3, color);
            Ink.Line(right, bottom, 3, color);
            Ink.Line(bottom, left, 3, color);
            Ink.Line(left, top, 3, color);
        }
        const float SettingsWidth = 940;
        bool ShowSettingsPrivacy => ads && ads.PrivacyOptionsRequired;
        float SettingsHeight => 1044 + (ShowSettingsPrivacy ? 112 : 0) + (SupportsPurchaseRestore ? 164 : 0);

        void DrawSettings()
        {
            var panel = overlayPanel;
            DrawOverlayShade(.48f);
            Ink.Card(panel, CircuitStyle.Panel, 40);
            float y = panel.y;
            Ink.TextAt(new Rect(120, y + 38, 840, 88), "Settings", 62, FG, TextAnchor.MiddleCenter, true);
            DrawCompactSettingSwitch("Sound", "Sound", new Rect(120, y + 164, 840, 112));
            DrawCompactSettingSwitch("Vibration", "Vibration", new Rect(120, y + 294, 840, 112));
            Ink.TextAt(new Rect(120, y + 444, 840, 60), "Art theme", 38, FG, TextAnchor.MiddleLeft, true);
            string[] names = { "Beige", "Mint", "Night" };
            for (int i = 0; i < names.Length; i++)
            {
                var tile = new Rect(120 + i * 290, y + 526, 260, 210);
                bool selected = CircuitStyle.Theme == i;
                Ink.Card(tile, selected ? CircuitStyle.Accent : CircuitStyle.SoftControl, 20);
                Ink.Card(new Rect(tile.x + 5, tile.y + 5, tile.width - 10, tile.height - 10), CircuitStyle.Panel, 16);
                Ink.Circle(new Vector2(tile.center.x, tile.y + 72), 40, CircuitStyle.SoftControl);
                Ink.Circle(new Vector2(tile.center.x, tile.y + 72), 36, CircuitStyle.ThemeBackground(i));
                Ink.TextAt(new Rect(tile.x + 10, tile.y + 132, tile.width - 20, 55), names[i], 34, FG, TextAnchor.MiddleCenter, selected);
                if (Ink.HitButton(tile, GUIContent.none, GUIStyle.none)) CircuitStyle.Theme = i;
            }
            float actionY = y + 786;
            if (Ink.Button(new Rect(120, actionY, 840, 100), "How to play", CircuitStyle.Accent, Color.white, 38))
                modalHelp = true;
            if (ShowSettingsPrivacy)
            {
                actionY += 112;
                if (Ink.Button(new Rect(120, actionY, 840, 96), "Ad privacy options", CircuitStyle.SoftControl, FG, 36))
                    ads.ShowPrivacyOptions();
            }
            if (SupportsPurchaseRestore) DrawRestorePurchases(new Rect(120, actionY + 112, 840, 88));
            if (Ink.Button(new Rect(340, panel.yMax - 106, 400, 68), "Close", CircuitStyle.SoftControl, FG, 31))
                settingsOpen = false;
        }
        void DrawCompactSettingSwitch(string item,string label,Rect row)
        {
            bool enabled=item=="Sound"?Progress.sound:Progress.vibration;
            var text=CircuitStyle.Beige ? CircuitStyle.ControlInk : Ink.Hex("555B63");
            Ink.Card(row,CircuitStyle.Beige ? CircuitStyle.Background : Ink.Hex("F3F5F7"),16);
            CircuitStyle.Draw(item=="Sound"?"Sound":"vibrations",new Rect(row.x+25,row.y+23,66,66),text,true);
            Ink.TextAt(new Rect(row.x+118,row.y+20,460,72),label,37,text,TextAnchor.MiddleLeft);
            var track=new Rect(row.xMax-160,row.center.y-35,130,70);
            Ink.Card(track,CircuitStyle.Beige ? (enabled ? CircuitStyle.Accent : Ink.Hex("B9A78F")) : (enabled ? Ink.Hex("205BE0") : Ink.Hex("A5A7AA")),35);
            Ink.Circle(new Vector2(enabled?track.xMax-35:track.x+35,track.center.y),28,Color.white);
            if(Ink.HitButton(row,GUIContent.none,GUIStyle.none))ToggleSetting(item);
        }

        void ToggleSetting(string item)
        {
            if(item=="Sound")
            {
                Progress.sound=!Progress.sound;
                if(!Progress.sound&&audioSource)audioSource.Stop();
                UpdateMusic();
            }
            else if(item=="Vibration")Progress.vibration=!Progress.vibration;
            else return;
            SaveStore.Save(Progress);
        }
        void DrawGame()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            if (CaptureHudHidden)
            {
                DrawCaptureBoard();
                DrawSideConfetti();
                return;
            }
#endif
            if(WinPopupVisible){DrawModal();return;}
            bool showHardLevelPopup = hardLevelClearRate != 0;
            const float rightButtonEdge = 1034;
            const float rightButtonX = rightButtonEdge - GameHeaderButtonSize;
            var mainHintRect = new Rect(rightButtonX, GameHintTop,
                GameHeaderButtonSize, GameHeaderButtonSize);
            int levelNumber = LevelIndex + 1;
            bool switchMode = Mode == GameMode.ArrowSwitch;
            bool workshopMode = Mode == GameMode.ArrowWorkshop;
            bool chameleonMode = Mode == GameMode.ArrowChameleon;
            bool moreGame = switchMode || workshopMode || chameleonMode;
            bool showClassicGuidance = Mode == GameMode.Classic && levelNumber >= 1 && levelNumber <= 5;
            bool showFreezeTutorial = FreezeTutorialPending && !CapturePlaying;
            bool showKeyTutorial = KeyTutorialPending && !CapturePlaying;
            bool showMechanicTutorial = showFreezeTutorial || showKeyTutorial;
            bool showKeyLockGuide = Arrows != null && Arrows.HasKeyLocks && Mode == GameMode.Classic &&
                levelNumber == CircuitLevels.FirstKeyLockLevel;
            bool showInstructions = Level.IsRescue || moreGame || showClassicGuidance || showKeyLockGuide;
            bool showZoomControls = showClassicGuidance && Arrows != null;
            bool showModeStatus = Modes.IsTimed(Mode) || Schulte != null || Octa != null;
            GUI.BeginGroup(new Rect(0,gameViewport.yMin,Width,340));
            Ink.Line(new Vector2(28, GameHeaderDividerY), new Vector2(Width - 28, GameHeaderDividerY), 2,
                Ink.WithAlpha(CircuitStyle.ControlInk, .24f));
            GUI.enabled = GUI.enabled && !HintTutorialActive && !showHardLevelPopup && !TeachingFirstTap && !TeachingZoom && !TeachingArrowSwitch && !TeachingWorkshop && !showMechanicTutorial &&
                !won && !failed && !RewardAdPending;
            if(CircuitStyle.IconButton(new Rect(48,GameHeaderButtonTop,GameHeaderButtonSize,GameHeaderButtonSize),"CommonIconBack"))
            {ReturnHome();GUI.EndGroup();return;}
            string title = moreGame ? $"{Modes.Name(Mode)} · Level {levelNumber}" : Mode == GameMode.Daily
                ? dailyDate.ToString("MMM dd") : "Level " + levelNumber;
            var titleColor = CircuitStyle.Beige ? CircuitStyle.Accent : FG;
            if (Mode == GameMode.Classic && CircuitLevels.IsHardMainLevel(LevelIndex))
                titleColor = CircuitStyle.Beige ? HomeHardLevelColor : Ink.Red;
            Ink.TextAt(new Rect(180,GameHeaderButtonTop + 2,720,80),title,moreGame?48:58,titleColor,TextAnchor.MiddleCenter,true);
            if (DrawSettingsIconButton(new Rect(rightButtonX, GameHeaderButtonTop, GameHeaderButtonSize, GameHeaderButtonSize),
                CircuitStyle.Accent))
                paused = true;
            const float heartSize = 64 * HeaderControlScale;
            int heartCount = Mode == GameMode.OneLife ? 1 : 3;
            for (int i = 0; i < heartCount; i++)
            {
                float heartCenterX = heartCount == 1 ? 467 : 541 + (i - 1) * 74 * HeaderControlScale;
                DrawGameHeart(new Rect(heartCenterX - heartSize * .5f,
                    GameHeartTop, heartSize, heartSize), i);
            }
            GUI.enabled = GUI.enabled && CanInteract;
            if (HintAvailable) DrawHintButton(mainHintRect);
            GUI.enabled = true;
            if (!HintTutorialActive && !showHardLevelPopup && !showMechanicTutorial) DrawAutoWinButton(new Rect(195, GameStatsTop, 210, 70));
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            if (!HintTutorialActive && !showHardLevelPopup) DrawCaptureButtons();
#endif
            if(showModeStatus)Ink.TextAt(new Rect(160,GameStatsTop + 65,760,70),Modes.IsTimed(Mode)?Mathf.CeilToInt(timeLeft)+"s":Schulte!=null?"Find "+Schulte.Next:Octa.MovesLeft+" moves",39,FG,TextAnchor.MiddleCenter,true);
            GUI.EndGroup();
            // Keep the board and its controls above the banner reserve, even before an ad loads.
            float bannerReserve = ads && ads.NoAds ? 0 : GameBannerReserve;
            float bannerBoundary = (Screen.height * (1 - bannerReserve) -
                Mathf.Max(screenOffset.y, GUI.matrix.m13)) / scale;
            float footerBottom = Mathf.Min(bannerBoundary, gameViewport.yMax) - 8;
            float footerY=Mathf.Min(gameViewport.yMax-Height,footerBottom-1905);
            float footerLift=gameViewport.yMax-Height-footerY;
            float instructionHeight = moreGame ? 196 : 70;
            const float zoomHeight = 65;
            float zoomTop = footerBottom - zoomHeight;
            float instructionTop = (showZoomControls ? zoomTop - 12 : footerBottom) - instructionHeight;
            float top = gameViewport.yMin + Mathf.Max(mainHintRect.yMax + 30 / scale, showModeStatus ? GameStatsTop + 146 : 0);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            if (CaptureToolsAvailable) top = Mathf.Max(top, gameViewport.yMin + GameStatsTop + 146);
#endif
            float bottom = showInstructions ? instructionTop - 8 : showZoomControls ? zoomTop - 8 : footerBottom;
            if (Mode == GameMode.ArrowClash || Mode == GameMode.Battle)
                bottom = Mathf.Min(bottom, gameViewport.yMax - footerLift - (Mode == GameMode.ArrowClash ? 590 : 455));
            var boardRect=new Rect(gameViewport.xMin+32,top,gameViewport.width-64,Mathf.Max(100,bottom-top));
            GUI.BeginGroup(boardRect);DrawBoard(new Rect(0,0,boardRect.width,boardRect.height), boardRect.position);GUI.EndGroup();
            if (showHardLevelPopup)
            {
                DrawAnimatedOverlay(Overlay.HardLevel, DrawHardLevelPopup);
                return;
            }
            DrawSideConfetti();
            DrawCupArrowCounter(boardRect);
            DrawMoveNotice();
            DrawArrowCombo(boardRect);
            DrawArrowLike(boardRect);
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            DrawCaptureHand(boardRect.position);
#endif
            bool teachFirstTap = TeachingFirstTap;
            bool teachZoom = TeachingZoom;
            var instructionRect = new Rect(78, instructionTop, 924, instructionHeight);
            var zoomPlus = new Rect(820, zoomTop, 190, zoomHeight);
            if (won)
            {
                if (victoryPhase == VictoryPhase.Flight && Event.current.type == EventType.Repaint)
                {
                    var boardCenter = projectedCenter;
                    projectedCenter += boardRect.position;
                    foreach (var arrow in flying)
                        DrawArrowPath(arrow.id, arrow.elapsed, arrow.id == victoryFinalArrow, arrow.color);
                    projectedCenter = boardCenter;
                }
                else if (victoryPhase == VictoryPhase.Confetti && Event.current.type == EventType.Repaint)
                    DrawVictoryConfetti();
                else if (victoryPhase == VictoryPhase.CupRank)
                    DrawAnimatedOverlay(Overlay.CupRank, DrawStarRaceVictory);
                GUI.enabled = true;
                return;
            }
            if(Mode==GameMode.ArrowClash){GUI.BeginGroup(new Rect(0,footerY,Width,Height));DrawTray();GUI.EndGroup();}
            if(Mode==GameMode.Battle){Ink.TextAt(new Rect(78,footerY+1470,930,40),"Local opponent",27,FG);CircuitStyle.Draw("BarBg",new Rect(78,footerY+1520,924,18),Ink.Hex("CCBDA3"),false,true);Ink.Rect(new Rect(78,footerY+1520,924*botProgress,18),Ink.Red);}
            else if (switchMode)
            {
                if (!TeachingArrowSwitch) DrawArrowSwitchLegendPanel(instructionRect);
            }
            else if (workshopMode)
            {
                if (!TeachingWorkshop) DrawWorkshopControls(instructionRect, false);
            }
            else if (chameleonMode)
                DrawChameleonTutorial(boardRect, instructionRect);
            else if (showFreezeTutorial)
            {
                if (TeachingFreeze) DrawFreezeTutorial(boardRect);
            }
            else if (showKeyTutorial)
            {
                if (TeachingKeyLock) DrawKeyLockTutorial(boardRect);
            }
            else if (Level.IsRescue)
            {
                if (elapsed < 3f)
                    Ink.TextAt(instructionRect, "Clear every arrow to rescue the kitten!",
                        32, Ink.WithAlpha(FG, Mathf.InverseLerp(3f, 2.6f, elapsed)), TextAnchor.MiddleCenter, true);
            }
            else if (showKeyLockGuide)
                Ink.TextAt(instructionRect, "Send a key out to open every lock with the same number.",
                    28, FG, TextAnchor.MiddleCenter, true);
            else if (showInstructions && !teachFirstTap)
            {
                string instruction = teachZoom
                    ? (Application.isMobilePlatform ? "Spread two fingers or tap + to zoom in." : "Scroll up or click + to zoom in.")
                    : BoardInstruction();
                Ink.TextAt(instructionRect, instruction, teachZoom ? 34 : 27, FG, TextAnchor.MiddleCenter, teachZoom);
            }
            GUI.enabled=CanInteract;
            if (showZoomControls) DrawBoardZoomControls(zoomPlus, teachZoom, teachFirstTap);
            GUI.enabled=true;
            if(CanInteract&&Arrows!=null&&!Arrows.Cube&&!showMechanicTutorial)DrawHeldArrowRoute(boardRect.position);
            if (teachFirstTap && !CapturePlaying) DrawFirstTapTutorial(boardRect, instructionRect);
            else if (teachZoom && !CapturePlaying) DrawZoomTutorial(boardRect, instructionRect, zoomPlus);
            else if (TeachingArrowSwitch) DrawArrowSwitchTutorial(boardRect, instructionRect);
            else if (TeachingWorkshop) DrawWorkshopTutorial(boardRect, instructionRect);
            if (HintTutorialActive && !paused && !ArrowsAreAppearing)
                DrawHintTutorial(boardRect, new Rect(mainHintRect.x, mainHintRect.y + gameViewport.yMin,
                    mainHintRect.width, mainHintRect.height));
            if(RewardAdPending)Ink.TextAt(new Rect(180,gameViewport.center.y-45,720,90),"Loading ad…",38,FG,TextAnchor.MiddleCenter,true);
            bool lastHeartBreaking = failed && HeartBreakProgress(0) < 1;
            if(!RewardAdPending&&!lastHeartBreaking&&(paused||won||failed))DrawModal();
        }

        static readonly string[] MoveNoticeText =
        {
            "", "1 arrow can move right now", "2 arrows can move right now", "3 arrows can move right now"
        };

        void DrawMoveNotice()
        {
            if (idleMoveCount == 0 || !CanInteract || CapturePlaying || Event.current.type != EventType.Repaint) return;
            float age = arrowIdleSeconds - MoveNoticeDelay;
            if (age < 0 || age >= MoveNoticeDuration) return;
            float opacity = Mathf.SmoothStep(0, 1, age / .16f) *
                Mathf.SmoothStep(0, 1, (MoveNoticeDuration - age) / .25f);
            var panel = new Rect((Width - 740) * .5f, gameViewport.yMin + GameStatsTop + 10 * (1 - opacity), 740, 106);
            var shadow = panel;
            shadow.y += 7;
            Ink.Card(shadow, new Color(0, 0, 0, .14f * opacity), 22);
            Ink.Card(panel, Ink.WithAlpha(CircuitStyle.Panel, opacity), 22);
            Ink.TextAt(panel, MoveNoticeText[idleMoveCount], 39, Ink.WithAlpha(FG, opacity), TextAnchor.MiddleCenter, true);
        }

        static void DrawCupToken(Vector2 center, Vector2 direction, float length)
        {
            var tip = center + direction * (length * .5f);
            var gold = Ink.Hex("F5A519");
            Ink.Line(center - direction * (length * .5f), tip, length * .21f, gold);
            CircuitStyle.ArrowHead(tip, direction, length * .51f, length * .18f, gold);
        }

        void DrawCupArrowCounter(Rect board)
        {
            if (cupSlide <= 0 || Event.current.type != EventType.Repaint) return;
            // Restored runs and undo already have the correct board state. Count only landed tokens.
            int collected = -cupFlights.Count;
            foreach (int id in cupArrows)
                if (!Arrows.Active[id]) collected++;

            float x = gameViewport.xMin + Mathf.SmoothStep(-220, -40, cupSlide);
            var pill = new Rect(x, gameViewport.yMin + GameStatsTop, 214, 68);
            var shadow = pill;
            shadow.y += 5;
            Ink.Card(shadow, new Color(0, 0, 0, .15f), 34);
            Ink.Card(pill, Ink.Hex("FFFCF7"), 34);
            var icon = pill.center;
            var diagonal = new Vector2(1, -1).normalized;
            DrawCupToken(icon, diagonal, 42);
            float pulse = Mathf.Clamp01((CupHoldDuration - cupHold) / .2f);
            int size = 40 + Mathf.RoundToInt(9 * Mathf.Sin(pulse * Mathf.PI));
            Ink.TextAt(new Rect(icon.x + 28, pill.y, 62, pill.height), collected.ToString(),
                size, Ink.Hex("B87532"), TextAnchor.MiddleCenter, true);

            foreach (var token in cupFlights)
            {
                if (token.age < 0) continue;
                float t = Mathf.SmoothStep(0, 1, token.age / CupFlightDuration);
                var origin = board.position + token.start;
                var destination = new Vector2(gameViewport.xMin + 67, icon.y);
                var bend = (origin + destination) * .5f + new Vector2(120, -170);
                var a = Vector2.Lerp(origin, bend, t);
                var b = Vector2.Lerp(bend, destination, t);
                float angle = Vector2.SignedAngle((b - a).normalized, diagonal);
                Vector2 direction = Quaternion.Euler(0, 0, angle * Mathf.SmoothStep(0, 1, (t - .8f) * 5)) * (b - a).normalized;
                DrawCupToken(Vector2.Lerp(a, b, t), direction, Mathf.Lerp(token.size, 42, t));
            }
        }

        void DrawHintTutorial(Rect board, Rect button)
        {
            Ink.Rect(gameViewport, CircuitStyle.TutorialShade(.78f));
            if (HintTutorialAwaitingClick)
            {
                bool enabled = GUI.enabled;
                GUI.enabled = true;
                DrawHintButton(button);
                GUI.enabled = enabled;
                if (Event.current.type == EventType.Repaint)
                {
                    DrawTutorialHand(button.center + new Vector2(8, 20));
                    Ink.TextAt(new Rect(gameViewport.xMin + 40, button.yMax + 38, gameViewport.width - 80, 80),
                        "Tap Hint to find an arrow you can clear.", 34, Color.white, TextAnchor.MiddleCenter, true);
                }
            }
            else if (hint >= 0 && Event.current.type == EventType.Repaint)
            {
                GUI.BeginGroup(board);
                DrawArrowPath(hint);
                GUI.EndGroup();
                Ink.TextAt(new Rect(gameViewport.xMin + 40, button.yMax + 38, gameViewport.width - 80, 80),
                    "The arrow flashing green can move!", 34, Color.white, TextAnchor.MiddleCenter, true);
            }
        }

        void DrawFreezeTutorial(Rect board)
        {
            int arrow = FreezeTutorialArrow;
            string prompt = ShowingFreezeIntro ? "This frozen arrow has 1 layer of ice."
                : ShowingFreezeCountdown ? "The escape melts the last layer."
                : arrow == freezeTutorialFrozen ? "1 → 0. Tap the thawed arrow."
                : "Tap the highlighted arrow to melt the ice.";
            DrawMechanicSpotlight(board, arrow, !ShowingFreezeIntro && !ShowingFreezeCountdown,
                "Frozen Arrow", IceHighlight,
                "Each escape lowers the count by 1. At 0, you can tap the arrow.", prompt);
        }

        void DrawKeyLockTutorial(Rect board)
        {
            int arrow = KeyTutorialArrow;
            bool intro = ShowingKeyLockIntro;
            bool waiting = WaitingForTutorialKey;
            string prompt = intro ? "This arrow needs a matching key."
                : waiting ? "Wait for the key to leave the board."
                : arrow == keyTutorialKey ? "Tap the key arrow to send it out."
                : "Unlocked! Tap this arrow to clear it.";
            DrawMechanicSpotlight(board, arrow, !intro && !waiting, "Key & Lock", Ink.Hex("FFE18A"),
                "A key opens every lock with the same number after it escapes.", prompt, keyLock: true);
        }

        void DrawMechanicSpotlight(Rect board, int arrow, bool showHand, string title, Color accent,
            string rule, string prompt, bool keyLock = false)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 head = Project(Arrows.Head(arrow)) + board.position;
            var min = head;
            var max = head;
            foreach (var point in Arrows.Paths[arrow])
            {
                var position = Project(point) + board.position;
                min = Vector2.Min(min, position);
                max = Vector2.Max(max, position);
            }
            float padding = keyLock ? 58 : 24;
            var focus = Rect.MinMaxRect(min.x - padding, min.y - padding, max.x + padding, max.y + padding);
            if (keyLock)
            {
                focus.xMin = Mathf.Max(focus.xMin, gameViewport.xMin + 2);
                focus.yMin = Mathf.Max(focus.yMin, gameViewport.yMin + 2);
                focus.xMax = Mathf.Min(focus.xMax, gameViewport.xMax - 2);
                focus.yMax = Mathf.Min(focus.yMax, gameViewport.yMax - 2);
            }
            var shade = CircuitStyle.TutorialShade(.78f);
            float y = gameViewport.yMin;
            DrawTutorialShadeRow(focus, shade, ref y);
            Ink.Rect(Rect.MinMaxRect(gameViewport.xMin, y, gameViewport.xMax, gameViewport.yMax), shade);
            var topLeft = new Vector2(focus.xMin, focus.yMin);
            var topRight = new Vector2(focus.xMax, focus.yMin);
            var bottomLeft = new Vector2(focus.xMin, focus.yMax);
            var bottomRight = new Vector2(focus.xMax, focus.yMax);
            Ink.Line(topLeft, topRight, 3, accent);
            Ink.Line(topRight, bottomRight, 3, accent);
            Ink.Line(bottomRight, bottomLeft, 3, accent);
            Ink.Line(bottomLeft, topLeft, 3, accent);
            if (showHand)
                DrawTutorialHand(head + new Vector2(8, 12));
            const float textHeight = 150;
            float textWidth = Mathf.Min(924, gameViewport.width - 48);
            var center = gameViewport.center;
            var area = new Rect(center.x - textWidth * .5f, center.y - textHeight * .5f, textWidth, textHeight);
            if (keyLock)
            {
                var route = MotionPath(arrow);
                var marker = Project(route.Sample(route.Length * .5f)) + board.position;
                var markerArea = new Rect(marker.x - 42, marker.y - 36, 84, 100);
                if (area.Overlaps(markerArea))
                    area.y = marker.y < center.y ? markerArea.yMax + 14 : markerArea.yMin - textHeight - 14;
            }
            Ink.TextAt(new Rect(area.x, area.y, area.width, 48),
                title, 38, accent, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(area.x, area.y + 51, area.width, 48),
                rule, 26, Color.white, TextAnchor.MiddleCenter);
            Ink.TextAt(new Rect(area.x, area.y + 102, area.width, 48), prompt,
                30, Color.white, TextAnchor.MiddleCenter, true);
        }

        static readonly (string Text, Color Color)[] ArrowComboTiers =
        {
            ("Good!", Ink.Hex("78ED9F")),
            ("Great!", Ink.Hex("70DDFF")),
            ("Awesome!", Ink.Hex("B4A0FF")),
            ("Amazing!", Ink.Hex("FF94D5")),
            ("Fantastic!", Ink.Hex("FFAF78")),
            ("Incredible!", Ink.Hex("FFDA69")),
            ("Perfect!", Ink.Hex("FF7D83"))
        };

        Texture2D arrowLikeArtwork;

        void DrawArrowLike(Rect board)
        {
            if (arrowLikeElapsed < 0 || paused || failed || modalHelp || CaptureHudHidden ||
                Event.current.type != EventType.Repaint) return;
            if (!arrowLikeArtwork) arrowLikeArtwork = Resources.Load<Texture2D>("Artwork/FeedbackLike");
            if (!arrowLikeArtwork) return;

            float age = arrowLikeElapsed;
            float alpha = Mathf.Lerp(.45f, 1, Mathf.SmoothStep(0, 1, age / .08f)) *
                (1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.72f, ArrowLikeDuration, age)));
            float pop = Mathf.Clamp01(age / .22f);
            float size = 123 * (Mathf.Lerp(.76f, 1, Mathf.SmoothStep(0, 1, pop)) +
                .08f * Mathf.Sin(pop * Mathf.PI));
            var center = board.position + arrowLikePosition;
            var matrix = GUI.matrix;
            var color = GUI.color;
            try
            {
                GUIUtility.RotateAroundPivot(-7 * (1 - pop), center);
                GUI.color = Ink.WithAlpha(Color.white, alpha);
                GUI.DrawTexture(new Rect(center.x - size * .5f, center.y - size * .5f, size, size),
                    arrowLikeArtwork, ScaleMode.ScaleToFit, true);
            }
            finally
            {
                GUI.color = color;
                GUI.matrix = matrix;
            }
        }

        void DrawArrowCombo(Rect board)
        {
            const float duration = .9f;
            if (arrowCombo < 2 || paused || failed || Event.current.type != EventType.Repaint) return;
            float elapsed = Time.unscaledTime - lastComboClear;
            if (elapsed >= duration) return;

            var (text, color) = ArrowComboTiers[Mathf.Min(arrowCombo - 2, ArrowComboTiers.Length - 1)];
            float popTime = Mathf.Clamp01(elapsed / .24f);
            float scale = Mathf.Lerp(.7f, 1, popTime) + .29f * Mathf.Sin(Mathf.PI * popTime);
            float alpha = Mathf.Clamp01(elapsed / .07f) * Mathf.Clamp01((duration - elapsed) / .27f);
            var center = new Vector2(board.xMin + board.width * (.66f + arrowComboHorizontalOffset),
                board.yMin + 74 - elapsed * 30);
            int size = Mathf.RoundToInt(61 * scale);
            float textWidth = Ink.Measure(text, size, bold: true).x;
            var label = new Rect(center.x - 210, center.y - 55, 420, 110);
            var outline = Ink.WithAlpha(CircuitStyle.Beige ? Ink.Hex("4B301D") : Ink.Hex("342147"), alpha * .95f);
            Ink.TextAt(new Rect(label.x, label.y + 4, label.width, label.height), text, size + 2, outline, TextAnchor.MiddleCenter, true);
            Ink.TextAt(label, text, size, Ink.WithAlpha(color, alpha), TextAnchor.MiddleCenter, true);

            for (int i = 0; i < 3; i++)
            {
                float twinkle = Mathf.Sin(Mathf.PI * Mathf.Clamp01((elapsed - i * .065f) / .48f));
                if (twinkle <= .01f) continue;
                var star = center + new Vector2((i == 1 ? -1 : 1) * (textWidth * .5f + 13 + i * 9),
                    (i - 1) * 19 - 5);
                float radius = (i == 0 ? 10 : 6) * twinkle;
                var shine = Ink.WithAlpha(Color.Lerp(color, Color.white, .58f), alpha * twinkle);
                Ink.Line(star - Vector2.up * radius, star + Vector2.up * radius, 3, shine);
                Ink.Line(star - Vector2.right * radius * .72f, star + Vector2.right * radius * .72f, 3, shine);
            }
        }

        void DrawHardLevelPopup()
        {
            DrawOverlayShade(.13f);
            var panel = overlayPanel;
            var accent = HomeHardLevelColor;
            Ink.Card(new Rect(panel.x, panel.y + 8, panel.width, panel.height), Ink.WithAlpha(Color.black, .14f), 32);
            Ink.Card(panel, CircuitStyle.Panel, 32);
            Ink.TextAt(new Rect(panel.x + 40, panel.y + 12, 740, 54), "Hard Level", 35,
                FG, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(panel.x + 36, panel.y + 72, 748, 58), $"{hardLevelClearRate}% of players beat this level",
                41, FG, TextAnchor.MiddleCenter, true);
            if (CircuitStyle.Button(new Rect(panel.x + 230, panel.y + 151, 360, 72), "Play", accent, 37))
                hardLevelClearRate = 0;
        }

        void DrawChameleonTutorial(Rect board, Rect area)
        {
            string instruction = LevelIndex == 0 && moves == 0
                ? "Tap the red arrow at the bottom. Its neighbor will turn green."
                : Arrows.Hint() < 0 ? "No arrows can exit. Tap Undo to try a different order."
                : "Match each gate. Nearby arrows cycle from red to green to yellow.";
            Ink.TextAt(new Rect(area.x, area.y, area.width, 86), instruction, 31, FG, TextAnchor.MiddleCenter, true);
            if (LevelIndex == 0 && CanInteract && moves == 0 && !draggingBoard && Event.current.type == EventType.Repaint)
            {
                int arrow = Arrows.Hint();
                if (arrow >= 0)
                {
                    var target = board.position + Project(Arrows.Head(arrow));
                    float lift = 7 * (1 - Mathf.Cos(Time.unscaledTime * 6));
                    DrawTutorialHand(target + new Vector2(6, 9 + lift));
                }
            }
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && CanInteract && history.Count > 0;
            if (Ink.Button(new Rect(area.center.x - 130, area.y + 99, 260, 68), "Undo",
                CircuitStyle.SoftControl, CircuitStyle.ControlInk, 30)) Undo();
            GUI.enabled = enabled;
        }

        void DrawWorkshopTutorial(Rect board, Rect area)
        {
            Ink.Rect(gameViewport, CircuitStyle.TutorialShade(.74f));
            if (Event.current.type == EventType.Repaint && workshopTutorial != WorkshopTutorialStep.ChooseTool)
            {
                GUI.BeginGroup(board);
                int arrow = WorkshopTutorialArrow;
                DrawArrowPath(arrow, colorOverride: Ink.Hex("FFDE8B"));
                if (!arrowPress.Held)
                {
                    float phase = Mathf.Repeat(Time.unscaledTime, 1.1f) / 1.1f;
                    float lift = 7 * (1 - Mathf.Cos(phase * Mathf.PI * 2));
                    DrawTutorialHand(Project(Arrows.Head(arrow)) + new Vector2(6, 9 + lift));
                }
                GUI.EndGroup();
            }
            DrawWorkshopControls(area, true);
        }

        void DrawWorkshopControls(Rect area, bool tutorial)
        {
            string instruction = tutorial ? workshopTutorial switch
            {
                WorkshopTutorialStep.ChooseTool => "Tap Rotate to turn an arrow clockwise.",
                WorkshopTutorialStep.TurnArrow => "Tap the highlighted arrow to turn it.",
                _ => "Now tap the arrow again to clear it."
            } : workshopRotateSelected ? "Tap an arrow to turn it clockwise."
                : Arrows.WorkshopTurnsRemaining > 0 ? "Use Rotate to open blocked routes."
                : "No turns left. Clear the remaining arrows or undo.";
            Ink.TextAt(new Rect(area.x, area.y + 8, area.width, 66), instruction, 34,
                tutorial ? Color.white : FG, TextAnchor.MiddleCenter, true);

            var rotate = new Rect(tutorial ? area.center.x - 172 : area.center.x - 332, area.y + 91, 344, 74);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && CanInteract && Arrows.WorkshopTurnsRemaining > 0 &&
                (!tutorial || workshopTutorial != WorkshopTutorialStep.ClearArrow);
            string rotateLabel = workshopRotateSelected ? "Cancel Rotate" : $"Rotate · {Arrows.WorkshopTurnsRemaining} left";
            if (Ink.Button(rotate, rotateLabel, CircuitStyle.Accent, Color.white, 29))
            {
                workshopRotateSelected = !workshopRotateSelected;
                if (tutorial) workshopTutorial = workshopRotateSelected
                    ? WorkshopTutorialStep.TurnArrow : WorkshopTutorialStep.ChooseTool;
            }
            if (!tutorial)
            {
                GUI.enabled = enabled && CanInteract && history.Count > 0;
                if (Ink.Button(new Rect(area.center.x + 35, rotate.y, 270, rotate.height),
                    "Undo", CircuitStyle.SoftControl, FG, 29)) Undo();
            }
            GUI.enabled = enabled;
        }

        void AdvanceArrowSwitchAfterTap(int arrow)
        {
            if (!TeachingArrowSwitch || arrow != SwitchTutorialArrow) return;
            switchTutorial = switchTutorial == SwitchTutorialStep.ClearRoute
                ? SwitchTutorialStep.TapSwitch : SwitchTutorialStep.WatchSwitch;
        }

        void UpdateArrowSwitchTutorial()
        {
            if (page != Page.Game || switchTutorial != SwitchTutorialStep.WatchSwitch) return;
            int index = ((ArrowSwitchLevelData)Level).tutorialSwitchArrow;
            var flight = flying.Find(arrow => arrow.id == index);
            float distanceToSwitch = Vector3.Distance(Arrows.Head(index), Arrows.Decode(Arrows.SwitchGates.pad));
            if (flight == null || FlightDistance(index, MotionPath(index), flight.elapsed, false, Vector2.zero) >= distanceToSwitch)
                switchTutorial = SwitchTutorialStep.Swapped;
        }

        void DrawArrowSwitchTutorial(Rect board, Rect area)
        {
            var gates = Arrows.SwitchGates;
            bool swapped = switchTutorial == SwitchTutorialStep.Swapped;
            Ink.Rect(gameViewport, CircuitStyle.TutorialShade(.74f));
            if (Event.current.type == EventType.Repaint)
            {
                GUI.BeginGroup(board);
                if (switchTutorial == SwitchTutorialStep.OpenGate || swapped)
                    DrawArrowSwitchGate(gates.initiallyOpen, ArrowSwitchMarkerSize, !swapped);
                if (switchTutorial == SwitchTutorialStep.LockedGate || swapped)
                    DrawArrowSwitchGate(gates.initiallyClosed, ArrowSwitchMarkerSize, swapped);
                if (switchTutorial is SwitchTutorialStep.PurpleSwitch or SwitchTutorialStep.TapSwitch or SwitchTutorialStep.WatchSwitch)
                    DrawArrowSwitchPad(ArrowSwitchMarkerSize, false);
                int arrow = SwitchTutorialArrow;
                if (arrow >= 0)
                {
                    DrawArrowPath(arrow, colorOverride: Ink.Hex("FFDE8B"));
                    if (!arrowPress.Held)
                    {
                        float phase = Mathf.Repeat(Time.unscaledTime, 1.1f) / 1.1f;
                        float lift = 7 * (1 - Mathf.Cos(phase * Mathf.PI * 2));
                        DrawTutorialHand(Project(Arrows.Head(arrow)) + new Vector2(6, 9 + lift));
                    }
                }
                else if (switchTutorial == SwitchTutorialStep.WatchSwitch)
                {
                    int index = ((ArrowSwitchLevelData)Level).tutorialSwitchArrow;
                    var flight = flying.Find(item => item.id == index);
                    if (flight != null) DrawArrowPath(index, flight.elapsed, colorOverride: flight.color);
                }
                GUI.EndGroup();
            }

            var (title, detail, color) = switchTutorial switch
            {
                SwitchTutorialStep.OpenGate => ("Green gate", "Arrows can pass through an open gate.", Ink.Hex("83E8BE")),
                SwitchTutorialStep.LockedGate => ("Red gate", "A locked gate blocks arrows.", Ink.Hex("FF969C")),
                SwitchTutorialStep.PurpleSwitch => ("Purple switch", "Send an arrow through it to swap the gates.", Ink.Hex("CDB6FF")),
                SwitchTutorialStep.ClearRoute => ("Clear the route", "Tap the highlighted arrow to free the switch arrow.", Color.white),
                SwitchTutorialStep.TapSwitch => ("Trigger the switch", "Tap the highlighted arrow to send it through the switch.", Ink.Hex("CDB6FF")),
                SwitchTutorialStep.WatchSwitch => ("Trigger the switch", "Watch the arrow reach the purple switch.", Ink.Hex("CDB6FF")),
                _ => ("Gates swapped", "The locked gate opened and the open gate locked.", Ink.Hex("83E8BE"))
            };
            Ink.TextAt(new Rect(area.x, area.y, area.width, 51), title, 39, color, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(area.x, area.y + 53, area.width, 54), detail, 29, Color.white, TextAnchor.MiddleCenter);

            if (switchTutorial is SwitchTutorialStep.OpenGate or SwitchTutorialStep.LockedGate or
                SwitchTutorialStep.PurpleSwitch or SwitchTutorialStep.Swapped)
            {
                bool pressed = Ink.Button(new Rect(area.center.x - 155, area.y + 114, 310, 65),
                    swapped ? "Play" : "Next", CircuitStyle.Accent, Color.white, 30);
                if (pressed || (!swapped && Ink.HitButton(board, GUIContent.none, GUIStyle.none)))
                    switchTutorial++;
            }
        }

        void DrawArrowSwitchLegendPanel(Rect area)
        {
            var heading = new Rect(area.x, area.y, area.width, 68);
            string instruction = LevelIndex == 0
                ? "Clear the remaining arrows."
                : "Send arrows through the purple switch to swap the gates.";
            Ink.TextAt(heading, instruction, 32, FG, TextAnchor.MiddleCenter, true);

            float width = (area.width - 28) / 3;
            var badge = new Rect(area.x, area.y + 72, width, 60);
            DrawArrowSwitchLegend(badge, OpenGateColor, "Open gate");
            badge.x += width + 14;
            DrawArrowSwitchLegend(badge, LockedGateColor, "Locked gate");
            badge.x += width + 14;
            DrawArrowSwitchLegend(badge, GateSwitchColor, "Unlock switch");
        }

        void DrawArrowSwitchLegend(Rect badge, Color color, string label)
        {
            Ink.Card(badge, CircuitStyle.SoftControl, 18);
            Ink.Circle(new Vector2(badge.x + 26, badge.center.y), 10, color);
            badge.xMin += 49;
            Ink.TextAt(badge, label, 27, FG, TextAnchor.MiddleLeft, true);
        }

        void DrawFirstTapTutorial(Rect board, Rect instruction)
        {
            if (Event.current.type != EventType.Repaint) return;
            int arrow = FindHint();
            if (arrow < 0) return;
            var target = Project(Arrows.Head(arrow)) + board.position;
            if (!board.Contains(target)) return;
            Ink.Rect(gameViewport, CircuitStyle.TutorialShade(.74f));
            GUI.BeginGroup(board);
            DrawArrowPath(arrow, colorOverride: Ink.Hex("FFDE8B"));
            GUI.EndGroup();
            Ink.TextAt(instruction, "Tap the arrow to clear it.", 34, Color.white, TextAnchor.MiddleCenter, true);
            if (arrowPress.Held) return;

            float phase = Mathf.Repeat(Time.unscaledTime, 1.1f) / 1.1f;
            float lift = 14 * (1 - Mathf.Cos(phase * Mathf.PI * 2)) * .5f;
            Ink.Circle(target, Mathf.Lerp(17, 34, phase), Ink.WithAlpha(CircuitStyle.Accent, .30f * (1 - phase)));
            DrawTutorialHand(target + new Vector2(6, 9 + lift));
        }

        void DrawZoomTutorial(Rect board, Rect instruction, Rect plus)
        {
            if (Event.current.type != EventType.Repaint) return;
            DrawTutorialShade(board, instruction, plus);
            float phase = Mathf.Repeat(Time.unscaledTime, 1.55f) / 1.55f;
            float spread = Mathf.SmoothStep(45, Mathf.Min(170, board.width * .24f), Mathf.Clamp01(phase / .73f));
            var center = board.center + Vector2.up * Mathf.Min(110, board.height * .2f);
            var left = center - Vector2.right * spread;
            var right = center + Vector2.right * spread;
            Ink.Circle(left, 19, Ink.WithAlpha(CircuitStyle.Accent, .45f));
            Ink.Circle(right, 19, Ink.WithAlpha(CircuitStyle.Accent, .45f));
            DrawTutorialHand(left + Vector2.up * 9);
            DrawTutorialHand(right + Vector2.up * 9);
        }

        void DrawTutorialShade(Rect boardFocus, Rect instruction, Rect plus)
        {
            var shade = CircuitStyle.TutorialShade(.67f);
            float y = gameViewport.yMin;
            DrawTutorialShadeRow(boardFocus, shade, ref y);
            DrawTutorialShadeRow(instruction, shade, ref y);
            if (plus.width > 0) DrawTutorialShadeRow(plus, shade, ref y);
            Ink.Rect(Rect.MinMaxRect(gameViewport.xMin, y, gameViewport.xMax, gameViewport.yMax), shade);
        }

        void DrawTutorialShadeRow(Rect opening, Color shade, ref float y)
        {
            float top = Mathf.Clamp(opening.yMin, y, gameViewport.yMax);
            float bottom = Mathf.Clamp(opening.yMax, top, gameViewport.yMax);
            float left = Mathf.Clamp(opening.xMin, gameViewport.xMin, gameViewport.xMax);
            float right = Mathf.Clamp(opening.xMax, left, gameViewport.xMax);
            if (top > y) Ink.Rect(Rect.MinMaxRect(gameViewport.xMin, y, gameViewport.xMax, top), shade);
            Ink.Rect(Rect.MinMaxRect(gameViewport.xMin, top, left, bottom), shade);
            Ink.Rect(Rect.MinMaxRect(right, top, gameViewport.xMax, bottom), shade);
            y = bottom;
        }

        static void DrawTutorialHand(Vector2 tip)
        {
            var outline = CircuitStyle.Beige ? Ink.Hex("503923") : Ink.Hex("272840");
            var hand = Ink.Hex("FFF5E6");
            var palm = new Rect(tip.x - 11, tip.y + 34, 52, 49);
            var thumb = tip + new Vector2(-21, 42);
            Ink.Line(thumb, tip + new Vector2(-2, 62), 23, outline);
            Ink.Card(palm, outline, 19);
            Ink.Line(tip + Vector2.up * 10, tip + Vector2.up * 52, 22, outline);
            Ink.Line(thumb, tip + new Vector2(0, 61), 14, hand);
            Ink.Card(new Rect(palm.x + 4, palm.y + 4, palm.width - 8, palm.height - 8), hand, 15);
            Ink.Line(tip + Vector2.up * 10, tip + Vector2.up * 53, 14, hand);
        }

        void DrawBoardZoomControls(Rect plus, bool teachZoom, bool teachFirstTap)
        {
            var minus = new Rect(70, plus.y, 190, plus.height);
            var reset = new Rect(360, plus.y, 360, plus.height);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !teachZoom && !teachFirstTap;
            if (teachZoom) Ink.Card(plus, CircuitStyle.Accent, 18);
            if (Ink.HitButton(minus, GUIContent.none, GUIStyle.none)) SetBoardZoom(zoom - .25f);
            if (Ink.HitButton(reset, GUIContent.none, GUIStyle.none)) ResetBoardZoom();
            GUI.enabled = enabled && !teachFirstTap;
            if (Ink.HitButton(plus, GUIContent.none, GUIStyle.none)) SetBoardZoom(zoom + .25f);
            Ink.TextAt(minus, "−", 44, FG, TextAnchor.MiddleCenter);
            Ink.TextAt(reset, Arrows.Cube ? "Rotate / Zoom" : "Fit board", 28, FG, TextAnchor.MiddleCenter);
            Ink.TextAt(plus, "+", 44, teachZoom ? Color.white : FG, TextAnchor.MiddleCenter);
            GUI.enabled = enabled;
        }

        void DrawGameHeart(Rect rect, int index)
        {
            float progress = HeartBreakProgress(index);
            if (index < hearts || progress >= 1)
            {
                CircuitStyle.Draw("CommonIconHeart1", rect,
                    index < hearts ? Color.white : Ink.WithAlpha(Color.white, .2f), true);
                return;
            }

            var red = CircuitStyle.Heart;
            Ink.Heart(rect, Ink.WithAlpha(red, .2f));
            if (progress < .28f)
            {
                float pulse = 1 + Mathf.Sin(progress / .28f * Mathf.PI) * .13f;
                var size = rect.size * pulse;
                Ink.Heart(new Rect(rect.center - size * .5f, size), red);
                var center = rect.center;
                var bend1 = center + new Vector2(-5, -5);
                var bend2 = center + new Vector2(5, 2);
                Ink.Line(center + new Vector2(2, -20), bend1, 4, CircuitStyle.Background);
                Ink.Line(bend1, bend2, 4, CircuitStyle.Background);
                Ink.Line(bend2, center + new Vector2(-2, 18), 4, CircuitStyle.Background);
                return;
            }

            float split = Mathf.InverseLerp(.28f, 1, progress);
            float spread = Mathf.SmoothStep(0, 22, split);
            float drop = 28 * split * split;
            var color = Ink.WithAlpha(red, 1 - split);
            var left = new Rect(rect.x - spread, rect.y + drop, rect.width * .5f, rect.height);
            var right = new Rect(rect.center.x + spread, rect.y + drop, rect.width * .5f, rect.height);
            Ink.HeartHalf(left, false, color);
            Ink.HeartHalf(right, true, color);
            for (int i = 0; i < 5; i++)
            {
                float angle = i * 1.26f;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                Ink.Circle(rect.center + direction * (10 + 31 * split), 3, color);
            }
        }

        static readonly (string Text, Color Color)[] VictoryWords =
        {
            ("Clear!", Ink.Hex("45E88B")),
            ("Speedrun", Ink.Hex("FF9B4F")),
            ("Good Game", Ink.Hex("42CFFF")),
            ("Victory", Ink.Hex("C78BFF"))
        };
        static readonly Color[] VictoryConfettiColors =
        {
            Ink.Hex("FF729E"), Ink.Hex("FFCC4D"), Ink.Hex("54EFA3"), Ink.Hex("49D8FA"),
            Ink.Hex("BA8BFF"), Ink.Hex("FF9D61"), Ink.Hex("78AAFF")
        };
        (string Text, Color Color) victoryWord;
        string[] victoryLetters;
        float[] victoryLetterWidths;
        float victoryWordWidth;

        void DrawSideConfetti()
        {
            if (sideConfettiAges.Count == 0 || paused || failed || Event.current.type != EventType.Repaint) return;
            var bounds = gameViewport;
            var matrix = GUI.matrix;
            foreach (float age in sideConfettiAges)
            {
                // Two short fans of paper. Horizontal drag keeps the center clear.
                for (int i = 0; i < 56; i++)
                {
                    float t = age - (i * 13 % 17) * .005f;
                    if (t <= 0) continue;
                    float side = (i & 1) == 0 ? -1 : 1;
                    float spread = (i * 23 % 59) / 58f;
                    float lift = (i * 37 % 61) / 60f;
                    float inward = (.06f + spread * .29f) * (1 - Mathf.Exp(-3.6f * t));
                    float rise = t * (.68f + .43f * lift - .86f * t);
                    float flutter = Mathf.Sin(i * 2.4f + t * 13) * 14 * t;
                    var point = new Vector2(bounds.center.x + side * bounds.width * (.51f - inward) + flutter,
                        bounds.yMin + bounds.height * (.68f - rise));
                    if (!bounds.Contains(point)) continue;
                    float opacity = 1 - Mathf.SmoothStep(0, 1, (age - .72f) / (SideConfettiDuration - .72f));
                    var color = Ink.WithAlpha(VictoryConfettiColors[i % VictoryConfettiColors.Length], opacity);
                    float angle = i * 137 + side * t * (260 + (i % 5) * 105);
                    float length = 12 + i % 13;
                    float thickness = 3 + 7 * Mathf.Abs(Mathf.Cos(i + t * 10));
                    GUI.matrix = matrix * Matrix4x4.TRS(point, Quaternion.Euler(0, 0, angle), Vector3.one);
                    Ink.Card(new Rect(-length * .5f, -thickness * .5f, length, thickness), color, 1.5f);
                }
            }
            GUI.matrix = matrix;
        }

        void DrawVictoryConfetti()
        {
            float progress = Mathf.Clamp01(victoryConfettiElapsed / VictoryConfettiDuration);
            float time = Mathf.Sqrt(progress);
            float opacity = 1 - Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.62f, 1, progress));
            var bounds = gameViewport;
            var matrix = GUI.matrix;
            for (int i = 0; i < 72; i++)
            {
                float side = i % 2 == 0 ? -1 : 1;
                float variation = (i * 47 % 73) / 72f;
                float height = (i * 29 % 71) / 70f;
                var origin = new Vector2(bounds.center.x + side * bounds.width * .31f, bounds.center.y + 135);
                var point = origin + new Vector2(-side * (70 + variation * 540) * time,
                    -(180 + height * 510) * time + 475 * time * time);
                if (!bounds.Contains(point)) continue;
                float angle = i * .79f + time * ((i % 3 - 1) * 8 + 3);
                float halfLength = 6 + i % 9;
                float thickness = 4 + i % 4;
                var color = Ink.WithAlpha(VictoryConfettiColors[i % VictoryConfettiColors.Length], opacity);
                // Reuse the white GUI texture instead of rasterizing every spinning angle.
                GUI.matrix = matrix * Matrix4x4.TRS(point,
                    Quaternion.Euler(0, 0, angle * Mathf.Rad2Deg), Vector3.one);
                Ink.Card(new Rect(-halfLength - thickness * .5f, -thickness * .5f,
                    halfLength * 2 + thickness, thickness), color, thickness * .5f);
            }
            GUI.matrix = matrix;
            DrawVictoryWord(bounds);
        }

        void DrawVictoryWord(Rect bounds)
        {
            const int fontSize = 112;
            const float letterDelay = .072f;
            const float popDuration = .22f;
            if (victoryLetterWidths == null)
            {
                victoryLetterWidths = new float[victoryLetters.Length];
                victoryWordWidth = 0;
                for (int i = 0; i < victoryLetters.Length; i++)
                {
                    float width = victoryLetters[i] == " " ? fontSize * .32f :
                        Ink.Measure(victoryLetters[i], fontSize, bold: true).x;
                    victoryLetterWidths[i] = width;
                    victoryWordWidth += width;
                }
            }

            float x = bounds.center.x - victoryWordWidth * .5f;
            float y = bounds.center.y - bounds.height * .09f;
            float fade = Mathf.Clamp01((VictoryConfettiDuration - victoryConfettiElapsed) / .22f);
            var shadowColor = Color.Lerp(victoryWord.Color, CircuitStyle.Beige ? Ink.Hex("653919") : Ink.Hex("423064"), .57f);
            int visibleOrder = 0;
            for (int i = 0; i < victoryLetters.Length; i++)
            {
                string letter = victoryLetters[i];
                float width = victoryLetterWidths[i];
                float centerX = x + width * .5f;
                x += width;
                if (letter == " ") continue;

                float elapsed = victoryConfettiElapsed - visibleOrder++ * letterDelay;
                if (elapsed <= 0) break;
                float t = Mathf.Clamp01(elapsed / popDuration);
                float size = Mathf.Lerp(.63f, 1, t) + .25f * Mathf.Sin(Mathf.PI * t);
                float alpha = fade * Mathf.Clamp01(elapsed / .065f);
                var rect = new Rect(centerX - width * .5f - 25, y - 82 + 23 * (1 - t), width + 50, 164);
                int glyphSize = Mathf.RoundToInt(fontSize * size);
                var shadow = new Rect(rect.x, rect.y + 4, rect.width, rect.height);
                Ink.TextAt(shadow, letter, glyphSize, Ink.WithAlpha(shadowColor, alpha * .72f),
                    TextAnchor.MiddleCenter, true);
                Ink.TextAt(rect, letter, glyphSize, Ink.WithAlpha(victoryWord.Color, alpha),
                    TextAnchor.MiddleCenter, true);
            }
        }
        string BoardStatus()=>Arrows!=null?Arrows.Remaining+" / "+Arrows.TargetCount+" arrows":Octa!=null?Octa.Remaining+" arrows":OneLine!=null?OneLine.Trail.Count+" steps":Links!=null?ConnectedCount()+" / "+Links.Connected.Length+" pairs":Mathf.FloorToInt(elapsed)+"s";
        int ConnectedCount(){int n=0;foreach(bool c in Links.Connected)if(c)n++;return n;}
        string BoardInstruction()=>Arrows!=null?(Arrows.Cube?"Drag to rotate. Tap an arrow to free it.":Mode==GameMode.Countdown?"Clear the marked arrow before its countdown expires.":Mode==GameMode.Reasoning?"Remember the paths. Tap to reveal an arrow.":"Tap to clear. Hold an arrow to preview its path."):Octa!=null?"Find a clear route through the arrows.":OneLine!=null?"Connect every line in one stroke.":Links!=null?"Connect matching dots. Do not cross lines.":"Find the numbers in order.";
        void DrawTray(){CircuitStyle.Draw("CommonAreaBg",new Rect(55,1370,970,120),Ink.Hex("D1C5AF"),false,true);for(int i=0;i<7;i++){var p=new Rect(105+i*132,1387,100,86);CircuitStyle.Draw("CommonBtnProps",p,Color.white,false,true);if(i<tray.Colors.Count)CircuitStyle.Draw("Arrow_head_black",new Rect(p.x+19,p.y+10,62,62),Ink.Palette[Mathf.Abs(tray.Colors[i])%7],true);}}
        void DrawModal()
        {
            var overlay = GetActiveOverlay();
            if (overlay == Overlay.DailyWin)
                DrawAnimatedOverlay(overlay, DrawDailyWin);
            else
                DrawAnimatedOverlay(overlay, DrawGameModal);
        }

        void DrawGameModal()
        {
            if (won)
            {
                if (newlyUnlockedFeatureLevel != 0) DrawFeatureUnlockedPopup();
                else if (rateUsPending) DrawRateUsPopup();
                else DrawWinPopup();
                return;
            }
            if (paused && !failed) { DrawPauseArtwork(); return; }

            DrawLossPopup();
        }

        void DrawLossPopup()
        {
            DrawOverlayShade(.75f);
            var panel = overlayPanel;
            float x = panel.x, y = panel.y;
            Ink.Card(new Rect(x - 4, y + 10, panel.width + 8, panel.height), new Color(0, 0, 0, .15f), 52);
            Ink.Card(panel, Ink.Hex("FFF9EC"), 50);
            Ink.TextAt(new Rect(x + 44, y + 68, 788, 110), "Out of Lives!", 76,
                Ink.Hex("594934"), TextAnchor.MiddleCenter, true);
            for (int i = 0; i < ContinueLives; i++)
            {
                float centerX = panel.center.x + (i - (ContinueLives - 1) * .5f) * 104;
                Ink.Heart(new Rect(centerX - 40, y + 210, 80, 80), CircuitStyle.Heart);
            }
            bool free = FreeContinue;
            string message = free ? $"Continue for free with\n{ContinueLives} more lives!" :
                continueAdFailed ? "Ad unavailable or incomplete.\nTry again to continue." :
                $"Watch an ad to get\n{ContinueLives} more lives!";
            Ink.TextAt(new Rect(x + 50, y + 316, 776, 136), message,
                continueAdFailed ? 45 : 51, CircuitStyle.Beige ? Ink.Hex("746148") : Ink.Hex("82745E"), TextAnchor.MiddleCenter);

            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !resultTransition.Pending;
            var resume = new Rect(x + 74, y + 540, 728, 146);
            var matrix = Ink.BeginButtonVisual(resume);
            Ink.Card(resume, CircuitStyle.Beige ? CircuitStyle.Accent : Ink.Hex("C57B35"), 34);
            Ink.TextAt(resume, "Continue", 58, Ink.Hex("FFF5DF"), TextAnchor.MiddleCenter, true);
            float badgeWidth = free ? 210 : 264;
            var badge = new Rect(resume.xMax + 24 - badgeWidth, resume.y - 41, badgeWidth, 82);
            Ink.Card(badge, CircuitStyle.Beige ? CircuitStyle.Success : Ink.Hex("6AAA00"), 41);
            Ink.TextAt(badge, free ? "Free" : "Watch Ad", free ? 48 : 42, Color.white, TextAnchor.MiddleCenter, true);
            GUI.matrix = matrix;
            bool resumePressed = Ink.HitButton(resume, GUIContent.none, GUIStyle.none);
            resumePressed |= Ink.HitButton(badge, GUIContent.none, GUIStyle.none);
            bool restartPressed = Ink.Button(new Rect(x + 74, y + 734, 728, 146), "Restart",
                Ink.Hex("F7DEC2"), CircuitStyle.Beige ? Ink.Hex("8B471F") : Ink.Hex("B56D30"), 56);
            GUI.enabled = enabled;
            if (resumePressed) RequestContinue();
            else if (restartPressed) RequestResultContinue();
        }

        void RequestResultContinue()
        {
            resultTransition.Request();CancelArrowPress();GUIUtility.hotControl=0;
            if(Event.current.type!=EventType.Used)Event.current.Use();
        }

        void DrawFeatureUnlockedPopup()
        {
            int feature = newlyUnlockedFeatureLevel;
            var (name, description, color) = feature switch
            {
                FeatureUnlocks.StarRaceLevel => ("Arrow Gold", "Collect golden arrows and win Classic levels to climb the weekly leaderboard.", StarRaceAccent),
                FeatureUnlocks.DailyWinFeatureLevel => ("Daily Win", "Win once a day, grow your streak and collect daily rewards.", CircuitStyle.Accent),
                FeatureUnlocks.DailyLevel => ("Daily Challenge", "Choose a day, finish its puzzle and collect a cup for every complete month.", CircuitStyle.Accent),
                _ => ("More Games", "Try new ways to play in Arrow Switch, Workshop and Chameleon.", CircuitStyle.Teal)
            };
            GUI.enabled = !resultTransition.Pending;
            Ink.Rect(gameViewport, CircuitStyle.Background);
            DrawCelebration();
            var panel = overlayPanel;
            Ink.Card(panel, CircuitStyle.Panel, 38);
            var iconCenter = new Vector2(panel.center.x, panel.y + 127);
            Ink.Card(new Rect(iconCenter.x - 143, iconCenter.y - 98, 286, 196), color, 29);
            if (feature == FeatureUnlocks.StarRaceLevel) DrawStarRaceTrophy(iconCenter, color);
            else if (feature == FeatureUnlocks.DailyWinFeatureLevel) DrawDailyWinCrownFire(new Rect(iconCenter.x - 58, iconCenter.y - 48, 116, 96));
            else if (feature == FeatureUnlocks.DailyLevel) DrawHomeDeskCalendar(iconCenter, color, Color.white);
            else
            {
                for (int row = 0; row < 2; row++)
                    for (int col = 0; col < 2; col++)
                        Ink.Card(new Rect(iconCenter.x - 62 + col * 66, iconCenter.y - 62 + row * 66, 57, 57),
                            Color.white, 14);
            }
            Ink.TextAt(new Rect(panel.x + 40, panel.y + 241, 760, 62), "Feature Unlocked",
                34, FG, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(panel.x + 40, panel.y + 304, 760, 86), name,
                58, FG, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(panel.x + 70, panel.y + 403, 700, 104), description,
                34, FG, TextAnchor.MiddleCenter);
            if (CircuitStyle.Button(new Rect(panel.x + 100, panel.y + 535, 640, 98), "Go", color, 43))
            {
                newlyUnlockedFeatureLevel = 0;
                if (feature == FeatureUnlocks.DailyWinFeatureLevel) { ReturnHome(); OpenDailyWin(); }
                else if (feature == FeatureUnlocks.DailyLevel) { ReturnHome(); OpenDailyChallenge(); }
                else
                {
                    ReturnHome();
                    if (feature == FeatureUnlocks.StarRaceLevel) OpenStarRace();
                    else OpenMoreGames();
                }
                return;
            }
            if (Ink.Button(new Rect(panel.x + 170, panel.y + 653, 500, 79), "Next Level",
                CircuitStyle.SoftControl, CircuitStyle.ControlInk, 34))
            {
                newlyUnlockedFeatureLevel = 0;
                RequestResultContinue();
            }
        }

        void DrawRateUsPopup()
        {
            if (Event.current.type == EventType.Repaint && PlayerPrefs.GetInt(RateUsShownKey, 0) == 0)
            {
                PlayerPrefs.SetInt(RateUsShownKey, 1);
                PlayerPrefs.Save();
            }

            GUI.enabled = true;
            Ink.Rect(gameViewport, CircuitStyle.Background);
            DrawCelebration();
            var panel = overlayPanel;
            Ink.Card(new Rect(panel.x, panel.y + 12, panel.width, panel.height), Ink.WithAlpha(Color.black, .09f), 40);
            Ink.Card(panel, CircuitStyle.Panel, 40);
            for (int i = -1; i <= 1; i++)
            {
                float size = i == 0 ? 132 : 88;
                var center = new Vector2(panel.center.x + i * 124, panel.y + (i == 0 ? 130 : 148));
                CircuitStyle.Draw("RiBtnStar", new Rect(center - Vector2.one * size * .5f, Vector2.one * size),
                    Ink.Gold, true);
            }
            Ink.TextAt(new Rect(panel.x + 50, panel.y + 213, 740, 100), "Enjoying Tidy Arrow?",
                56, FG, TextAnchor.MiddleCenter, true);
            Ink.TextAt(new Rect(panel.x + 65, panel.y + 321, 710, 100),
                "Share your feedback with a rating on Google Play.", 34, FG, TextAnchor.MiddleCenter);
            if (CircuitStyle.Button(new Rect(panel.x + 100, panel.y + 446, 640, 108),
                "Rate Us", CircuitStyle.Accent, 47))
            {
                rateUsPending = false;
                Application.OpenURL("https://play.google.com/store/apps/details?id=com.vik.arrow");
            }
            if (Ink.Button(new Rect(panel.x + 220, panel.y + 588, 400, 80), "Not Now",
                CircuitStyle.SoftControl, FG, 34))
                rateUsPending = false;
        }

        Vector3[][] winPreviewPaths;
        Vector3[] winPreviewDirections;
        Color[] winPreviewColors;
        Rect winPreviewBounds;
        bool winPreviewKeepOrientation;

        void CaptureWinPreview()
        {
            winPreviewPaths = null;
            if (Arrows == null || Arrows.Cube) return;
            winPreviewBounds = Arrows.ContentBounds;
            winPreviewKeepOrientation = Level.PreserveBoardOrientation;
            winPreviewPaths = new Vector3[Arrows.Paths.Length][];
            winPreviewDirections = new Vector3[Arrows.Paths.Length];
            winPreviewColors = new Color[Arrows.Paths.Length];
            for (int i = 0; i < Arrows.Paths.Length; i++)
            {
                winPreviewPaths[i] = Arrows.Paths[i].ToArray();
                winPreviewDirections[i] = Arrows.Direction(i);
                winPreviewColors[i] = ArrowColor(i);
            }
        }

        void DrawWinPreview(Rect frame)
        {
            Ink.Card(new Rect(frame.x, frame.y + 9, frame.width, frame.height), Ink.WithAlpha(Color.black, .1f), 28);
            Ink.Card(frame, Color.Lerp(CircuitStyle.Accent, CircuitStyle.Panel, .78f), 28);
            var paper = new Rect(frame.x + 10, frame.y + 10, frame.width - 20, frame.height - 20);
            Ink.Card(paper, CircuitStyle.Background, 20);
            if (Event.current.type != EventType.Repaint || winPreviewPaths == null) return;
            var area = new Rect(paper.x + 24, paper.y + 24, paper.width - 48, paper.height - 48);
            bool rotate = BoardLayout.ShouldRotate(winPreviewBounds, winPreviewKeepOrientation);
            float cell = BoardLayout.FitScale(area, rotate
                ? new Rect(0, 0, winPreviewBounds.height, winPreviewBounds.width) : winPreviewBounds);
            float stroke = Mathf.Min(cell * .2f, 5);
            Vector2 Point(Vector3 p) => BoardLayout.ProjectOriented(new Vector2(p.x, p.y), winPreviewBounds, area.center, cell, rotate);
            for (int i = 0; i < winPreviewPaths.Length; i++)
            {
                var path = winPreviewPaths[i];
                if (path.Length == 0) continue;
                var color = winPreviewColors[i];
                for (int j = 1; j < path.Length; j++) Ink.Line(Point(path[j - 1]), Point(path[j]), stroke, color);
                var direction = winPreviewDirections[i];
                CircuitStyle.ArrowHead(Point(path[path.Length - 1]),
                    BoardLayout.ScreenDirection(new Vector2(direction.x, direction.y), rotate).normalized,
                    Mathf.Min(cell * .58f, stroke * 3.8f), stroke, color);
            }
        }

        void DrawWinPopup()
        {
            // Fully cover gameplay, including the frame in which the last arrow
            // was cleared. No board, HUD or gameplay buttons are drawn behind it.
            GUI.enabled=!resultTransition.Pending;
            Ink.Rect(gameViewport,CircuitStyle.Background);
            DrawCelebration();
            var card = overlayPanel;
            Ink.Card(new Rect(card.x,card.y+9,card.width,card.height),Ink.WithAlpha(Color.black,.07f),40);
            Ink.Card(card,Color.Lerp(CircuitStyle.Background,Color.white,CircuitStyle.Theme==2?.07f:.5f),40);
            bool split = popupArea.width >= popupArea.height * 1.2f;
            float previewHeight = split ? 0 : card.height - WinControlsHeight;
            var panel = new Rect(split ? card.xMax - 900 : card.center.x - 450,
                split ? card.center.y - WinControlsHeight * .5f : card.y, 900, WinControlsHeight + previewHeight);
            int earnedStars = StarRace.StarsFromHearts(Mode == GameMode.OneLife ? hearts + 2 : hearts);
            for(int i=0;i<3;i++)
            {
                float size=i==1?116:84;
                var center=new Vector2(panel.center.x+(i-1)*150,panel.y+(i==1?76:92));
                var starColor=i<earnedStars?Ink.Gold:Ink.WithAlpha(FG,.16f);
                CircuitStyle.Draw("RiBtnStar",new Rect(center-Vector2.one*size*.5f,Vector2.one*size),starColor,true);
            }
            Ink.TextAt(new Rect(panel.x+60,panel.y+144,780,74),"Well Done!",64,FG,TextAnchor.MiddleCenter,true);
            DrawWinPreview(split
                ? new Rect(card.x + 40, card.y + 40, card.width - 940, card.height - 80)
                : new Rect(card.x + 70, card.y + 235, card.width - 140, previewHeight));
            float belowPreview = panel.y + 235 + previewHeight;
            Ink.TextAt(new Rect(panel.x+60,belowPreview+16,780,58),
                Mode == GameMode.Daily ? "Daily Challenge Completed!" : "Level " + (LevelIndex + 1) + " Completed!",
                34, FG, TextAnchor.MiddleCenter);
            var stats=new Rect(panel.x+70,belowPreview+90,760,126);
            Ink.Card(stats,Ink.WithAlpha(CircuitStyle.Accent,.09f),24);
            bool daily = Mode == GameMode.Daily;
            float column = stats.width / (daily ? 3 : 2);
            int finishTime = Mathf.RoundToInt(elapsed * 1000);
            DrawWinStat(stats, 0, column, "Time", FormatCompletionTime(finishTime, daily));
            if (daily)
                DrawWinStat(stats, 1, column, "Best time",
                    FormatCompletionTime(DailyChallengeResults.BestTime(Progress, DailyDateKey), true));
            DrawWinStat(stats, daily ? 2 : 1, column, "Moves", moves.ToString());
            if(winHintReward>0)
            {
                var reward=new Rect(panel.x+190,belowPreview+276,520,92);
                Ink.Card(reward,Ink.WithAlpha(CircuitStyle.Accent,.12f),24);
                DrawHintBulb(new Rect(reward.x + 100, reward.y + 17, 58, 58), CircuitStyle.Accent);
                Ink.TextAt(new Rect(reward.x+182,reward.y,250,92),
                    winHintReward == 1 ? "+1 Hint" : $"+{winHintReward} Hints",42,FG,TextAnchor.MiddleLeft,true);
            }
            float nextY=belowPreview+(winHintReward>0?384:276);
            var nextButton = new Rect(panel.x + 70, nextY, 760, 180);
            bool nextPressed;
            if (!daily && !FinishedLevelSet)
            {
                int nextIndex = LevelIndex + 1;
                bool hard = Mode == GameMode.Classic && CircuitLevels.IsHardMainLevel(nextIndex);
                var matrix = Ink.BeginButtonVisual(nextButton);
                CircuitStyle.RaisedCard(nextButton, hard ? HomeHardLevelColor : CircuitStyle.Accent, 32);
                Ink.TextAt(new Rect(nextButton.x, nextButton.y + 27, nextButton.width, 72),
                    "Next Level", 64, Color.white, TextAnchor.MiddleCenter, true);
                string subtitle = hard ? $"Level {nextIndex + 1} · Hard Level" : $"Level {nextIndex + 1}";
                Ink.TextAt(new Rect(nextButton.x + 20, nextButton.y + 105, nextButton.width - 40, 48),
                    subtitle, 39, Ink.WithAlpha(Color.white, .9f), TextAnchor.MiddleCenter);
                GUI.matrix = matrix;
                nextPressed = Ink.HitButton(nextButton, GUIContent.none, GUIStyle.none);
            }
            else
                nextPressed = CircuitStyle.Button(nextButton, daily ? "Calendar" : "Finish",
                    CircuitStyle.Accent, 58);
            if(nextPressed)
            {
                if (daily) { ReturnHome(); OpenDailyChallenge(dailyDate); }
                else RequestResultContinue();
                GUI.enabled=true;return;
            }
            var home=new Rect(panel.center.x-122.5f,nextY+200,245,74);
            Ink.Card(home,Ink.WithAlpha(CircuitStyle.Accent,.08f),22);
            Ink.TextAt(home,"Home",34,FG,TextAnchor.MiddleCenter,true);
            if(Ink.HitButton(home,GUIContent.none,GUIStyle.none))ReturnHome();
            GUI.enabled=true;
        }

        void DrawWinStat(Rect stats, int index, float width, string label, string value)
        {
            float x = stats.x + index * width;
            if (index > 0)
                Ink.Rect(new Rect(x, stats.y + 22, 2, 82), Ink.WithAlpha(CircuitStyle.Accent, .2f));
            Ink.TextAt(new Rect(x, stats.y + 12, width, 36), label, 27, FG, TextAnchor.MiddleCenter);
            Ink.TextAt(new Rect(x, stats.y + 50, width, 62), value, 48, FG, TextAnchor.MiddleCenter, true);
        }

        static string FormatCompletionTime(int milliseconds, bool showTenths)
        {
            int seconds = milliseconds / 1000;
            string time = $"{seconds / 60:00}:{seconds % 60:00}";
            return showTenths ? time + "." + (milliseconds / 100 % 10) : time;
        }
        static void DrawHintBulb(Rect rect, Color color)
        {
            float size = Mathf.Min(rect.width, rect.height);
            var center = rect.center;
            Ink.Circle(center + new Vector2(0, -.13f * size), .17f * size, color);
            Ink.Card(new Rect(center.x - .085f * size, center.y - .055f * size,
                .17f * size, .19f * size), color, .035f * size);
            Ink.Line(center + new Vector2(-.065f, .22f) * size,
                center + new Vector2(.065f, .22f) * size, .05f * size, color);
            Ink.Line(center + new Vector2(-.04f, .30f) * size,
                center + new Vector2(.04f, .30f) * size, .035f * size, color);
        }

        void DrawHintButton(Rect rect)
        {
            var matrix = Ink.BeginButtonVisual(rect);
            Ink.Card(rect, CircuitStyle.Accent, 24);
            DrawHintBulb(rect, Color.white);
            bool unlimited=HintEconomy.Unlimited(Mode,LevelIndex);
            string text=HintTutorialAwaitingClick?"Free":unlimited?"∞":Progress.freeHints>0?Progress.freeHints.ToString():"AD";
            float radius = Mathf.Min(rect.width, rect.height) * .19f;
            var center = new Vector2(rect.xMax, rect.yMax);
            Ink.Circle(center, radius, Ink.Hex("C6384C"));
            var badge = new Rect(center.x - radius, center.y - radius, radius * 2, radius * 2);
            int fontSize = Mathf.RoundToInt(radius * Mathf.Min(1.2f, 3.1f / text.Length));
            Ink.TextAt(badge, text, fontSize, Color.white, TextAnchor.MiddleCenter, true);
            GUI.matrix = matrix;
            if (Ink.HitButton(rect, new GUIContent(string.Empty, "Hint"), GUIStyle.none)) Hint();
        }
        void DrawPauseArtwork()
        {
            DrawOverlayShade(.55f);
            var panel = overlayPanel;
            Ink.Card(panel, CircuitStyle.Panel, 32);
            Ink.TextAt(new Rect(110, panel.y + 48, 860, 90), "Paused", 60, FG, TextAnchor.MiddleCenter, true);
            DrawCompactSettingSwitch("Sound", "Sound", new Rect(120, panel.y + 190, 840, 112));
            DrawCompactSettingSwitch("Vibration", "Vibration", new Rect(120, panel.y + 318, 840, 112));
            if (CircuitStyle.Button(new Rect(120, panel.y + 485, 840, 102), "Continue", CircuitStyle.Accent, 40))
                paused = false;
            if (CircuitStyle.Button(new Rect(120, panel.y + 614, 400, 102), "Restart", CircuitStyle.Accent, 34))
                StartGame(Mode, LevelIndex, restart: true);
            if (CircuitStyle.Button(new Rect(560, panel.y + 614, 400, 102), "Home", CircuitStyle.Accent, 34))
                ReturnHome();
            if (SupportsPurchaseRestore) DrawRestorePurchases(new Rect(120, panel.y + 744, 840, 88));
        }
        void DrawCelebration(){for(int i=0;i<22;i++){float t=(Time.unscaledTime*.28f+i*.073f)%1;float x=95+(i*137%890)+Mathf.Sin(t*9+i)*30;CircuitStyle.Draw("RiBtnStar",new Rect(x,-100+t*2000,24+i%4*9,24+i%4*9),Ink.Palette[i%7],true);}}
        void DrawHelp()
        {
            DrawOverlayShade(.65f);
            CircuitStyle.Draw("CommonDialogBg", overlayPanel, CircuitStyle.Beige ? CircuitStyle.Panel : Color.white, false, true);
            Ink.TextAt(new Rect(145, 365, 790, 100), "How to play", 64, CircuitStyle.Beige ? CircuitStyle.Foreground : Ink.Hex("30353C"), TextAnchor.MiddleCenter, true);

            DrawHelpMode(492, "Classic",
                "Tap arrows with a clear path to the edge. Clear the board to win. Spread two fingers to zoom in.");
            DrawHelpMode(658, "Daily Challenge",
                "Choose a date on the calendar. Resume unfinished days and complete a whole month to earn its cup.");
            DrawHelpMode(824, "Arrow Switch",
                "Green gates let arrows through. Red gates block them. Send an arrow through the purple switch to swap which gate is open.");
            DrawHelpMode(990, "Arrow Workshop",
                "Tap Rotate, then tap an arrow to turn it clockwise. Use your limited turns to open paths.");
            DrawHelpMode(1156, "Arrow Chameleon",
                "Match each arrow to its gate color. Clearing an arrow cycles its neighbors from red to green to yellow and back. Use Undo if stuck.");
            if (CircuitStyle.Button(new Rect(175, 1380, 730, 120), "Got it", CircuitStyle.Accent, 45))
                modalHelp = false;
        }

        void DrawHelpMode(float y, string title, string description)
        {
            Ink.TextAt(new Rect(165, y, 750, 42), title, 34, CircuitStyle.Beige ? CircuitStyle.Foreground : Ink.Hex("30353C"), TextAnchor.MiddleLeft, true);
            Ink.TextAt(new Rect(165, y + 45, 750, 110), description, 30, CircuitStyle.Beige ? CircuitStyle.ControlInk : Ink.Hex("60656E"), TextAnchor.UpperLeft);
        }
    }
}
