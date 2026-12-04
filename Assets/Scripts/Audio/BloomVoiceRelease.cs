using System;
using UnityEngine;

namespace DesertBloom {
    // Per-source audio-thread envelope. No frame-rate volume steps or added sounds.
    public sealed class BloomVoiceRelease : MonoBehaviour {
        sealed class Release {public double Start,End;}
        volatile Release release;
        int sampleRate=48000;
        public void ResetEnvelope(int rate){sampleRate=rate;release=null;}
        public void Fade(double start,double seconds){var current=release;if(current==null || start<current.Start)release=new Release{Start=start,End=start+Math.Max(.008,seconds)};}
        void OnAudioFilterRead(float[] data,int channels){
            var fade=release;if(fade==null)return;
            double origin=AudioSettings.dspTime;
            for(int frame=0;frame<data.Length/channels;frame++){
                double at=origin+(double)frame/sampleRate;
                float gain=at<=fade.Start?1:at>=fade.End?0:(float)(.5+.5*Math.Cos(Math.PI*(at-fade.Start)/(fade.End-fade.Start)));
                for(int c=0;c<channels;c++)data[frame*channels+c]*=gain;
            }
        }
    }
}
