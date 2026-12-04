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
public static class PreAudioUXCheck
{
    static readonly List<string> report=new List<string>();
    static IEnumerator routine;static double next;static BloomApp app;static int failures,checks;
    static PreAudioUXCheck(){EditorApplication.update+=Watch;}
    static void Check(bool value,string label){checks++;if(!value)failures++;report.Add((value?"PASS ":"FAIL ")+label);}
    static void Watch(){
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        const string request="Temp/PreAudioUX.request";
        if(File.Exists(request) && !EditorApplication.isPlayingOrWillChangePlaymode){
            File.Delete(request);SessionState.SetBool("PreAudioUX",true);
            EditorSceneManager.SaveOpenScenes();EditorSceneManager.OpenScene("Assets/Scenes/HandDrawnGarden.unity");
            EditorApplication.isPlaying=true;routine=null;next=EditorApplication.timeSinceStartup+4;
        }
        if(!SessionState.GetBool("PreAudioUX",false) || !EditorApplication.isPlaying || EditorApplication.timeSinceStartup<next)return;
        try{
            if(routine==null){report.Clear();checks=failures=0;routine=Run();}
            if(routine.MoveNext()){next=EditorApplication.timeSinceStartup+Convert.ToDouble(routine.Current);return;}
        }catch(Exception e){failures++;report.Add("FAIL "+e);}
        if(app!=null){app.StopPlayback();app.Challenge.Cancel();app.Challenge.HideResults();app.NewTake();}
        report.Add("Checks="+checks+" failures="+failures);
        report.Add("Scheduling measurements exclude OS/device/speaker latency. Listening quality requires human acceptance.");
        Directory.CreateDirectory("Reports/AudioUX");File.WriteAllLines("Reports/AudioUX/Results.txt",report);
        SessionState.SetBool("PreAudioUX",false);routine=null;app=null;EditorApplication.isPlaying=false;
    }
    static IEnumerator Run(){
        app=UnityEngine.Object.FindObjectOfType<BloomApp>();
        typeof(BloomChallenge).GetField("saveProgress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app.Challenge,false);
        typeof(BloomChallenge).GetProperty("History").SetValue(app.Challenge,new BloomAttemptHistory(false));
        app.UI.RestoreMode(false,false);app.UI.DismissMenus();app.UI.ReleaseTextFocus();app.SetGuide(false);app.UseOriginalSound();
        // A device/configuration change after the attack must not replay a live note
        // still waiting for the main thread to retire its visual event.
        app.NewTake();int recoveryVoices=app.Audio.Played;
        app.TriggerNote(0);System.Threading.Thread.Sleep(35);app.RequestAudioRecovery();yield return .1;
        Check(app.Audio.Played==recoveryVoices+1 && app.RecordedCount==1,"Audio recovery never reschedules an expired live attack");
        app.NewTake();yield return .1;
        int guidanceSounds=app.SoundedCount;app.StartDemo();app.RequestAudioRecovery();yield return .35;
        Check(app.Demo && app.SoundedCount==guidanceSounds+1,"Audio recovery preserves the next future Guidance note");
        app.StopPlayback();app.SetGuide(false);app.NewTake();yield return .1;
        AudioSettings.GetDSPBufferSize(out int frames,out int buffers);
        report.Add("OUTPUT rate="+AudioSettings.outputSampleRate+" bufferFrames="+frames+" buffers="+buffers+" nominalBufferedMs="+(1000d*frames*buffers/AudioSettings.outputSampleRate).ToString("F2"));
        int[] pitches={0,2,4,5,7,9,11};
        foreach(BloomInstrument instrument in Enum.GetValues(typeof(BloomInstrument))){
            app.SetInstrument(instrument);app.NewTake();
            foreach(int pitch in pitches){
                var timer=System.Diagnostics.Stopwatch.StartNew();var clip=app.Audio.PrepareTone(pitch,false,1.1f,instrument);timer.Stop();
                var samples=new float[clip.samples];Check(clip.GetData(samples,0),"Readable rendered clip "+instrument+" "+pitch);
                float peak=samples.Max(v=>Mathf.Abs(v));int onset=Array.FindIndex(samples,v=>Mathf.Abs(v)>=peak*.01f);
                double onsetMs=1000d*onset/clip.frequency;float jump=0;
                for(int i=1;i<samples.Length;i++)jump=Mathf.Max(jump,Mathf.Abs(samples[i]-samples[i-1]));
                report.Add("CLIP "+instrument+" pitch="+pitch+" peak="+peak.ToString("F4")+" onsetMs="+onsetMs.ToString("F2")+" maxSampleJump="+jump.ToString("F4")+" prepareMs="+timer.Elapsed.TotalMilliseconds.ToString("F2"));
                Check(samples.All(v=>!float.IsNaN(v)&&!float.IsInfinity(v)) && peak>.01f && peak<.99f,"Finite audible unclipped clip "+instrument+" "+pitch);
                Check(onset>=0 && onsetMs<60,"Sample attack within 60 ms "+instrument+" "+pitch);
                Check(Math.Abs(samples[0])<.001f && Math.Abs(samples[samples.Length-1])<.001f,"Clip starts/ends near zero "+instrument+" "+pitch);
            }
            var latencies=new List<double>();double pressed=0;
            Action<int,bool,double,float,float,bool> listen=(p,t,at,g,d,a)=>latencies.Add((at-pressed)*1000);
            app.Audio.VoiceScheduled+=listen;int before=app.TriggerCount,voices=app.Audio.Played;
            float livePeak=0;var liveOutput=new float[2048];
            for(int i=0;i<21;i++){
                pressed=AudioSettings.dspTime;app.TriggerNote(i%7);
                Check(app.Glow[i%7]>.9f,"Immediate flower response "+instrument+" #"+i);yield return .08;
                AudioListener.GetOutputData(liveOutput,0);livePeak=Mathf.Max(livePeak,liveOutput.Max(v=>Mathf.Abs(v)));
            }
            Check(livePeak>.001f && livePeak<.99f,"Live solo output is audible without clipping "+instrument);
            report.Add("LIVE "+instrument+" peak="+livePeak.ToString("F4"));
            app.Audio.VoiceScheduled-=listen;
            Check(app.TriggerCount==before+21 && app.Audio.Played==voices+21,"Rapid seven-key sequence has no duplicate/dropped sound "+instrument);
            Check(latencies.Count==21 && latencies.Max()<100,"Warm input-to-scheduled-start below 100 ms "+instrument);
            report.Add("SCHEDULE "+instrument+" minMs="+latencies.Min().ToString("F2")+" meanMs="+latencies.Average().ToString("F2")+" maxMs="+latencies.Max().ToString("F2"));
            app.StopPlayback();yield return .2;
            voices=app.Audio.Played;for(int i=0;i<8;i++){app.TriggerNote(3);yield return .09;}
            Check(app.Audio.Played==voices+8,"Eight repeated notes each sound once "+instrument);
            app.StopPlayback();yield return .25;
            var output=new float[2048];AudioListener.GetOutputData(output,0);
            Check(output.Max(v=>Mathf.Abs(v))<.001f,"Stop clears sounding voices "+instrument);
        }
        app.SetMixEnabled(true);for(int i=0;i<3;i++)app.SetMixLevel(i,1);
        float mixPeak=0;var pcm=new float[2048];
        for(int i=0;i<14;i++){app.TriggerNote(i%7);yield return .09;AudioListener.GetOutputData(pcm,0);mixPeak=Mathf.Max(mixPeak,pcm.Max(v=>Mathf.Abs(v)));}
        report.Add("MIX rapidPeak="+mixPeak.ToString("F4"));Check(mixPeak>.001f && mixPeak<.99f,"Three-instrument rapid mix remains audible without clipping");
        app.StopPlayback();app.UseOriginalSound();app.SetInstrument(BloomInstrument.Piano);app.NewTake();
        Check(app.Audio.ActiveHarmonyVoices==0 && app.Audio.HarmonyPlayed==0,"No hidden harmony voices during solo or mix");
    }
}
