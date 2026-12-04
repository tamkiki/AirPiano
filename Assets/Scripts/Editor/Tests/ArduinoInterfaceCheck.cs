using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using DesertBloom;
using UnityEditor;
using UnityEngine;

[InitializeOnLoad]
public static class ArduinoInterfaceCheck
{
    sealed class FakePort : IArduinoTransport
    {
        public readonly ConcurrentQueue<char> Bytes = new ConcurrentQueue<char>();
        public volatile bool Broken;
        public void Send(string value) { foreach (char c in value) Bytes.Enqueue(c); }
        public void Open() { }
        public int Read(char[] b, int offset, int count)
        {
            if (Broken) throw new IOException("Simulated unplug");
            if (!Bytes.TryDequeue(out char c)) { Thread.Sleep(2); throw new TimeoutException(); }
            b[offset] = c; return 1;
        }
        public void Dispose() { }
    }
    static readonly List<string> report = new List<string>();
    static readonly MethodInfo update = typeof(ArduinoInput).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
    static ArduinoInput input;
    static void Check(bool value, string name) { if (!value) throw new Exception("FAIL " + name); report.Add("PASS " + name); }
    static void Pump(int milliseconds = 80)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        do { Thread.Sleep(5); update.Invoke(input, null); } while (timer.ElapsedMilliseconds < milliseconds);
    }
    static ArduinoInterfaceCheck() { EditorApplication.update += Watch; }
    static void Watch()
    {
        const string request = "Temp/ArduinoInterfaceCheck.request";
        if (!File.Exists(request) || EditorApplication.isCompiling || EditorApplication.isUpdating || EditorApplication.isPlayingOrWillChangePlaymode) return;
        File.Delete(request); Run();
    }
    [MenuItem("AirPiano/Test Arduino interface")]
    public static void Run()
    {
        report.Clear(); GameObject go = null;
        try
        {
            var packets = new List<ArduinoPacket>(); var parser = new ArduinoStreamParser();
            parser.Feed("INFO,AIRPIANO_", packets.Add); parser.Feed("MEGA2560,1\r\nNOTE,0,5", packets.Add); parser.Feed(".0\nSTATE,0,5.0\n", packets.Add);
            Check(packets.Count == 3 && packets[1].Zone == 0, "Chunked ASCII and CRLF parsing");
            foreach (var bad in new[] {"NOTE,7,75", "NOTE,0,NaN", "NOTE,0,Infinity", "NOTE,0,0", "NOTE,0,1", "NOTE,-1,5", "NOTE,0,221", "junk", "STATE,0,-1"})
                Check(!ArduinoStreamParser.Parse(bad, out _), "Reject invalid packet: " + bad);
            parser.Feed(new string('x', 200) + "\nNOTE,6,65.0\n", packets.Add);
            Check(packets.Count == 4 && packets[3].Zone == 6, "Oversize line recovery");
            foreach(var valid in new[]{"NOTE,-1,-1", "NOTE,0,2.0", "NOTE,2,25.0", "NOTE,2,30.6", "NOTE,3,29.4", "NOTE,6,69.9", "STATE,-1,100.0"})
                Check(ArduinoStreamParser.Parse(valid,out _),"Accept valid release/zone/hysteresis telemetry: "+valid);
            foreach(var bad in new[]{"NOTE,-2,-1", "NOTE,0,-1", "STATE,0,0", "STATE,-1,NaN", "STATE,-1,221", "INFO,AIRPIANO_MEGA2560,2", "NOTE,0,5,extra"})
                Check(!ArduinoStreamParser.Parse(bad,out _),"Reject malformed telemetry: "+bad);
            report.Add("OBSERVATION: NOTE,3,25.0 accepted="+ArduinoStreamParser.Parse("NOTE,3,25.0",out _)+"; parser trusts firmware zone, does not cross-check lane distance.");
            go = new GameObject("Arduino interface test") { hideFlags = HideFlags.HideAndDontSave };
            input = go.AddComponent<ArduinoInput>(); input.ReconnectDelayMilliseconds = 25;
            var wire = new FakePort(); input.TransportFactory = (port, baud) => wire;
            var notes = new List<int>(); input.Note = notes.Add;
            input.Connect(); Pump(); Check(input.IsConnected, "Worker opens transport");
            wire.Send("INFO,AIRPIANO_MEGA2560,1\nNOTE,-1,-1.0\n"); Pump();
            double[] centers={3.5,7.5,13,18,22,27,32.5};
            for (int i = 0; i < 7; i++) { wire.Send("NOTE," + i + "," + centers[i].ToString(System.Globalization.CultureInfo.InvariantCulture) + "\n"); Pump(); }
            var profile=new BloomAirProfile();
            Check(Math.Abs(profile.RequiredSeconds(0,6,1)-1.8)<.00001,"Conservative gameplay timing budget is unchanged by compact firmware zones");
            Check(string.Join(",", notes) == "0,1,2,3,4,5,6", "Seven zones map to A S D F G H J exactly once");
            wire.Send("NOTE,6,32.5\nSTATE,6,32.5\nSTATE,6,32.5\n"); Pump();
            Check(notes.Count == 7, "Held zone and heartbeats never repeat notes");
            wire.Send("NOTE,-1,-1.0\nNOTE,6,32.5\n"); Pump(); Check(notes.Count == 8, "Release and re-entry repeats the same key");
            wire.Send("INFO,AIRPIANO_MEGA2560,1\n"); Pump(); Check(!input.InputReady && input.CurrentZone == -1, "Board reboot clears held key/readiness");
            wire.Send("NOTE,6,32.5\n"); Pump(); Check(notes.Count == 9, "Same zone works after reboot");
            input.HeartbeatTimeoutSeconds = .12f; Pump(160); Check(!input.InputReady && input.CurrentZone == -1, "Silent sensor releases stale zone");
            input.HeartbeatTimeoutSeconds = 4; input.MaxNoteAgeSeconds = .02f;
            wire.Send("NOTE,-1,-1.0\nNOTE,0,3.5\n"); Thread.Sleep(100); Pump(); Check(notes.Count == 9, "Old queued notes are not played late");
            input.MaxNoteAgeSeconds = .5f;
            wire.Broken = true; Pump(); Check(input.State == ArduinoLinkState.Retrying || !input.HasData, "Unplug resets input and retries");
            wire.Broken = false; Pump(150); wire.Send("INFO,AIRPIANO_MEGA2560,1\nNOTE,0,3.5\n"); Pump();
            Check(input.InputReady && notes.Count == 10, "Reconnect restores input without duplicate notes");
            int beforeTelemetry=notes.Count;
            wire.Send("STATE,2,13.0\nSTATE,3,18.0\n");Pump();
            Check(notes.Count==beforeTelemetry && input.CurrentZone==3,"Moving STATE telemetry updates zone without playing notes");
            wire.Send("STATE,-1,-1\nNOTE,0,3.5\n");Pump();
            Check(notes.Count==beforeTelemetry+1,"STATE release permits same-zone re-entry");
            int beforeMalformed=notes.Count;
            wire.Send("NOTE,7,75\nNOTE,0,0\nNOTE,0,NaN\n");Pump();
            Check(notes.Count==beforeMalformed,"Malformed packets never trigger live notes");
            input.Disconnect(); Pump(); Check(!input.Running && !input.InputReady, "Disconnect clears readiness");
            input.Connect(); input.Disconnect(); input.Connect(); Pump(150); input.Disconnect(); Pump();
            Check(ArduinoInput.LiveWorkerCount == 0, "Rapid connect/disconnect leaves no worker");
            foreach (string scene in new[] { "HandDrawnGarden" })
            {
                string text = File.ReadAllText("Assets/Scenes/" + scene + ".unity");
                Check(text.Contains("Port: COM3") && text.Contains("BaudRate: 9600") && text.Contains("AutoConnect: 0"), "Scene serial configuration: " + scene);
            }
            report.Add("AVAILABLE PORTS: " + string.Join(",", ArduinoInput.Ports()));
            report.Add("PASS Software interface checks. Physical USB/sensor not tested.");
        }
        catch (Exception e) { report.Add(e.ToString()); Debug.LogException(e); }
        finally
        {
            if (input != null) input.Disconnect();
            if (go != null) UnityEngine.Object.DestroyImmediate(go);
            Directory.CreateDirectory("Reports/ArduinoReady");
            File.WriteAllLines("Reports/ArduinoReady/InterfaceRecheck.txt", report);
            File.WriteAllText("Temp/ArduinoInterfaceCheck.result", report[report.Count-1]);
        }
    }
}
