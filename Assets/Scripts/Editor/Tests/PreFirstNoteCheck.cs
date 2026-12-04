using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using DesertBloom;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class PreFirstNoteCheck
{
    static IEnumerator routine;
    static double next;
    static BloomApp app;
    static string mode;
    static readonly List<string> report=new List<string>();
    static PreFirstNoteCheck(){EditorApplication.update+=Watch;}
    static void Watch()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        const string request="Temp/PreFirstNote.request";
        if(File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode){
            SessionState.SetString("FirstNote.Mode",File.ReadAllText(request).Trim());File.Delete(request);
            SessionState.SetBool("FirstNote.Running",true);EditorApplication.isPlaying=true;routine=null;next=0;
        }
        if(!SessionState.GetBool("FirstNote.Running",false) || !EditorApplication.isPlaying)return;
        if(next==0){next=EditorApplication.timeSinceStartup+4;return;}
        if(EditorApplication.timeSinceStartup<next)return;
        try{
            if(routine==null){mode=SessionState.GetString("FirstNote.Mode","Baseline");report.Clear();routine=Run();}
            if(routine.MoveNext()){next=EditorApplication.timeSinceStartup+Convert.ToDouble(routine.Current);return;}
        }catch(Exception e){report.Add("FAIL "+e);}
        if(app!=null){app.StopPlayback();app.Challenge.Cancel();app.Challenge.HideResults();app.RestoreFreeTakeAfterRun();}
        Directory.CreateDirectory("Reports/FirstNote");File.WriteAllLines("Reports/FirstNote/"+mode+".txt",report);
        SessionState.SetBool("FirstNote.Running",false);routine=null;app=null;EditorApplication.isPlaying=false;
    }
    static IEnumerator Run()
    {
        app=UnityEngine.Object.FindObjectOfType<BloomApp>();
        typeof(BloomChallenge).GetField("saveProgress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app.Challenge,false);
        typeof(BloomChallenge).GetProperty("History").SetValue(app.Challenge,new BloomAttemptHistory(false));
        int silent=0,cases=0,expectedLate=0,failures=0;
        foreach(BloomInstrument instrument in Enum.GetValues(typeof(BloomInstrument)))
        foreach(float speed in mode=="Baseline"?new[]{1f}:BloomChallenge.Speeds)
        foreach(float delay in new[]{0f,.30f})
        foreach(int song in new[]{0,1,2,3,4})
        {
            app.Challenge.Cancel();app.Challenge.HideResults();app.StopPlayback();app.UI.DismissMenus();app.UI.ReleaseTextFocus();
            app.SelectSong(song);app.SetInstrument(instrument);app.Challenge.SetSpeed(speed);app.Challenge.StartRun();
            if(app.FocusPaused)app.CancelFocusPause();
            int key=app.SelectedSong.Notes[0],voices=app.Audio.Played,sounds=app.SoundedCount;
            // Reproduce a user's first response after Go without waiting three seconds per case.
            app.Challenge.Engine.RebaseClock(AudioSettings.dspTime-app.Challenge.Engine.Origin-delay);
            app.TriggerNote(key);yield return .08;
            bool played=app.Audio.Played==voices+1 && app.SoundedCount==sounds+1 && app.Challenge.Engine.Hits==1;
            bool withinWindow=delay<=app.Challenge.Chart.Onsets[0]+app.Challenge.Chart.GoodWindow;
            if(!withinWindow)expectedLate++;
            if(played!=withinWindow)failures++;
            cases++;if(!played)silent++;
            report.Add((played?"PLAYED ":"SILENT ")+instrument+" / "+app.SelectedSong.Id+" / speed="+speed+" / responseAfterGo="+delay+" / voices="+(app.Audio.Played-voices)+" / misses="+app.Challenge.Engine.Misses+" / hits="+app.Challenge.Engine.Hits);
        }
        report.Add("Cases="+cases+" silent="+silent+" expectedLate="+expectedLate+" failures="+failures);
        if(mode!="Baseline" && failures!=0)throw new Exception("In-window first input must play exactly once; expired input must remain rejected");
    }
}
