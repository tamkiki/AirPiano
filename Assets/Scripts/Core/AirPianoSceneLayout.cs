using UnityEngine;

namespace DesertBloom {
    // Serialized scene objects: available in edit mode and reused at runtime.
    public sealed class AirPianoSceneLayout : MonoBehaviour {
        public BloomApp GameManager;
        public BloomChallenge GameModeManager;
        public BloomAudio AudioManager;
        public ArduinoInput ArduinoManager;
        public Camera MainCamera;
        public Canvas Canvas;
        public RectTransform Viewport,SceneObjects,Panels,PianoKeyboard,Overlays;
        public HandDrawnGardenView Flowers;
        [HideInInspector] public RectTransform[] AuthoredUIElements;
        public bool IsAuthored(RectTransform rect)=>AuthoredUIElements!=null && System.Array.IndexOf(AuthoredUIElements,rect)>=0;
        public Transform UiParent(string name){
            if(name=="Seven piano keys")return PianoKeyboard;
            if(name=="Paused game overlay" || name=="COM port list" || name=="Browse song library" || name=="Sound settings overlay" || name=="Challenge result overlay" || name=="Settings overlay" || name=="Progress history overlay" || name=="How to play overlay")return Overlays;
            return Panels;
        }
    }
}
