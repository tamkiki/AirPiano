using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Ports;
using System.Text;
using System.Threading;
using UnityEngine;

namespace DesertBloom {
    public interface IArduinoTransport : IDisposable {
        void Open();
        // Temporary silence throws TimeoutException; zero bytes means end of stream.
        int Read(char[] buffer,int offset,int count);
    }
    public enum ArduinoLinkState { Disconnected,Connecting,Connected,Retrying }
    public enum ArduinoPacketKind { Note,State,Info }
    public struct ArduinoPacket {
        public ArduinoPacketKind Kind;
        public int Zone;
        public double Distance;
        public string Device;
    }
    // Chunk-safe, bounded parser. STATE and INFO are telemetry, never key presses.
    public sealed class ArduinoStreamParser {
        readonly StringBuilder line=new StringBuilder();bool dropping;
        public void Feed(string fragment,Action<ArduinoPacket> accept){
            foreach(char c in fragment){
                if(c=='\n'){if(!dropping && Parse(line.ToString(),out var p))accept(p);line.Clear();dropping=false;}
                else if(!dropping){if(line.Length>=128)dropping=true;else line.Append(c);}
            }
        }
        public static bool Parse(string value,out ArduinoPacket packet){
            packet=default;var parts=value.Trim().Split(',');if(parts.Length!=3)return false;
            if(parts[0]=="INFO" && parts[1]=="AIRPIANO_MEGA2560" && parts[2]=="1"){packet.Kind=ArduinoPacketKind.Info;packet.Device=parts[1];return true;}
            if(parts[0]!="NOTE" && parts[0]!="STATE")return false;
            if(!int.TryParse(parts[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int zone) || zone< -1 || zone>6 ||
               !double.TryParse(parts[2],NumberStyles.Float,CultureInfo.InvariantCulture,out double distance) || double.IsNaN(distance) || double.IsInfinity(distance))return false;
            if(parts[0]=="NOTE"){
                // Match the HC-SR04 firmware's valid echo range. Zero/near-zero
                // readings are not a hand in lane A and must never become notes.
                if(zone==-1 ? distance!=-1 : distance<2 || distance>220)return false;
            }else if(distance!= -1 && (distance<2 || distance>220) || zone>=0 && distance<2)return false;
            packet.Kind=parts[0]=="NOTE"?ArduinoPacketKind.Note:ArduinoPacketKind.State;packet.Zone=zone;packet.Distance=distance;return true;
        }
    }
    // Emit once per zone entry. A release (-1) permits the same zone to play again.
    sealed class ArduinoNoteGate {
        int previous=-1;
        public void Receive(int note,Action<int> play){
            if(note< -1 || note>6 || note==previous)return;
            previous=note;
            if(note>=0)play(note);
        }
    }
    [DisallowMultipleComponent]
    public class ArduinoInput : MonoBehaviour {
        sealed class SerialTransport : IArduinoTransport {
            readonly SerialPort port;
            public SerialTransport(string name,int baud){port=new SerialPort(name,baud,Parity.None,8,StopBits.One){Handshake=Handshake.None,DtrEnable=true,RtsEnable=false,ReadTimeout=100,WriteTimeout=100,Encoding=Encoding.ASCII,NewLine="\n"};}
            public void Open()=>port.Open();
            public int Read(char[] buffer,int offset,int count){
                if(count==0)return 0;
                // Unity's Mono character-buffer read can time out waiting for the
                // requested 256 characters and discard a short Arduino packet.
                // Block for one byte, then drain only bytes already available.
                int read=0;
                do {
                    try {
                        int value=port.ReadByte();
                        if(value<0)break;
                        buffer[offset+read++]=(char)value;
                    }catch(TimeoutException){if(read==0)throw;break;}
                }while(read<count && port.BytesToRead>0);
                return read;
            }
            public void Dispose()=>port.Dispose();
        }
        enum EventKind { Open,Retry,Reset,Overflow,Packet }
        struct InputEvent {public EventKind Kind;public ArduinoPacket Packet;public string Text;public long At;}
        sealed class Channel {
            public readonly ConcurrentQueue<InputEvent> Events=new ConcurrentQueue<InputEvent>();
            public volatile bool Cancelled;
            public volatile bool Opened;
            public string SelectedPort;
            public Thread Worker;
            public void Push(InputEvent value){
                if(Cancelled)return;
                if(Events.Count>=128){while(Events.TryDequeue(out _)){}Events.Enqueue(new InputEvent{Kind=EventKind.Overflow});}
                Events.Enqueue(value);
            }
        }
        [Tooltip("Mega 2560 USB port. Leave empty only to auto-select a single available port.")]
        public string Port="COM3";
        public int BaudRate=9600;
        [Min(100)] public int ReconnectDelayMilliseconds=1500;
        [Min(.1f)] public float MaxNoteAgeSeconds=.5f;
        [Min(2)] public float HeartbeatTimeoutSeconds=4;
        public bool AutoConnect=false;
        public ArduinoLinkState State {get;private set;}=ArduinoLinkState.Disconnected;
        public string Status {get;private set;}="Arduino disconnected";
        public string LastError {get;private set;}="";
        public string ConnectedPort {get;private set;}="";
        public string Device {get;private set;}="";
        public int CurrentZone {get;private set;}=-1;
        public double DistanceCm {get;private set;}=-1;
        public bool Running=>channel!=null;
        public bool IsConnected=>State==ArduinoLinkState.Connected;
        public bool HasData {get;private set;}
        public double LastPacketAgeSeconds=>lastPacket==0?double.PositiveInfinity:Elapsed(lastPacket);
        public bool InputReady=>IsConnected && HasData && (!heartbeat || LastPacketAgeSeconds<HeartbeatTimeoutSeconds);
        // Age of the packet currently delivered to Note, measured on the receive worker clock.
        public double NoteAgeSeconds {get;private set;}
        public Action<int> Note;
        public Action<int> Zone;
        // Test seam uses the real worker/parser/main-thread delivery, without touching USB.
        public Func<string,int,IArduinoTransport> TransportFactory;
        public static int LiveWorkerCount=>Volatile.Read(ref workers);
        static int workers;
        readonly List<Channel> retired=new List<Channel>();
        Channel channel;
        ArduinoNoteGate gate=new ArduinoNoteGate();
        long lastPacket;bool heartbeat,staleReleased;
        static double Elapsed(long at)=>(Stopwatch.GetTimestamp()-at)/(double)Stopwatch.Frequency;
        public static string[] Ports(){try{var values=SerialPort.GetPortNames();Array.Sort(values,StringComparer.OrdinalIgnoreCase);return values;}catch{return new string[0];}}
        void Start(){if(AutoConnect && Application.isPlaying)Connect();}
        public void Connect(){
            Disconnect();if(!isActiveAndEnabled)return;
            channel=new Channel();State=ArduinoLinkState.Connecting;Status="Connecting: "+(string.IsNullOrWhiteSpace(Port)?"auto":Port.Trim());LastError="";
            StartWorkerIfReady();
        }
        void StartWorkerIfReady(){
            retired.RemoveAll(c=>c.Worker==null || !c.Worker.IsAlive);
            var c=channel;if(c==null || c.Worker!=null || retired.Count>0)return;
            string port=Port==null?"":Port.Trim();int baud=BaudRate,retry=Math.Max(25,ReconnectDelayMilliseconds);var factory=TransportFactory??((name,speed)=>(IArduinoTransport)new SerialTransport(name,speed));
            c.Worker=new Thread(()=>Read(c,port,baud,retry,factory)){IsBackground=true,Name="AirPiano Mega2560 input"};c.Worker.Start();
        }
        public void Disconnect(){
            var c=channel;channel=null;
            if(c!=null){c.Cancelled=true;if(c.Worker!=null && c.Worker.IsAlive)retired.Add(c);}
            ResetInput();State=ArduinoLinkState.Disconnected;Status="Arduino disconnected";ConnectedPort="";LastError="";Device="";heartbeat=false;lastPacket=0;
        }
        void ResetInput(){gate=new ArduinoNoteGate();CurrentZone=-1;DistanceCm=-1;HasData=false;staleReleased=false;Zone?.Invoke(-1);}
        static void Read(Channel c,string port,int baud,int retry,Func<string,int,IArduinoTransport> factory){
            Interlocked.Increment(ref workers);
            try{while(!c.Cancelled){
                try{
                    string selected=port;
                    if(selected.Length==0){var ports=Ports();if(ports.Length!=1)throw new InvalidOperationException("Select a COM port (found "+ports.Length+")");selected=ports[0];}
                    using(var serial=factory(selected,baud)){
                        serial.Open();if(c.Cancelled)break;c.SelectedPort=selected;c.Opened=true;
                        c.Push(new InputEvent{Kind=EventKind.Open,Text=selected});
                        var parser=new ArduinoStreamParser();var buffer=new char[256];
                        while(!c.Cancelled){try{int count=serial.Read(buffer,0,buffer.Length);if(count<=0)throw new EndOfStreamException("Serial stream ended");parser.Feed(new string(buffer,0,count),p=>c.Push(new InputEvent{Kind=EventKind.Packet,Packet=p,At=Stopwatch.GetTimestamp()}));}catch(TimeoutException){}}
                    }
                }catch(Exception error){
                    c.Opened=false;
                    if(!c.Cancelled){while(c.Events.TryDequeue(out _)){}c.Push(new InputEvent{Kind=EventKind.Reset});string reason=error is UnauthorizedAccessException?"port busy":error is IOException?"port unavailable":error.Message;c.Push(new InputEvent{Kind=EventKind.Retry,Text="Arduino: "+(port.Length==0?"auto":port)+" / "+reason+" (retrying)"});}
                }
                for(int waited=0;waited<retry && !c.Cancelled;waited+=25)Thread.Sleep(Math.Min(25,retry-waited));
            }}finally{c.Opened=false;Interlocked.Decrement(ref workers);}
        }
        protected virtual void Update(){
            StartWorkerIfReady();var c=channel;if(c==null)return;int notes=0;bool overflow=false;
            if(c.Opened && State!=ArduinoLinkState.Connected){ResetInput();ConnectedPort=c.SelectedPort;State=ArduinoLinkState.Connected;}
            while(c==channel && c.Events.TryDequeue(out var e)){
                if(e.Kind==EventKind.Reset || e.Kind==EventKind.Overflow){ResetInput();if(e.Kind==EventKind.Overflow)overflow=true;continue;}
                if(e.Kind==EventKind.Open){ResetInput();heartbeat=false;lastPacket=0;ConnectedPort=e.Text;LastError="";State=ArduinoLinkState.Connected;continue;}
                if(e.Kind==EventKind.Retry){ResetInput();ConnectedPort="";State=ArduinoLinkState.Retrying;LastError=e.Text;Status=e.Text;continue;}
                var p=e.Packet;
                // INFO is the firmware boot banner. A reset may keep the USB port
                // open, but the old held key/readiness must not survive that reboot.
                if(p.Kind==ArduinoPacketKind.Info){ResetInput();Device=p.Device;heartbeat=true;lastPacket=0;NoteAgeSeconds=0;continue;}
                if(Elapsed(e.At)>(p.Kind==ArduinoPacketKind.Note?MaxNoteAgeSeconds:HeartbeatTimeoutSeconds)){ResetInput();continue;}
                lastPacket=e.At;HasData=true;staleReleased=false;CurrentZone=p.Zone;DistanceCm=p.Distance;Zone?.Invoke(p.Zone);
                if(p.Kind==ArduinoPacketKind.State){heartbeat=true;if(p.Zone<0)gate.Receive(-1,_=>{});continue;}
                gate.Receive(p.Zone,n=>{if(!overflow && notes<8){NoteAgeSeconds=Elapsed(e.At);Note?.Invoke(n);}notes++;});
            }
            if(IsConnected){
                if(!InputReady && HasData && !staleReleased){gate=new ArduinoNoteGate();CurrentZone=-1;Zone?.Invoke(-1);staleReleased=true;}
                string reading=!HasData?"Waiting for sensor":!InputReady?"No sensor data":CurrentZone>=0?"ASDFGHJ"[CurrentZone]+" / Key "+(CurrentZone+1)+" / "+DistanceCm.ToString("F1",CultureInfo.InvariantCulture)+" cm":DistanceCm>=0?"No hand / "+DistanceCm.ToString("F1",CultureInfo.InvariantCulture)+" cm":"No echo";
                Status="Connected: "+ConnectedPort+" / "+BaudRate+"\n"+reading;
            }
        }
        protected virtual void OnDisable()=>Disconnect();
        protected virtual void OnDestroy()=>Disconnect();
    }
}
