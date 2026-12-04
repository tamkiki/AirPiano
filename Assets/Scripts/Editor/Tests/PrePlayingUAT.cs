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
public static class PrePlayingUAT
{
    static readonly List<string> report=new List<string>(),errors=new List<string>();
    static BloomApp app;static IEnumerator routine;static double next;static int passed,failed;static string mode;static bool exerciseFocus;
    static PrePlayingUAT(){EditorApplication.update+=Watch;Application.logMessageReceived+=(m,s,t)=>{if(SessionState.GetBool("PrePlaying",false) && (t==LogType.Error || t==LogType.Exception))errors.Add(m);};}
    static void Check(bool value,string label){if(value){passed++;report.Add("PASS "+label);}else{failed++;report.Add("FAIL "+label);}}
    static void Watch(){
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(File.Exists("Temp/PrePlaying.request") && !EditorApplication.isPlayingOrWillChangePlaymode){
            SessionState.SetString("PrePlaying.Mode",File.ReadAllText("Temp/PrePlaying.request").Trim());File.Delete("Temp/PrePlaying.request");SessionState.SetBool("PrePlaying",true);
            EditorSceneManager.SaveOpenScenes();EditorSceneManager.OpenScene("Assets/Scenes/HandDrawnGarden.unity");EditorApplication.isPlaying=true;routine=null;next=0;
        }
        if(!SessionState.GetBool("PrePlaying",false) || !EditorApplication.isPlaying)return;
        if(next==0){next=EditorApplication.timeSinceStartup+4;return;}
        if(app!=null && app.FocusPaused && !exerciseFocus){app.CancelFocusPause();app.Audio.ResumeListener();}
        if(EditorApplication.timeSinceStartup<next)return;
        try{
            if(routine==null){report.Clear();errors.Clear();passed=failed=0;mode=SessionState.GetString("PrePlaying.Mode","Final");routine=Run();}
            if(routine.MoveNext()){next=EditorApplication.timeSinceStartup+Convert.ToDouble(routine.Current);return;}
            Check(errors.Count==0,"No runtime exceptions");Finish();
        }catch(Exception e){failed++;report.Add("FAIL "+e);Finish();}
    }
    static void Finish(){
        if(app!=null){app.Challenge.Cancel();app.Challenge.HideResults();app.StopPlayback();app.NewTake();}
        report.Add("Passed "+passed+"; failed "+failed);Directory.CreateDirectory("Reports/Playing");
        File.WriteAllLines("Reports/Playing/"+mode+".txt",report);SessionState.SetBool("PrePlaying",false);routine=null;app=null;EditorApplication.isPlaying=false;
    }
    static void Free(){app.Challenge.Cancel();app.Challenge.HideResults();app.StopPlayback();app.UI.DismissMenus();app.UI.RestoreMode(false,false);app.SetGuide(false);app.RestoreFreeTakeAfterRun();app.NewTake();}
    static void Setup(int song=0){Free();app.SelectSong(song);app.UI.RestoreMode(true,true);app.SetGuide(false);app.UI.DismissMenus();}
    static IEnumerator Run(){
        app=UnityEngine.Object.FindObjectOfType<BloomApp>();
        // Keep automation scores out of the user's saved progress.
        typeof(BloomChallenge).GetField("saveProgress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app.Challenge,false);
        typeof(BloomChallenge).GetProperty("History").SetValue(app.Challenge,new BloomAttemptHistory(false));
        Free();
        app.UI.SettingsButton.onClick.Invoke();
        Check(app.UI.SettingsVisible && app.UI.KeyboardCaptured,"Settings opens and captures piano input");
        app.UI.InstrumentButton.onClick.Invoke();
        Check(app.UI.SoundMenuVisible,"Sound button opens instrument settings");
        foreach(BloomInstrument instrument in new[]{BloomInstrument.Piano,BloomInstrument.Guitar,BloomInstrument.Kantele}){
            app.UI.InstrumentOptions[(int)instrument].onClick.Invoke();
            Check(app.Instrument==instrument && !app.Mixed,"Instrument button selects dry solo: "+instrument);
        }
        app.UI.MixSoundButton.onClick.Invoke();Check(app.Mixed,"Mix button enables mixing");
        for(int i=0;i<3;i++){
            app.UI.MixSliders[i].value=.37f;
            Check(Math.Abs(app.MixLevels[i]-.37f)<.001f,"Mix slider changes channel "+i);
            app.UI.MixMuteButtons[i].onClick.Invoke();
            Check(app.MixLevels[i]==0,"Mix channel button mutes channel "+i);
            app.UI.MixMuteButtons[i].onClick.Invoke();
            Check(app.MixLevels[i]>0,"Mix channel button restores channel "+i);
        }
        app.UI.OriginalSoundButton.onClick.Invoke();
        Check(!app.Mixed && !app.Harmony && app.Reverb<.001f,"Original sound removes layers and effects");
        int previewSounds=app.Audio.Played;app.UI.AuditionButton.onClick.Invoke();yield return .7;
        Check(app.Audio.Played>previewSounds,"Sound preview schedules audible voices");
        app.UI.SoundCloseButton.onClick.Invoke();Check(!app.UI.SoundMenuVisible,"Sound Done closes the overlay");
        app.UI.DismissMenus();app.UI.ReleaseTextFocus();yield return .04;
        foreach(int song in Enumerable.Range(0,BloomSongs.All.Length)){
            app.UI.OpenFreeSongSelection();app.UI.LevelButtons[song].onClick.Invoke();
            Check(app.SelectedSongIndex==song && !app.UI.GameModeSelected && !app.UI.LibraryVisible,"Free song button selects and closes: "+song);
        }
        Setup();float originalSpeed=app.Challenge.Speed;
        for(int i=0;i<BloomChallenge.Speeds.Length;i++){
            float previous=app.Challenge.Speed;app.UI.SpeedButton.onClick.Invoke();
            Check(app.Challenge.Speed!=previous && app.Challenge.Chart!=null,"Speed button rebuilds chart: "+i);
        }
        Check(app.Challenge.Speed==originalSpeed,"Speed cycle returns to original selection");
        exerciseFocus=true;app.Challenge.StartRun();app.HandleFocus(false);double pausedOrigin=app.Challenge.Engine.Origin;
        yield return .12;app.HandleFocus(true);yield return 2.2;
        Check(!app.FocusPaused && app.Challenge.Engine.Origin>pausedOrigin+2,"Focus return rebases countdown after resume delay");
        Check(!AudioListener.pause,"Focus return restores audio listener");
        exerciseFocus=false;
        Setup();app.Challenge.StartRun();double origin=app.Challenge.Engine.Origin;app.Challenge.StartRun();
        Check(app.Challenge.Active && app.Challenge.Engine.Origin==origin,"Repeated StartRun preserves the original countdown");
        Setup();app.UI.StartRunButton.onClick.Invoke();app.UI.StartRunButton.onClick.Invoke();
        Check(app.Challenge.Active,"Double-click Start playing does not cancel the run");
        Setup();app.Challenge.StartRun();int selected=app.SelectedSongIndex;app.SelectSong((selected+1)%BloomSongs.All.Length);
        Check(app.Challenge.Active && app.SelectedSongIndex==selected,"Stale song selection cannot interrupt a run");
        if(mode=="Baseline")yield break;
        Setup();app.Challenge.StartRun();app.Challenge.Engine.RebaseClock(AudioSettings.dspTime-app.Challenge.Engine.Origin);
        app.TriggerNote(app.Challenge.Engine.Expected);int existingIndex=app.Challenge.Engine.Index;app.Challenge.StartRun();
        Check(existingIndex==1 && app.Challenge.Engine.Index==1,"Repeated StartRun cannot reset an already scored run");
        Setup();app.Challenge.StartRun();var pointerKey=app.UI.PianoKeys[app.Challenge.Engine.Expected].GetComponent<BloomPianoKeyInput>();
        var pointer=new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current){button=UnityEngine.EventSystems.PointerEventData.InputButton.Left};
        int gestureCount=app.TriggerCount;pointerKey.OnPointerDown(pointer);
        app.Challenge.Engine.RebaseClock(AudioSettings.dspTime-app.Challenge.Engine.Origin);yield return .03;
        pointerKey.OnPointerUp(pointer);pointerKey.ClickFallback();
        Check(app.TriggerCount==gestureCount,"Holding a countdown gesture through Go never queues a note");
        pointerKey.OnPointerDown(pointer);pointerKey.OnPointerUp(pointer);pointerKey.ClickFallback();
        Check(app.TriggerCount==gestureCount+1,"A fresh pointer gesture at Go plays exactly once");
        app.HandleFocus(false);int pausedCount=app.TriggerCount;app.TriggerNote(app.Challenge.Engine.Expected);
        Check(app.FocusPaused && app.TriggerCount==pausedCount,"Paused Game Mode rejects notes");app.CancelFocusPause();app.Audio.ResumeListener();
        Free();
        foreach(BloomInstrument instrument in new[]{BloomInstrument.Piano,BloomInstrument.Guitar,BloomInstrument.Kantele}){
            app.SetInstrument(instrument);app.NewTake();int count=app.Audio.Played;
            var livePitches=new List<int>();var replayPitches=new List<int>();var replayTimes=new List<double>();bool captureReplay=false;
            Action<int,bool,double,float,float,bool> listen=(p,t,at,g,d,a)=>{if(captureReplay){replayPitches.Add(p);replayTimes.Add(at);}else livePitches.Add(p);};
            app.Audio.VoiceScheduled+=listen;
            foreach(int note in new[]{0,1,2,3,4,5,6,6,6}){app.TriggerNote(note);yield return .12;}
            Check(app.RecordedCount==9 && app.Audio.Played==count+9,"Free seven keys and repeated note: "+instrument);
            Check(app.Audio.LastInstrument==instrument,"Solo instrument preserved: "+instrument);
            var recording=app.RecordedNotes.ToArray();captureReplay=true;app.StartReplay();
            int before=app.TriggerCount;app.TriggerNote(0);Check(app.TriggerCount==before,"Live notes blocked during replay: "+instrument);
            double deadline=EditorApplication.timeSinceStartup+5;
            while(app.TakeReplay && EditorApplication.timeSinceStartup<deadline)yield return .03;
            app.Audio.VoiceScheduled-=listen;
            Check(!app.TakeReplay && livePitches.SequenceEqual(replayPitches),"Replay matches played pitches/count: "+instrument);
            double deviation=0;for(int n=0;n<Math.Min(recording.Length,replayTimes.Count);n++)deviation=Math.Max(deviation,Math.Abs((replayTimes[n]-replayTimes[0])-(recording[n].Offset-recording[0].Offset)));
            Check(deviation<.025,"Replay preserves rhythm: "+instrument);report.Add("REPLAY "+instrument+" scheduleDeviationMs="+(deviation*1000).ToString("F3"));
            app.NewTake();Check(app.RecordedCount==0 && !app.Replay,"New take clears recording: "+instrument);
        }
        app.SetInstrument(BloomInstrument.Piano);app.TriggerNote(2);yield return .1;var freeTake=app.RecordedNotes.ToArray();
        app.UI.GameModeButton.onClick.Invoke();app.UI.DismissMenus();app.TriggerNote(4);
        Check(app.RecordedCount==freeTake.Length,"Game warmup does not overwrite Free recording");
        app.UI.FreeModeButton.onClick.Invoke();app.UI.DismissMenus();
        Check(app.RecordedNotes.Select(n=>n.Note).SequenceEqual(freeTake.Select(n=>n.Note)),"Returning to Free restores the original take");
        foreach(int song in Enumerable.Range(0,BloomSongs.All.Length)){
            Setup(song);app.Challenge.StartRun();var engine=app.Challenge.Engine;int count=app.TriggerCount;
            app.TriggerNote(engine.Expected);Check(app.TriggerCount==count && app.RecordedCount==0,"Countdown is silent: "+app.SelectedSong.Title);
            // Exercise every real TriggerNote/audio/result path, moving the game clock
            // to each beat to avoid a long manual wait. Song 1 is also played in real time below.
            for(int step=0;step<app.SelectedSong.Notes.Length;step++){
                engine.RebaseClock(AudioSettings.dspTime-engine.Due);
                int expected=engine.Expected;int score=engine.Score;int index=engine.Index;
                if(step==0){app.TriggerNote((expected+1)%7);Check(engine.Score==score && engine.Index==index,"Wrong key does not consume target: "+app.SelectedSong.Title);}
                // Place controlled inputs exactly on the beat after any cold render
                // or editor scheduling delay. The separate real-time case never rebases.
                engine.RebaseClock(AudioSettings.dspTime-engine.Due);
                int played=app.TriggerCount;app.TriggerNote(expected);
                Check(engine.Index==step+1 && app.TriggerCount==played+1,"Scored note schedules sound: song "+song+" note "+step);
                yield return .07;
            }
            Check(app.Challenge.ResultsVisible && engine.Result.Score==100 && engine.Result.Perfect==app.SelectedSong.Notes.Length,"Whole-song actual flow scores 100: "+app.SelectedSong.Title+" score="+engine.Result.Score+" perfect="+engine.Result.Perfect+" good="+engine.Result.Good);
            Check(app.LastSoundedKey==app.SelectedSong.Notes.Last(),"Last note sounds before results: "+app.SelectedSong.Title);
            Check(!app.UI.ResultPanelVisible,"Result popup waits for last-note attack: "+app.SelectedSong.Title);
            app.UI.ResultCloseButton.onClick.Invoke();Check(!app.Challenge.ResultsVisible && !app.Challenge.Active,"Result close returns to idle");
        }
        Setup();app.Challenge.StartRun();var clock=app.Challenge.Engine;double end=EditorApplication.timeSinceStartup+app.Challenge.Chart.Duration+8;
        report.Add("REALTIME song="+app.SelectedSong.Title+" speed="+app.Challenge.Speed+" duration="+app.Challenge.Chart.Duration.ToString("F2"));
        while(app.Challenge.Active && EditorApplication.timeSinceStartup<end){
            if(AudioSettings.dspTime>=clock.Due && clock.Expected>=0)app.TriggerNote(clock.Expected);
            yield return .005;
        }
        Check(app.Challenge.ResultsVisible && clock.Result.Score==100,"Real-time song follows the beat and scores 100");
        Check(clock.Result.Misses==0,"Real-time song does not skip unplayed notes");
        Setup();app.Challenge.StartRun();var missed=app.Challenge.Engine;
        missed.RebaseClock(AudioSettings.dspTime-missed.Origin-app.Challenge.Chart.Duration-app.Challenge.Chart.GoodWindow-1);
        app.Challenge.Advance(AudioSettings.dspTime);
        Check(app.Challenge.ResultsVisible && missed.Result.Misses==app.SelectedSong.Notes.Length && missed.Result.Score==0,"No-input run ends with Misses without waiting for a final key");
    }
}
