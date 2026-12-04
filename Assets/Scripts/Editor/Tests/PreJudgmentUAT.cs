using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DesertBloom;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[InitializeOnLoad]
public static class PreJudgmentUAT
{
    static readonly List<string> report=new List<string>(),errors=new List<string>();
    static BloomApp app;static IEnumerator routine;static double next;static int passed,failed;static string mode;
    static PreJudgmentUAT(){EditorApplication.update+=Watch;Application.logMessageReceived+=(m,s,t)=>{if(SessionState.GetBool("PreJudgment",false) && (t==LogType.Error || t==LogType.Exception))errors.Add(m);};}
    static void Check(bool value,string label){if(value){passed++;report.Add("PASS "+label);}else{failed++;report.Add("FAIL "+label);}}
    static void Watch(){
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(File.Exists("Temp/PreJudgment.request") && !EditorApplication.isPlayingOrWillChangePlaymode){
            SessionState.SetString("PreJudgment.Mode",File.ReadAllText("Temp/PreJudgment.request").Trim());File.Delete("Temp/PreJudgment.request");SessionState.SetBool("PreJudgment",true);
            EditorSceneManager.SaveOpenScenes();EditorSceneManager.OpenScene("Assets/Scenes/HandDrawnGarden.unity");EditorApplication.isPlaying=true;routine=null;next=0;
        }
        if(!SessionState.GetBool("PreJudgment",false) || !EditorApplication.isPlaying)return;
        if(next==0){next=EditorApplication.timeSinceStartup+4;return;}
        if(app!=null && app.FocusPaused){app.CancelFocusPause();app.Audio.ResumeListener();}
        if(EditorApplication.timeSinceStartup<next)return;
        try{
            if(routine==null){report.Clear();errors.Clear();passed=failed=0;mode=SessionState.GetString("PreJudgment.Mode","Final");routine=Run();}
            if(routine.MoveNext()){next=EditorApplication.timeSinceStartup+Convert.ToDouble(routine.Current);return;}
            Check(errors.Count==0,"No runtime exceptions");Finish();
        }catch(Exception e){failed++;report.Add("FAIL "+e);Finish();}
    }
    static void Finish(){
        if(app!=null){app.Challenge.Cancel();app.Challenge.HideResults();app.StopPlayback();app.RestoreFreeTakeAfterRun();app.NewTake();}
        report.Add("Passed "+passed+"; failed "+failed);Directory.CreateDirectory("Reports/Judgments");File.WriteAllLines("Reports/Judgments/"+mode+".txt",report);
        SessionState.SetBool("PreJudgment",false);routine=null;app=null;EditorApplication.isPlaying=false;
    }
    static void Setup(int song,float speed=1){
        app.Challenge.Cancel();app.Challenge.HideResults();app.StopPlayback();app.UI.DismissMenus();app.RestoreFreeTakeAfterRun();app.NewTake();
        app.SelectSong(song);app.UI.RestoreMode(true,true);app.SetGuide(false);app.Challenge.SetSpeed(speed);app.Challenge.StartRun();
    }
    static void FeedbackCases(){
        Setup(0,2);var chart=app.Challenge.Chart;var engine=app.Challenge.Engine;
        double judgedAt=engine.Origin+chart.Onsets[0]+chart.GoodWindow-.0001;
        double nextOpen=engine.Origin+chart.Onsets[1]-chart.GoodWindow;
        app.ReceiveJudgment(BloomJudgment.Good,engine.Expected,engine.Expected,judgedAt);
        Check(!app.Feedback.HoldsNextCue(nextOpen+.0001),"Late Good feedback never hides the next valid hit window");
        var feedback=new BloomFeedback();double missedAt=engine.Origin+chart.GoodWindow+.0001;int repeated=chart.Song.Notes[1];
        feedback.Apply(BloomJudgment.Miss,-1,repeated,missedAt,.22);
        Check(feedback.State(repeated,repeated,nextOpen+.0001)==BloomKeyState.Target,"Repeated-note Miss turns yellow when the next window opens");
        Check(feedback.State(repeated,-1,missedAt+.001)==BloomKeyState.Miss,"Miss is red before the next cue");
        feedback.Clear();feedback.Apply(BloomJudgment.Good,0,0,100,.1);feedback.LimitCueHoldUntil(100.03);
        Check(feedback.State(0,1,100.04)==BloomKeyState.Correct && feedback.State(1,1,100.04)==BloomKeyState.Target,"Green acknowledgement and the next distinct key stay readable");
        Check(feedback.State(0,0,100.04)==BloomKeyState.Target,"Repeated correct key becomes yellow at the next window");
        feedback.Apply(BloomJudgment.Wrong,2,0,100.04,.18);
        Check(feedback.State(0,0,100.05)==BloomKeyState.Target,"An intervening wrong key cannot restore stale green over a valid yellow cue");
        app.Challenge.Cancel();
    }
    static void Matrix(){
        var profile=new BloomAirProfile();
        foreach(var song in BloomSongs.All.Where(s=>s.Available))foreach(float speed in BloomChallenge.Speeds){
            var chart=new BloomChart(song,profile,speed);string id=song.Title+" @ "+speed;
            foreach(string pattern in new[]{"Perfect","GoodEarly","GoodLate","WrongCorrect","Alternating","AllMiss","LastMiss"}){
                var engine=new BloomChallengeEngine();engine.Start(chart,100);
                Check(engine.Submit(engine.Expected,engine.Origin-.0001)==BloomJudgment.None && engine.Hits==0,"Countdown: "+id+pattern);
                if(pattern=="AllMiss")engine.Tick(engine.Origin+chart.Duration+chart.GoodWindow+1);
                else for(int n=0;n<song.Notes.Length;n++){
                    double due=engine.Origin+chart.Onsets[n];
                    bool miss=(pattern=="Alternating" && n%3==2) || (pattern=="LastMiss" && n==song.Notes.Length-1);
                    if(miss){engine.Tick(due+chart.GoodWindow+.0001);continue;}
                    if(pattern=="WrongCorrect"){
                        int before=engine.Score,combo=engine.Combo,index=engine.Index;
                        for(int key=0;key<7;key++)if(key!=song.Notes[n])engine.Submit(key,due);
                        Check(engine.Score==before && engine.Combo==combo && engine.Index==index,"Six wrong keys have no score/combo/advance penalty: "+id+n);
                    }
                    double good=(chart.PerfectWindow+chart.GoodWindow)*.5;
                    double offset=pattern=="GoodEarly" && n>0?-good:pattern=="GoodLate" || pattern=="Alternating" && n%3==1?good:0;
                    engine.Submit(song.Notes[n],due+offset);
                    int hits=engine.Hits;engine.Submit(song.Notes[n],due+offset+.00001);
                    Check(engine.Hits==hits,"One hit per target: "+id+n);
                }
                Check(engine.State==BloomRunState.Complete && engine.Result!=null,"Finishes: "+id+pattern);
                int expected=(int)Math.Round(100d*(engine.Perfect+.6*engine.Good)/song.Notes.Length);
                Check(engine.Score==expected && engine.Hits+engine.Misses==song.Notes.Length,"Mixed score/count formula: "+id+pattern);
                Check(engine.MaxCombo<=engine.Hits && engine.Score>=0 && engine.Score<=100,"Result bounds: "+id+pattern);
            }
            foreach(double offset in new[]{-chart.GoodWindow,-chart.PerfectWindow,0,chart.PerfectWindow,chart.GoodWindow}){
                var e=new BloomChallengeEngine();e.Start(chart,100);e.Submit(e.Expected,e.Origin);
                int before=e.Hits;var verdict=e.Submit(e.Expected,e.Due+offset);
                Check(e.Hits==before+1 && verdict==(Math.Abs(offset)<=chart.PerfectWindow?BloomJudgment.Perfect:BloomJudgment.Good),"Inclusive timing boundary "+offset+": "+id);
            }
            var serial=new BloomChallengeEngine();serial.Start(chart,100);
            for(int n=0;n<song.Notes.Length;n++)serial.Submit(song.Notes[n],serial.Origin+chart.Onsets[n]+.25,.25);
            Check(serial.Score==100 && serial.Perfect==song.Notes.Length,"Arduino compensated perfect run: "+id);
        }
    }
    static IEnumerator Run(){
        app=UnityEngine.Object.FindObjectOfType<BloomApp>();typeof(BloomChallenge).GetField("saveProgress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app.Challenge,false);
        Directory.CreateDirectory("Reports/Judgments/Screenshots");
        typeof(BloomChallenge).GetProperty("History").SetValue(app.Challenge,new BloomAttemptHistory(false));
        FeedbackCases();if(mode=="Baseline")yield break;Matrix();ResultCases();ExhaustiveScoreCases();
        foreach(int song in Enumerable.Range(0,BloomSongs.All.Length)){
            foreach(string kind in new[]{"Perfect","GoodEarly","GoodLate","GoodLastEdge","EarlyOutside","LateMiss","WrongKeyboard","WrongArduino"}){
                Setup(song,kind=="GoodLastEdge"?2:1);var e=app.Challenge.Engine;var chart=app.Challenge.Chart;
                e.RebaseClock(AudioSettings.dspTime-e.Due);app.TriggerNote(e.Expected);yield return .03;
                double middle=(chart.PerfectWindow+chart.GoodWindow)*.5;
                double gap=chart.Onsets[2]-chart.Onsets[1]-2*chart.GoodWindow;
                double delta=kind=="WrongArduino"?app.Challenge.arduinoOffsetSeconds:kind=="GoodEarly"?-middle:kind=="GoodLate"?middle:kind=="GoodLastEdge"?chart.GoodWindow-.02:kind=="EarlyOutside"?-chart.GoodWindow-.1:kind=="LateMiss"?chart.GoodWindow+gap*.25:0;
                int expected=e.Expected,hit=e.Hits,miss=e.Misses,notes=app.TriggerCount;
                e.RebaseClock(AudioSettings.dspTime-delta-e.Due);
                bool wrong=kind.StartsWith("Wrong");int actual=wrong?(expected+1)%7:expected;
                app.TriggerNote(actual,kind=="WrongArduino",AudioSettings.dspTime);
                if(wrong){
                    Check(e.Hits==hit && e.Expected==expected && app.UI.KeyState(actual)==BloomKeyState.Wrong,"Wrong key remains red and target retained: "+kind+song);
                    Check(app.TriggerCount==notes+1,"Wrong note sounds once: "+kind+song);
                    if(song==0 && kind=="WrongKeyboard"){yield return .03;ScreenCapture.CaptureScreenshot("Reports/Judgments/Screenshots/Wrong.png");yield return .03;}
                    e.RebaseClock(AudioSettings.dspTime-e.Due);app.TriggerNote(expected);
                    Check(e.Hits==hit+1 && app.UI.KeyState(expected)==BloomKeyState.Correct,"Correction turns green and scores: "+kind+song);
                }else if(kind=="EarlyOutside"){
                    Check(e.Hits==hit && app.TriggerCount==notes,"Too early correct note is silent and unscored: "+song);
                    e.RebaseClock(AudioSettings.dspTime-e.Due);app.TriggerNote(expected);Check(e.Hits==hit+1,"Fresh on-time retry works: "+song);
                }else if(kind=="LateMiss")Check(e.Misses==miss+1 && e.Hits==hit && app.TriggerCount==notes,"Late note becomes Miss without sounding: "+song);
                else {
                    Check(e.Hits==hit+1 && app.TriggerCount==notes+1 && app.UI.KeyState(actual)==BloomKeyState.Correct,"Correct input sounds, scores and turns green: "+kind+song);
                    if(kind=="GoodLastEdge")Check(!app.Feedback.HoldsNextCue(e.Due-chart.GoodWindow+.0001),"Next yellow cue is on time after late Good: "+song);
                    if(song==0 && kind=="Perfect"){yield return .03;ScreenCapture.CaptureScreenshot("Reports/Judgments/Screenshots/Correct.png");yield return .03;}
                }
                yield return .02;
            }
        }
        Setup(0);var finished=app.Challenge.Engine;int savedBefore=app.Challenge.History.Attempts.Count;
        for(int i=0;i<app.SelectedSong.Notes.Length;i++){
            finished.RebaseClock(AudioSettings.dspTime-finished.Due);app.TriggerNote(finished.Expected);
        }
        yield return .45;
        Check(finished.Result!=null && finished.Result.Score==100 && app.UI.ResultPanelVisible,"Score result appears after a completed perfect run");
        var grade=app.UI.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t=>t.name=="Grade and score");
        var stats=app.UI.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t=>t.name=="Accuracy and combo");
        Check(grade.text.Contains("100 / 100") && stats.text.Contains("Accuracy 100%"),"Result UI displays engine score and accuracy");
        var attempt=app.Challenge.History.Attempts.Last();
        Check(attempt.Score==finished.Result.Score && attempt.Perfect==finished.Result.Perfect && attempt.Completed,"History stores the same completed result");
        app.Challenge.Advance(AudioSettings.dspTime);
        Check(app.Challenge.History.Attempts.Count==savedBefore+1,"Repeated result handling does not duplicate history");
        app.UI.ResultCloseButton.onClick.Invoke();app.UI.ShowHistory();yield return .05;
        Check(app.UI.HistoryText.Contains("100 / 100"),"History UI displays the completed score");app.UI.DismissMenus();
        Setup(4);var interrupted=app.Challenge.Engine;int bestBefore=app.Challenge.BestScore(app.SelectedSong);
        for(int i=0;i<app.SelectedSong.Notes.Length-1;i++){interrupted.RebaseClock(AudioSettings.dspTime-interrupted.Due);app.TriggerNote(interrupted.Expected);}
        app.Challenge.EndRun();yield return .05;
        var partial=interrupted.Result;var earlyAttempt=app.Challenge.History.Attempts.Last();
        Check(partial!=null && !partial.Completed && partial.Stars==0 && partial.Misses==1,"Near-complete early end has no completion stars");
        Check(!app.Challenge.NewBest && app.Challenge.BestScore(app.SelectedSong)==bestBefore,"Early end cannot replace personal best");
        Check(!earlyAttempt.Completed && earlyAttempt.Score==partial.Score && earlyAttempt.Stars==0,"History matches the interrupted result");
        var earlyGrade=app.UI.GetComponentsInChildren<TMPro.TMP_Text>(true).First(t=>t.name=="Grade and score");
        Check(earlyGrade.text.Contains("Run ended") && partial.Advice.Contains("Finish") && !partial.Advice.Contains("mastered"),"Early-end UI and advice explain incomplete run");
    }
    static void ExhaustiveScoreCases(){
        foreach(var song in BloomSongs.All){
            var chart=new BloomChart(song,new BloomAirProfile(),1);int total=song.Notes.Length;
            for(int perfect=0;perfect<=total;perfect++)for(int good=0;good<=total-perfect;good++){
                var engine=new BloomChallengeEngine();engine.Start(chart,100);
                for(int i=0;i<total;i++){
                    double due=engine.Due;
                    if(i<perfect)engine.Submit(engine.Expected,due);
                    else if(i<perfect+good)engine.Submit(engine.Expected,due+(chart.PerfectWindow+chart.GoodWindow)*.5);
                    else engine.Tick(due+chart.GoodWindow+.001);
                }
                // Independent integer rounding, including ties-to-even, rather
                // than reading or reusing the production Score implementation.
                int weighted=100*perfect+60*good,whole=weighted/total,remainder=weighted%total;
                int expectedScore=whole+(remainder*2>total || remainder*2==total && whole%2!=0?1:0);
                double accuracy=100d*(perfect+good)/total;
                int stars=expectedScore>=95 && accuracy>=98?5:expectedScore>=85 && accuracy>=90?4:expectedScore>=70?3:expectedScore>=50?2:expectedScore>0?1:0;
                var result=engine.Result;string id=song.Id+" P="+perfect+" G="+good;
                Check(result!=null && result.Completed && result.Score==expectedScore && result.Stars==stars,"Exhaustive score/stars: "+id);
                Check(result.Hits==perfect+good && result.Perfect==perfect && result.Good==good && result.Misses==total-perfect-good,"Exhaustive note accounting: "+id);
                Check(Math.Abs(result.Accuracy-accuracy)<1e-8 && result.MaxCombo==perfect+good,"Exhaustive accuracy/combo: "+id);
            }
        }
        var fixture=new BloomSong(5,"Early-end rating fixture","",new int[100],Enumerable.Repeat(1d,100).ToArray(),1,.4,.15,id:"early-end-rating",pitches:new int[100]);
        var early=new BloomChallengeEngine();early.Start(new BloomChart(fixture,new BloomAirProfile(),1),100);
        for(int i=0;i<98;i++)early.Submit(early.Expected,early.Due);
        early.EndEarly();var ended=early.Result;
        Check(ended.Score==98 && ended.Stars==0 && !ended.Completed && ended.Grade=="Run ended","High-scoring early end still has no completion rating");
        Check(!ended.Advice.Contains("mastered") && !ended.Advice.Contains("Excellent") && ended.Advice.Contains("Finish"),"Early end never claims the challenge was mastered");
    }
    static void ResultCases(){
        var song=new BloomSong(1,"Isolated scoring fixture","",new int[100],Enumerable.Repeat(1d,100).ToArray(),1,.4,.15,id:"isolated-score-fixture",pitches:new int[100]);
        var chart=new BloomChart(song,new BloomAirProfile(),1);
        foreach(var scenario in new[]{new[]{100,0,0,100,5},new[]{0,100,0,60,2},new[]{50,25,25,65,2},new[]{0,0,100,0,0},new[]{95,0,5,95,4},new[]{98,0,2,98,5},new[]{70,0,30,70,3}}){
            var engine=new BloomChallengeEngine();engine.Start(chart,100);
            for(int i=0;i<100;i++){
                double due=engine.Due;
                if(i<scenario[0])engine.Submit(0,due);
                else if(i<scenario[0]+scenario[1])engine.Submit(0,due+(chart.PerfectWindow+chart.GoodWindow)*.5);
                else engine.Tick(due+chart.GoodWindow+.001);
            }
            var result=engine.Result;
            Check(result!=null && result.Score==scenario[3] && result.Stars==scenario[4],"Independent score/star fixture P="+scenario[0]+" G="+scenario[1]+" M="+scenario[2]);
            Check(result.Perfect==scenario[0] && result.Good==scenario[1] && result.Misses==scenario[2] && result.Hits==scenario[0]+scenario[1],"Result note breakdown matches fixture");
            double accuracy=scenario[0]+scenario[1];double timing=accuracy==0?0:100d*(scenario[0]+.6*scenario[1])/accuracy;
            Check(Math.Abs(result.Accuracy-accuracy)<1e-8 && Math.Abs(result.Timing-timing)<1e-8,"Accuracy and timing represent different metrics");
            int score=engine.Score;engine.Submit(0,engine.Origin+chart.Duration+10);engine.Tick(engine.Origin+chart.Duration+10);
            Check(engine.Score==score && ReferenceEquals(result,engine.Result),"Completed score is immutable under extra input");
        }
        var early=new BloomChallengeEngine();early.Start(chart,100);
        for(int i=0;i<10;i++)early.Submit(0,early.Due);
        early.EndEarly();var ended=early.Result;early.EndEarly();
        Check(ended.Score==10 && !ended.Completed && ended.Stars==0 && ended.Hits==10 && ended.Misses==90 && ReferenceEquals(ended,early.Result),"Early end scores against full song and awards no stars");
        var combo=new BloomChallengeEngine();combo.Start(chart,100);combo.Submit(0,combo.Due);
        combo.Submit(1,combo.Due);Check(combo.Combo==1 && combo.Score==1 && combo.Index==1,"Wrong key preserves score combo and target");
        combo.Tick(combo.Due+chart.GoodWindow+.001);Check(combo.Combo==0 && combo.MaxCombo==1 && combo.Misses==1,"Miss resets current combo but preserves best combo");
        combo.Cancel();Check(combo.Score==0 && combo.Result==null && combo.Hits==0 && combo.Misses==0,"Cancel clears previous scoring state");
    }
}
