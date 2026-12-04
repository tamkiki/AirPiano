using System;
using System.IO;
using System.Linq;
using DesertBloom;
using UnityEditor;

[InitializeOnLoad]
public static class PrePhraseTimingCheck {
    static PrePhraseTimingCheck(){EditorApplication.update+=Watch;}
    static void Watch(){
        const string request="Temp/PrePhraseTiming.request";
        if(!File.Exists(request) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)return;
        string mode=File.ReadAllText(request).Trim();File.Delete(request);
        Directory.CreateDirectory("Reports/Timing");
        try{
            BloomCatalog.Initialize();var song=BloomSongs.All.First(s=>s.Id=="fur-elise");var profile=new BloomAirProfile();
            using(var output=new StreamWriter("Reports/Timing/"+mode+".txt")){
                foreach(float speed in BloomChallenge.Speeds){
                    var chart=new BloomChart(song,profile,speed);
                    output.WriteLine("SPEED "+speed+" duration="+chart.Duration.ToString("F3"));
                    for(int i=1;i<chart.Onsets.Length;i++){
                        double gap=chart.Onsets[i]-chart.Onsets[i-1];
                        output.WriteLine("GAP "+i+" beats="+song.Beats[i-1]+" seconds="+gap.ToString("F3"));
                        if(mode=="Final"){
                            double required=(profile.RequiredSeconds(song.Notes[i-1],song.Notes[i],song.Level)+.1)/(speed*BloomChart.DefaultPace(song));
                            if(gap+1e-8<required)throw new Exception("Insufficient gesture time at "+i);
                            if(chart.GoodWindow*2>=gap)throw new Exception("Overlapping hit windows");
                            var beats=song.Beats.OrderBy(b=>b).ToArray();double median=beats[beats.Length/2];
                            double oldGap=song.Beats[i-1]*chart.BeatSeconds;
                            if(song.Beats[i-1]<=median*1.5 && Math.Abs(gap-oldGap)>1e-8)throw new Exception("Short-note timing changed");
                            if(song.Beats[i-1]>median*1.5 && gap>=oldGap)throw new Exception("Long hold was not shortened");
                        }
                    }
                }
                output.WriteLine("PASS Timing inspection completed");
            }
        }catch(Exception e){File.WriteAllText("Reports/Timing/Failure.txt",e.ToString());}
    }
}
