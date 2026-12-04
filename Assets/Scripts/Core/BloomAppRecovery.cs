using System;
using UnityEngine;

namespace DesertBloom {
    public sealed partial class BloomApp {
        double lastDsp;
        bool audioRecovery;
        int focusReadyFrame;
        public bool FocusPaused {get;private set;}
        double pausedAt,resumeAt=-1;
        public double PerformanceTime=>FocusPaused?pausedAt:AudioSettings.dspTime;
        public string FocusPauseText=>resumeAt<0?"Game paused":"Resuming in "+Math.Max(1,(int)Math.Ceiling(resumeAt-AudioSettings.dspTime));
        public void CancelFocusPause(){FocusPaused=false;resumeAt=-1;}
        bool UpdateFocusPause(){
            if(!FocusPaused)return false;
            if(resumeAt<0 || AudioSettings.dspTime<resumeAt)return true;
            double now=AudioSettings.dspTime,pausedSeconds=now-pausedAt;
            // Reopening a nearly expired cue gives almost no time to react.
            // Put the current beat far enough ahead for its full hit window,
            // shifting following beats equally and preserving score/progress.
            double cueLead=Challenge.Engine.State==BloomRunState.Playing
                ?Math.Max(0,Challenge.Chart.GoodWindow-(Challenge.Engine.Due-pausedAt)):0;
            Challenge.Engine.RebaseClock(pausedSeconds+cueLead);
            // Recorded input and already accepted sound events only pause for
            // real elapsed time; cue preparation must not create negative offsets.
            takeOrigin+=pausedSeconds;
            foreach(var note in pending){
                bool attackAlreadyStarted=note.Due<=pausedAt;
                note.Start+=pausedSeconds;note.Due+=pausedSeconds;
                note.Scheduled=attackAlreadyStarted;
            }

            // Focus has already been stable throughout the resume countdown.
            // Accept a fresh key-down on the frame the pause overlay disappears.
            Feedback.Clear();CancelFocusPause();focusReadyFrame=Time.frameCount-1;
            lastDsp=AudioSettings.dspTime;Audio.ResumeListener();return false;
        }
        bool VerificationMode=>Array.Exists(Environment.GetCommandLineArgs(),a=>a=="-bloomVerify");
        bool KeyboardInputReady=>Time.frameCount>focusReadyFrame && (Application.isFocused || VerificationMode);
        void OnEnable(){AudioSettings.OnAudioConfigurationChanged+=AudioConfigurationChanged;}
        void OnDisable(){AudioSettings.OnAudioConfigurationChanged-=AudioConfigurationChanged;}
        void AudioConfigurationChanged(bool changed){audioRecovery=true;}
        void OnApplicationFocus(bool focused){HandleFocus(focused);}
        void OnApplicationPause(bool paused){HandleFocus(!paused);}
        public void HandleFocus(bool focused){
            if(UI!=null)UI.ReleaseTextFocus();
            focusReadyFrame=Time.frameCount+1;
            if(!focused && Challenge!=null && Challenge.Active){
                if(!FocusPaused){pausedAt=AudioSettings.dspTime;FocusPaused=true;Audio.Silence();}
                resumeAt=-1;
            }
            if(focused){
                RestoreDisplayQuality();if(Audio!=null)Audio.ResumeListener();
                if(FocusPaused && resumeAt<0)resumeAt=AudioSettings.dspTime+2;
            }
        }
        void RestoreDisplayQuality(){
            BloomDisplayQuality.Apply(SceneLayout);
        }
        // Configuration changes can invalidate scheduled voices or reset the DSP clock.
        // Recover scheduling only: never inject another note, score, or recording entry.
        public void RequestAudioRecovery(){audioRecovery=true;}
        void RecoverAudioIfNeeded(){
            if(!audioRecovery || Audio==null)return;audioRecovery=false;
            double now=AudioSettings.dspTime,shift=now<lastDsp-.05?now-lastDsp:0;
            Audio.Silence();Audio.ResumeListener();
            if(shift!=0){
                Challenge.Engine.RebaseClock(shift);takeOrigin+=shift;playbackEnd+=shift;
                foreach(var note in pending){note.Start+=shift;note.Due+=shift;}
                Feedback.Clear();
            }
            // The audio thread may have played an attack before Update retires its
            // visual event. Replaying overdue entries produces a second attack
            // after device changes or recording-software audio reconfiguration.
            // Retire those entries visually; only future attacks need rescheduling.
            foreach(var note in pending)note.Scheduled=note.Due<=now;
            lastDsp=now;
        }
    }
}
