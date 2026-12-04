using System;

namespace DesertBloom
{
    public sealed class BloomSong
    {
        public readonly int Level;
        public readonly string Title,Focus;
        public readonly int[] Notes;
        public readonly double[] Beats;
        public readonly double BaseBeat,GoodWindow,PerfectWindow;
        public readonly string Id,Category,Composer,Source;
        public readonly string ScoreVersion;
        public readonly bool Available;
        public readonly int[] Semitones;
        public readonly double[] Gates;
        public BloomSong(int level,string title,string focus,int[] notes,double[] beats,double beat,double good,double perfect,string category="Traditional",string composer="Traditional",string id=null,int[] pitches=null,double[] gates=null,string source="",string scoreVersion="v1",bool available=true) {
            if(notes.Length!=beats.Length)throw new ArgumentException("Each note requires a duration");
            Level=level;Title=title;Focus=focus;Notes=notes;Beats=beats;BaseBeat=beat;GoodWindow=good;PerfectWindow=perfect;
            Category=category;Composer=composer;Id=id??title.ToLowerInvariant().Replace(" ","-");Semitones=pitches;Gates=gates;Source=source;
            ScoreVersion=scoreVersion;Available=available;
            if(pitches!=null && pitches.Length!=notes.Length || gates!=null && gates.Length!=notes.Length)throw new ArgumentException("Pitch and gate arrays must match notes");
        }
        public int Pitch(int note,int step){if(Semitones==null)return BloomData.Intervals[BloomSongs.MajorScale][note];if(step>=0 && step<Notes.Length && Notes[step]==note)return Semitones[step];for(int i=0;i<Notes.Length;i++)if(Notes[i]==note)return Semitones[i];return BloomData.Intervals[BloomSongs.MajorScale][note];}
    }
    public sealed class BloomAirProfile
    {
        // Conservative challenge pacing budget, independent of compact firmware zone edges.
        // These are design assumptions, not measured physical distances or hardware latency.
        public double ZoneWidthCm=10,SettleSeconds=.30,RepeatSeconds=.65,ArduinoOffsetSeconds=.25;
        public double RequiredSeconds(int from,int to,int level) {
            if(from==to)return Math.Max(RepeatSeconds,SettleSeconds*2);
            double[] speedCmPerSecond={40,55,70,85,100};
            return SettleSeconds+Math.Abs(to-from)*ZoneWidthCm/speedCmPerSecond[level-1];
        }
    }
    public sealed class BloomChart
    {
        public readonly BloomSong Song;
        public readonly double[] Onsets;
        public readonly double BeatSeconds,Duration,Speed,GoodWindow,PerfectWindow;
        public readonly int ZoneCount,MaxJump,Span;
        public double MeanInterval=>Duration/Song.Notes.Length;
        // Slow the harder built-in challenges without changing reference Guidance tempo.
        public static double DefaultPace(BloomSong song){switch(BloomCatalog.MainRank(song)){case 3:return .60;case 4:return .57;case 5:return .54;default:return 1;}}
        public BloomChart(BloomSong song,BloomAirProfile profile,double speed=1) {
            if(double.IsNaN(speed) || double.IsInfinity(speed) || speed<=0)throw new ArgumentOutOfRangeException(nameof(speed));
            Song=song;Speed=speed;BeatSeconds=song.BaseBeat;
            int min=6,max=0,jump=0;var used=new bool[7];
            for(int i=0;i<song.Notes.Length;i++) {
                int note=song.Notes[i];
                if(note<0 || note>6 || song.Beats[i]<=0)throw new ArgumentException("Invalid song note or duration");
                used[note]=true;min=Math.Min(min,note);max=Math.Max(max,note);
                if(i>0){jump=Math.Max(jump,Math.Abs(note-song.Notes[i-1]));}
            }
            double effectiveSpeed=speed*DefaultPace(song);
            int rank=BloomCatalog.MainRank(song);
            bool accessiblePacing=rank>=3;
            if(accessiblePacing){
                // One tempo for the whole phrase preserves its rhythmic proportions.
                // Even the shortest note allows a visible cue and a deliberate gesture.
                double minimumInterval=rank==3?.95:rank==4?.90:.85;
                for(int i=1;i<song.Notes.Length;i++)
                    BeatSeconds=Math.Max(BeatSeconds,Math.Max(
                        profile.RequiredSeconds(song.Notes[i-1],song.Notes[i],song.Level)+.1,
                        minimumInterval*DefaultPace(song))/song.Beats[i-1]);
            }
            BeatSeconds/=effectiveSpeed;
            foreach(bool u in used)if(u)ZoneCount++;
            MaxJump=jump;Span=max-min;Onsets=new double[song.Notes.Length];
            // Fur Elise: retain the gesture-friendly short notes, but compress the
            // extended phrase holds that otherwise grow to several seconds at slow speeds.
            // Only the challenge chart changes; song/reference Guidance data stays intact.
            var orderedBeats=(double[])song.Beats.Clone();Array.Sort(orderedBeats);
            double phraseLimit=song.Id=="fur-elise"?orderedBeats[orderedBeats.Length/2]*1.5*BeatSeconds:double.PositiveInfinity;
            double shortest=double.MaxValue;
            for(int i=1;i<Onsets.Length;i++){
                double interval=accessiblePacing?song.Beats[i-1]*BeatSeconds:Math.Max(song.Beats[i-1]*BeatSeconds,(profile.RequiredSeconds(song.Notes[i-1],song.Notes[i],song.Level)+.1)/effectiveSpeed);
                if(song.Id=="fur-elise"){
                    double gestureMinimum=(profile.RequiredSeconds(song.Notes[i-1],song.Notes[i],song.Level)+.1)/effectiveSpeed;
                    interval=Math.Max(gestureMinimum,Math.Min(interval,phraseLimit));
                }
                Onsets[i]=Onsets[i-1]+interval;shortest=Math.Min(shortest,interval);
            }
            // Slower play must give more response time, not merely a longer wait.
            // Cap windows below half an interval so two beats cannot be collected together.
            // Every level must keep neighbouring hit windows separate, including fast
            // playback of the introductory songs. Slower play expands response time.
            GoodWindow=Math.Min((accessiblePacing?Math.Max(song.GoodWindow,.48):song.GoodWindow)/Math.Min(1,speed),shortest*.45);
            PerfectWindow=Math.Min((accessiblePacing?Math.Max(song.PerfectWindow,.20):song.PerfectWindow)/Math.Min(1,speed),GoodWindow*.55);
            // Go opens the first cue's full hit window. Previously the first beat
            // was exactly at Go, so the countdown consumed its entire early half.
            // Shift the whole chart equally to preserve every musical interval.
            for(int i=0;i<Onsets.Length;i++)Onsets[i]+=GoodWindow;
            Duration=Onsets[Onsets.Length-1]+Math.Min(song.Beats[song.Beats.Length-1]*BeatSeconds,phraseLimit);
        }
    }
    public static class BloomSongs
    {
        public const int MajorScale=4;
        public static BloomSong[] All {get;private set;}=Array.Empty<BloomSong>();
        public static int Add(BloomSong song){for(int i=0;i<All.Length;i++)if(All[i].Id==song.Id){All[i]=song;return i;}var expanded=new BloomSong[All.Length+1];Array.Copy(All,expanded,All.Length);expanded[All.Length]=song;All=expanded;return All.Length-1;}
    }
}
