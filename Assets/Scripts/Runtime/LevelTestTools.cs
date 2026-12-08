using UnityEngine;

namespace DrawArrow
{
    public sealed partial class GameApp
    {
        bool LevelToolsOpen
        {
            get
            {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
                return page == Page.Home && LevelTestToolsSettings.Enabled && levelToolsOpen;
#else
                return false;
#endif
            }
        }
        void CloseLevelTestTools()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            levelToolsOpen=false;
#endif
        }
        void DrawLevelTestTools()
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            if(!LevelTestToolsSettings.Enabled){levelToolsOpen=false;return;}
            if(!levelToolsOpen)
            {
                var button=new Rect((Width-360)*.5f,HomePlayPanelTop+HomePlayPanelHeight+28,360,76);
                if(Ink.Button(button,"Test tools",CircuitStyle.SoftControl,CircuitStyle.ControlInk,31))
                {CancelArrowPress();levelToolsOpen=true;levelTestInput=(ActiveMainLevel+1).ToString();levelTestError="";testNotificationStatus="";}
                return;
            }
            DrawOverlayShade(new Rect(0,0,Width,Height),.65f);
            Ink.Card(new Rect(80,550,920,930),CircuitStyle.Background,28);
            Ink.TextAt(new Rect(130,590,820,70),"Test level chính",48,FG,TextAnchor.MiddleCenter,true);
            Ink.TextAt(new Rect(140,690,800,55),"Level (1 – "+ActiveMainLevelCount+")",32,FG);
            if(levelTestInputStyle==null)levelTestInputStyle=new GUIStyle(GUI.skin.textField){fontSize=42,alignment=TextAnchor.MiddleLeft};
            levelTestInput=GUI.TextField(new Rect(140,755,510,90),levelTestInput,9,levelTestInputStyle);
            if(Ink.Button(new Rect(680,755,260,90),"Play",CircuitStyle.Accent,Color.white,38))TryJumpToMainLevel(levelTestInput);
            if(!string.IsNullOrEmpty(levelTestError))Ink.TextAt(new Rect(140,855,800,70),levelTestError,28,Ink.Red);
            if(Ink.Button(new Rect(140,955,800,90),"Xóa tiến trình level chính",Ink.Hex("A84E39"),Color.white,34))ResetMainLevelProgress();
            Ink.TextAt(new Rect(140,1065,800,75),"Xóa tiến trình sẽ đưa về level 1. Giữ coin, âm thanh, rung và các chế độ khác.",28,FG,TextAnchor.MiddleCenter);
            if (Ink.Button(new Rect(140, 1170, 800, 80), "Test Noti", CircuitStyle.SoftControl, CircuitStyle.ControlInk, 34))
                TestNotification();
            Ink.TextAt(new Rect(140, 1260, 800, 65), testNotificationStatus, 28, FG, TextAnchor.MiddleCenter);
            if(Ink.Button(new Rect(340,1350,400,80),"Đóng",Ink.Hex("6F767A"),Color.white,34))CloseLevelTestTools();
#endif
        }

        void DrawAutoWinButton(Rect rect)
        {
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
            if (!LevelTestToolsSettings.Enabled || !CanInteract ||
                !Ink.Button(rect, "Auto Win", CircuitStyle.SoftControl, CircuitStyle.ControlInk, 27))
                return;

            CancelArrowPress();
            CompleteWin(isTestWin: true);
#endif
        }
#if UNITY_EDITOR || DEVELOPMENT_BUILD || ARROW_VIDEO_BUILD
        bool levelToolsOpen;
        string levelTestInput="1",levelTestError="";
        string testNotificationStatus = "";
        GUIStyle levelTestInputStyle;

        void TestNotification()
        {
#if !ARROW_VIDEO_BUILD && !UNITY_EDITOR && (UNITY_ANDROID || UNITY_IOS)
            var reminders = FindFirstObjectByType<ReminderNotifications>();
            testNotificationStatus = reminders == null ? "Thông báo chưa sẵn sàng." : reminders.ScheduleTest();
#else
            testNotificationStatus = "Dùng bản Development Build trên Android hoặc iOS.";
#endif
        }

        bool TryJumpToMainLevel(string input)
        {
            if(!LevelTestToolsSettings.Enabled)return false;
            int count=ActiveMainLevelCount;
            if(!int.TryParse(input,out int number)||number<1||number>count)
            {levelTestError="Nhập số level từ 1 đến "+count+".";return false;}
            Progress.SelectedClassicIndex=number-1;
            SaveStore.Save(Progress);
            CloseLevelTestTools();StartGame(GameMode.Classic,number-1);return true;
        }
        void ResetMainLevelProgress()
        {
            if(!LevelTestToolsSettings.Enabled)return;
            Progress.SelectedClassicIndex=0;
            Progress.mainLevelsCompleted=0;
            ReturnHome();
        }
#endif
    }
}
