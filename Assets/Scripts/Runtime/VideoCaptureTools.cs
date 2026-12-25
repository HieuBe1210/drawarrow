using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
        bool CaptureHudHidden { get; set; }
        bool CapturePlaying { get; set; }
        int captureArrow = -1;
        float captureMoveStarted;
        float captureMoveDuration;
        Vector2 captureFrom;
        Vector2 captureTip;
        bool captureHandVisible;
        const float CaptureDoubleTapWindow = .4f;
        float captureTopTapAt = float.NegativeInfinity;
        bool captureAutoPlayQueued;

        bool CaptureToolsAvailable => LevelTestToolsSettings.Enabled &&
            page == Page.Game && Mode == GameMode.Classic && Arrows != null;

        void DrawCaptureButtons()
        {
            if (!CaptureToolsAvailable || !CanInteract)
                return;

            if (Ink.Button(new Rect(290, GameStatsTop + 70, 240, 64), "Hide UI", CircuitStyle.SoftControl, CircuitStyle.ControlInk, 27))
                ToggleCaptureHud();
            if (Ink.Button(new Rect(550, GameStatsTop + 70, 240, 64), CapturePlaying ? "Stop" : "Auto Play",
                CircuitStyle.SoftControl, CircuitStyle.ControlInk, 27))
                ToggleCapturePlayback();
        }

        void DrawCaptureBoard()
        {
            // A double tap anywhere in the top strip restores the HUD.
            float top = gameViewport.yMin;
            var topStrip = new Rect(gameViewport.xMin, top, gameViewport.width, 100);
            var pointerX = Event.current.mousePosition.x;
            if (GUI.Button(topStrip, GUIContent.none, GUIStyle.none))
                HandleCaptureTopTap(pointerX >= topStrip.xMax - 128);

            var board = new Rect(gameViewport.xMin + 32, top + 100, gameViewport.width - 64, gameViewport.height - 160);
            GUI.BeginGroup(board);
            DrawBoard(new Rect(Vector2.zero, board.size), board.position);
            GUI.EndGroup();
            DrawCaptureHand(board.position);
        }

        void HandleCaptureTopTap(bool atRightCorner)
        {
            float now = Time.unscaledTime;
            if (now - captureTopTapAt <= CaptureDoubleTapWindow)
            {
                ToggleCaptureHud();
                return;
            }

            captureTopTapAt = now;
            captureAutoPlayQueued = atRightCorner;
        }

        void ToggleCaptureHud()
        {
            CaptureHudHidden = !CaptureHudHidden;
            captureTopTapAt = float.NegativeInfinity;
            captureAutoPlayQueued = false;
            hint = -1;
            toastUntil = 0;
            CancelArrowPress();
            captureHandVisible = false;
        }

        void ToggleCapturePlayback()
        {
            if (!CanInteract)
                return;

            CancelArrowPress();
            CapturePlaying = !CapturePlaying;
            captureArrow = -1;
            captureHandVisible = false;
        }

        void ResetCaptureTools()
        {
            CaptureHudHidden = false;
            captureTopTapAt = float.NegativeInfinity;
            captureAutoPlayQueued = false;
            CapturePlaying = false;
            captureArrow = -1;
            captureHandVisible = false;
        }

        void UpdateCapturePlayback()
        {
            if (!CaptureToolsAvailable)
                return;

            if (Input.GetKeyDown(KeyCode.F8) && (CanInteract || CaptureHudHidden))
                ToggleCaptureHud();
            if (Input.GetKeyDown(KeyCode.F9))
                ToggleCapturePlayback();
            if (captureAutoPlayQueued && Time.unscaledTime - captureTopTapAt > CaptureDoubleTapWindow)
            {
                captureAutoPlayQueued = false;
                ToggleCapturePlayback();
            }
            if (!CapturePlaying)
                return;

            if (!CanInteract)
            {
                CapturePlaying = false;
                captureHandVisible = false;
                return;
            }

            if (captureArrow < 0)
            {
                captureArrow = Arrows.Hint();
                if (captureArrow < 0)
                {
                    if (flying.Exists(arrow => Arrows.IsKeyArrow(arrow.id))) return;
                    CapturePlaying = false;
                    captureHandVisible = false;
                    return;
                }
                captureMoveStarted = Time.unscaledTime;
                captureMoveDuration = Mathf.Clamp(28f / Arrows.TargetCount, .29f, .66f);
                captureFrom = captureTip;
            }

            if (Time.unscaledTime - captureMoveStarted < captureMoveDuration)
                return;

            if (Arrows.CanExit(captureArrow))
                TapArrow(captureArrow);
            captureArrow = -1;
        }

        void DrawCaptureHand(Vector2 boardOrigin)
        {
            if (!CapturePlaying || captureArrow < 0 || Event.current.type != EventType.Repaint)
                return;

            Vector2 target = boardOrigin + Project(Arrows.Head(captureArrow));
            if (!captureHandVisible)
            {
                captureFrom = target + new Vector2(85, 105);
                captureHandVisible = true;
            }

            float progress = Mathf.Clamp01((Time.unscaledTime - captureMoveStarted) / captureMoveDuration);
            float travel = Mathf.SmoothStep(0, 1, Mathf.Clamp01(progress / .76f));
            var tip = Vector2.Lerp(captureFrom, target, travel);
            tip.y -= 12 * Mathf.Sin(travel * Mathf.PI);
            tip.y += 7 * Mathf.Sin(Mathf.Clamp01((progress - .76f) / .24f) * Mathf.PI);
            captureTip = tip;

            var outline = Ink.Hex("272840");
            var skin = Ink.Hex("FFF5E6");
            var middle = tip + new Vector2(23, 5);
            var thumb = tip + new Vector2(-20, 45);
            var palm = new Rect(tip.x - 12, tip.y + 41, 63, 49);
            Ink.Line(thumb, tip + new Vector2(0, 65), 22, outline);
            Ink.Line(tip + new Vector2(0, 9), tip + new Vector2(0, 55), 22, outline);
            Ink.Line(middle + new Vector2(0, 9), middle + new Vector2(0, 50), 22, outline);
            Ink.Card(palm, outline, 19);
            Ink.Line(thumb, tip + new Vector2(1, 65), 14, skin);
            Ink.Line(tip + new Vector2(0, 9), tip + new Vector2(0, 57), 14, skin);
            Ink.Line(middle + new Vector2(0, 9), middle + new Vector2(0, 52), 14, skin);
            Ink.Card(new Rect(palm.x + 4, palm.y + 4, palm.width - 8, palm.height - 8), skin, 15);
        }
#else
        const bool CaptureHudHidden = false;
        const bool CapturePlaying = false;
#endif
    }
}
