using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace DesertBloom {
    public sealed partial class BloomUI {
        Button instrument;
        RectTransform instrumentMenu;
        TMP_Text mixStatus;
        readonly TMP_Text[] mixPercent=new TMP_Text[3];
        public Button InstrumentButton=>instrument;
        public Button[] InstrumentOptions {get;}=new Button[3];
        public Button[] MixMuteButtons {get;}=new Button[3];
        public Slider[] MixSliders {get;}=new Slider[3];
        public Button OriginalSoundButton {get;private set;}
        public Button MixSoundButton {get;private set;}
        public Button SoundCloseButton {get;private set;}
        public Button AuditionButton {get;private set;}
        public bool SoundMenuVisible=>instrumentMenu!=null && instrumentMenu.gameObject.activeSelf;
        void InitializeInstrumentUI(RectTransform controls) {
            instrument=Action(controls,"Sound",18,15,270,()=>{
                if(SoundMenuVisible){instrumentMenu.gameObject.SetActive(false);return;}
                app.Challenge.Cancel();app.StopPlayback();CloseSongLibrary();portList.gameObject.SetActive(false);
                instrumentMenu.gameObject.SetActive(true);instrumentMenu.SetAsLastSibling();
            },34);
            instrumentMenu=Panel(transform,"Sound settings overlay",0,0,1280,720);
            instrumentMenu.GetComponent<Image>().color=new Color(.025f,.04f,.07f,.86f);instrumentMenu.GetComponent<Image>().raycastTarget=true;
            var panel=Panel(instrumentMenu,"Choose instrument and mix",310,145,660,424);
            panel.GetComponent<Image>().color=new Color(.09f,.10f,.14f,1);
            Label(panel,"Sound heading",22,10,470,34,"INSTRUMENTS & MIX",23,TextAlignmentOptions.MidlineLeft);
            SoundCloseButton=Action(panel,"Done",548,14,90,()=>{app.StopPlayback();instrumentMenu.gameObject.SetActive(false);ReleaseTextFocus();},30);
            OriginalSoundButton=Action(panel,"Original / solo",22,58,300,()=>{app.StopPlayback();app.UseOriginalSound();},32);
            MixSoundButton=Action(panel,"Mix instruments",338,58,300,()=>{app.StopPlayback();app.SetMixEnabled(true);},32);
            for(int i=0;i<3;i++) {
                int index=i;var choice=(BloomInstrument)i;float y=110+i*68;
                InstrumentOptions[i]=Action(panel,BloomInstruments.Names[i],22,y,162,()=>{app.StopPlayback();app.SetInstrument(choice);app.UseOriginalSound();},30);
                Label(panel,"Character "+i,22,y+31,268,19,BloomInstruments.Character[i],10,TextAlignmentOptions.MidlineLeft);
                MixMuteButtons[i]=Action(panel,"Mix channel "+i,196,y,72,()=>{bool solo=!app.Mixed;BeginMixFromSolo();app.SetMixLevel(index,solo?.6f:app.MixLevels[index]>.001f?0:.6f);},30);
                MixSliders[i]=CreateLevelSlider(panel,"Mix level "+i,294,y+5,260,value=>{BeginMixFromSolo();app.SetMixLevel(index,value);});
                mixPercent[i]=Label(panel,"Mix percent "+i,567,y,70,30,"",12);
            }
            AuditionButton=Action(panel,"Preview sound",22,340,176,app.AuditionSound,31);
            mixStatus=Label(panel,"Sound status",218,336,420,40,"",12,TextAlignmentOptions.MidlineLeft);mixStatus.enableWordWrapping=true;
            Label(panel,"Sound help",22,387,616,22,"Solo keeps one dry instrument. Mix layers the same melody.",11,TextAlignmentOptions.MidlineLeft);
            instrumentMenu.gameObject.SetActive(false);
        }
        void RefreshInstrumentUI() {
            instrument.interactable=true;
            State(instrument,app.Mixed?"Sound: instrument mix  >":"Sound: "+BloomInstruments.Names[(int)app.Instrument]+"  >",app.Mixed);
            if(!SoundMenuVisible)return;
            State(OriginalSoundButton,"Original / solo",!app.Mixed && !app.Harmony && app.Reverb<.001f);
            State(MixSoundButton,"Mix instruments",app.Mixed);
            float total=app.MixLevels.x+app.MixLevels.y+app.MixLevels.z;
            for(int i=0;i<3;i++) {
                State(InstrumentOptions[i],BloomInstruments.Names[i],!app.Mixed && i==(int)app.Instrument);
                State(MixMuteButtons[i],!app.Mixed?"Mix +":app.MixLevels[i]>.001f?"On":"Add",app.Mixed && app.MixLevels[i]>.001f);
                MixSliders[i].SetValueWithoutNotify(app.MixLevels[i]);mixPercent[i].text=Mathf.RoundToInt(app.MixLevels[i]*100)+"%";
            }
            mixStatus.text=app.Mixed?(total<.001f?"Mix muted / raise a level":"Mix / adjust each instrument level"):("Solo / "+BloomInstruments.Names[(int)app.Instrument]+(app.Harmony || app.Reverb>.001f?" / effects enabled":" / original dry tone"));
        }
        void BeginMixFromSolo(){if(app.Mixed)return;int solo=(int)app.Instrument;app.StopPlayback();for(int i=0;i<3;i++)app.SetMixLevel(i,i==solo?.8f:0);}
        public bool KeyboardCaptured=>ModeMenuVisible || ModernModalVisible || EditingPort || Time.frameCount<=textInputReleaseFrame || LibraryVisible || SoundMenuVisible || (portList!=null && portList.gameObject.activeSelf) || app.Challenge.ResultsVisible;
        public void DismissMenus(){if(SoundMenuVisible)app.StopPlayback();modeMenuOpen=false;CloseModernMenus();CloseSongLibrary();if(instrumentMenu!=null)instrumentMenu.gameObject.SetActive(false);if(portList!=null)portList.gameObject.SetActive(false);if(port!=null)port.DeactivateInputField();if(UnityEngine.EventSystems.EventSystem.current!=null)UnityEngine.EventSystems.EventSystem.current.SetSelectedGameObject(null);if(app.Challenge.ResultsVisible)app.Challenge.Cancel();}
    }
}
