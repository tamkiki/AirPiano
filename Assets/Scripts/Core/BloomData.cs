using UnityEngine;

namespace DesertBloom
{
    public static class BloomData
    {
        public static readonly string[] ScaleNames = { "Jimson Weed / C Lydian", "Red Hills Dusk / F Maj9", "Oriental Poppy / G Mixolydian", "Black Iris Sky / D Dorian", "Song scale / C Major" };
        public static readonly int[][] Intervals = { new[] {0,2,4,6,7,9,11}, new[] {5,7,9,12,14,17,19}, new[] {-5,-3,-1,0,2,4,5}, new[] {2,4,5,7,9,11,12}, new[] {0,2,4,5,7,9,11} };
        public static readonly string[][] Notes = { new[] {"C","D","E","F#","G","A","B"}, new[] {"F","G","A","C","D","F'","G'"}, new[] {"G","A","B","C","D","E","F"}, new[] {"D","E","F","G","A","B","C'"}, new[] {"C","D","E","F","G","A","B"} };
        public static readonly int[] Petals = {8,7,6,7,8,6,7};
        public static readonly float[] Y = {.50f,.43f,.53f,.41f,.52f,.44f,.50f};
        // One equal-tempered tuning: semitone zero is C4, nine is A4=440 Hz.
        // The legacy boolean remains for existing in-memory playback structures and cannot change tuning.
        public static float Frequency(int semitone, bool unused=false) => 440f * Mathf.Pow(2, (semitone-9) / 12f);
        public static string PitchName(int semitone){int midi=semitone+60;string[] names={"C","C#","D","D#","E","F","F#","G","G#","A","A#","B"};return names[(midi%12+12)%12]+(midi/12-1);}
        public static float KeyX(int note) => 256 + (note + .5f) * (768f / 7);
    }
}
