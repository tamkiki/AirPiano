using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertBloom {
    public sealed partial class BloomUI {
        RectTransform rulesScrim;Button freeRules,gameRules,freeSongButton;
        public Button FreeSongButton=>freeSongButton;TMP_Text rulesExample,rulesBody;
        public string RulesText=>rulesBody.text;
        public bool RulesVisible=>rulesScrim!=null && rulesScrim.gameObject.activeSelf;
        public Button RulesButton=>GameModeSelected?gameRules:freeRules;
        void InitializeRulesUI(){
            Place(freeContext,12,112,210,326);
            freeSongButton=Action(freeContext,"Choose song",12,132,186,OpenFreeSongSelection,30);
            freeRules=Action(freeContext,"How to play",12,280,186,ShowRules,28);
            Place(gameContext,12,112,210,434);
            gameRules=Action(gameContext,"How to play",12,360,186,ShowRules,28);
            rulesScrim=Panel(transform,"How to play overlay",0,0,1280,720);
            var shade=rulesScrim.GetComponent<Image>();shade.color=new Color(.025f,.04f,.07f,.94f);shade.raycastTarget=true;
            var panel=Panel(rulesScrim,"Rules dialog",276,104,728,512);panel.GetComponent<Image>().color=new Color(.09f,.11f,.16f,1);
            Label(panel,"Rules title",24,14,550,36,"How to play",25,TextAlignmentOptions.MidlineLeft);
            Action(panel,"Got it",610,16,94,()=>{rulesScrim.gameObject.SetActive(false);ReleaseTextFocus();},32);
            rulesBody=Label(panel,"Mode and scoring rules",28,70,672,350,"",19,TextAlignmentOptions.TopLeft);
            rulesBody.enableWordWrapping=true;
            rulesExample=Label(panel,"Score example",28,430,672,60,"",16,TextAlignmentOptions.TopLeft);
            rulesExample.enableWordWrapping=true;rulesExample.color=new Color(1,.84f,.57f);
            rulesScrim.gameObject.SetActive(false);
        }
        public void ShowRules(){
            if(app.Challenge.Active || app.Replay)return;
            rulesBody.text=GameModeSelected?
                "<b>GAME MODE</b>\n1. Choose a level and speed, then press Start playing.\n2. Wait for Go. Press the yellow numbered key on the beat.\n3. Release before repeating the same key.\n\n<b>FEEDBACK</b>\nYellow Press = next key. Green Correct = correct note.\nRed Miss = wrong key or missed beat.\nMissed beats advance automatically. The song ends on time.":
                "<b>FREE MODE</b>\n1. Press keys 1-7 or A S D F G H J, or use your hand.\n2. Play freely. Your notes are recorded automatically.\n3. Choose Replay my playing to hear your recording.\n\n<b>OPTIONAL HELP</b>\nChoose song for Practice and Guidance.\nPractice: follow the yellow key. Green = correct; red = wrong.\nGuidance: watch and listen to the selected song.\nRelease before repeating the same key.";
            if(UseModeDropdowns && !GameModeSelected)rulesBody.text=rulesBody.text.Replace("Replay my playing","Replay").Replace("Choose song for Practice and Guidance.","Choose Song practice to select a song for Practice and Guidance.");
            rulesBody.fontSize=19;
            rulesBody.text+="\n\nKeyboard: 1-7 / A S D F G H J, or click a key.\nArduino: connect in Settings; 7 zones over 2-35 cm. Lift to repeat.";
            rulesExample.text=GameModeSelected?
                "100 points total. Per note: Perfect 100% / Good 60% / Miss 0%.\nRed feedback does not subtract points. Countdown and too-early input are silent and unscored.":
                "No score or penalties. Use New take to start a fresh recording.\nDuring Guidance or Replay, press Stop to return to playing.";
            DismissMenus();rulesScrim.gameObject.SetActive(true);rulesScrim.SetAsLastSibling();
        }
    }
}
