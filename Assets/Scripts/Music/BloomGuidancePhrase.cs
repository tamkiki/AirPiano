using System;
namespace DesertBloom {
    // Musical demonstration timing is independent of the hand-movement training budget.
    public sealed class BloomGuidancePhrase {
        public readonly int Bpm;
        public readonly double[] Onsets,Durations;
        public readonly double Duration;
        public BloomGuidancePhrase(BloomSong song){
            var original=BloomCatalog.Reference(song);
            // Parsed beats already include the MIDI tempo map, relative to BaseBeat.
            // Do not replace that timing with a level-based or training-speed tempo.
            double beat=original.BaseBeat;
            if(double.IsNaN(beat) || double.IsInfinity(beat) || beat<=0)throw new ArgumentException("Invalid source tempo",nameof(song));
            if(original.Beats.Length!=song.Notes.Length)throw new ArgumentException("Guidance must match the source melody",nameof(song));
            Bpm=(int)Math.Round(60d/beat);
            Onsets=new double[song.Notes.Length];Durations=new double[Onsets.Length];
            for(int i=0;i<Onsets.Length;i++){
                double interval=original.Beats[i]*beat;
                if(i>0)Onsets[i]=Onsets[i-1]+original.Beats[i-1]*beat;
                double gate=original.Gates==null?interval*.92:original.Gates[i]*beat;
                Durations[i]=Math.Max(.06,Math.Min(interval*.94,gate));
            }
            Duration=Onsets[Onsets.Length-1]+Durations[Durations.Length-1];
        }
    }
}
