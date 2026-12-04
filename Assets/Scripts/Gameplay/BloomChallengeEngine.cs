using System;

namespace DesertBloom
{
    public enum BloomRunState { Idle,Countdown,Playing,Complete }
    public enum BloomJudgment { None,Ready,Travel,Wrong,Perfect,Good,Miss }
    public sealed class BloomRunResult
    {
        public int Score,Stars,Hits,Wrong,Misses,Perfect,Good,MaxCombo;
        public double Accuracy,Timing;
        public bool Completed;
        public string Grade,Advice;
    }
    // Pure game rules: the same chart and judgments are used for keyboard and serial input.
    public sealed class BloomChallengeEngine
    {
        const double TimingTolerance=1e-7; // Numerical tolerance only; 0.1 microseconds.
        public BloomRunState State {get;private set;}
        public BloomChart Chart {get;private set;}
        public BloomRunResult Result {get;private set;}
        public int Index {get;private set;}
        public int Hits {get;private set;}
        public int Misses {get;private set;}
        public int Wrong {get;private set;}
        public int Combo {get;private set;}
        public int MaxCombo {get;private set;}
        public int Perfect {get;private set;}
        public int Good {get;private set;}
        public int LastWrongNote {get;private set;}=-1;
        public int LastInputNote {get;private set;}=-1;
        public int LastExpectedNote {get;private set;}=-1;
        public event Action<BloomJudgment,int,int,double> Judged;
        public double Origin {get;private set;}
        public double FeedbackUntil {get;private set;}
        public BloomJudgment Judgment {get;private set;}
        public string Feedback {get;private set;}="Choose a level, then start.";
        double earned,timing;
        // Compatibility for presentation/readers: scored runs now follow a fixed timeline.
        public bool PendingMiss=>false;
        public double TimelineDelay=>0;
        public bool Active => State==BloomRunState.Countdown || State==BloomRunState.Playing;
        public int Expected => Chart!=null && Index<Chart.Song.Notes.Length?Chart.Song.Notes[Index]:-1;
        public double Due => Chart!=null && Index<Chart.Onsets.Length?Origin+TimelineDelay+Chart.Onsets[Index]:Origin;
        public bool IsInputWindowOpen(double gestureTime)=>State==BloomRunState.Playing && Expected>=0 && Math.Abs(gestureTime-Due)<=Chart.GoodWindow+TimingTolerance;
        public int Score => Chart==null?0:Math.Max(0,Math.Min(100,(int)Math.Round(earned/Chart.Song.Notes.Length)));
        public double Accuracy => Hits+Misses==0?0:100d*Hits/(Hits+Misses);
        public void Start(BloomChart chart,double now) {
            Chart=chart;Origin=now+3;Index=Hits=Misses=Wrong=Combo=MaxCombo=Perfect=Good=0;
            earned=timing=0;Result=null;State=BloomRunState.Countdown;LastWrongNote=LastInputNote=LastExpectedNote=-1;
            Show(BloomJudgment.Ready,"Get ready / start at key "+(Expected+1),now);
        }
        public void RebaseClock(double delta){if(Active){Origin+=delta;FeedbackUntil+=delta;}}
        public void Cancel(){State=BloomRunState.Idle;Result=null;Judgment=BloomJudgment.None;LastWrongNote=LastInputNote=LastExpectedNote=-1;Index=Hits=Misses=Wrong=Combo=MaxCombo=Perfect=Good=0;earned=timing=FeedbackUntil=0;Feedback="Choose a level, then start.";}
        void Show(BloomJudgment judgment,string text,double now){Judgment=judgment;Feedback=text;FeedbackUntil=now+1.15;Judged?.Invoke(judgment,LastInputNote,LastExpectedNote,now);}
        public void Tick(double now,double inputLag=0) {
            if(State==BloomRunState.Countdown && now>=Origin){State=BloomRunState.Playing;Show(BloomJudgment.Ready,"Go / play key "+(Expected+1),now);}
            if(State!=BloomRunState.Playing)return;
            while(Index<Chart.Song.Notes.Length && now>Due+Chart.GoodWindow+inputLag+TimingTolerance) {
                int missed=Expected;LastInputNote=-1;LastExpectedNote=missed;Misses++;Combo=0;
                Show(BloomJudgment.Miss,"Missed beat / keep following the music",now);
                Index++;
            }
            if(Index==Chart.Song.Notes.Length)Finish(true);
        }
        public BloomJudgment Submit(int note,double now,double arduinoOffset=0) {
            if(note<0 || note>6 || !Active || now<Origin-TimingTolerance)return BloomJudgment.None;
            // A late serial packet must be allowed through before judging its compensated arrival.
            // Countdown eligibility uses actual receive time in BloomApp, not scoring compensation.
            // A fresh first gesture after Go may compensate slightly before the opening beat.
            double judgedAt=Math.Max(Origin,now-arduinoOffset);
            Tick(now,arduinoOffset);
            if(State==BloomRunState.Countdown)return BloomJudgment.None;
            if(State!=BloomRunState.Playing)return BloomJudgment.None;
            LastInputNote=note;LastExpectedNote=Expected;
            double delta=judgedAt-Due;
            if(Math.Abs(delta)>Chart.GoodWindow+TimingTolerance){
                Show(BloomJudgment.Travel,"Follow the highlighted beat",now);return Judgment;
            }
            if(note!=Expected) {
                // Intermediate stable zones are normal while moving across an ultrasonic beam.
                // Non-target gestures provide feedback only; they do not change the score,
                // accuracy, combo, or current target. Only an expired target becomes a Miss.
                if(delta < -Chart.PerfectWindow-TimingTolerance){Show(BloomJudgment.Travel,"Move toward key "+(Expected+1)+" / travel has no penalty",now);return Judgment;}
                Wrong++;LastWrongNote=note;
                Show(BloomJudgment.Wrong,"Wrong key "+(note+1)+" / expected key "+(Expected+1),now);return Judgment;
            }
            double quality;
            if(Math.Abs(delta)<=Chart.PerfectWindow+TimingTolerance){Perfect++;quality=1;Show(BloomJudgment.Perfect,"Perfect / steady control!",now);}
            else {Good++;quality=.6;Show(BloomJudgment.Good,"Good / correct note: follow the pulse",now);}
            Hits++;Combo++;MaxCombo=Math.Max(MaxCombo,Combo);timing+=quality;earned+=100*quality;Index++;
            if(Index==Chart.Song.Notes.Length)Finish(true);
            return Judgment;
        }
        public void EndEarly(){if(!Active)return;Misses+=Chart.Song.Notes.Length-Index;Index=Chart.Song.Notes.Length;Finish(false);}
        void Finish(bool completed) {
            if(State==BloomRunState.Complete)return;
            State=BloomRunState.Complete;
            int stars=Score>=95 && Accuracy>=98?5:Score>=85 && Accuracy>=90?4:Score>=70?3:Score>=50?2:Score>0?1:0;
            string grade=stars==5?"S":stars==4?"A":stars==3?"B":stars==2?"C":stars==1?"D":"Keep practicing";
            string advice=Misses>0?"Follow the highlighted key and aim for the beat.":Wrong>0?"Check the highlighted number before pressing.":Good>Perfect?"Good control. Refine when you enter each zone.":"Excellent control. Try the next level!";
            if(!completed)advice="Run ended early. Finish the song to earn a completion rating.";
            else if(stars==5 && Chart.Song.Level==5)advice="Excellent! You mastered the full-range challenge.";
            Result=new BloomRunResult{Score=Score,Stars=completed?stars:0,Grade=completed?grade:"Run ended",Completed=completed,Hits=Hits,Wrong=Wrong,Misses=Misses,Perfect=Perfect,Good=Good,MaxCombo=MaxCombo,Accuracy=Accuracy,Timing=Hits==0?0:100*timing/Hits,Advice=advice};
        }
    }
}
