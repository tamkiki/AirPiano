using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Editor maintenance only. Never deletes assets, edits scene objects or exits Play Mode.
[InitializeOnLoad]
public static class PreProjectOrganizer
{
    const string OrganizeRequest = "Temp/PreOrganize.request";
    const string VerifyRequest = "Temp/PreVerify.request";
    const string BuildRequest = "Temp/PreBuild.request";
    static double readyAt;

    static PreProjectOrganizer(){EditorApplication.update += Watch;}

    static bool EditorBusy => EditorApplication.isPlayingOrWillChangePlaymode
        || EditorApplication.isCompiling || EditorApplication.isUpdating;

    static void Watch()
    {
        if(EditorBusy){readyAt=0;return;}
        if(!File.Exists(OrganizeRequest) && !File.Exists(VerifyRequest) && !File.Exists(BuildRequest)){
            readyAt=0;return;
        }
        // Allow scene/play-mode transitions to settle before maintenance or builds.
        if(readyAt==0){readyAt=EditorApplication.timeSinceStartup+2;return;}
        if(EditorApplication.timeSinceStartup<readyAt)return;
        readyAt=0;
        if(File.Exists(OrganizeRequest)){
            ExecuteRequest(OrganizeRequest,"Temp/PreOrganize.result",()=>{
                Organize();return "PASS Project folders and art import settings checked.\n";
            });
        }else if(File.Exists(VerifyRequest)){
            ExecuteRequest(VerifyRequest,"Temp/PreVerify.result",()=>{
                AirPianoPreEditor.Verify();return "PASS Scene verification completed.\n";
            });
        }else{
            ExecuteRequest(BuildRequest,"Reports/UAT/Build.txt",()=>{
                AirPianoPreEditor.BuildWindows();return "PASS Windows x64 release build\nHandDrawnGarden is the only scene.\n";
            });
        }
    }

    static void ExecuteRequest(string request,string result,Func<string> action)
    {
        File.Delete(request);
        Directory.CreateDirectory(Path.GetDirectoryName(result));
        try{File.WriteAllText(result,action());}
        catch(Exception exception){File.WriteAllText(result,"FAIL "+exception);Debug.LogException(exception);}
    }

    [MenuItem("AirPiano/Organize project folders")]
    public static void Organize()
    {
        if(EditorBusy)throw new InvalidOperationException("Finish Play Mode, compilation and asset import before organizing the project.");
        foreach(string folder in new[]{
            "Assets/Scripts/Core","Assets/Scripts/Gameplay","Assets/Scripts/Input",
            "Assets/Scripts/Arduino","Assets/Scripts/Audio","Assets/Scripts/Music",
            "Assets/Scripts/Presentation/HandDrawnGarden","Assets/Scripts/UI/Menus",
            "Assets/Scripts/UI/Keyboard","Assets/Scripts/UI/Display","Assets/Scripts/Editor/Tests"
        })EnsureFolder(folder);

        int updated=0;
        foreach(string guid in AssetDatabase.FindAssets("t:Texture2D",new[]{"Assets/Art"})){
            var importer=AssetImporter.GetAtPath(AssetDatabase.GUIDToAssetPath(guid)) as TextureImporter;
            if(importer==null)continue;
            if(importer.maxTextureSize==4096
                && importer.textureCompression==TextureImporterCompression.Uncompressed
                && !importer.mipmapEnabled && importer.filterMode==FilterMode.Bilinear)continue;
            importer.maxTextureSize=4096;
            importer.textureCompression=TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled=false;
            importer.filterMode=FilterMode.Bilinear;
            importer.SaveAndReimport();updated++;
        }
        AssetDatabase.Refresh();
        Directory.CreateDirectory("Reports/Maintenance");
        File.WriteAllText("Reports/Maintenance/Organization.txt",
            "PASS Required script folders checked.\nUpdated art importers: "+updated+
            "\nNo assets moved or deleted; scene objects unchanged.\n");
    }

    static void EnsureFolder(string path)
    {
        if(AssetDatabase.IsValidFolder(path))return;
        string parent=Path.GetDirectoryName(path).Replace('\\','/');
        EnsureFolder(parent);
        string guid=AssetDatabase.CreateFolder(parent,Path.GetFileName(path));
        if(string.IsNullOrEmpty(guid))throw new IOException("Could not create project folder: "+path);
    }
}
