using System;
using System.IO;
using UnityEngine;
namespace DesertBloom {
    public static class BloomCatalog {
        [Serializable] public sealed class Entry {public string file,title,composer,category,id,source;public int level=3,limit=32,track=-1,start;}
        [Serializable] public sealed class Manifest {public Entry[] songs;}
        static bool loaded;
        static readonly System.Collections.Generic.Dictionary<string,BloomSong> references=new System.Collections.Generic.Dictionary<string,BloomSong>();
        public static BloomSong Reference(BloomSong song)=>references.TryGetValue(song.Id,out var original)?original:song;
        public static int MainRank(BloomSong song) {
            switch(song.Id){case "happy-birthday":return 1;case "ukko-nooa":return 2;case "ode-to-joy":return 3;case "canon":return 4;case "fur-elise":return 5;default:return 0;}
        }
        public static int NextSong(int index) {
            int rank=MainRank(BloomSongs.All[index]);
            if(rank==0)return Math.Min(BloomSongs.All.Length-1,index+1);
            for(int step=1;step<=5;step++){int wanted=(rank-1+step)%5+1;int next=Array.FindIndex(BloomSongs.All,s=>MainRank(s)==wanted);if(next>=0)return next;}
            return index;
        }
        public static void Initialize() {
            if(loaded)return;loaded=true;
            var asset=Resources.Load<TextAsset>("Scores/catalog");
            if(asset!=null)foreach(var entry in JsonUtility.FromJson<Manifest>(asset.text).songs) {
                var midi=Resources.Load<TextAsset>("Scores/"+entry.file);
                if(midi==null)throw new InvalidDataException("Missing score "+entry.file);
                var original=BloomMidi.Parse(midi.bytes,entry.title,entry.level,entry.category,entry.composer,entry.limit,entry.track,entry.id,entry.source,entry.start);
                references[original.Id]=original;BloomSongs.Add(BloomArrangement.Refine(original));
            }
            Array.Sort(BloomSongs.All,(a,b)=>a.Level.CompareTo(b.Level));
            if(BloomSongs.All.Length!=5)throw new InvalidDataException("Exactly five built-in level scores are required.");
        }


    }
}
