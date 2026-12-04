using UnityEngine;
namespace DesertBloom {
    [DisallowMultipleComponent]
    public sealed class AirPianoInterface : MonoBehaviour {
        [Header("Buttons and text")]
        [Tooltip("Default for dynamic readouts. Static labels can be styled on their TMP components.")]
        public Color Text=new Color(1,.95f,.88f,1);
        public Color ButtonIdle=new Color(1,.94f,.86f,.095f);
        public Color ButtonSelected=new Color(.92f,.55f,.29f,.29f);
        [Header("Piano feedback")]
        public Color IdleKey=Color.white;
        public Color TargetKey=new Color(242/255f,198/255f,109/255f,1);
        public Color CorrectKey=new Color(141/255f,189/255f,157/255f,1);
        public Color WrongKey=new Color(228/255f,154/255f,159/255f,1);
        [Header("Shared artwork - replace these sprites to reskin the UI")]
        public Sprite Panel,Key,Star;
    }
}
