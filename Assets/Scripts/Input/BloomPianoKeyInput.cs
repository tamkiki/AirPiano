using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace DesertBloom {
    public sealed class BloomPianoKeyInput : MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler {
        [Header("Press animation")]
        [Range(0,.15f)] public float ScaleTravel=.035f;
        [Range(0,12)] public float PressDepth=2.2f;
        Vector3 restScale=Vector3.one;
        BloomApp app;int note;RectTransform rect;Vector2 rest;Image flash;float impulse,depression;bool gesture,held,released;Button button;
        public bool Held=>held;
        public void Initialize(BloomApp performance,int zone,Image highlight,RectTransform artwork){app=performance;note=zone;rect=artwork;rest=rect.anchoredPosition;restScale=rect.localScale;flash=highlight;button=GetComponent<Button>();}
        public void ClickFallback(){if(!gesture)app.TriggerNote(note);}
        public void OnPointerDown(PointerEventData data){
            if(data.button!=PointerEventData.InputButton.Left)return;
            gesture=true;released=false;
            // Consume a countdown press even if released after Go; require a fresh gesture.
            // The visual button state is refreshed in LateUpdate. A fresh press on
            // the Go frame must use the current clock rather than last frame's lock.
            bool readyOnGo=app.Challenge!=null && app.Challenge.Active
                && AudioSettings.dspTime>=app.Challenge.Engine.Origin
                && (app.UI==null || !app.UI.KeyboardCaptured);
            if((!button.IsInteractable() && !readyOnGo) || !app.LiveInputAllowed){held=false;return;}
            held=true;app.TriggerNote(note);
        }
        public void OnPointerUp(PointerEventData data){if(data.button!=PointerEventData.InputButton.Left)return;held=false;released=true;}
        public void OnPointerExit(PointerEventData data){held=false;}
        public void Pulse(){impulse=depression=1;Apply();}
        void Apply(){if(rect==null)return;rect.localScale=restScale*(1-ScaleTravel*depression);rect.anchoredPosition=rest+Vector2.down*(PressDepth*depression);if(flash!=null)flash.color=new Color(1,1,1,impulse*.10f);}
        void LateUpdate(){impulse=Mathf.MoveTowards(impulse,0,Time.unscaledDeltaTime*8);depression=Mathf.Lerp(depression,Mathf.Max(held?1:0,impulse),1-Mathf.Exp(-35*Time.unscaledDeltaTime));Apply();if(released){gesture=false;released=false;}}
        public void ResetInteraction(){gesture=held=released=false;impulse=depression=0;Apply();}
        void OnDisable(){ResetInteraction();}
        void OnApplicationFocus(bool focused){if(!focused)ResetInteraction();}
    }
}
