using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DesertBloom;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class PreRecoveryNoteCheck
{
    static readonly BindingFlags Private=BindingFlags.Instance|BindingFlags.NonPublic;
    static readonly List<string> report=new List<string>();
    static IEnumerator routine;static BloomApp app;static double next;static string mode;static int failures,checks;
    static PreRecoveryNoteCheck(){EditorApplication.update+=Watch;}
    static void Check(bool value,string label){checks++;if(!value)failures++;report.Add((value?"PASS ":"FAIL ")+label);}
    static void Watch(){
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        const string request="Temp/PreRecoveryNote.request";
        if(File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode){SessionState.SetString("RecoveryNote.Mode",File.ReadAllText(request).Trim());File.Delete(request);SessionState.SetBool("RecoveryNote.Running",true);EditorApplication.isPlaying=true;routine=null;next=0;}
        if(!SessionState.GetBool("RecoveryNote.Running",false) || !EditorApplication.isPlaying)return;
        if(next==0){next=EditorApplication.timeSinceStartup+4;return;}
        if(EditorApplication.timeSinceStartup<next)return;
        try{if(routine==null){mode=SessionState.GetString("RecoveryNote.Mode","Baseline");report.Clear();checks=failures=0;routine=Run();}if(routine.MoveNext()){next=EditorApplication.timeSinceStartup+Convert.ToDouble(routine.Current);return;}}
        catch(Exception e){failures++;report.Add("FAIL "+e);}
        if(app!=null){app.CancelFocusPause();app.StopPlayback();app.Challenge.Cancel();app.Challenge.HideResults();app.RestoreFreeTakeAfterRun();}
        report.Add("Checks="+checks+" failures="+failures);Directory.CreateDirectory("Reports/RecoveryNote");File.WriteAllLines("Reports/RecoveryNote/"+mode+".txt",report);
        SessionState.SetBool("RecoveryNote.Running",false);routine=null;app=null;EditorApplication.isPlaying=false;
    }
    static void ResumeNow(){typeof(BloomApp).GetField("resumeAt",Private).SetValue(app,AudioSettings.dspTime-.001);typeof(BloomApp).GetMethod("UpdateFocusPause",Private).Invoke(app,null);}
    static void Setup(int song,float speed){app.CancelFocusPause();app.Challenge.Cancel();app.Challenge.HideResults();app.StopPlayback();app.UI.DismissMenus();app.UI.ReleaseTextFocus();app.SelectSong(song);app.SetInstrument(BloomInstrument.Piano);app.Challenge.SetSpeed(speed);app.Challenge.StartRun();}
    static IEnumerator Run(){
        app=UnityEngine.Object.FindObjectOfType<BloomApp>();typeof(BloomChallenge).GetField("saveProgress",Private).SetValue(app.Challenge,false);typeof(BloomChallenge).GetProperty("History").SetValue(app.Challenge,new BloomAttemptHistory(false));
        foreach(int song in new[]{0,1,2,3,4})foreach(float speed in BloomChallenge.Speeds)foreach(int step in new[]{0,3}){
            Setup(song,speed);var engine=app.Challenge.Engine;var chart=app.Challenge.Chart;
            for(int i=0;i<step;i++)engine.Submit(app.SelectedSong.Notes[i],engine.Origin+chart.Onsets[i]);
            engine.RebaseClock(AudioSettings.dspTime-engine.Due-(chart.GoodWindow-.02));
            engine.Tick(AudioSettings.dspTime);int expected=engine.Expected,hits=engine.Hits,misses=engine.Misses,score=engine.Score,voices=app.Audio.Played;
            app.HandleFocus(false);app.HandleFocus(true);
            app.TriggerNote(expected);Check(app.Audio.Played==voices && engine.Hits==hits,"Resume countdown stays silent: "+song+" @ "+speed+" #"+step);
            ResumeNow();
            string id=app.SelectedSong.Id+" @ "+speed+" #"+step;
            Check(!app.FocusPaused && engine.Score==score && engine.Misses==misses,"Resume preserves progress: "+id);
            Check(engine.Due-AudioSettings.dspTime>=chart.GoodWindow-.015,"Resume restores full target window: "+id);
            Check((bool)typeof(BloomApp).GetProperty("KeyboardInputReady",Private).GetValue(app),"Keyboard ready on visible resume frame: "+id);
            double reaction=Math.Min(.30,chart.GoodWindow*1.5);
            engine.RebaseClock(-reaction);app.TriggerNote(expected);yield return .08;
            Check(engine.Hits==hits+1 && engine.Misses==misses && app.Audio.Played==voices+1,"First post-resume gesture sounds and scores once: "+id);
        }
        Setup(0,1);var e=app.Challenge.Engine;e.RebaseClock(AudioSettings.dspTime-e.Due);
        int played=app.Audio.Played;app.TriggerNote(e.Expected);
        // Let the audio attack start before the next game Update retires its event.
        System.Threading.Thread.Sleep(35);app.HandleFocus(false);app.HandleFocus(true);ResumeNow();yield return .12;
        Check(app.Audio.Played==played+1,"Resume never repeats an attack that already started");
    }
}
