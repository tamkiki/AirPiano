using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace DesertBloom {
    [Serializable] public sealed class BloomAttempt {
        public string SongId,SongTitle,ChartVersion,Utc;
        public int Level,Score,Stars,Perfect,Good,Misses,Wrong;
        public float Speed;
        public double Accuracy;
        public bool Completed;
    }
    // Attempts are local to this player profile. Comparisons require the same chart and speed.
    public sealed class BloomAttemptHistory {
        const string Storage="AirPiano.Attempts.v1";
        const int Limit=100;
        [Serializable] sealed class Data {public List<BloomAttempt> Attempts=new List<BloomAttempt>();}
        Data data=new Data();readonly bool persist;readonly string storageKey;
        public IReadOnlyList<BloomAttempt> Attempts=>data.Attempts;
        public BloomAttemptHistory(bool persistToPlayerPrefs,string preferenceKey=Storage){persist=persistToPlayerPrefs;storageKey=preferenceKey;if(persist)Restore(PlayerPrefs.GetString(storageKey,""));}
        public void Restore(string json){
            try{
                var loaded=string.IsNullOrEmpty(json)?new Data():JsonUtility.FromJson<Data>(json);
                if(loaded==null || loaded.Attempts==null)loaded=new Data();
                loaded.Attempts.RemoveAll(a=>a==null || string.IsNullOrEmpty(a.SongId) || a.Speed<=0 || float.IsNaN(a.Speed) || float.IsInfinity(a.Speed)
                    || a.Score<0 || a.Score>100 || a.Stars<0 || a.Stars>5
                    || double.IsNaN(a.Accuracy) || double.IsInfinity(a.Accuracy) || a.Accuracy<0 || a.Accuracy>100
                    || a.Perfect<0 || a.Good<0 || a.Misses<0 || a.Wrong<0);
                if(loaded.Attempts.Count>Limit)loaded.Attempts.RemoveRange(0,loaded.Attempts.Count-Limit);
                data=loaded;
            }catch(ArgumentException){data=new Data();}
        }
        public string Serialize()=>JsonUtility.ToJson(data);
        public void Add(BloomSong song,float speed,BloomRunResult result){
            if(result==null)return;
            data.Attempts.Add(new BloomAttempt{SongId=song.Id,SongTitle=song.Title,ChartVersion=song.ScoreVersion,Level=song.Level,Speed=speed,Score=result.Score,Accuracy=result.Accuracy,Stars=result.Stars,Perfect=result.Perfect,Good=result.Good,Misses=result.Misses,Wrong=result.Wrong,Completed=result.Completed,Utc=DateTime.UtcNow.ToString("O",CultureInfo.InvariantCulture)});
            if(data.Attempts.Count>Limit)data.Attempts.RemoveAt(0);
            if(persist){PlayerPrefs.SetString(storageKey,Serialize());PlayerPrefs.Save();}
        }
    }
}
