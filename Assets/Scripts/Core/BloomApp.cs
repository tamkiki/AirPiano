using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace DesertBloom
{
    public sealed partial class BloomApp : MonoBehaviour
    {
        public sealed class FallingPetal { public int Note; public Vector2 Start; public float Progress,Life=1,Phase; public bool Landed; public double StartedAt; }
        public readonly List<FallingPetal> Falling=new List<FallingPetal>(7);
        public readonly float[] Glow=new float[7],Open=new float[7];
        public readonly float[][] Attached=new float[7][], Regrow=new float[7][];
        readonly int[] nextPetal=new int[7];
        readonly KeyCode[] letters={KeyCode.A,KeyCode.S,KeyCode.D,KeyCode.F,KeyCode.G,KeyCode.H,KeyCode.J};
        public BloomAudio Audio {get;private set;}
        public ArduinoInput Serial {get;private set;}
        public BloomChallenge Challenge {get;private set;}
        public int SelectedSongIndex {get;private set;}
        public BloomSong SelectedSong => BloomSongs.All[SelectedSongIndex];
        public float Clock {get;private set;}
        public int Scale {get;private set;}
        public int GuideStep {get;private set;}
        public int TriggerCount {get;private set;}
        public int SoundedCount {get;private set;}
        public int LastSoundedKey=>lastSoundedKey;
        public int LastSoundedPitch=>lastSoundedPitch;
        public bool Preset528 => false;
        public bool Harmony {get=>false;set{}} // Compatibility: accompaniment is permanently disabled.
        public bool Guide=true;
        public BloomInstrument Instrument {get;private set;}
        public bool Mixed {get;private set;}
        public Vector4 MixLevels {get;private set;}=new Vector4(.65f,.45f,.55f,0);
        public void SetInstrument(BloomInstrument instrument) {
            Instrument=(BloomInstrument)Mathf.Clamp((int)instrument,0,2);
            Mixed=false;RefreshPendingSound();
        }
        public void SetMixEnabled(bool enabled){Mixed=enabled;RefreshPendingSound();}
        public void SetMixLevel(int index,float value){var levels=MixLevels;levels[Mathf.Clamp(index,0,2)]=Mathf.Clamp01(value);MixLevels=levels;Mixed=true;RefreshPendingSound();}
        public void SetReverb(float value){Reverb=0;if(Audio!=null)Audio.SetReverb(0);RefreshPendingSound();}
        public void UseOriginalSound(){SetMixEnabled(false);SetHarmony(false);SetReverb(0);}
        void RefreshPendingSound(){foreach(var note in pending)if(!note.Scheduled && (note.Source==NoteSource.Demo || note.Source==NoteSource.Preview)){var settings=note.Settings;settings.Instrument=Instrument;settings.Mixed=note.Source==NoteSource.Demo?false:Mixed;settings.MixLevels=MixLevels;settings.Reverb=0;note.Settings=settings;}if(Mixed && MixLevels.x+MixLevels.y+MixLevels.z<=.001f)Audio.StopHarmony();RequestSoundWarmup();}
        public bool Replay {get;private set;}
        public bool Demo {get;private set;}
        public bool TakeReplay => Replay && !Demo;
        public BloomGuidancePhrase GuidancePhrase {get;private set;}
        public BloomFeedback Feedback {get;}=new BloomFeedback();
        public int RecordedCount => recording.Count;
        public int PendingCount => pending.Count;
        int feedbackPitch,lastSoundedPitch,lastSoundedKey=-1;
        public void SetHarmony(bool unused) {if(Audio!=null)Audio.StopHarmony();}
        public event System.Action<SoundedNote> NoteSounded;
        public enum NoteSource { Live, Demo, Take, Preview, Warmup }
        public struct SoundSettings {
            public BloomInstrument Instrument;
            public bool Mixed;
            public Vector4 MixLevels;
            public int MelodyPitch;
            public bool CustomPitch;
            public bool MelodyLine;
            public int Scale;
            public bool Tuning,Harmony;
            public float Reverb;
            public int HarmonyRoot,SongIndex;
            public bool ArrangedChord;
            public int ChordBass;
            public bool HarmonyAttack,RewardFlower;
            public float NoteSeconds;
        }
        public struct SoundedNote {
            public int Note;
            public SoundSettings Settings;
            public NoteSource Source;
            public double DspTime;
        }
        public struct RecordedNote {
            public int Note;
            public double Offset;
            public SoundSettings Settings;
        }
        sealed class PendingNote {
            public int Note,GuideIndex;
            public SoundSettings Settings;
            public NoteSource Source;
            public double Start,Due;
            public bool Started,Scheduled;
        }
        readonly List<RecordedNote> recording=new List<RecordedNote>();
        List<RecordedNote> freeTakeBackup;bool freeTakeNewOnInput;
        readonly List<PendingNote> pending=new List<PendingNote>();
        double takeOrigin,playbackEnd;
        bool newTakeOnInput;
        bool guideBeforeDemo;int guideStepBeforeDemo;
        public IReadOnlyList<RecordedNote> RecordedNotes => recording;
        public float Reverb=0;
        string readout="";
        public string Readout => readout;
        public BloomUI UI {get;private set;}
        public BloomViewport Viewport {get;private set;}

        [HideInInspector] public AirPianoSceneLayout SceneLayout;
        public Vector2 FlowerPosition(int i) => SceneLayout!=null && SceneLayout.Flowers!=null?SceneLayout.Flowers.DesignFlowerPosition(i):new Vector2(BloomData.KeyX(i),720*BloomData.Y[i]+Mathf.Sin(Clock*.9f+i*.85f)*7);
        void Awake() {
            if(SceneLayout==null)throw new System.InvalidOperationException("Open an authored AirPiano scene");
            Application.targetFrameRate=60;Application.runInBackground=true;
            BloomCatalog.Initialize();
            SelectedSongIndex=System.Array.FindIndex(BloomSongs.All,s=>s.Id=="happy-birthday");
            if(SelectedSongIndex<0)SelectedSongIndex=0;
            for(int i=0;i<7;i++){Open[i]=.45f;Attached[i]=new float[BloomData.Petals[i]];Regrow[i]=new float[BloomData.Petals[i]];for(int j=0;j<Attached[i].Length;j++)Attached[i][j]=1;}
            Audio=SceneLayout.AudioManager; Audio.Initialize();UseOriginalSound();
            Serial=SceneLayout.ArduinoManager; Serial.Note=i=>TriggerNote(i,true,AudioSettings.dspTime-Serial.NoteAgeSeconds);
            Challenge=SceneLayout.GameModeManager;Challenge.Initialize(this);
            Serial.Zone=Challenge.UpdateZone;
            UseSongScale();
            RestoreDisplayQuality();
            WarmFreeSounds();
            BindPresentation();

        }
        SoundSettings CaptureSettings(int step) {
            step=Mathf.Clamp(step,0,SelectedSong.Notes.Length-1);
            bool custom=SelectedSong.Semitones!=null && (Guide || Challenge.Active || Demo);
            var settings=new SoundSettings{Instrument=Instrument,Mixed=Mixed,MixLevels=MixLevels,MelodyLine=Guide || Challenge.Active || Demo,Scale=Scale,Tuning=Preset528,Harmony=Harmony,Reverb=Reverb,CustomPitch=custom,MelodyPitch=custom?SelectedSong.Semitones[step]:BloomData.Intervals[Scale][SelectedSong.Notes[step]],
                SongIndex=SelectedSongIndex,HarmonyRoot=0,HarmonyAttack=false,RewardFlower=true,
                NoteSeconds=custom?SongNoteSeconds(step):1.1f};

            return settings;
        }
        public void ReceiveJudgment(BloomJudgment judgment,int actual,int expected,double now){
            if(judgment!=BloomJudgment.None && judgment!=BloomJudgment.Ready && judgment!=BloomJudgment.Travel){int step=Mathf.Clamp(Challenge.Engine.Index,0,SelectedSong.Notes.Length-1);feedbackPitch=SelectedSong.Pitch(actual>=0?actual:expected,step);}
            double duration=.35;
            if(Challenge.Active){
                int index=Challenge.Engine.Index;var onsets=Challenge.Chart.Onsets;
                // Keep acknowledgement separate from the next cue without hiding fast beats.
                if(judgment==BloomJudgment.Perfect || judgment==BloomJudgment.Good)duration=index+1<onsets.Length?System.Math.Min(.10/Challenge.Speed,(onsets[index+1]-onsets[index])*.20):.10/Challenge.Speed;
                else if(judgment==BloomJudgment.Wrong)duration=.18;
                else if(judgment==BloomJudgment.Miss)duration=.22;
            }
            Feedback.Apply(judgment,actual,expected,now,duration);
            if(Challenge.Active && (judgment==BloomJudgment.Perfect || judgment==BloomJudgment.Good)){
                int next=Challenge.Engine.Index+1;
                if(next<Challenge.Chart.Onsets.Length)
                    Feedback.LimitCueHoldUntil(Challenge.Engine.Origin+Challenge.Chart.Onsets[next]-Challenge.Chart.GoodWindow);
            }
        }
        // Every input path shares this gate. Countdown gestures are discarded, never queued.
        public bool LiveInputAllowed=>!Replay && !FocusPaused && (Challenge==null || !Challenge.ResultsVisible && !(Challenge.Engine.State==BloomRunState.Countdown && AudioSettings.dspTime<Challenge.Engine.Origin));
        public void TriggerNote(int note,bool fromArduino=false,double receivedAt=double.NaN) {
            if(fromArduino && UI!=null && UI.KeyboardCaptured)return;
            if(note<0 || note>6 || !SelectedSong.Available)return;
            if(!LiveInputAllowed)return;
            // Reject packets actually received during the countdown, independently of score offset.
            if(fromArduino && Challenge!=null && Challenge.Active && !double.IsNaN(receivedAt) && receivedAt<Challenge.Engine.Origin)return;
            double now=AudioSettings.dspTime;
            if(Challenge!=null)Challenge.Advance(now,fromArduino);
            if(Challenge!=null && Challenge.ResultsVisible)return;
            if(UI!=null)UI.PulseKey(note);
            bool inChallenge=Challenge!=null && Challenge.Active;
            int step=inChallenge?Challenge.Engine.Index:GuideStep;
            int expected=inChallenge?Challenge.Engine.Expected:SelectedSong.Notes[GuideStep];
            var settings=CaptureSettings(step);
            if(UI!=null && UI.GameModeSelected && !inChallenge && !TakeReplay){
                settings.CustomPitch=false;settings.MelodyPitch=BloomData.Intervals[Scale][note];settings.RewardFlower=true;settings.MelodyLine=false;
                Feedback.Played(note,now);QueueNote(note,settings,now,NoteSource.Warmup);return;
            }
            settings.MelodyPitch=settings.CustomPitch?SelectedSong.Pitch(note,step):BloomData.Intervals[Scale][note];
            if(Challenge!=null && !Challenge.Submit(note,now,fromArduino)){
                if(inChallenge && Challenge.Engine.State==BloomRunState.Playing && note!=expected && !fromArduino)Feedback.WrongInput(note,now);
                // Out-of-window input does not replay the target melody or enter the take.
                return;
            }
            {
                bool correct=!inChallenge && !Guide || note==expected;
                settings.RewardFlower=correct;
                if(!correct){settings.HarmonyAttack=false;}
                if(!inChallenge && Guide){feedbackPitch=settings.MelodyPitch;Feedback.Apply(correct?BloomJudgment.Perfect:BloomJudgment.Wrong,note,expected,now);}
                else if(!inChallenge)Feedback.Played(note,now);
                if(newTakeOnInput){recording.Clear();newTakeOnInput=false;}
                if(recording.Count==0)takeOrigin=now;
                recording.Add(new RecordedNote{Note=note,Offset=now-takeOrigin,Settings=settings});
                if(Guide && note==SelectedSong.Notes[GuideStep])GuideStep=(GuideStep+1)%SelectedSong.Notes.Length;
            }
            QueueNote(note,settings,now,NoteSource.Live);
        }
        void QueueNote(int note,SoundSettings settings,double start,NoteSource source,int guideIndex=-1) {
            settings.Harmony=false;settings.HarmonyAttack=false;settings.ArrangedChord=false;settings.Reverb=0; // Also sanitize older recorded takes.
            TriggerCount++;
            var pendingNote=new PendingNote{Note=note,Settings=settings,Start=start,Due=start+.015,Source=source,GuideIndex=guideIndex};
            pending.Add(pendingNote);
            if(start<=AudioSettings.dspTime){pendingNote.Started=true;StartVisual(pendingNote);pendingNote.Scheduled=true;ScheduleSound(pendingNote);}
        }
        void ApplyRecordedSettings(SoundSettings settings) {
            Instrument=settings.Instrument;
            Mixed=settings.Mixed;MixLevels=settings.MixLevels;
            Scale=settings.Scale;Harmony=settings.Harmony;
            Reverb=0;Audio.SetReverb(0);
        }
        void StartVisual(PendingNote note) {
            int index=note.Note;
            if(note.Source==NoteSource.Take)ApplyRecordedSettings(note.Settings);
            if(note.Source==NoteSource.Demo)GuideStep=note.GuideIndex>=0?note.GuideIndex:GuideStep;
            if(!note.Settings.RewardFlower)return;
            Glow[index]=1;Open[index]=Mathf.Min(1.2f,Open[index]+.45f);
        }
        void ScheduleSound(PendingNote note) {
            int index=note.Note;var settings=note.Settings;
            int semi=settings.MelodyPitch;
            float sum=settings.Mixed?settings.MixLevels.x+settings.MixLevels.y+settings.MixLevels.z:1;
            double at=note.Due;
            Audio.BeginMelodyNote(semi,at,settings.MelodyLine);
            for(int i=0;i<3;i++) {
                float weight=settings.Mixed?(sum>.001f?settings.MixLevels[i]/sum:0):(i==(int)settings.Instrument?1:0);
                if(weight<=0)continue;
                note.Due=System.Math.Max(note.Due,Audio.ToneAt(semi,settings.Tuning,at,.88f*weight,(index/6f-.5f)*.65f,settings.NoteSeconds,false,(BloomInstrument)i));
            }
        }
        void LandNote(PendingNote note) {
            int index=note.Note;var settings=note.Settings;
            lastSoundedKey=index;lastSoundedPitch=settings.MelodyPitch;
            SoundedCount++;
            if(settings.RewardFlower){Glow[index]=1;Open[index]=1.12f;}
            if(note.Source==NoteSource.Demo || note.Source==NoteSource.Take){Feedback.Played(index,AudioSettings.dspTime);if(UI!=null)UI.PulseKey(index);}
            readout=BloomData.PitchName(settings.MelodyPitch)+" / "+(settings.Mixed?"Instrument mix":BloomInstruments.Names[(int)settings.Instrument])+" / "+BloomData.Frequency(settings.MelodyPitch).ToString("F1")+" Hz";
            NoteSounded?.Invoke(new SoundedNote{Note=index,Settings=settings,Source=note.Source,DspTime=note.Due});
        }
        public void SetScale(int index) {
            if(Challenge!=null && Challenge.Active)Challenge.Cancel();
            Scale=Mathf.Clamp(index,0,BloomData.Intervals.Length-1);
            Guide=false;
            if(Replay)StopPlayback();
            readout=BloomData.ScaleNames[Scale];
        }
        // Compatibility for old verification callers; there is one fixed tuning now.
        public void SetTuning(bool unused) { }
        public void SetGuide(bool enabled){if(Challenge.Active)return;if(Replay)StopPlayback();Guide=enabled;if(enabled)UseSongScale();}
        public void UseSongScale(){Scale=BloomSongs.MajorScale;}
        public void SelectSong(int index,bool freeSelection=false) {
            if(Challenge.Active)return;
            if(!freeSelection && UI!=null && !UI.GameModeSelected)PreserveFreeTakeForRun();
            Challenge.Cancel();StopPlayback();bool practice=Guide;SelectedSongIndex=Mathf.Clamp(index,0,BloomSongs.All.Length-1);GuideStep=0;Guide=freeSelection?practice:true;
            UseSongScale();Challenge.RebuildChart();if(freeSelection)ResumeRecordingClock();else newTakeOnInput=true;
            readout="Level "+SelectedSong.Level+" / "+SelectedSong.Title;
            if(UI!=null)UI.NotifySongSelected(freeSelection);
        }
        public bool KeyUsed(int note)=>TakeReplay || SelectedSong.Semitones==null || !(Guide || Challenge.Active || Demo) || System.Array.IndexOf(SelectedSong.Notes,note)>=0;
        public string KeyLabel(int note){
            if(TakeReplay && note==lastSoundedKey)return BloomData.PitchName(lastSoundedPitch);
            if(SelectedSong.Semitones==null || !(Guide || Challenge.Active || Demo))return BloomData.Notes[Scale][note];
            if(Feedback.FeedbackActive(AudioSettings.dspTime) && note==(Feedback.Judgment==BloomJudgment.Miss?Feedback.Expected:Feedback.Actual))return BloomData.PitchName(feedbackPitch);
            if(Replay && note==lastSoundedKey)return BloomData.PitchName(lastSoundedPitch);
            int step=Challenge.Active?Challenge.Engine.Index:GuideStep;return BloomData.PitchName(SelectedSong.Pitch(note,step));
        }
        public void StartDemo() {
            if(!Challenge.Active)EnsureGuidanceSoundReady();
            if(!SelectedSong.Available || Challenge.Active || TakeReplay)return;
            if(Demo){StopPlayback();return;}
            guideBeforeDemo=Guide;guideStepBeforeDemo=GuideStep;
            Challenge.Cancel();UseSongScale();Challenge.RebuildChart();
            StopPlayback();Replay=Demo=true;Guide=true;GuideStep=0;
            GuidancePhrase=new BloomGuidancePhrase(SelectedSong);
            playbackEnd=QueueSongPass(NoteSource.Demo,AudioSettings.dspTime+.12);
            readout=SelectedSong.Title+" / song demo";
        }
        public void AuditionSound() {
            Challenge.Cancel();StopPlayback();double origin=AudioSettings.dspTime+.08;
            int[] pitches={0,4,7,12};
            for(int i=0;i<pitches.Length;i++)QueueNote(i,new SoundSettings{Instrument=Instrument,Mixed=Mixed,MixLevels=MixLevels,MelodyPitch=pitches[i],CustomPitch=true,MelodyLine=true,Reverb=Reverb,NoteSeconds=1.8f,RewardFlower=false},origin+i*.48,NoteSource.Preview);
            readout="Sound preview / "+(Mixed?"instrument mix":BloomInstruments.Names[(int)Instrument]);
        }
        double QueueSongPass(NoteSource source,double origin) {
            for(int i=0;i<SelectedSong.Notes.Length;i++) {
                var settings=CaptureSettings(i);settings.NoteSeconds=(float)GuidancePhrase.Durations[i];settings.MelodyLine=true;settings.Mixed=false;settings.Reverb=0;
                QueueNote(SelectedSong.Notes[i],settings,origin+GuidancePhrase.Onsets[i],source,i);
            }
            return origin+GuidancePhrase.Duration+.15;
        }
        public bool StartReplay() {
            if(Challenge.Active)return false;
            if(recording.Count==0){readout="Play some notes first, then replay your performance.";return false;}
            Challenge.Cancel();
            StopPlayback();Replay=true;Demo=false;
            double origin=AudioSettings.dspTime+.12;
            foreach(var note in recording)QueueNote(note.Note,note.Settings,origin+note.Offset,NoteSource.Take);
            playbackEnd=0;foreach(var note in pending)playbackEnd=System.Math.Max(playbackEnd,note.Due+.4);
            readout="Replaying your performance / "+recording.Count+" notes";
            return true;
        }
        public void StopPlayback(bool resetDemoGuide=true) {
            bool wasDemo=Demo;
            bool wasTake=TakeReplay;

            Replay=Demo=false;pending.Clear();Falling.Clear();Audio.Silence();Feedback.Clear();
            if(wasDemo && resetDemoGuide){Guide=guideBeforeDemo;GuideStep=guideStepBeforeDemo;readout="Guidance stopped";}
            if(wasTake || wasDemo)ResumeRecordingClock();
        }
        public void NewTake() {
            ResetPerformance();recording.Clear();newTakeOnInput=false;
            readout="New performance / recording your next notes.";
        }
        public void PreserveFreeTakeForRun(){if(freeTakeBackup!=null)return;freeTakeBackup=new List<RecordedNote>(recording);freeTakeNewOnInput=newTakeOnInput;}
        public void RestoreFreeTakeAfterRun(){
            if(freeTakeBackup==null)return;
            recording.Clear();recording.AddRange(freeTakeBackup);freeTakeBackup=null;newTakeOnInput=freeTakeNewOnInput;
            // Time spent in Game Mode is not a silent gap in the free performance.
            ResumeRecordingClock();
        }
        void ResumeRecordingClock(){takeOrigin=AudioSettings.dspTime-(recording.Count>0?recording[recording.Count-1].Offset+.25:0);}
        public void ResetPerformance() {
            if(Challenge!=null)Challenge.Cancel();
            StopPlayback();GuideStep=0;
            for(int i=0;i<7;i++){Glow[i]=0;Open[i]=.45f;for(int j=0;j<Attached[i].Length;j++){Attached[i][j]=1;Regrow[i][j]=0;}}
            readout="";
        }
        void Update() {
            if(UpdateFocusPause())return;
            RecoverAudioIfNeeded();
            float dt=Time.unscaledDeltaTime;Clock+=dt;
            if(UI!=null && Input.GetKeyDown(KeyCode.Escape))UI.DismissMenus();
            bool shortcut=Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl)
                || Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt)
                || Input.GetKey(KeyCode.LeftCommand) || Input.GetKey(KeyCode.RightCommand)
                || Input.GetKey(KeyCode.LeftWindows) || Input.GetKey(KeyCode.RightWindows);
            if(KeyboardInputReady && !shortcut && (UI==null || !UI.KeyboardCaptured)) {
                for(int i=0;i<7;i++)if(Input.GetKeyDown(letters[i]) || Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha1+i)) || Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad1+i)))TriggerNote(i);
                if(Input.GetKeyDown(KeyCode.Space)){if(Replay)StopPlayback();else StartReplay();}
                if(Input.GetKeyDown(KeyCode.P)){if(UI!=null)UI.ListenToSong();else if(Demo)StopPlayback();else StartDemo();}
                if(Input.GetKeyDown(KeyCode.R))ResetPerformance();
                if(Input.GetKeyDown(KeyCode.Return)){if(UI!=null)UI.PrimaryAction();else if(Challenge.Active)Challenge.EndRun();else Challenge.StartRun();}
            }
            for(int i=0;i<7;i++){Glow[i]=Mathf.MoveTowards(Glow[i],0,dt*.7f);Open[i]=Mathf.Lerp(Open[i],.42f,Mathf.Min(1,dt*.5f));for(int j=0;j<Attached[i].Length;j++){if(Regrow[i][j]>0)Regrow[i][j]-=dt;else Attached[i][j]=Mathf.Min(1,Attached[i][j]+dt*.72f);}}
            double now=AudioSettings.dspTime;
            lastDsp=now;
            for(int i=0;i<pending.Count;) {
                var note=pending[i];
                if(!note.Started && now>=note.Start){note.Started=true;StartVisual(note);}
                // Demonstrations know their future notes: leave room for a cold sample render.
                if(!note.Scheduled && now+(note.Source==NoteSource.Demo?.35:.1)>=note.Due){note.Scheduled=true;ScheduleSound(note);}
                if(now>=note.Due){LandNote(note);pending.RemoveAt(i);}else i++;
            }
            for(int i=Falling.Count-1;i>=0;i--) {
                var petal=Falling[i];petal.Progress=Mathf.Clamp01((float)((now-petal.StartedAt)/.85));
                if(petal.Progress>=1){petal.Landed=true;petal.Life-=dt*.54f;}
                if(petal.Life<=0)Falling.RemoveAt(i);
            }
            if(Replay && now>=playbackEnd && pending.Count==0){bool wasDemo=Demo;Replay=Demo=false;if(wasDemo){Guide=guideBeforeDemo;GuideStep=guideStepBeforeDemo;readout="Guidance finished";}ResumeRecordingClock();}
        }
    }
}
