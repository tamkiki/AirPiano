using UnityEngine;
namespace DesertBloom {
    public sealed partial class BloomApp {
        public void EnsureDesignPreview(){
            if(Application.isPlaying || SceneLayout==null)return;
            Audio=SceneLayout.AudioManager;Serial=SceneLayout.ArduinoManager;Challenge=SceneLayout.GameModeManager;
            BloomCatalog.Initialize();SelectedSongIndex=Mathf.Clamp(SelectedSongIndex,0,BloomSongs.All.Length-1);
            EnsureFlowerState();
            if(Challenge.Chart==null)Challenge.Initialize(this);
        }
        void EnsureFlowerState(){for(int i=0;i<7;i++)if(Attached[i]==null){Open[i]=.45f;Attached[i]=new float[BloomData.Petals[i]];Regrow[i]=new float[BloomData.Petals[i]];for(int j=0;j<Attached[i].Length;j++)Attached[i][j]=1;}}
        public void PrepareInterfaceDesign(){EnsureDesignPreview();var stage=SceneLayout.Viewport.gameObject;UI=stage.GetComponent<BloomUI>();if(UI==null)UI=stage.AddComponent<BloomUI>();UI.Initialize(this);}
        void BindPresentation(){
            Viewport=SceneLayout.MainCamera.GetComponent<BloomViewport>();Viewport.Refresh();
            if(SceneLayout.Flowers!=null)SceneLayout.Flowers.App=this;
            var stage=SceneLayout.Viewport.gameObject;UI=stage.GetComponent<BloomUI>();if(UI==null)UI=stage.AddComponent<BloomUI>();UI.Initialize(this);
            RestoreDisplayQuality();
        }
    }
}
