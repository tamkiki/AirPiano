using System;
using System.Linq;
namespace DesertBloom {
    public static class BloomArrangement {
        public static BloomSong Refine(BloomSong song) {
            int rank=BloomCatalog.MainRank(song);if(rank==0 || song.Semitones==null)return song;
            int maximum=rank==1?3:rank==2?4:rank==3?5:rank==4?6:7;
            double[] meanIntervals={1.08,.88,.76,.70,.67};int[] repeats={1,1,1,1,1};
            var ordered=song.Beats.OrderBy(b=>b).ToArray();double typical=ordered[ordered.Length/2];
            var sourceBeats=song.Beats.Select(b=>Math.Max(.5,Math.Min(3,b/typical))).ToArray();
            int[] classes=song.Semitones.Select(p=>(p%12+12)%12).Distinct().OrderBy(x=>x).ToArray();
            int[] order=Enumerable.Range(0,classes.Length).ToArray(),best=null;double cheapest=double.MaxValue;
            var profile=new BloomAirProfile();
            Action<int> search=null;search=depth=> {
                if(depth<order.Length) {
                    for(int i=depth;i<order.Length;i++){int t=order[i];order[i]=order[depth];order[depth]=t;search(depth+1);t=order[i];order[i]=order[depth];order[depth]=t;}return;
                }
                var map=song.Semitones.Select(p=>Math.Min(maximum-1,(int)Math.Round(Array.IndexOf(order,Array.IndexOf(classes,(p%12+12)%12))*(maximum-1d)/Math.Max(maximum-1,classes.Length-1)))).ToArray();
                double beat=0,distance=0;
                for(int i=0;i<map.Length-1;i++){int next=i+1;beat=Math.Max(beat,profile.RequiredSeconds(map[i],map[next],rank)/sourceBeats[i]);distance+=Math.Abs(map[next]-map[i]);}
                double cost=beat+distance*.00001;if(cost<cheapest){cheapest=cost;best=map;}
            };
            search(0);
            int count=song.Notes.Length*repeats[rank-1];
            var notes=Enumerable.Range(0,count).Select(i=>best[i%best.Length]).ToArray();
            var pitches=Enumerable.Range(0,count).Select(i=>song.Semitones[i%song.Semitones.Length]).ToArray();
            var beats=Enumerable.Range(0,count).Select(i=>sourceBeats[i%sourceBeats.Length]).ToArray();
            double required=0;for(int i=1;i<count;i++)required=Math.Max(required,profile.RequiredSeconds(notes[i-1],notes[i],rank)/beats[i-1]);
            // Stretch only a physically demanding transition, rather than slowing every note.
            double target=meanIntervals[rank-1]*count,lo=0,hi=target/beats.Sum();
            for(int iteration=0;iteration<40;iteration++){double middle=(lo+hi)*.5,total=beats[count-1]*middle;
                for(int i=0;i<count-1;i++)total+=Math.Max(beats[i]*middle,profile.RequiredSeconds(notes[i],notes[i+1],rank)+.1);
                if(total>target)hi=middle;else lo=middle;
            }
            double beatSeconds=Math.Max(.01,(lo+hi)*.5);
            var gates=beats.Select(b=>b*.94).ToArray();
            return new BloomSong(rank,song.Title,"One complete theme / no practice loops",notes,beats,beatSeconds,song.GoodWindow,song.PerfectWindow,song.Category,song.Composer,song.Id,pitches,gates,song.Source,rank==5?"core-themes-v12-compact-phrase-holds":"core-themes-v11-no-penalty");
        }
        public static bool Chord(BloomSong song,int step,out int bass,out bool attack) {
            int[] starts,roots;
            switch(BloomCatalog.MainRank(song)) {
                case 1:starts=new[]{0,7,11,12};roots=new[]{-12,-7,-5,-12};break;
                case 2:starts=new[]{0,6,12,16,24};roots=new[]{-12,-5,-12,-5,-12};break;
                case 3:starts=new[]{0,4,7,10,13,15,19,22,25,28};roots=new[]{-12,-12,-5,-12,-5,-12,-12,-5,-12,-12};break;
                case 4:starts=new[]{0,4,8,12,16,20,24,28,32};roots=new[]{-10,-15,-13,-18,-5,-10,-5,-15,-10};break;
                case 5:starts=new[]{0,9,13,16,18,27,31,34};roots=new[]{-15,-15,-20,-15,-15,-15,-20,-15};break;
                default:bass=0;attack=false;return false;
            }
            int phrase=0;for(int i=1;i<starts.Length && starts[i]<=step;i++)phrase=i;
            bass=roots[phrase];attack=Array.IndexOf(starts,step)>=0;return true;
        }
    }
}
