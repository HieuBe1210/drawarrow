using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class FeatureUnlockValidation
    {
        public static void Run()
        {
            int checks=0;
            void Check(bool value,string reason){if(!value)throw new Exception(reason);checks++;}
            var progress=new ProgressData();
            Check(!FeatureUnlocks.StarRaceUnlocked(progress)&&!FeatureUnlocks.DailyUnlocked(progress)&&!FeatureUnlocks.MoreGamesUnlocked(progress),"Fresh save locks all features");
            FeatureUnlocks.RecordMainWin(progress,5);
            Check(!FeatureUnlocks.DailyUnlocked(progress)&&FeatureUnlocks.NewlyUnlockedLevel(progress,20)==21,"Daily unlocks after winning level 20");
            FeatureUnlocks.RecordMainWin(progress,6);
            Check(FeatureUnlocks.DailyUnlocked(progress)&&!FeatureUnlocks.StarRaceUnlocked(progress),"Winning level 6 opens Daily only");
            FeatureUnlocks.RecordMainWin(progress,9);
            Check(!FeatureUnlocks.StarRaceUnlocked(progress)&&FeatureUnlocks.NewlyUnlockedLevel(progress,10)==11,"Star Race unlocks after winning level 10");
            FeatureUnlocks.RecordMainWin(progress,10);
            Check(FeatureUnlocks.StarRaceUnlocked(progress)&&!FeatureUnlocks.MoreGamesUnlocked(progress),"Winning level 10 opens Star Race");
            FeatureUnlocks.RecordMainWin(progress,14);
            Check(!FeatureUnlocks.MoreGamesUnlocked(progress)&&FeatureUnlocks.NewlyUnlockedLevel(progress,15)==FeatureUnlocks.DailyWinFeatureLevel,"Daily Win popup unlocks after winning level 15");
            FeatureUnlocks.RecordMainWin(progress,15);
            FeatureUnlocks.RecordMainWin(progress,1);
            Check(progress.mainLevelsCompleted==15,"Replaying an early level retains unlocks");
            const string key="drawarrow.progress.v1";
            bool hadSave=PlayerPrefs.HasKey(key);string previous=PlayerPrefs.GetString(key);
            var host=new GameObject("Feature unlock validation");
            try
            {
                SaveStore.Save(progress);
                var legacy=new ProgressData();legacy.levels[0]=20;
                string oldJson=JsonUtility.ToJson(legacy).Replace(",\"mainLevelsCompleted\":0","");
                Check(!oldJson.Contains("\"mainLevelsCompleted\""),"Migration fixture is an older save");
                PlayerPrefs.SetString(key,oldJson);
                Check(FeatureUnlocks.DailyUnlocked(SaveStore.Load()),"Existing level-21 save keeps its earned unlock");
                var app=host.AddComponent<GameApp>();app.Progress=new ProgressData{sound=false};
                var win=typeof(GameApp).GetMethod("Win",BindingFlags.Instance|BindingFlags.NonPublic);
                app.StartGame(GameMode.Classic,5);
                Check(!FeatureUnlocks.DailyUnlocked(app.Progress)&&app.Progress.mainLevelsCompleted==0,"Selecting level 6 does not grant a win");
                app.StartGame(GameMode.Daily);
                Check(app.Mode==GameMode.Classic&&app.LevelIndex==5,"Daily entry is blocked before the milestone");
                win.Invoke(app,null);
                Check(app.Progress.mainLevelsCompleted==6&&FeatureUnlocks.DailyUnlocked(SaveStore.Load()),"Actual Classic win records the Daily unlock immediately");
                app.StartGame(GameMode.Daily);
                Check(app.Mode==GameMode.Daily&&app.Level!=null,"Daily entry works after winning level 6");
                app.StartGame(GameMode.Classic,13);win.Invoke(app,null);
                app.StartGame(GameMode.Arrows3D,0);
                Check(app.Mode==GameMode.Classic&&app.LevelIndex==13,"Retired modes cannot replace the current board");
                Check(!FeatureUnlocks.MoreGamesUnlocked(app.Progress),"Winning level 14 keeps More Games locked");
                app.StartGame(GameMode.Classic,14);
                app.StartGame(GameMode.ArrowSwitch,0);
                Check(app.Mode==GameMode.Classic&&app.LevelIndex==14,"Selecting level 15 does not unlock More Games");
                win.Invoke(app,null);
                Check(FeatureUnlocks.MoreGamesUnlocked(SaveStore.Load()),"Winning level 15 persists More Games unlock");
                app.StartGame(GameMode.ArrowSwitch,0);
                Check(app.Mode==GameMode.ArrowSwitch&&app.LevelIndex==0,"Arrow Switch starts after beating level 15");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);
                if(hadSave)PlayerPrefs.SetString(key,previous);else PlayerPrefs.DeleteKey(key);
                PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/feature-unlocks.json","{\"passed\":true,\"checks\":"+checks+
                ",\"starRaceUnlockLevel\":"+FeatureUnlocks.StarRaceLevel+",\"dailyUnlockLevel\":"+FeatureUnlocks.DailyLevel+
                ",\"moreGamesUnlockLevel\":"+FeatureUnlocks.MoreGamesLevel+"}");
            Debug.Log("FEATURE_UNLOCK_VALIDATION_PASSED checks="+checks);
        }
    }
}
