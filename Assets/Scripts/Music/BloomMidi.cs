using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;

namespace DesertBloom {
    public static class BloomMidi {
        sealed class Note {public int Pitch,Track,Channel;public long Tick,End;}
        sealed class Tempo {public long Tick;public int Value;}
        sealed class Reader {
            public byte[] Data;public int Position,Limit;
            public Reader(byte[] data,int start=0,int limit=-1){Data=data;Position=start;Limit=limit<0?data.Length:limit;}
            public int Byte(){if(Position>=Limit)throw new InvalidDataException("MIDI is truncated.");return Data[Position++];}
            public int Number(int count){int value=0;for(int i=0;i<count;i++)value=checked(value*256+Byte());return value;}
            public long Variable(){long value=0;for(int i=0;i<4;i++){int b=Byte();value=(value<<7)|(uint)(b&127);if(b<128)return value;}throw new InvalidDataException("Invalid MIDI event length.");}
            public void Skip(long count){if(count<0 || count>Limit-Position)throw new InvalidDataException("Invalid MIDI chunk size.");Position+=(int)count;}
            public string Tag(){return new string(new[]{(char)Byte(),(char)Byte(),(char)Byte(),(char)Byte()});}
        }
        public static BloomSong Parse(byte[] data,string title,int level=3,string category="Imported",string composer="Imported MIDI",int maxNotes=64,int preferredTrack=-1,string id=null,string source="",int startNote=0) {
            if(data==null || data.Length<14 || data.Length>4*1024*1024)throw new InvalidDataException("Choose a MIDI file smaller than 4 MB.");
            var r=new Reader(data);if(r.Tag()!="MThd")throw new InvalidDataException("This is not a Standard MIDI file.");
            int header=r.Number(4),format=r.Number(2),tracks=r.Number(2),division=r.Number(2);
            if(header<6 || format>1 || tracks<1 || tracks>128 || division==0 || (division&32768)!=0)throw new InvalidDataException("Use MIDI format 0 or 1 with beat-based timing.");
            r.Skip(header-6);var notes=new List<Note>();var tempos=new List<Tempo>{new Tempo{Tick=0,Value=500000}};
            for(int track=0;track<tracks;track++) {
                if(r.Tag()!="MTrk")throw new InvalidDataException("Missing MIDI track.");int size=r.Number(4);if(size<0 || size>r.Limit-r.Position)throw new InvalidDataException("Invalid MIDI track size.");
                var tr=new Reader(data,r.Position,r.Position+size);r.Skip(size);long tick=0;int running=0;var active=new Dictionary<int,Note>();
                while(tr.Position<tr.Limit) {
                    tick=checked(tick+tr.Variable());int first=tr.Byte(),status=first;
                    if(first<128){if(running==0)throw new InvalidDataException("Invalid MIDI running status.");status=running;tr.Position--;}
                    if(status==255){running=0;int type=tr.Byte();long length=tr.Variable();if(type==81 && length==3){int tempo=tr.Number(3);if(tempo<=0)throw new InvalidDataException("Invalid MIDI tempo.");tempos.Add(new Tempo{Tick=tick,Value=tempo});}else tr.Skip(length);if(type==47)break;continue;}
                    if(status==240 || status==247){running=0;tr.Skip(tr.Variable());continue;}
                    if(status<128 || status>=240)throw new InvalidDataException("Unsupported MIDI event.");running=status;
                    int kind=status&240,channel=status&15,a=tr.Byte(),b=(kind==192||kind==208)?0:tr.Byte();if(a>127 || b>127)throw new InvalidDataException("Invalid MIDI note data.");
                    int key=channel*128+a;
                    if(kind==144 && b>0 && channel!=9) {
                        if(active.TryGetValue(key,out var previous))previous.End=tick;
                        var note=new Note{Pitch=a,Track=track,Channel=channel,Tick=tick,End=tick+division};notes.Add(note);active[key]=note;
                        if(notes.Count>100000)throw new InvalidDataException("This MIDI has too many events.");
                    } else if(kind==128 || kind==144 && b==0){if(active.TryGetValue(key,out var note)){note.End=Math.Max(note.Tick+1,tick);active.Remove(key);}}
                }
                foreach(var note in active.Values)note.End=Math.Max(note.Tick+division,tick);
            }
            if(notes.Count==0)throw new InvalidDataException("No pitched melody notes were found.");
            var groups=notes.GroupBy(n=>n.Track*16+n.Channel).ToList();
            var eligible=preferredTrack>=0?groups.Where(g=>g.First().Track==preferredTrack).ToList():groups;
            if(eligible.Count==0)throw new InvalidDataException("The selected melody track has no notes.");
            // Prefer a populated upper voice over bass accompaniment; never combine percussion or unrelated channels.
            var melody=eligible.Where(g=>g.Count()>=Math.Min(8,notes.Count)).OrderByDescending(g=>g.Average(n=>n.Pitch)+Math.Min(5,Math.Log(g.Count()+1))).FirstOrDefault()??eligible.OrderByDescending(g=>g.Count()).First();
            var selected=(preferredTrack==-2?notes.AsEnumerable():melody).GroupBy(n=>n.Tick).OrderBy(g=>g.Key).Select(g=>g.OrderByDescending(n=>n.Pitch).First()).Skip(Math.Max(0,startNote)).Take(Math.Max(1,Math.Min(2000,maxNotes))).ToList();
            if(selected.Count==0)throw new InvalidDataException("The selected highlight starts beyond the melody.");
            var orderedTempos=tempos.OrderBy(t=>t.Tick).ToArray();double baseBeat=orderedTempos.LastOrDefault(t=>t.Tick<=selected[0].Tick)?.Value/1000000d??.5;
            Func<long,double> seconds=tick=>{long last=0;int tempo=500000;double total=0;foreach(var change in orderedTempos){if(change.Tick>tick)break;total+=(change.Tick-last)*(double)tempo/division/1000000;last=change.Tick;tempo=change.Value;}return total+(tick-last)*(double)tempo/division/1000000;};
            var unique=selected.Select(n=>n.Pitch).Distinct().OrderBy(n=>n).ToArray();int count=selected.Count;
            var zones=new int[count];var pitches=new int[count];var beats=new double[count];var gates=new double[count];
            for(int i=0;i<count;i++) {
                var note=selected[i];int rank=Array.IndexOf(unique,note.Pitch);
                zones[i]=unique.Length<=7?rank:(int)Math.Round(rank*6d/(unique.Length-1));pitches[i]=note.Pitch-60;
                double start=seconds(note.Tick),end=seconds(note.End);gates[i]=Math.Max(.05,(end-start)/baseBeat);
                beats[i]=Math.Max(.125,((i+1<count?seconds(selected[i+1].Tick):end)-start)/baseBeat);
            }
            // Compare register-based and octave-folded layouts; choose the mapping needing the least slowdown.
            var classes=selected.Select(n=>n.Pitch%12).Distinct().OrderBy(n=>n).ToArray();var profile=new BloomAirProfile();
            level=Math.Max(1,Math.Min(5,level));
            double best=baseBeat,initialDistance=0;for(int i=1;i<count;i++){best=Math.Max(best,profile.RequiredSeconds(zones[i-1],zones[i],level)/beats[i-1]);initialDistance+=Math.Abs(zones[i]-zones[i-1]);}best+=initialDistance*.00001;
            for(int rotation=0;rotation<classes.Length;rotation++) {
                var candidate=new int[count];double slowest=baseBeat,totalDistance=0;
                for(int i=0;i<count;i++){int rank=(Array.IndexOf(classes,selected[i].Pitch%12)-rotation+classes.Length)%classes.Length;candidate[i]=classes.Length<=7?rank:(int)Math.Round(rank*6d/(classes.Length-1));if(i>0){slowest=Math.Max(slowest,profile.RequiredSeconds(candidate[i-1],candidate[i],level)/beats[i-1]);totalDistance+=Math.Abs(candidate[i]-candidate[i-1]);}}
                double cost=slowest+totalDistance*.00001;if(cost<best){best=cost;zones=candidate;}
            }
            double[] good={.65,.55,.45,.38,.32},perfect={.25,.22,.20,.18,.16};level=Math.Max(1,Math.Min(5,level));
            if(id==null){using(var sha=SHA256.Create())id="midi-"+BitConverter.ToString(sha.ComputeHash(data)).Replace("-","").ToLowerInvariant().Substring(0,20);}
            string focus="Melody excerpt / "+count+" notes / release repeated zones";
            return new BloomSong(level,title,focus,zones,beats,baseBeat,good[level-1],perfect[level-1],category,composer,id,pitches,gates,source);
        }
    }
}
