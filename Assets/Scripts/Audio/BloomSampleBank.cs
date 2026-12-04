using System;
using System.Collections.Generic;
using UnityEngine;
namespace DesertBloom {
    public sealed class BloomSampleBank {
        [Serializable] sealed class Entry {public string instrument,resource;public int midi;public float rootHz;}
        [Serializable] sealed class Manifest {public Entry[] samples;}
        sealed class Sample {public float[] Data;public float RootHz,Peak;public int Rate;}
        readonly Dictionary<BloomInstrument,List<Sample>> banks=new Dictionary<BloomInstrument,List<Sample>>();
        public void Load() {
            var manifest=Resources.Load<TextAsset>("Instruments/banks");
            if(manifest==null)throw new InvalidOperationException("Real instrument recordings are missing");
            foreach(var entry in JsonUtility.FromJson<Manifest>(manifest.text).samples) {
                if(!Enum.TryParse<BloomInstrument>(entry.instrument,out var instrument))continue;
                var clip=Resources.Load<AudioClip>(entry.resource);
                if(clip==null)throw new InvalidOperationException("Missing recorded sample: "+entry.resource);
                clip.LoadAudioData();var raw=new float[clip.samples*clip.channels];
                if(!clip.GetData(raw,0))throw new InvalidOperationException("Sample must decompress on load: "+entry.resource);
                var data=new float[clip.samples];float peak=.001f;
                for(int i=0;i<data.Length;i++){for(int c=0;c<clip.channels;c++)data[i]+=raw[i*clip.channels+c]/clip.channels;peak=Mathf.Max(peak,Mathf.Abs(data[i]));}
                if(!banks.TryGetValue(instrument,out var list))banks[instrument]=list=new List<Sample>();
                list.Add(new Sample{Data=data,RootHz=BloomTuning.Root(entry.resource,entry.rootHz),Peak=peak,Rate=clip.frequency});
            }
            foreach(var instrument in new[]{BloomInstrument.Guitar,BloomInstrument.Kantele})if(Count(instrument)<8)throw new InvalidOperationException("Incomplete sample bank: "+instrument);
        }
        public int Count(BloomInstrument instrument)=>banks.TryGetValue(instrument,out var bank)?bank.Count:0;
        public float[] Render(BloomInstrument instrument,float hz,float seconds,int rate,bool accompaniment) {
            if(!banks.TryGetValue(instrument,out var bank))throw new InvalidOperationException("Unknown recorded instrument: "+instrument);
            Sample sample=bank[0];float error=float.MaxValue;
            foreach(var candidate in bank){float distance=Mathf.Abs(Mathf.Log(hz/candidate.RootHz,2));if(distance<error){sample=candidate;error=distance;}}
            var data=new float[Mathf.CeilToInt(rate*seconds)];double ratio=hz/sample.RootHz;
            float attack=.002f;
            float release=Mathf.Min(.20f,seconds*.25f);
            for(int i=0;i<data.Length;i++) {
                double t=(double)i/rate,position=t*sample.Rate*ratio;int index=(int)position;
                if(index+1>=sample.Data.Length)break;
                float envelope=Mathf.Min(1,(float)t/attack)*Mathf.Clamp01((seconds-(float)t)/release);
                envelope*=Mathf.Clamp01((float)((sample.Data.Length-1-position)/(sample.Rate*ratio*.015)));
                if(accompaniment)envelope*=Mathf.Exp(-(float)t*.6f);
                data[i]=Mathf.Lerp(sample.Data[index],sample.Data[index+1],(float)(position-index))*.46f/sample.Peak*envelope;
            }
            return data;
        }
    }
}
