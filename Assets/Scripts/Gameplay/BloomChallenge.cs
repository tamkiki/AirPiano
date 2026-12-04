using System;
using UnityEngine;

namespace DesertBloom
{
    public sealed class BloomChallenge : MonoBehaviour
    {
        [Min(1)] public float zoneWidthCm=10;
        [Min(.1f)] public float stableDetectionSeconds=.30f;
        [Min(.3f)] public float releaseAndReturnSeconds=.65f;
        [Range(0,.6f)] public float arduinoOffsetSeconds=.25f;
        public BloomChallengeEngine Engine {get;}=new BloomChallengeEngine();
        public BloomChart Chart {get;private set;}
        public BloomAttemptHistory History {get;private set;}
        public bool ResultsVisible {get;private set;}
        double resultShowAt;
        public bool ResultPresentationReady=>ResultsVisible && AudioSettings.dspTime>=resultShowAt;
        public bool NewBest {get;private set;}
        public bool Active => Engine.Active;
        public static readonly float[] Speeds={.75f,1f,1.25f,1.5f,2f};
        public float Speed {get;private set;}=1;
        int presentationFrame=-1;double presentationTime;
        public double PresentationTime {get{if(presentationFrame!=Time.frameCount){presentationFrame=Time.frameCount;presentationTime=app.PerformanceTime;}return presentationTime;}}
        public double CueLeadSeconds=>1.6/Speed;
        public int PreviewKey=>Active && !app.FocusPaused && Engine.Due-PresentationTime<=CueLeadSeconds && !app.Feedback.HoldsNextCue(PresentationTime)?Engine.Expected:-1;
        public int CueKey=>Active && !app.FocusPaused && Engine.IsInputWindowOpen(PresentationTime) && !app.Feedback.HoldsNextCue(PresentationTime)?Engine.Expected:-1;
        BloomApp app;
        int zone=-1;
        public int CurrentZone=>zone;
        bool handledResult,saveProgress;
        public BloomAirProfile Profile => new BloomAirProfile{ZoneWidthCm=zoneWidthCm,SettleSeconds=stableDetectionSeconds,RepeatSeconds=releaseAndReturnSeconds,ArduinoOffsetSeconds=arduinoOffsetSeconds};
        public void Initialize(BloomApp performance) {
            app=performance;
            Engine.Judged-=app.ReceiveJudgment;Engine.Judged+=app.ReceiveJudgment;
            saveProgress=!System.Array.Exists(System.Environment.GetCommandLineArgs(),a=>a=="-bloomVerify");
            History=new BloomAttemptHistory(saveProgress);
            RebuildChart();
        }
        public void RebuildChart(){Chart=new BloomChart(app.SelectedSong,Profile,Speed);app.RequestSoundWarmup();}
        public bool SetSpeed(float speed){if(Active || ResultsVisible || app.Replay || Array.IndexOf(Speeds,speed)<0)return false;Speed=speed;RebuildChart();return true;}
        public void CycleSpeed(){int index=Array.IndexOf(Speeds,Speed);SetSpeed(Speeds[(index+1)%Speeds.Length]);}
        string Key(BloomSong song,string suffix)=>"DesertBloom.Score100.v1."+song.ScoreVersion+"."+song.Id+(Speed==1?"":".speed"+Mathf.RoundToInt(Speed*100))+"."+suffix;
        public int BestScore(int level)=>BestScore(BloomSongs.All[level-1]);
        public int BestStars(int level)=>BestStars(BloomSongs.All[level-1]);
        public int BestScore(BloomSong song)=>PlayerPrefs.GetInt(Key(song,"score"),0);
        public int BestStars(BloomSong song)=>PlayerPrefs.GetInt(Key(song,"stars"),0);
        public void StartRun() {
            if(Active || !app.SelectedSong.Available)return;
            if(app.UI!=null)app.UI.EnterGameModeForRun();
            app.PreserveFreeTakeForRun();app.NewTake();app.UseSongScale();
            RebuildChart();app.EnsureSongSoundReady();handledResult=false;ResultsVisible=NewBest=false;
            Engine.Start(Chart,AudioSettings.dspTime);
        }
        bool CountdownOnly=>Engine.State==BloomRunState.Countdown && app.PerformanceTime<Engine.Origin;
        public void EndRun(){if(CountdownOnly){Cancel();return;}Engine.EndEarly();HandleResult();}
        public void Cancel(){bool countdownOnly=CountdownOnly;app.CancelFocusPause();if(Active && !countdownOnly){Engine.EndEarly();HandleResult();}Engine.Cancel();ResultsVisible=false;handledResult=false;if(app!=null)app.Feedback.Clear();}
        public void HideResults(){ResultsVisible=false;}
        public void UpdateZone(int note){zone=note;}
        public bool Submit(int note,double now,bool fromArduino) {
            if(app.FocusPaused)return false;
            if(ResultsVisible)return false;
            if(!Active)return true;
            if(Engine.State==BloomRunState.Countdown && now<Engine.Origin){Engine.Submit(note,now);return false;}
            var judgment=Engine.Submit(note,now,fromArduino?arduinoOffsetSeconds:0);
            HandleResult();return judgment==BloomJudgment.Wrong || judgment==BloomJudgment.Perfect || judgment==BloomJudgment.Good;
        }
        public void CycleOffset(){
            if(Active)return;
            float[] steps={0,.15f,.25f,.35f,.45f};int current=-1;
            for(int i=0;i<steps.Length;i++)if(Mathf.Abs(arduinoOffsetSeconds-steps[i])<.01f)current=i;
            arduinoOffsetSeconds=steps[(current+1)%steps.Length];
        }
        public void Advance(double now,bool fromArduino=false) {
            if(!Active || app.FocusPaused)return;
            Engine.Tick(now,fromArduino || app.Serial.InputReady?arduinoOffsetSeconds:0);
            HandleResult();
        }
        void Update(){Advance(AudioSettings.dspTime);}
        void HandleResult() {
            if(handledResult || Engine.State!=BloomRunState.Complete)return;
            handledResult=true;ResultsVisible=true;
            var result=Engine.Result;
            resultShowAt=AudioSettings.dspTime+(result.Completed?.35:0);
            History.Add(Chart.Song,Speed,result);
            NewBest=result.Completed && result.Score>BestScore(Chart.Song);
            if(saveProgress && result.Completed) {
                var song=Chart.Song;
                PlayerPrefs.SetInt(Key(song,"score"),Mathf.Max(BestScore(song),result.Score));
                PlayerPrefs.SetInt(Key(song,"stars"),Mathf.Max(BestStars(song),result.Stars));
                PlayerPrefs.Save();
            }
        }
    }
}
