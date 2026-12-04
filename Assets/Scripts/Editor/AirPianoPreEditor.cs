using System;
using System.IO;
using System.Linq;
using DesertBloom;
using TMPro;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

[InitializeOnLoad]
public static class AirPianoPreEditor
{
    const string ScenePath="Assets/Scenes/HandDrawnGarden.unity";
    static int checks;
    static double ready;
    static int playPhase,expectedSoundCount;
    static void Check(bool value,string label){if(!value)throw new Exception(label);checks++;Debug.Log("PRE_PASS "+label);}
    static AirPianoPreEditor(){EditorApplication.update+=Watch;EditorApplication.delayCall+=FirstOpen;}
    static void FirstOpen(){
        string key="AirPianoPre.FirstOpen."+Application.dataPath;
        if(Application.isBatchMode || EditorPrefs.GetBool(key,false) || EditorApplication.isPlayingOrWillChangePlaymode)return;
        if(EditorApplication.isCompiling || EditorApplication.isUpdating){EditorApplication.delayCall+=FirstOpen;return;}
        if(EditorSceneManager.GetActiveScene().isDirty)return;
        EditorSceneManager.OpenScene(ScenePath);EditorPrefs.SetBool(key,true);
    }
    static void Watch(){
        if(EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        if(File.Exists("Temp/PreAcceptance.request") && !EditorApplication.isPlayingOrWillChangePlaymode){
            File.Delete("Temp/PreAcceptance.request");SessionState.SetBool("AirPianoPre.Test",true);EditorSceneManager.OpenScene(ScenePath);EditorApplication.isPlaying=true;ready=0;playPhase=0;
        }
        if(!SessionState.GetBool("AirPianoPre.Test",false) || !EditorApplication.isPlaying)return;
        if(ready==0){ready=EditorApplication.timeSinceStartup+4;return;}
        if(EditorApplication.timeSinceStartup<ready)return;
        bool finished=false;
        try{finished=RunPlayChecks();}catch(Exception e){finished=true;Directory.CreateDirectory("Reports");File.WriteAllText("Reports/PlayAcceptance.txt","FAIL "+e);Debug.LogException(e);}
        if(finished){SessionState.SetBool("AirPianoPre.Test",false);EditorApplication.isPlaying=false;}
    }
    [MenuItem("AirPiano/Prepare hand-drawn scene")]
    public static void Prepare(){
        if(EditorApplication.isPlaying)throw new Exception("Exit Play Mode before preparing the scene.");
        foreach(string unused in new[]{"Assets/XR","Assets/XRI","Assets/Prefabs","Assets/Plugins"})
            if(AssetDatabase.IsValidFolder(unused) && Directory.GetFiles(unused,"*",SearchOption.AllDirectories).Length==0)AssetDatabase.DeleteAsset(unused);
        var scene=EditorSceneManager.OpenScene(ScenePath);
        var layout=UnityEngine.Object.FindObjectOfType<AirPianoSceneLayout>();
        Check(layout!=null,"Serialized hand-drawn layout exists");
        foreach(var transform in scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray()){
            if(transform==null)continue;
            if(transform.name=="Background selection" || transform.name=="VR / simulator" || transform.name=="Butterfly" || transform.name=="Drifting petals")
                UnityEngine.Object.DestroyImmediate(transform.gameObject);
        }
        foreach(var visual in layout.GetComponentsInChildren<FlowerVisual>(true).ToArray())
            if((int)visual.Part>1)UnityEngine.Object.DestroyImmediate(visual.gameObject);
        layout.Flowers.Visuals=layout.Flowers.GetComponentsInChildren<FlowerVisual>(true);
        layout.Flowers.AuthoredArtwork=true;
        layout.GameManager.PrepareInterfaceDesign();
        var ui=layout.Viewport.GetComponent<BloomUI>();
        var settings=layout.GetComponentsInChildren<RectTransform>(true).First(t=>t.name=="Settings dialog");
        var serial=settings.Find("Arduino connection") as RectTransform;
        if(serial!=null){
            Place(serial,24,126,632,220);
            foreach(var text in serial.GetComponentsInChildren<TMP_Text>(true)){
                if(text.name=="Status" || text.name=="Serial title" || text.name=="Protocol")text.rectTransform.sizeDelta=new Vector2(604,text.rectTransform.sizeDelta.y);
            }
            var connect=serial.Find("Connect") as RectTransform;if(connect!=null)connect.sizeDelta=new Vector2(604,connect.sizeDelta.y);
        }
        var offset=settings.GetComponentsInChildren<Button>(true).FirstOrDefault(b=>b.name.Contains("offset"));
        if(offset!=null)Place((RectTransform)offset.transform,24,360,632,34);
        ui.FinishAuthoring();
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        PlayerSettings.productName="AirPianoPre";PlayerSettings.companyName="AirPianoPre";
        PlayerSettings.runInBackground=true;PlayerSettings.macRetinaSupport=true;
        PlayerSettings.SetPreloadedAssets(PlayerSettings.GetPreloadedAssets().Where(a=>a!=null).ToArray());
        EditorSceneManager.MarkSceneDirty(scene);EditorSceneManager.SaveScene(scene);AssetDatabase.SaveAssets();
        Verify();
    }
    static void Place(RectTransform r,float x,float y,float width,float height){r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(width,height);}
    public static void Verify(){
        checks=0;
        var scene=EditorSceneManager.OpenScene(ScenePath);
        Check(Directory.GetFiles("Assets/Scenes","*.unity",SearchOption.AllDirectories).Length==1,"Exactly one scene");
        Check(EditorBuildSettings.scenes.Length==1 && EditorBuildSettings.scenes[0].path==ScenePath,"Hand-drawn-only build settings");
        Check(!Directory.Exists("Assets/XR") && !Directory.Exists("Assets/XRI"),"No XR assets");
        var all=scene.GetRootGameObjects().SelectMany(r=>r.GetComponentsInChildren<Transform>(true)).ToArray();
        foreach(var t in all)Check(GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(t.gameObject)==0,"No missing scripts: "+t.name);
        Check(!all.Any(t=>t.name=="Background selection" || t.name=="VR / simulator"),"No background/VR controls");
        var layout=UnityEngine.Object.FindObjectOfType<AirPianoSceneLayout>();
        Check(layout.Flowers.Visuals.Count(v=>v.Part==FlowerVisualPart.Flower)==7,"Seven authored flowers");
        Check(layout.GetComponentsInChildren<BloomPianoKeyInput>(true).Length==7,"Seven piano input components");
        foreach(var image in layout.GetComponentsInChildren<Image>(true))
            if(image.name.StartsWith("Flower "))Check(image.sprite!=null,"Flower sprite: "+image.name);
        Check(layout.ArduinoManager.Port=="COM3" && layout.ArduinoManager.BaudRate==9600,"Arduino defaults retained");
        Check(File.Exists("Arduino/AirPiano7Notes/AirPiano7Notes.ino"),"Arduino IDE firmware retained");
        Check(ArduinoStreamParser.Parse("NOTE,6,65.0",out var packet) && packet.Zone==6,"Arduino J zone parser");
        Check(!ArduinoStreamParser.Parse("NOTE,0,NaN",out _),"Malformed Arduino input rejected");
        Directory.CreateDirectory("Reports");File.WriteAllText("Reports/Verification.txt","PASS "+checks+" checks\nSingle hand-drawn scene; no other presentation assets or XR dependency.\n");
    }
    static bool RunPlayChecks(){
        var app=UnityEngine.Object.FindObjectOfType<BloomApp>();
        if(playPhase==0){
        checks=0;
        Check(app!=null && app.SceneLayout!=null && app.SceneLayout.Flowers!=null,"Hand-drawn startup");
        Check(app.UI!=null && app.UI.AuthoredDesign,"Authored UI binds");
        Check(app.UI.RuntimeCreatedDesignObjects==0,"No generated replacement UI objects");
        Check(app.UI.PianoKeys.Length==7,"Seven playable keys");
        app.SetGuide(false);app.NewTake();int count=app.SoundedCount;
        for(int i=0;i<7;i++){Check(app.UI.PianoKeys[i].interactable,"Key interactable "+(i+1));app.TriggerNote(i);}
        Check(app.RecordedCount==7,"All seven keys record");
        expectedSoundCount=count+7;playPhase=1;ready=EditorApplication.timeSinceStartup+.5;return false;
        }
        Check(app.SoundedCount==expectedSoundCount,"All seven scheduled notes sound");
        app.StartReplay();Check(app.TakeReplay,"Replay starts");app.StopPlayback();
        app.StartDemo();Check(app.Demo,"Guidance starts");app.StopPlayback();
        app.SetGuide(true);Check(app.Guide,"Practice starts");app.SetGuide(false);
        app.Challenge.StartRun();Check(app.Challenge.Active,"Game Mode starts");int countdownTriggerCount=app.TriggerCount;
        app.TriggerNote(0);Check(app.TriggerCount==countdownTriggerCount,"Countdown rejects playing");app.Challenge.Cancel();app.NewTake();
        Check(!app.SceneLayout.GetComponentsInChildren<Transform>(true).Any(t=>t.name=="Background selection" || t.name=="VR / simulator"),"No retired controls at runtime");
        Directory.CreateDirectory("Reports");File.WriteAllText("Reports/PlayAcceptance.txt","PASS "+checks+" checks\nKeys, recording, replay, Guidance, Practice, Game Mode and countdown.\n");
        return true;
    }
    [MenuItem("AirPiano/Build Windows")]
    public static void BuildWindows(){
        Verify();Directory.CreateDirectory("Build/Windows");
        var result=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{ScenePath},locationPathName="Build/Windows/AirPiano.exe",target=BuildTarget.StandaloneWindows64,options=BuildOptions.None});
        if(result.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed: "+result.summary.result);
        const string sources="Build/Windows/Instrument-Sources";Directory.CreateDirectory(sources+"/Kantele");
        foreach(string path in Directory.GetFiles("Reference/Instruments/Licenses"))File.Copy(path,sources+"/"+Path.GetFileName(path),true);
        foreach(string path in Directory.GetFiles("Reference/Instruments/Kantele"))File.Copy(path,sources+"/Kantele/"+Path.GetFileName(path),true);
        foreach(string path in Directory.GetFiles("Tools/Audio","*.py"))File.Copy(path,sources+"/"+Path.GetFileName(path),true);
        foreach(string name in new[]{"banks.json","tuning.json"})File.Copy("Assets/Audio/Resources/Instruments/"+name,sources+"/"+name,true);
        File.Copy("Assets/Audio/Resources/Instruments/ATTRIBUTION.txt","Build/Windows/Instrument-Licenses.txt",true);
        File.Copy("Assets/Audio/Resources/Piano/ATTRIBUTION.txt","Build/Windows/Piano-Licenses.txt",true);
        if(File.Exists("Assets/Music/Resources/Scores/ATTRIBUTION.txt"))File.Copy("Assets/Music/Resources/Scores/ATTRIBUTION.txt","Build/Windows/Score-Licenses.txt",true);
    }
}
