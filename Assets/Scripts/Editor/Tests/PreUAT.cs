using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using DesertBloom;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[InitializeOnLoad]
public static class PreUAT
{
    static readonly List<string> report=new List<string>(),errors=new List<string>();
    static IEnumerator routine;static double next;static int checks;
    static EditorWindow gameView;static int oldSize;
    static BloomApp app;
    static PreUAT(){EditorApplication.update+=Watch;Application.logMessageReceived+=(m,s,t)=>{if(SessionState.GetBool("PreUAT",false) && (t==LogType.Exception || t==LogType.Error))errors.Add(m);};}
    static void Check(bool value,string label){checks++;if(!value)throw new Exception(label);report.Add("PASS "+label);}
    static void Watch(){
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(File.Exists("Temp/PreUAT.request") && !EditorApplication.isPlayingOrWillChangePlaymode){
            File.Delete("Temp/PreUAT.request");SessionState.SetBool("PreUAT",true);report.Clear();errors.Clear();checks=0;routine=null;
            EditorSceneManager.SaveOpenScenes();EditorSceneManager.OpenScene("Assets/Scenes/HandDrawnGarden.unity");
            gameView=EditorWindow.GetWindow(typeof(EditorWindow).Assembly.GetType("UnityEditor.GameView"));
            oldSize=(int)gameView.GetType().GetProperty("selectedSizeIndex").GetValue(gameView);
            SessionState.SetInt("PreUAT.OldSize",oldSize);
            EditorApplication.isPlaying=true;next=EditorApplication.timeSinceStartup+4;
        }
        if(!SessionState.GetBool("PreUAT",false) || !EditorApplication.isPlaying || EditorApplication.timeSinceStartup<next)return;
        try{
            if(routine==null)routine=Run();
            if(routine.MoveNext()){next=EditorApplication.timeSinceStartup+Convert.ToDouble(routine.Current);return;}
            report.Add("PASS "+checks+" checks");Finish();
        }catch(Exception e){report.Add("FAIL "+e);Finish();}
    }
    static void Finish(){
        if(app!=null){app.StopPlayback();app.Challenge.Cancel();app.Challenge.HideResults();app.NewTake();}
        Directory.CreateDirectory("Reports/UAT");File.WriteAllLines("Reports/UAT/Results.txt",report);
        SessionState.SetBool("PreUAT",false);
        if(gameView!=null)gameView.GetType().GetProperty("selectedSizeIndex").SetValue(gameView,SessionState.GetInt("PreUAT.OldSize",0));
        EditorApplication.isPlaying=false;routine=null;
    }
    static void Rules(){
        var profile=new BloomAirProfile();BloomCatalog.Initialize();
        foreach(var song in BloomSongs.All.Where(s=>s.Available))foreach(float speed in BloomChallenge.Speeds){
            var chart=new BloomChart(song,profile,speed);
            string id=song.Title+" @ "+speed;
            Check(chart.PerfectWindow>0 && chart.GoodWindow>=chart.PerfectWindow,"Timing windows: "+id);
            foreach(string pattern in new[]{"Perfect","Good","WrongCorrect","Miss","Spam"}){
                var engine=new BloomChallengeEngine();engine.Start(chart,100);
                Check(engine.Submit(song.Notes[0],engine.Origin-.01)==BloomJudgment.None && engine.Index==0,"Countdown gate: "+id+pattern);
                if(pattern=="Miss")engine.Tick(engine.Origin+chart.Duration+chart.GoodWindow+1);
                else if(pattern=="Spam"){
                    for(int n=0;n<100;n++)engine.Submit(n%7,engine.Origin+n*.0001);
                    Check(engine.Hits<=1,"Spam cannot clear song: "+id);engine.Tick(engine.Origin+chart.Duration+1);
                }else for(int n=0;n<song.Notes.Length;n++){
                    double due=engine.Origin+chart.Onsets[n];
                    if(pattern=="WrongCorrect"){
                        int before=engine.Score,index=engine.Index;
                        engine.Submit((song.Notes[n]+1)%7,due);
                        Check(engine.Score==before && engine.Index==index,"Wrong key has no penalty/advance: "+id+" #"+n);
                    }
                    double offset=pattern=="Good"?(chart.PerfectWindow+chart.GoodWindow)*.5:0;
                    engine.Submit(song.Notes[n],due+offset);
                }
                Check(engine.State==BloomRunState.Complete && engine.Result!=null,"Completes on timeline: "+id+pattern);
                if(pattern!="Spam")Check(engine.Score==(pattern=="Miss"?0:pattern=="Good"?60:100),"Score formula: "+id+pattern);
            }
        }
        var history=new BloomAttemptHistory(false);
        history.Restore("{\"Attempts\":[{\"SongId\":\"invalid\",\"Speed\":1,\"Score\":999,\"Accuracy\":500}]}");
        Check(history.Attempts.Count==0,"Invalid historical scores rejected");
        string storage="AirPiano.UAT.History."+Guid.NewGuid().ToString("N");
        try{
            var saved=new BloomAttemptHistory(true,storage);
            saved.Add(BloomSongs.All[0],.75f,new BloomRunResult{Score=60,Stars=2,Accuracy=100,Completed=true});
            var loaded=new BloomAttemptHistory(true,storage);
            Check(loaded.Attempts.Count==1 && loaded.Attempts[0].Score==60 && loaded.Attempts[0].Speed==.75f,"T03 history persists and reloads under isolated storage");
            Check(loaded.Attempts[0].ChartVersion==BloomSongs.All[0].ScoreVersion && DateTime.TryParse(loaded.Attempts[0].Utc,out _),"T03 history retains arrangement and date");
            for(int i=0;i<105;i++)history.Add(BloomSongs.All[0],1,new BloomRunResult{Score=i%101,Accuracy=100,Completed=true});
            Check(history.Attempts.Count==100,"T03 history retains latest 100 attempts");
        }finally{PlayerPrefs.DeleteKey(storage);PlayerPrefs.Save();}
    }
    static IEnumerator Run(){
        Directory.CreateDirectory("Reports/UAT/Screenshots");
        app=UnityEngine.Object.FindObjectOfType<BloomApp>();Check(app!=null,"Scene starts");
        typeof(BloomChallenge).GetField("saveProgress",BindingFlags.Instance|BindingFlags.NonPublic).SetValue(app.Challenge,false);
        typeof(BloomChallenge).GetProperty("History").SetValue(app.Challenge,new BloomAttemptHistory(false));
        Check(app.UI.AuthoredDesign && app.UI.RuntimeCreatedDesignObjects==0,"Authored scene UI reused without replacement controls");
        Check(PlayerSettings.macRetinaSupport,"Retina display support enabled");
        foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Art"})){
            var importer=(TextureImporter)AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid));
            Check(importer.maxTextureSize>=4096 && importer.textureCompression==TextureImporterCompression.Uncompressed && !importer.mipmapEnabled,"Full-resolution uncompressed art: "+importer.assetPath);
        }
        Rules();
        app.UI.RestoreMode(true,false);yield return .05;
        Check(!app.UI.StartRunButton.interactable,"T01 Start disabled until a level is selected");
        app.UI.BrowseSongsButton.onClick.Invoke();app.UI.LevelButtons[0].onClick.Invoke();yield return .05;
        Check(app.UI.LevelSelected && app.UI.StartRunButton.interactable && !app.Challenge.Active,"T01 selecting level enables Start without starting a run");
        app.Challenge.History.Add(app.SelectedSong,1,new BloomRunResult{Score=40,Accuracy=60,Completed=true});
        app.Challenge.History.Add(app.SelectedSong,1,new BloomRunResult{Score=60,Accuracy=80,Completed=true});
        app.UI.ShowHistory();yield return .05;
        Check(app.UI.HistoryText.Contains("40 / 100") && app.UI.HistoryText.Contains("60 / 100"),"T03 history UI shows both attempts");
        Check(app.UI.ProgressText.Contains("+20 points"),"T03 history UI shows improvement at matching speed");
        app.UI.DismissMenus();
        app.Challenge.HideResults();app.NewTake();app.UI.RestoreMode(false,false);app.SetGuide(false);
        int started=app.Audio.Played;
        for(int i=0;i<7;i++){
            var pointer=new PointerEventData(EventSystem.current){button=PointerEventData.InputButton.Left};
            var input=app.UI.PianoKeys[i].GetComponent<BloomPianoKeyInput>();int before=app.TriggerCount;
            input.OnPointerDown(pointer);input.OnPointerUp(pointer);input.ClickFallback();
            Check(app.TriggerCount==before+1,"Pointer down + click triggers once: key "+(i+1));yield return .15;
        }
        Check(app.RecordedCount==7 && app.Audio.Played>=started+7,"Seven keys record and schedule audio");
        foreach(BloomInstrument instrument in new[]{BloomInstrument.Piano,BloomInstrument.Guitar,BloomInstrument.Kantele})Check(app.Audio.SampleCount(instrument)>=8,"Instrument samples: "+instrument);
        foreach(var size in new[]{new[]{1280,720},new[]{1920,1080},new[]{1024,768},new[]{800,450},new[]{2560,1600},new[]{3840,2160}}){
            SetSize(size[0],size[1]);yield return .4;
            app.UI.RestoreMode(false,false);app.UI.DismissMenus();app.UI.ReleaseTextFocus();yield return .1;Validate("Free");Capture(size,"Free");yield return .1;
            app.UI.FreeModeButton.onClick.Invoke();yield return .1;Validate("FreeMenu");Capture(size,"FreeMenu");yield return .1;
            app.UI.FreeSongButton.onClick.Invoke();yield return .1;Validate("Songs");Check(app.UI.LevelButtons.Length==BloomSongs.All.Length,"All song rows present");Capture(size,"Songs");yield return .1;
            app.UI.LevelButtons[0].onClick.Invoke();yield return .1;Check(!app.UI.GameModeSelected,"Free song selection preserves mode");
            app.UI.SettingsButton.onClick.Invoke();yield return .1;Validate("Settings");Capture(size,"Settings");yield return .1;app.UI.DismissMenus();
            app.UI.HistoryButton.onClick.Invoke();yield return .1;Validate("History");Capture(size,"History");yield return .1;app.UI.DismissMenus();
            app.UI.ShowRules();yield return .1;Validate("Help");Capture(size,"Help");yield return .1;app.UI.DismissMenus();
            app.UI.GameModeButton.onClick.Invoke();yield return .1;Validate("GameMenu");Capture(size,"GameMenu");yield return .1;
            foreach(var key in app.UI.PianoKeys){
                var rt=(RectTransform)key.transform;var point=RectTransformUtility.WorldToScreenPoint(app.SceneLayout.Canvas.worldCamera,rt.TransformPoint(rt.rect.center));
                var hits=new List<RaycastResult>();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=point},hits);
                Check(hits.Count>0 && ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)==key.gameObject,"Key raycast at "+size[0]+": "+key.name+" / hits="+string.Join(",",hits.Select(h=>h.gameObject.name)));
                foreach(var relative in new[]{new Vector2(.1f,.1f),new Vector2(.9f,.1f),new Vector2(.1f,.9f),new Vector2(.9f,.9f)}){
                    var local=new Vector2(Mathf.Lerp(rt.rect.xMin,rt.rect.xMax,relative.x),Mathf.Lerp(rt.rect.yMin,rt.rect.yMax,relative.y));
                    var edge=RectTransformUtility.WorldToScreenPoint(app.SceneLayout.Canvas.worldCamera,rt.TransformPoint(local));
                    hits.Clear();EventSystem.current.RaycastAll(new PointerEventData(EventSystem.current){position=edge},hits);
                    Check(hits.Count>0 && ExecuteEvents.GetEventHandler<IPointerDownHandler>(hits[0].gameObject)==key.gameObject,"T06 key inset-corner raycast "+size[0]+" "+key.name+" "+relative);
                }
            }
            app.UI.DismissMenus();
        }
        app.UI.RestoreMode(false,false);app.SelectSong(0,true);app.SetGuide(true);yield return .1;
        int expected=app.SelectedSong.Notes[app.GuideStep],wrong=(expected+1)%7;
        app.TriggerNote(wrong);yield return .03;Check(app.UI.KeyState(wrong)==BloomKeyState.Wrong,"Practice wrong key is red");
        app.TriggerNote(expected);yield return .03;Check(app.UI.KeyState(expected)==BloomKeyState.Correct,"Practice correct key is green");
        app.SetGuide(false);app.StartDemo();Check(app.Demo,"Guidance starts");int count=app.TriggerCount;app.TriggerNote(2);Check(app.TriggerCount==count,"Guidance blocks live notes");yield return .8;app.StopPlayback();
        foreach(var song in BloomSongs.All.Where(s=>s.Available).ToArray()){
            app.SelectSong(Array.IndexOf(BloomSongs.All,song),true);app.SetGuide(false);
            var pitches=new List<int>();var times=new List<double>();bool accompaniment=false;
            Action<int,bool,double,float,float,bool> listen=(p,t,at,g,d,a)=>{pitches.Add(p);times.Add(at);accompaniment|=a;};
            app.Audio.VoiceScheduled+=listen;app.StartDemo();double deadline=EditorApplication.timeSinceStartup+app.GuidancePhrase.Duration+5;
            float peak=0;var pcm=new float[1024];
            while(app.Demo && EditorApplication.timeSinceStartup<deadline){
                AudioListener.GetOutputData(pcm,0);Check(pcm.All(v=>!float.IsNaN(v) && !float.IsInfinity(v)),"Finite mixer output");foreach(float sample in pcm)peak=Mathf.Max(peak,Mathf.Abs(sample));
                yield return .12;
            }
            app.Audio.VoiceScheduled-=listen;
            Check(!app.Demo,"Guidance ends: "+song.Title);
            Check(pitches.SequenceEqual(song.Semitones),"Guidance pitch/order/count: "+song.Title);
            Check(!accompaniment,"Guidance remains melody only: "+song.Title);
            double deviation=0;for(int n=0;n<times.Count;n++)deviation=Math.Max(deviation,Math.Abs(times[n]-times[0]-app.GuidancePhrase.Onsets[n]));
            report.Add("AUDIO "+song.Title+" peak="+peak.ToString("F4")+" maxScheduleDeviationMs="+(deviation*1000).ToString("F3"));
            Check(peak>.0001f && peak<.999f,"Audible non-clipping mixer output: "+song.Title);
            Check(deviation<.025,"Guidance timing: "+song.Title);
        }
        Check(errors.Count==0,"No runtime errors: "+string.Join(";",errors));
    }
    static void Validate(string state){
        Canvas.ForceUpdateCanvases();
        foreach(var button in app.UI.GetComponentsInChildren<Button>()){
            if(!button.IsInteractable() || button.GetComponentInParent<ScrollRect>()!=null)continue;
            var rt=(RectTransform)button.transform;var corners=new Vector3[4];rt.GetWorldCorners(corners);
            var viewport=app.SceneLayout.Viewport;var bounds=viewport.rect;
            Check(corners.All(p=>{var q=viewport.InverseTransformPoint(p);return q.x>=bounds.xMin-2 && q.x<=bounds.xMax+2 && q.y>=bounds.yMin-2 && q.y<=bounds.yMax+2;}),state+" button within viewport: "+button.name);
        }
    }
    static void Capture(int[] size,string state){ScreenCapture.CaptureScreenshot("Reports/UAT/Screenshots/"+size[0]+"x"+size[1]+"-"+state+".png");}
    static void SetSize(int width,int height){
        var assembly=typeof(EditorWindow).Assembly;var sizesType=assembly.GetType("UnityEditor.GameViewSizes");
        var singleton=typeof(ScriptableSingleton<>).MakeGenericType(sizesType).GetProperty("instance").GetValue(null);
        var group=sizesType.GetMethod("GetGroup").Invoke(singleton,new[]{Enum.Parse(assembly.GetType("UnityEditor.GameViewSizeGroupType"),"Standalone")});
        var sizeType=assembly.GetType("UnityEditor.GameViewSize");var kind=assembly.GetType("UnityEditor.GameViewSizeType");
        var value=Activator.CreateInstance(sizeType,BindingFlags.Instance|BindingFlags.Public|BindingFlags.NonPublic,null,new[]{Enum.ToObject(kind,1),(object)width,height,"PreUAT "+width+"x"+height},null);
        group.GetType().GetMethod("AddCustomSize").Invoke(group,new[]{value});
        int index=(int)group.GetType().GetMethod("GetTotalCount").Invoke(group,null)-1;
        gameView=EditorWindow.GetWindow(assembly.GetType("UnityEditor.GameView"));gameView.GetType().GetProperty("selectedSizeIndex").SetValue(gameView,index);gameView.Repaint();
    }
}
