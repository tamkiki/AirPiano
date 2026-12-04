using System;
using System.Collections.Generic;
using UnityEngine;
namespace DesertBloom {
    public static class BloomTuning {
        [Serializable] sealed class Entry {public string resource;public float rootHz;}
        [Serializable] sealed class Manifest {public Entry[] samples;}
        static Dictionary<string,float> roots;
        public static float Root(string resource,float fallback) {
            if(roots==null){roots=new Dictionary<string,float>();var asset=Resources.Load<TextAsset>("Instruments/tuning");if(asset==null)throw new InvalidOperationException("Missing measured instrument tuning map");foreach(var entry in JsonUtility.FromJson<Manifest>(asset.text).samples)roots[entry.resource]=entry.rootHz;}
            return roots.TryGetValue(resource,out var hz)?hz:fallback;
        }
    }
}
