using TMPro;
using UnityEngine;

namespace DesertBloom
{
    public sealed partial class BloomUI
    {
        readonly TMP_Text[] keyStatus=new TMP_Text[7];
        readonly TMP_Text[] keyShortcuts=new TMP_Text[7];
        static readonly Color GrayKey=Color.white,GoldKey=new Color(242/255f,198/255f,109/255f,1),GreenKey=new Color(141/255f,189/255f,157/255f,1),RedKey=new Color(228/255f,154/255f,159/255f,1);
        public Color KeyColor(int note)=>keys[note].color;
        int TargetNote() {
            if(app.Challenge.ResultsVisible || app.Replay)return -1;
            if(app.Challenge.Active)return app.Challenge.CueKey;
            if(GameModeSelected)return -1;
            return app.Guide?app.SelectedSong.Notes[app.GuideStep]:-1;
        }
        public BloomKeyState KeyState(int note)=>app.Feedback.State(note,TargetNote(),app.Challenge.Active?app.Challenge.PresentationTime:AudioSettings.dspTime);
        void RefreshKeyboard() {
            double now=app.Challenge.Active?app.Challenge.PresentationTime:AudioSettings.dspTime;int target=TargetNote();
            for(int i=0;i<7;i++) {
                var state=app.Feedback.State(i,target,now);Color c=Appearance!=null?Appearance.IdleKey:GrayKey;
                float beatFlash=app.Challenge.Active?Mathf.Exp(-Mathf.Pow((float)((now-app.Challenge.Engine.Due)/.09),2)):.25f;
                if(state==BloomKeyState.Target)c=Color.Lerp(Appearance!=null?Appearance.TargetKey:GoldKey,new Color(1,.91f,.68f,1),.06f+.12f*beatFlash);
                else if(state==BloomKeyState.Correct || state==BloomKeyState.Played)c=Appearance!=null?Appearance.CorrectKey:GreenKey;
                else if(state==BloomKeyState.Wrong || state==BloomKeyState.Miss)c=Appearance!=null?Appearance.WrongKey:RedKey;
                keys[i].color=c;
                Color textColor=ReadableKeyInk(c);
                noteLabels[i].color=textColor;
                string status=state==BloomKeyState.Target?"Press":(state==BloomKeyState.Correct || state==BloomKeyState.Played)?"Correct":(state==BloomKeyState.Wrong || state==BloomKeyState.Miss)?"Miss":"";
                keyStatus[i].text=GameModeSelected?status:"";
                keyStatus[i].color=textColor;
                keyShortcuts[i].color=textColor;
                string name=(i+1).ToString();if(noteLabels[i].text!=name)noteLabels[i].text=name;
            }
        }
        // Feedback colors are designer-editable. Keep numbers, shortcuts and symbols readable.
        static Color ReadableKeyInk(Color background){
            float luminance=.2126f*Mathf.GammaToLinearSpace(background.r)+.7152f*Mathf.GammaToLinearSpace(background.g)+.0722f*Mathf.GammaToLinearSpace(background.b);
            var dark=new Color(.04f,.06f,.08f,1);
            float darkLuminance=.2126f*Mathf.GammaToLinearSpace(dark.r)+.7152f*Mathf.GammaToLinearSpace(dark.g)+.0722f*Mathf.GammaToLinearSpace(dark.b);
            float lightContrast=1.05f/(luminance+.05f),darkContrast=(luminance+.05f)/(darkLuminance+.05f);
            if(lightContrast>=darkContrast)return Color.white;
            return darkContrast>=4.5f?dark:Color.black;
        }
    }
}
