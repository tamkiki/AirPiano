using System;

namespace DesertBloom
{
    public enum BloomKeyState { Idle,Target,Correct,Wrong,Miss,Played }
    public sealed class BloomFeedback
    {
        readonly BloomKeyState[] states=new BloomKeyState[7];
        readonly double[] until=new double[7],since=new double[7];
        public BloomJudgment Judgment {get;private set;}
        public int Actual {get;private set;}=-1;
        public int Expected {get;private set;}=-1;
        public double BannerUntil {get;private set;}
        double cueHoldUntil=double.PositiveInfinity;
        public bool BannerActive(double now)=>now<BannerUntil;
        public bool FeedbackActive(double now)=>now<BannerUntil;
        public bool HoldsNextCue(double now)=>FeedbackActive(now) && now<cueHoldUntil && (Judgment==BloomJudgment.Perfect || Judgment==BloomJudgment.Good);
        public void LimitCueHoldUntil(double deadline){cueHoldUntil=deadline;}
        // Visual correction is independent of scoring: early keyboard mistakes can be shown without changing timing or score.
        public void WrongInput(int note,double now){if(note<0 || note>6)return;states[note]=BloomKeyState.Wrong;since[note]=now;until[note]=now+.55;}
        public void Clear(){Array.Clear(until,0,7);Judgment=BloomJudgment.None;BannerUntil=0;cueHoldUntil=double.PositiveInfinity;Actual=Expected=-1;}
        public void Apply(BloomJudgment judgment,int actual,int expected,double now,double duration=.35) {
            if(judgment==BloomJudgment.Ready || judgment==BloomJudgment.Travel || judgment==BloomJudgment.None)return;
            Judgment=judgment;Actual=actual;Expected=expected;cueHoldUntil=double.PositiveInfinity;BannerUntil=now+Math.Max(.09,Math.Min(.35,duration));
            int note=judgment==BloomJudgment.Miss?expected:actual;if(note<0 || note>6)return;
            states[note]=judgment==BloomJudgment.Wrong?BloomKeyState.Wrong:judgment==BloomJudgment.Miss?BloomKeyState.Miss:BloomKeyState.Correct;
            since[note]=now;until[note]=judgment==BloomJudgment.Wrong?now+.55:BannerUntil;
        }
        public void Played(int note,double now){if(note<0 || note>6 || until[note]>now && states[note]!=BloomKeyState.Played)return;states[note]=BloomKeyState.Played;since[note]=now;until[note]=now+.22;}
        public BloomKeyState State(int note,int target,double now) {
            if(HoldsNextCue(now))return until[note]>now?states[note]:BloomKeyState.Idle;
            if(until[note]>now) {
                if((states[note]==BloomKeyState.Wrong || states[note]==BloomKeyState.Miss) && note==target){
                    // A valid next cue always wins on a repeated key. The miss is
                    // acknowledged in red during the gap before that window opens.
                    return BloomKeyState.Target;
                }
                // A repeated target acknowledges the hit, then cues the next gesture before its beat.
                if(states[note]==BloomKeyState.Correct && note==target)return BloomKeyState.Target;
                return states[note];
            }
            return note==target?BloomKeyState.Target:BloomKeyState.Idle;
        }
    }
}
