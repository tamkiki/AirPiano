using TMPro;
using UnityEngine;
namespace DesertBloom {
 public sealed partial class BloomUI {
  RectTransform focusPauseOverlay;TMP_Text focusPauseTitle;
  void InitializePauseUI(){
   focusPauseOverlay=Panel(transform,"Paused game overlay",0,0,1280,720);
   var shade=focusPauseOverlay.GetComponent<UnityEngine.UI.Image>();shade.color=new Color(.035f,.055f,.08f,.9f);shade.raycastTarget=true;
   focusPauseTitle=Label(focusPauseOverlay,"Pause heading",300,275,680,52,"Game paused",30);
   Label(focusPauseOverlay,"Pause explanation",300,337,680,66,"Return to the game window to resume.\nTiming is paused. No points are lost.",18);
   focusPauseOverlay.gameObject.SetActive(false);
  }
  void RefreshPauseUI(){
   bool paused=app.FocusPaused;focusPauseOverlay.gameObject.SetActive(paused);
   if(paused){focusPauseTitle.text=app.FocusPauseText;focusPauseOverlay.SetAsLastSibling();}
  }
 }
}
