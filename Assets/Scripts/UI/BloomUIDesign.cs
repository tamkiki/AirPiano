using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Events;
namespace DesertBloom {
    public sealed partial class BloomUI {
        [Serializable] public struct DesignReference {public string Id;public RectTransform Object;}
        [SerializeField,HideInInspector] bool authoredDesign;
        [SerializeField,HideInInspector] DesignReference[] designReferences;
        public bool AuthoredDesign=>authoredDesign;
        public int RuntimeCreatedDesignObjects {get;private set;}
        public AirPianoInterface Appearance;
        readonly Dictionary<string,RectTransform> designObjects=new Dictionary<string,RectTransform>();
        readonly Dictionary<Transform,string> designIds=new Dictionary<Transform,string>();
        bool bindingDesign;
        readonly Dictionary<string,UnityAction> buttonActions=new Dictionary<string,UnityAction>();
        public string ActionId(Button button)=>designIds.TryGetValue(button.transform,out var id)?id:button.name;
        public void ExecuteDesignAction(string id){if(buttonActions.TryGetValue(NormalizeId(id),out var action))action();}
        void BindAction(Button button,UnityAction action){
            string id=ActionId(button);buttonActions[id]=action;button.onClick.RemoveAllListeners();
            if(button.onClick.GetPersistentEventCount()==0)button.onClick.AddListener(()=>ExecuteDesignAction(id));
        }
        public void SetPianoMix(float value){BeginMixFromSolo();app.SetMixLevel(0,value);}
        public void SetGuitarMix(float value){BeginMixFromSolo();app.SetMixLevel(1,value);}
        public void SetKanteleMix(float value){BeginMixFromSolo();app.SetMixLevel(2,value);}

        sealed class DesignState {
            public RectTransform Rect;public Vector2 Min,Max,Pivot,Position,Size;public Vector3 Scale;public Quaternion Rotation;
            public Graphic Graphic;public Color Color;public Sprite Sprite;public Image.Type ImageType;
            public TMP_Text Text;public string Content;public float FontSize;public FontStyles FontStyle;public TMP_FontAsset Font;
            public TextAlignmentOptions Alignment;public bool Wrap;public Vector4 Margin;
            public DesignState(RectTransform r){Rect=r;Min=r.anchorMin;Max=r.anchorMax;Pivot=r.pivot;Position=r.anchoredPosition;Size=r.sizeDelta;Scale=r.localScale;Rotation=r.localRotation;
                Graphic=r.GetComponent<Graphic>();if(Graphic!=null)Color=Graphic.color;
                var image=r.GetComponent<Image>();if(image!=null){Sprite=image.sprite;ImageType=image.type;}
                Text=r.GetComponent<TMP_Text>();if(Text!=null){Content=Text.text;FontSize=Text.fontSize;FontStyle=Text.fontStyle;Font=Text.font;Alignment=Text.alignment;Wrap=Text.enableWordWrapping;Margin=Text.margin;}
            }
            public void Restore(){if(Rect==null)return;Rect.anchorMin=Min;Rect.anchorMax=Max;Rect.pivot=Pivot;Rect.anchoredPosition=Position;Rect.sizeDelta=Size;Rect.localScale=Scale;Rect.localRotation=Rotation;
                if(Graphic!=null)Graphic.color=Color;var image=Rect.GetComponent<Image>();if(image!=null){image.sprite=Sprite;image.type=ImageType;}
                if(Text!=null){Text.text=Content;Text.fontSize=FontSize;Text.fontStyle=FontStyle;Text.font=Font;Text.alignment=Alignment;Text.enableWordWrapping=Wrap;Text.margin=Margin;}
            }
        }
        List<DesignState> BeginDesignBinding(){
            buttonActions.Clear();designObjects.Clear();designIds.Clear();designIds[transform]="Interface";
            if(app.SceneLayout!=null){designIds[app.SceneLayout.Panels]="Panels";designIds[app.SceneLayout.PianoKeyboard]="Keyboard";designIds[app.SceneLayout.Overlays]="Dialogs";}
            if(designReferences!=null)foreach(var item in designReferences)if(item.Object!=null){string id=NormalizeId(item.Id);designObjects[id]=item.Object;designIds[item.Object]=id;}
            Appearance=GetComponentInParent<AirPianoInterface>();
            bindingDesign=authoredDesign;
            if(!authoredDesign)return null;
            var states=new List<DesignState>();foreach(var rect in GetComponentsInChildren<RectTransform>(true))states.Add(new DesignState(rect));return states;
        }
        string DesignId(Transform parent,string name){if(!designIds.TryGetValue(parent,out var id)){id=parent.name;designIds[parent]=id;}return NormalizeId(id+"/"+name);}
        static readonly string[,] FriendlyRoles={
            {"Performance controls","Top bar"},{"Your performance","Free Mode"},{"Song library","Game Mode"},{"Ode to Joy guide","Practice guidance"},
            {"Browse song library","Song selection"},{"Challenge result overlay","Results"},{"Demo / P","Guidance"},{"Reset / R","Reset"}
        };
        static string NormalizeId(string id){for(int i=0;i<FriendlyRoles.GetLength(0);i++)id=id.Replace("/"+FriendlyRoles[i,0],"/"+FriendlyRoles[i,1]);return id;}
        public RectTransform DesignObject(string id)=>designObjects.TryGetValue(NormalizeId(id),out var value)?value:null;
        public bool NameDesignObjects(){bool changed=false;foreach(var item in designObjects)if(item.Value!=null)for(int i=0;i<FriendlyRoles.GetLength(0);i++)if(item.Value.name==FriendlyRoles[i,0]){item.Value.name=FriendlyRoles[i,1];changed=true;}return changed;}
        public void FinishAuthoring(){
            var list=new List<DesignReference>();foreach(var pair in designObjects)if(pair.Value!=null)list.Add(new DesignReference{Id=pair.Key,Object=pair.Value});designReferences=list.ToArray();authoredDesign=true;
            if(app.SceneLayout!=null)app.SceneLayout.AuthoredUIElements=GetComponentsInChildren<RectTransform>(true);
        }
        public Sprite[] DesignArtwork()=>new[]{rounded,ivorySprite,starSprite};
        public void AssignArtwork(Sprite[] assets){Appearance.Panel=assets[0];Appearance.Key=assets[1];Appearance.Star=assets[2];}
        public void RefreshDesignPreview(){Refresh();}
        public void RestoreMode(bool game,bool level){GameModeSelected=game;LevelSelected=level;}
        static T Component<T>(GameObject obj) where T:UnityEngine.Component {var value=obj.GetComponent<T>();return value!=null?value:obj.AddComponent<T>();}
        static void RemoveDesignObject(GameObject obj){if(Application.isPlaying)Destroy(obj);else DestroyImmediate(obj);}
    }
}
