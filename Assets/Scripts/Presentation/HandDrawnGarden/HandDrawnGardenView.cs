using UnityEngine;
using UnityEngine.UI;
namespace DesertBloom {
    // The hand-drawn images and their authored positions are the scene artwork.
    [ExecuteAlways, RequireComponent(typeof(CanvasRenderer))]
    public sealed class HandDrawnGardenView : MaskableGraphic {
        public BloomApp App;
        public FlowerVisual[] Visuals;
        [HideInInspector] public bool AuthoredArtwork=true;
        public Vector2 DesignFlowerPosition(int note){
            if(Visuals!=null)foreach(var visual in Visuals)
                if(visual!=null && visual.Part==FlowerVisualPart.Flower && visual.Note==note){
                    var local=rectTransform.InverseTransformPoint(visual.BloomWorldPosition);
                    return new Vector2(local.x+640,360-local.y);
                }
            return new Vector2(BloomData.KeyX(note),720*BloomData.Y[note]);
        }
        protected override void Awake(){base.Awake();raycastTarget=false;}
        void Update(){
            if(Application.isPlaying)return;
            var layout=GetComponentInParent<AirPianoSceneLayout>();
            if(layout!=null){App=layout.GameManager;App.EnsureDesignPreview();}
        }
        protected override void OnPopulateMesh(VertexHelper vh){vh.Clear();}
    }
}
