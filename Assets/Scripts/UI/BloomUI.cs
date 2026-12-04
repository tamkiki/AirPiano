using System;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace DesertBloom
{
    // Retained UI and signed-distance-field text: no low-resolution OnGUI bitmap scaling.
    public sealed partial class BloomUI : MonoBehaviour
    {
        BloomApp app;
        TMP_FontAsset font;
        TMP_InputField port;
        int textInputReleaseFrame=-1;
        TMP_Text guideProgress,guideSequence,status;
        RectTransform guidePanel,portList;
        Image[] keys=new Image[7];
        TMP_Text[] noteLabels=new TMP_Text[7];
        Button guide,demo,takeReplay,connect,reset;
        public Button DemoButton => demo;
        public Button ReplayButton => takeReplay;
        public Button GuideButton=>guide;
        public TMP_InputField PortInput=>port;
        public Button PortsButton {get;private set;}
        public Button ConnectButton=>connect;
        Sprite rounded;
        Texture2D roundedTexture;
        readonly BloomPianoKeyInput[] keyPress=new BloomPianoKeyInput[7];
        public void PulseKey(int note){if(note>=0 && note<keyPress.Length && keyPress[note]!=null)keyPress[note].Pulse();}
        public bool EditingPort => port!=null && port.isFocused;
        public TMP_FontAsset Font => font;
        public Button[] PianoKeys {get;}=new Button[7];
        public RectTransform Stage => (RectTransform)transform;
        public Canvas Canvas => GetComponentInParent<Canvas>();
        Color ink=>Appearance!=null?Appearance.Text:new Color(1,.95f,.88f,1);
        Color idle=>Appearance!=null?Appearance.ButtonIdle:new Color(1,.94f,.86f,.095f);
        Color active=>Appearance!=null?Appearance.ButtonSelected:new Color(.92f,.55f,.29f,.29f);

        public void Initialize(BloomApp performance) {
            app=performance;
            var savedDesign=BeginDesignBinding();
            font=Resources.Load<TMP_FontAsset>("Fonts & Materials/LiberationSans SDF");
            if(font==null)throw new InvalidOperationException("TMP Essential Resources are required. Use Desert Bloom / Build Windows.");
            if(Appearance!=null && Appearance.Panel!=null)rounded=Appearance.Panel;
            else{roundedTexture=MakeRoundedTexture();rounded=Sprite.Create(roundedTexture,new Rect(0,0,128,128),new Vector2(.5f,.5f),200,0,SpriteMeshType.FullRect,new Vector4(32,32,32,32));}
            if(EventSystem.current==null && app.SceneLayout==null){var input=new GameObject("UI input",typeof(EventSystem),typeof(StandaloneInputModule));input.transform.SetParent(app.transform,false);}

            var top=Panel(transform,"Performance controls",226,16,828,64);
            guide=Action(top,"Guide",302,15,160,()=>{modeMenuOpen=false;app.SetGuide(!app.Guide);},34);
            reset=Action(top,"Reset / R",476,15,150,()=>{DismissMenus();app.ResetPerformance();},34);
            demo=Action(top,"Demo / P",640,15,170,()=>{if(app.Demo)app.StopPlayback();else app.StartDemo();},34);

            guidePanel=Panel(transform,"Ode to Joy guide",256,540,768,48);
            guideProgress=Label(guidePanel,"Guide step",16,1,736,24,"",12);
            guideSequence=Label(guidePanel,"Guide sequence",16,23,736,23,"",13);
            var keyboard=Panel(transform,"Seven piano keys",248,596,784,102);
            for(int i=0;i<7;i++) {
                int note=i;float x=8+i*(768f/7)+3;
                var b=Action(keyboard,"Key "+(i+1),x,6,102,()=>app.TriggerNote(note),89);
                PianoKeys[i]=b;b.transition=Selectable.Transition.None;
                var existing=b.transform.Find("Label");if(existing!=null)RemoveDesignObject(existing.gameObject);
                // Keep a stationary, full-size raycast surface while animating only the artwork.
                b.GetComponent<Image>().color=Color.clear;
                var face=Image(b.transform,"Key face",0,0,102,89,idle,false);keys[i]=face;b.targetGraphic=face;
                noteLabels[i]=Label(face.transform,"Note",0,8,102,44,(i+1).ToString(),36);noteLabels[i].fontStyle=FontStyles.Bold;
                keyStatus[i]=Label(face.transform,"Key status",0,40,102,23,"",11);
                keyShortcuts[i]=Label(face.transform,"Shortcut",0,56,102,26,"ASDFGHJ"[i].ToString(),18);keyShortcuts[i].fontStyle=FontStyles.Bold;
                var pressFlash=Image(face.transform,"Press glow",1,1,100,87,new Color(1,1,1,0));
                keyPress[i]=Component<BloomPianoKeyInput>(b.gameObject);keyPress[i].Initialize(app,note,pressFlash,(RectTransform)face.transform);
                b.onClick.RemoveAllListeners();if(b.onClick.GetPersistentEventCount()==0)b.onClick.AddListener(keyPress[i].ClickFallback);
            }

            var serial=Panel(transform,"Arduino connection",12,18,300,220);
            Label(serial,"Serial title",14,10,272,24,"ARDUINO / AIR PIANO",13,TextAlignmentOptions.MidlineLeft);
            MakeInput(serial,14,46,190,34);
            PortsButton=Action(serial,"Ports",214,46,72,ShowPorts,34);
            Label(serial,"Protocol",14,88,272,24,"9600 baud / 7 zones",13);
            connect=Action(serial,"Connect",14,122,272,()=>{if(app.Serial.Running)app.Serial.Disconnect();else {app.Serial.Port=port.text;app.Serial.Connect();}},36);
            status=Label(serial,"Status",14,168,272,44,"",12,TextAlignmentOptions.TopLeft);status.enableWordWrapping=true;
            var takePanel=Panel(transform,"Your performance",12,214,198,132);
            takeReplay=Action(takePanel,"Replay my playing",12,57,174,()=>{modeMenuOpen=false;if(app.TakeReplay)app.StopPlayback();else app.StartReplay();},29);
            Action(takePanel,"New take",12,94,174,()=>{modeMenuOpen=false;app.NewTake();},26);
            portList=Panel(transform,"COM port list",12,202,198,40);portList.gameObject.SetActive(false);
            InitializeChallengeUI();
            InitializeInstrumentUI(top);
            InitializeModernUI(top,serial,takePanel);
            if(savedDesign!=null)foreach(var state in savedDesign)state.Restore();
            bindingDesign=false;
            if(Application.isPlaying)Refresh();
        }
        RectTransform Rect(Transform parent,string name,float x,float y,float w,float h) {
            if(parent==transform && app.SceneLayout!=null)parent=app.SceneLayout.UiParent(name);
            string id=DesignId(parent,name);
            if(designObjects.TryGetValue(id,out var known) && known!=null)return known;
            var authored=parent.Find(name) as RectTransform;
            if(authored!=null && app.SceneLayout!=null && app.SceneLayout.IsAuthored(authored)){designObjects[id]=authored;designIds[authored]=id;return authored;}
            if(Application.isPlaying && authoredDesign)RuntimeCreatedDesignObjects++;
            var obj=new GameObject(name,typeof(RectTransform));obj.transform.SetParent(parent,false);
            var r=(RectTransform)obj.transform;r.anchorMin=r.anchorMax=new Vector2(0,1);r.pivot=new Vector2(0,1);r.anchoredPosition=new Vector2(x,-y);r.sizeDelta=new Vector2(w,h);
            designObjects[id]=r;designIds[r]=id;return r;
        }
        Image Image(Transform parent,string name,float x,float y,float w,float h,Color c,bool round=true) {
            var r=Rect(parent,name,x,y,w,h);var image=r.GetComponent<Image>();if(image==null)image=r.gameObject.AddComponent<Image>();image.color=c;image.raycastTarget=false;
            if(round){image.sprite=rounded;image.type=UnityEngine.UI.Image.Type.Sliced;}return image;
        }
        RectTransform Panel(Transform parent,string name,float x,float y,float w,float h) => (RectTransform)Image(parent,name,x,y,w,h,new Color(.105f,.075f,.10f,.75f)).transform;
        TMP_Text Label(Transform parent,string name,float x,float y,float w,float h,string text,float size,TextAlignmentOptions alignment=TextAlignmentOptions.Center) {
            var r=Rect(parent,name,x,y,w,h);var label=r.GetComponent<TextMeshProUGUI>();if(label==null)label=r.gameObject.AddComponent<TextMeshProUGUI>();label.font=font;label.fontSize=Mathf.Max(12,size);label.color=ink;label.text=text;label.alignment=alignment;
            label.enableWordWrapping=false;label.overflowMode=TextOverflowModes.Ellipsis;label.raycastTarget=false;label.extraPadding=true;return label;
        }
        Button Action(Transform parent,string text,float x,float y,float w,UnityAction clicked,float h=29) {
            var image=Image(parent,text,x,y,w,h,idle);image.raycastTarget=true;
            var b=image.GetComponent<Button>();if(b==null)b=image.gameObject.AddComponent<Button>();b.targetGraphic=image;
            if(!authoredDesign){var colors=b.colors;colors.highlightedColor=new Color(1,1,1,1);colors.pressedColor=new Color(1,.75f,.48f,1);colors.selectedColor=Color.white;b.colors=colors;}
            b.navigation=new Navigation{mode=Navigation.Mode.None};
            BindAction(b,()=>{if(!EditingPort && EventSystem.current!=null)EventSystem.current.SetSelectedGameObject(null);clicked();});
            if(!(authoredDesign && b.GetComponent<BloomPianoKeyInput>()!=null))Label(b.transform,"Label",3,0,w-6,h,text,12);return b;
        }
        void MakeInput(Transform parent,float x,float y,float w,float h) {
            var bg=Image(parent,"COM port",x,y,w,h,new Color(.04f,.05f,.08f,.9f));bg.raycastTarget=true;
            port=Component<TMP_InputField>(bg.gameObject);port.targetGraphic=bg;
            var clip=Rect(bg.transform,"Text viewport",6,1,w-12,h-2);Component<RectMask2D>(clip.gameObject);
            var text=(TextMeshProUGUI)Label(clip,"Text",0,0,w-12,h-2,"",13,TextAlignmentOptions.MidlineLeft);
            port.textViewport=clip;port.textComponent=text;
            port.SetTextWithoutNotify(app.Serial.Port);
            var placeholder=Label(clip,"Placeholder",0,0,w-12,h-2,"COM / auto",12,TextAlignmentOptions.MidlineLeft);placeholder.color=new Color(1,.94f,.86f,.5f);port.placeholder=placeholder;
            port.lineType=TMP_InputField.LineType.SingleLine;port.characterLimit=32;
            // Submit can blur the field before BloomApp.Update polls the same Return key.
            port.onEndEdit.RemoveAllListeners();port.onEndEdit.AddListener(_=>textInputReleaseFrame=Time.frameCount+1);
        }
        Slider CreateLevelSlider(Transform parent,string name,float x,float y,float w,UnityAction<float> changed) {
            var root=Rect(parent,name,x,y,w,24);
            var hit=Component<Image>(root.gameObject);hit.color=new Color(1,1,1,.008f);hit.raycastTarget=true;
            Image(root,"Track",0,10,w,4,new Color(1,.93f,.82f,.24f));
            var slider=Component<Slider>(root.gameObject);slider.minValue=0;slider.maxValue=1;
            var handle=Image(root,"Handle",0,3,13,14,new Color(1,.86f,.67f));handle.raycastTarget=true;
            handle.rectTransform.sizeDelta=new Vector2(13,-6);handle.rectTransform.anchoredPosition=Vector2.zero;
            slider.handleRect=handle.rectTransform;slider.targetGraphic=handle;slider.navigation=new Navigation{mode=Navigation.Mode.None};slider.onValueChanged.RemoveAllListeners();if(slider.onValueChanged.GetPersistentEventCount()==0)slider.onValueChanged.AddListener(changed);return slider;
        }
        void ShowPorts() {
            if(portList.gameObject.activeSelf){portList.gameObject.SetActive(false);return;}
            foreach(Transform child in portList)Destroy(child.gameObject);
            var ports=ArduinoInput.Ports();portList.sizeDelta=new Vector2(198,Mathf.Max(40,12+ports.Length*32));
            if(ports.Length==0)Label(portList,"No devices",12,6,174,28,"No COM ports found",12);
            for(int i=0;i<ports.Length;i++){string selected=ports[i];Action(portList,selected,12,6+i*32,174,()=>{port.text=selected;portList.gameObject.SetActive(false);});}
            portList.gameObject.SetActive(true);portList.SetAsLastSibling();
        }
        void State(Button b,string text,bool on=false) {b.GetComponent<Image>().color=on?active:idle;var label=b.GetComponentInChildren<TMP_Text>(true);if(label.text!=text)label.text=text;if(UseModeDropdowns){var tint=ink;tint.a*=b.IsInteractable()?1f:.42f;label.color=tint;}}
        void LateUpdate(){if(Application.isPlaying && app!=null)Refresh();}
        void Refresh() {
            RefreshModernUI();
            RefreshInstrumentUI();
            State(guide,"Practice "+(app.Guide?"ON":"OFF"),!GameModeSelected && app.Guide);
            State(demo,app.Demo?"Stop guidance":"Guidance",app.Demo);
            State(takeReplay,app.TakeReplay?"Stop replay":UseModeDropdowns?"Replay":"Replay my playing",app.TakeReplay);takeReplay.interactable=app.RecordedCount>0;
            State(connect,app.Serial.Running?"Disconnect":"Connect Arduino",app.Serial.Running);
            if(status.text!=app.Serial.Status)status.text=app.Serial.Status;
            guidePanel.gameObject.SetActive(app.Guide && !GameModeSelected && !app.Challenge.Active && !app.Challenge.ResultsVisible && !app.Demo);
            var song=app.SelectedSong;
            if(app.Guide){
                guideProgress.text="LEVEL "+song.Level+" / "+song.Title+"    "+(app.GuideStep+1)+" / "+song.Notes.Length;
                guideSequence.text=app.Feedback.FeedbackActive(AudioSettings.dspTime) || TargetNote()<0?"":"PRESS "+(song.Notes[app.GuideStep]+1)+" / "+"ASDFGHJ"[song.Notes[app.GuideStep]];
            }
            RefreshKeyboard();
            RefreshChallengeUI();
            if(UseModeDropdowns){RefreshActionTextStates(freeContext);RefreshActionTextStates(gameContext);RefreshActionTextStates(freeModeButton.transform.parent);}
        }
        void RefreshActionTextStates(Transform parent){
            foreach(Transform child in parent){var button=child.GetComponent<Button>();if(button==null)continue;var label=button.GetComponentInChildren<TMP_Text>(true);if(label==null)continue;var tint=ink;tint.a*=button.IsInteractable()?1f:.42f;label.color=tint;}
        }
        static Texture2D MakeRoundedTexture() {
            const int size=128;var t=new Texture2D(size,size,TextureFormat.RGBA32,false){name="High density rounded UI",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Bilinear};
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++){float dx=Mathf.Max(Mathf.Abs(x-(size-1)*.5f)-39,0),dy=Mathf.Max(Mathf.Abs(y-(size-1)*.5f)-39,0);pixels[y*size+x]=new Color(1,1,1,Mathf.Clamp01(25-Mathf.Sqrt(dx*dx+dy*dy)));}
            t.SetPixels(pixels);t.Apply();return t;
        }
        void OnDestroy(){if(authoredDesign || !Application.isPlaying)return;DestroyKeyboardSkin();if(rounded)Destroy(rounded);if(roundedTexture)Destroy(roundedTexture);if(starSprite)Destroy(starSprite);if(starTexture)Destroy(starTexture);}
    }
}
