using System.Collections.Generic;
using UnityEngine;

namespace DesertBloom
{
    public sealed class BloomAudio : MonoBehaviour
    {
        readonly Dictionary<int, AudioClip> clips = new Dictionary<int, AudioClip>();
        readonly List<AudioSource> voices = new List<AudioSource>();
        sealed class VoiceEnvelope {public AudioSource Source;public BloomVoiceRelease Envelope;public bool Melody,Fading;public int Pitch;public BloomInstrument Instrument;public double Start,FadeStart,FadeEnd;public float Gain;}
        readonly List<VoiceEnvelope> envelopes=new List<VoiceEnvelope>();
        public void BeginMelodyNote(int pitch,double at,bool singleLine) {
            foreach(var voice in envelopes)if(voice.Melody && !voice.Fading && voice.Start<at-.0001 && (singleLine || voice.Pitch==pitch)) {
                Release(voice,at,.018);
            }
        }
        readonly HashSet<AudioSource> harmonyVoices=new HashSet<AudioSource>();
        public void StopHarmony(){
            double now=AudioSettings.dspTime;
            foreach(var voice in envelopes)if(harmonyVoices.Contains(voice.Source)){
                if(voice.Start>now || !voice.Source.isPlaying){voice.Source.Stop();voice.Fading=voice.Melody=false;}
                else Release(voice,now,.018);
            }
            harmonyVoices.Clear();
        }
        public void BeginHarmonyChord(double at){
            foreach(var voice in envelopes)if(harmonyVoices.Contains(voice.Source) && !voice.Fading){
                if(voice.Start>=at){voice.Source.Stop();voice.Melody=voice.Fading=false;harmonyVoices.Remove(voice.Source);}
                else Release(voice,at,.018);
            }
        }
        public int ActiveHarmonyVoices {get{int count=0;foreach(var voice in harmonyVoices)if(voice.isPlaying)count++;return count;}}
        int next;
        readonly BloomSampleBank recorded=new BloomSampleBank();
        public int SampleCount(BloomInstrument instrument)=>instrument==BloomInstrument.Piano?piano.Count:recorded.Count(instrument);
        public int Played { get; private set; }
        public float LastFrequency { get; private set; }
        public float Energy { get; private set; }
        public string Diagnostics() {
            int playing=0;float peak=0;var data=new float[1024];
            foreach(var voice in voices){if(voice.isPlaying)playing++;voice.GetOutputData(data,0);foreach(float value in data)peak=Mathf.Max(peak,Mathf.Abs(value));}
            return "dsp="+AudioSettings.dspTime+" playing="+playing+" sourcePeak="+peak+" listenerVolume="+AudioListener.volume+" paused="+AudioListener.pause+" enabled="+GetComponent<AudioListener>().enabled+" active="+voices[0].gameObject.activeInHierarchy;
        }
        public void Initialize()
        {
            if(GetComponent<AudioListener>()==null)gameObject.AddComponent<AudioListener>();
            var host=new GameObject("Voice Pool");host.transform.SetParent(transform,false);host.SetActive(false);
            for (int i=0;i<128;i++) {
                var node=new GameObject("Note voice "+i);node.transform.SetParent(host.transform,false);
                var s=node.AddComponent<AudioSource>();s.playOnAwake=false;s.spatialBlend=0;s.ignoreListenerPause=true;
                var envelope=node.AddComponent<BloomVoiceRelease>();envelope.ResetEnvelope(AudioSettings.outputSampleRate);
                voices.Add(s);envelopes.Add(new VoiceEnvelope{Source=s,Envelope=envelope});
            }
            foreach(var effect in GetComponentsInChildren<AudioReverbFilter>(true))effect.enabled=false;
            LoadPiano();
            recorded.Load();
            SetReverb(0);
            host.SetActive(true);
        }
        public void SetReverb(float amount) { } // Compatibility only: playback is always dry.
        sealed class PianoSample { public float[] Data; public int Rate,Attack; public float RootHz,Peak; }
        readonly List<PianoSample> piano=new List<PianoSample>();
        public int PianoSampleCount => piano.Count;
        public int MelodyPlayed {get;private set;}
        public int HarmonyPlayed {get;private set;}
        public event System.Action<int,bool,double,float,float,bool> VoiceScheduled;
        void LoadPiano() {
            string[] names={"C3","Ds3","Fs3","A3","C4","Ds4","Fs4","A4","C5"};
            int[] midi={48,51,54,57,60,63,66,69,72};
            for(int n=0;n<names.Length;n++) {
                var clip=Resources.Load<AudioClip>("Piano/"+names[n]);
                if(clip==null)throw new System.InvalidOperationException("Missing recorded piano sample: "+names[n]);
                clip.LoadAudioData();var raw=new float[clip.samples*clip.channels];
                if(!clip.GetData(raw,0))throw new System.InvalidOperationException("Piano sample must decompress on load: "+names[n]);
                var data=new float[clip.samples];float peak=0;
                for(int i=0;i<data.Length;i++){for(int c=0;c<clip.channels;c++)data[i]+=raw[i*clip.channels+c]/clip.channels;peak=Mathf.Max(peak,Mathf.Abs(data[i]));}
                int attack=0;while(attack<data.Length-1 && Mathf.Abs(data[attack])<peak*.012f)attack++;
                piano.Add(new PianoSample{Data=data,Rate=clip.frequency,Attack=Mathf.Max(0,attack-64),Peak=Mathf.Max(.001f,peak),RootHz=BloomTuning.Root("Piano/"+names[n],440*Mathf.Pow(2,(midi[n]-69)/12f))});
            }
        }
        public void Tone(int semitone, bool tuning, float gain=.8f, float delay=0, float pan=0)
        {
            ToneAt(semitone,tuning,AudioSettings.dspTime+.06+delay,gain,pan);
        }
        public BloomInstrument LastInstrument {get;private set;}
        public double ToneAt(int semitone,bool tuning,double at,float gain=.8f,float pan=0,float duration=1.1f,bool accompaniment=false,BloomInstrument instrument=BloomInstrument.Piano)
        {
            if(accompaniment)return at;
            var clip=PrepareTone(semitone,tuning,duration,instrument);
            int slot=next++ % voices.Count;var source=voices[slot];source.Stop();source.clip=clip;source.volume=gain;source.panStereo=pan;
            envelopes[slot].Envelope.ResetEnvelope(AudioSettings.outputSampleRate);
            harmonyVoices.Remove(source);if(accompaniment)harmonyVoices.Add(source);
            double actualStart=System.Math.Max(at,AudioSettings.dspTime+.005);source.PlayScheduled(actualStart);
            var voiceState=envelopes[slot];voiceState.Melody=!accompaniment;voiceState.Fading=false;voiceState.Pitch=semitone;voiceState.Instrument=instrument;voiceState.Start=actualStart;
            Played++;if(accompaniment)HarmonyPlayed++;else{MelodyPlayed++;Energy=Mathf.Min(1,Energy+.3f*gain);}
            LastInstrument=instrument;LastFrequency=BloomData.Frequency(semitone,tuning);VoiceScheduled?.Invoke(semitone,tuning,actualStart,gain,duration,accompaniment);
            return actualStart;
        }
        public AudioClip PrepareTone(int semitone,bool tuning,float duration,BloomInstrument instrument){
            duration=Mathf.Clamp(duration,.06f,3.8f);
            int lengthId=Mathf.RoundToInt(duration*100);
            int id=(int)instrument*10000000+(semitone+100)*1000+lengthId;
            if(!clips.TryGetValue(id,out var clip)) {
                float frequency=BloomData.Frequency(semitone,tuning);PianoSample selected=piano[0];float error=float.MaxValue;
                foreach(var sample in piano){float e=Mathf.Abs(Mathf.Log(frequency/sample.RootHz,2));if(e<error){error=e;selected=sample;}}
                const int rate=24000;float seconds=lengthId/100f;var samples=new float[Mathf.CeilToInt(rate*seconds)];
                double ratio=frequency/selected.RootHz;float release=Mathf.Min(.18f,seconds*.24f);
                if(instrument!=BloomInstrument.Piano)samples=recorded.Render(instrument,frequency,seconds,rate,false);
                else for(int i=0;i<samples.Length;i++) {
                    double t=(double)i/rate,pos=selected.Attack+t*selected.Rate*ratio;int index=(int)pos;
                    if(index+1>=selected.Data.Length)break;
                    float value=Mathf.Lerp(selected.Data[index],selected.Data[index+1],(float)(pos-index));
                    float envelope=Mathf.Min(1,(float)t/.004f)*Mathf.Clamp01((seconds-(float)t)/release);
                    envelope*=Mathf.Clamp01((float)((selected.Data.Length-1-pos)/(selected.Rate*ratio*.015)));

                    samples[i]=value/selected.Peak*.46f*envelope;
                }
                clip=AudioClip.Create(BloomInstruments.Names[(int)instrument]+" "+frequency.ToString("F1")+" Hz / "+seconds,samples.Length,1,rate,false);clip.SetData(samples,0);clips[id]=clip;
            }
            return clip;
        }
        public void ResumeListener(){AudioListener.pause=false;var listener=GetComponent<AudioListener>();if(listener!=null)listener.enabled=true;}
        void Update() {
            Energy=Mathf.MoveTowards(Energy,0,Time.unscaledDeltaTime*.35f);double now=AudioSettings.dspTime;
            foreach(var voice in envelopes)if(voice.Fading && now>=voice.FadeStart) {
                if(now>=voice.FadeEnd){voice.Source.Stop();voice.Fading=voice.Melody=false;}
            }
        }
        static void Release(VoiceEnvelope voice,double at,double seconds){voice.Fading=true;voice.FadeStart=at;voice.FadeEnd=at+seconds;voice.Envelope.Fade(at,seconds);}
        public void Silence() {double now=AudioSettings.dspTime;foreach(var voice in envelopes){if(voice.Start>now || !voice.Source.isPlaying){voice.Source.Stop();voice.Melody=voice.Fading=false;}else Release(voice,now,.018);}harmonyVoices.Clear();Energy=0;}
        void OnDestroy() { foreach(var c in clips.Values)if(c)Destroy(c); }
    }
}
