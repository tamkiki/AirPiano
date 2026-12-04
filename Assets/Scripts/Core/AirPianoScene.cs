using UnityEngine;

namespace DesertBloom {
    // Connect the authored scene before the game manager initializes.
    [DefaultExecutionOrder(-10000)]
    public sealed class AirPianoScene : MonoBehaviour {
        public AirPianoSceneLayout Layout;
        void Awake(){
            if(Layout==null || Layout.GameManager==null)
                throw new System.InvalidOperationException("Missing authored AirPiano scene layout");
            Layout.GameManager.SceneLayout=Layout;
        }
    }
}
