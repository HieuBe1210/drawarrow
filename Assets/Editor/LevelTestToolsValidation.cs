using System;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace DrawArrow.Editor
{
    public static class LevelTestToolsValidation
    {
        public static void Run()
        {
            int checks=0;
            void Check(bool value,string reason){if(!value)throw new Exception(reason);checks++;}
            var settings=Resources.Load<LevelTestToolsSettings>("LevelTestToolsSettings");
            Check(settings!=null,"Test tools settings asset exists");
            bool previousEnabled=settings.enableLevelTools;
            const string key="drawarrow.progress.v1";
            bool hadSave=PlayerPrefs.HasKey(key);string previous=PlayerPrefs.GetString(key);
            string[] keys={"arrow_tidy_rate_us_shown","arrow.hard_level_rate_seed","arrow.loading.last_shape","drawarrow.artTheme"};
            var previousInts=Array.ConvertAll(keys,k=>PlayerPrefs.HasKey(k)?(int?)PlayerPrefs.GetInt(k):null);
            var host=new GameObject("Level tools validation");
            host.SetActive(false);
            try
            {
                settings.enableLevelTools=true;Check(LevelTestToolsSettings.Enabled,"Enabled in Editor");
                var app=host.AddComponent<GameApp>();
                app.Progress=new ProgressData{coins=321,wins=17,sound=false,vibration=false};
                app.Progress.levels[(int)GameMode.ArrowClash]=7;
                var jump=typeof(GameApp).GetMethod("TryJumpToMainLevel",BindingFlags.NonPublic|BindingFlags.Instance);
                var reset=typeof(GameApp).GetMethod("ResetTestData",BindingFlags.NonPublic|BindingFlags.Instance);
                bool Jump(string value)=>(bool)jump.Invoke(app,new object[]{value});
                var gold=typeof(GameApp).GetField("cupArrowCount",BindingFlags.NonPublic|BindingFlags.Instance);
                app.Progress.mainLevelsCompleted=9;
                app.Progress.classicCupArrowCounts[9]=4;
                Check(Jump("10")&&(int)gold.GetValue(app)==0,"Locked Arrow Gold ignores counts in older saves");
                FeatureUnlocks.RecordMainWin(app.Progress,10);
                Check(Jump("11")&&(int)gold.GetValue(app) is >=2 and <=6,"Arrow Gold starts after winning level 10");
                Check(Jump("6")&&app.LevelIndex==5&&app.Level.id==CircuitLevels.Load(GameMode.Classic,5).id,"Level input uses the actual one-based main-level number");
                Check(SaveStore.Load().levels[0]==5,"Selected main level is saved for Home Play");
                int max=CircuitLevels.MainSetCount;
                foreach(string invalid in new[]{"0","-1","text","",(max+1).ToString(),"99999999999999999999"})
                    Check(!Jump(invalid)&&app.LevelIndex==5&&app.Progress.levels[0]==5,"Invalid input cannot change current progress");
                Check(Jump("3")&&app.Level.id==CircuitLevels.Load(GameMode.Classic,2).id,"Jump follows the active main level catalog");
                app.Progress.mainLevelsCompleted=15;
                app.Progress.dailyWin.streakDays=2;
                app.Progress.dailyWins.Add("2026-01-01");
                app.Progress.dailyRuns.Add(new DailyRunState{date="2026-01-02"});
                app.Progress.arrowRuns.Add(new ArrowRunState{levelIndex=5});
                app.Progress.starRaceWeeks.Add(new StarRaceWeek{monday="2026-01-05"});
                app.Progress.classicCupArrowCounts[5]=4;
                app.Progress.hintTutorialCompleted=true;
                app.Progress.freeHints=42;
                app.Progress.rankedLevels[0]=17;
                foreach(var k in keys)PlayerPrefs.SetInt(k,2);
                reset.Invoke(app,null);
                var saved=SaveStore.Load();
                Check(app.LevelIndex==0&&app.Level.id==CircuitLevels.Load(GameMode.Classic,0).id,"Reset starts Classic level one");
                Check((int)gold.GetValue(app)==0&&saved.classicCupArrowCounts[0]==0,"Fresh profile has no gold arrows");
                Check(Array.TrueForAll(saved.levels,n=>n==0)&&saved.mainLevelsCompleted==0,"All modes and milestones reset");
                Check(saved.coins==250&&saved.freeHints==3&&saved.wins==0&&saved.sound&&saved.vibration,"Economy and settings reset");
                Check(!saved.hintTutorialCompleted&&saved.dailyWin.streakDays==0&&!FeatureUnlocks.DailyWinUnlocked(saved)&&saved.dailyWins.Count==0,"Tutorials and Daily Win reset");
                Check(saved.dailyRuns.Count==0&&!saved.arrowRuns.Exists(run=>run.levelIndex!=0),"No old runs remain");
                Check(saved.starRaceWeeks.Count==0&&saved.classicCupArrowCounts[5]==0&&saved.rankedLevels[0]==0,"Cup and ranking reset");
                Check(PlayerPrefs.GetInt(keys[0])==0&&PlayerPrefs.GetInt(keys[3])==0,"Rating prompt and theme reset");
                settings.enableLevelTools=false;Check(!LevelTestToolsSettings.Enabled,"Disable switch hides tools");
                Check(!Jump("100")&&app.Progress.levels[0]==0,"Disabled tools cannot jump");
                app.Progress.levels[0]=9;reset.Invoke(app,null);
                Check(app.Progress.levels[0]==9,"Disabled tools cannot reset progress");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(host);settings.enableLevelTools=previousEnabled;
                if(hadSave)PlayerPrefs.SetString(key,previous);else PlayerPrefs.DeleteKey(key);
                for(int i=0;i<keys.Length;i++)
                    if(previousInts[i].HasValue)PlayerPrefs.SetInt(keys[i],previousInts[i].Value);else PlayerPrefs.DeleteKey(keys[i]);
                PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Verification");
            File.WriteAllText("Verification/level-test-tools.json","{\"passed\":true,\"checks\":"+checks+"}");
            Debug.Log("LEVEL_TEST_TOOLS_VALIDATION_PASSED checks="+checks);
        }
    }
}
