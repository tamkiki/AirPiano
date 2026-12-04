using System.Collections;
using UnityEngine;
namespace DesertBloom {
 public sealed partial class BloomApp {
  Coroutine soundWarmup;
  float SongNoteSeconds(int step){var chart=Challenge.Chart;double interval=step+1<chart.Onsets.Length?chart.Onsets[step+1]-chart.Onsets[step]:chart.Duration-chart.Onsets[step];double gate=SelectedSong.Gates==null?.94:SelectedSong.Gates[step]/SelectedSong.Beats[step];return Mathf.Clamp((float)(interval*System.Math.Min(.96,gate)),.08f,3.8f);}
  void WarmFreeSounds(){for(int instrument=0;instrument<3;instrument++)for(int key=0;key<7;key++)Audio.PrepareTone(BloomData.Intervals[Scale][key],false,1.1f,(BloomInstrument)instrument);}
  public void RequestSoundWarmup(){
   if(!Application.isPlaying || Audio==null || Challenge==null || Challenge.Chart==null || !isActiveAndEnabled)return;
   if(soundWarmup!=null)StopCoroutine(soundWarmup);
   soundWarmup=StartCoroutine(PrepareSelectedSound());
  }
  IEnumerator PrepareSelectedSound(){
   var song=SelectedSong;var chart=Challenge.Chart;var instrument=Instrument;bool mixed=Mixed;
   for(int key=0;key<7;key++){PrepareWithMix(BloomData.Intervals[Scale][key],1.1f,instrument,mixed);yield return null;}
   var phrase=new BloomGuidancePhrase(song);
   for(int i=0;i<song.Notes.Length;i++){
    if(song!=SelectedSong || chart!=Challenge.Chart)break;
    PrepareWithMix(song.Semitones[i],SongNoteSeconds(i),instrument,mixed);
    Audio.PrepareTone(song.Semitones[i],false,(float)phrase.Durations[i],instrument);yield return null;
   }
   soundWarmup=null;
  }
  void PrepareWithMix(int pitch,float duration,BloomInstrument instrument,bool mixed){
   for(int i=0;i<3;i++)if(mixed?MixLevels[i]>0:i==(int)instrument)Audio.PrepareTone(pitch,false,duration,(BloomInstrument)i);
  }
  public void EnsureSongSoundReady(){for(int i=0;i<SelectedSong.Notes.Length;i++)PrepareWithMix(SelectedSong.Semitones[i],SongNoteSeconds(i),Instrument,Mixed);}
  void EnsureGuidanceSoundReady(){var phrase=new BloomGuidancePhrase(SelectedSong);for(int i=0;i<SelectedSong.Notes.Length;i++)Audio.PrepareTone(SelectedSong.Semitones[i],false,(float)phrase.Durations[i],Instrument);}
 }
}
