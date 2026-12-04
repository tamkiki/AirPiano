using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace DesertBloom
{
    public sealed partial class BloomUI
    {
        readonly List<Button> levels=new List<Button>();
        Button startRun,offset,nextLevel,replayRun;
        TMP_Text runHeader,runFeedback,runNext,resultTitle,resultGrade,resultStats,resultCounts,resultAdvice,resultBest;
        RectTransform runHud,resultScrim;
        Image runProgress;
        readonly Image[] stars=new Image[5];
        Sprite starSprite;
        Texture2D starTexture;
        public Button StartRunButton => startRun;
        public Button[] LevelButtons => levels.ToArray();
        public bool ResultPanelVisible => resultScrim!=null && resultScrim.gameObject.activeSelf;
        public Button ResultCloseButton {get;private set;}
        public Button ResultSongsButton {get;private set;}
        void InitializeChallengeUI() {
            InitializeSongLibrary();

            runHud=Panel(transform,"Challenge progress",256,518,768,70);
            runHeader=Label(runHud,"Challenge score",16,3,736,22,"",12);
            runFeedback=Label(runHud,"Live judgment",16,25,736,24,"",15);
            runNext=Label(runHud,"Next target",16,49,736,17,"",11);
            Image(runHud,"Progress track",16,67,736,3,new Color(1,1,1,.14f),false);
            runProgress=Image(runHud,"Progress",16,67,0,3,new Color(1,.78f,.34f),false);

            resultScrim=(RectTransform)Image(transform,"Challenge result overlay",0,0,1280,720,new Color(.035f,.05f,.08f,.8f),false).transform;
            resultScrim.GetComponent<Image>().raycastTarget=true;
            var results=Panel(resultScrim,"Performance evaluation",318,190,644,338);
            results.GetComponent<Image>().color=new Color(.105f,.075f,.12f,.98f);
            resultTitle=Label(results,"Result song",16,12,520,30,"",20);
            resultTitle.overflowMode=TextOverflowModes.Ellipsis;
            ResultCloseButton=Action(results,"Close",548,12,74,app.Challenge.Cancel,27);
            resultGrade=Label(results,"Grade and score",16,44,612,45,"",31);
            MakeStarSprite();
            for(int i=0;i<5;i++){stars[i]=Image(results,"Star "+(i+1),212+i*46,96,36,36,Color.white,false);stars[i].sprite=starSprite;}
            resultStats=Label(results,"Accuracy and combo",16,145,612,24,"",15);
            resultCounts=Label(results,"Note breakdown",16,175,612,23,"",13);
            resultAdvice=Label(results,"Performance advice",20,207,604,39,"",15);resultAdvice.enableWordWrapping=true;
            resultBest=Label(results,"Personal best",16,250,612,22,"",13);
            Action(results,"Try again",22,291,143,app.Challenge.StartRun,32);
            replayRun=Action(results,"Replay my run",179,291,143,()=>{app.Challenge.HideResults();app.StartReplay();},32);
            nextLevel=Action(results,"Next song",336,291,143,()=>{app.SelectSong(BloomCatalog.NextSong(app.SelectedSongIndex));app.Challenge.StartRun();},32);
            ResultSongsButton=Action(results,"Choose song",493,291,129,()=>browseSongs.onClick.Invoke(),32);
            resultScrim.gameObject.SetActive(false);
        }
        void MakeStarSprite() {
            if(Appearance!=null && Appearance.Star!=null){starSprite=Appearance.Star;return;}
            const int size=192;
            var vertices=new Vector2[10];
            for(int i=0;i<10;i++){float a=Mathf.PI*.5f-i*Mathf.PI/5;vertices[i]=new Vector2(96,96)+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*(i%2==0?90:39.6f);}
            starTexture=new Texture2D(size,size,TextureFormat.RGBA32,false){name="Antialiased star badge",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            var pixels=new Color[size*size];
            for(int y=0;y<size;y++)for(int x=0;x<size;x++) {
                float alpha=0;
                for(int s=0;s<4;s++) {
                    var p=new Vector2(x+(s%2)*.5f+.25f,y+(s/2)*.5f+.25f);bool inside=false;
                    for(int i=0,j=9;i<10;j=i++)if((vertices[i].y>p.y)!=(vertices[j].y>p.y) && p.x<(vertices[j].x-vertices[i].x)*(p.y-vertices[i].y)/(vertices[j].y-vertices[i].y)+vertices[i].x)inside=!inside;
                    if(inside)alpha+=.25f;
                }
                pixels[y*size+x]=new Color(1,1,1,alpha);
            }
            starTexture.SetPixels(pixels);starTexture.Apply();
            starSprite=Sprite.Create(starTexture,new Rect(0,0,size,size),new Vector2(.5f,.5f),100);
        }
        void RefreshChallengeUI() {
            var challenge=app.Challenge;var engine=challenge.Engine;var chart=challenge.Chart;var song=app.SelectedSong;
            bool busy=challenge.Active;
            RefreshSongLibrary();
            State(gameSpeed,"Speed: "+challenge.Speed.ToString("0.00")+(UseModeDropdowns?"x":"x  >"),challenge.Speed!=1);gameSpeed.interactable=!busy && !app.Replay && !challenge.ResultsVisible;
            State(startRun,UseModeDropdowns?"Start playing":busy?"End run":app.Replay?"Stop playback":LevelSelected?"Start Level "+song.Level:"Choose a level first",busy || (UseModeDropdowns && LevelSelected && !app.Replay));
            if(UseModeDropdowns)startRun.interactable=LevelSelected && song.Available && !busy && !app.Replay && !challenge.ResultsVisible;
            State(browseSongs,UseModeDropdowns?"Choose a level":LevelSelected?"Change level":"1  Choose a level",!LevelSelected);
            State(offset,"Arduino offset: "+(challenge.arduinoOffsetSeconds*1000).ToString("F0")+" ms");offset.interactable=!busy;
            guide.interactable=!GameModeSelected && !busy && !app.Replay;demo.interactable=app.SelectedSong.Available && !busy && !app.TakeReplay;
            takeReplay.interactable=app.RecordedCount>0;
            runHud.gameObject.SetActive(busy);
            if(busy) {
                int total=song.Notes.Length;
                runHeader.text="LEVEL "+song.Level+" / "+song.Title+"    "+engine.Index+" / "+total+"    SCORE "+engine.Score+" / 100    COMBO "+engine.Combo;
                bool counting=engine.State==BloomRunState.Countdown;
                bool showGo=!counting && challenge.PresentationTime-engine.Origin<.45;
                runFeedback.text=counting?"GET READY  "+Math.Max(1,(int)Math.Ceiling(engine.Origin-AudioSettings.dspTime))+" / First key: "+(engine.Expected+1)+" / "+"ASDFGHJ"[engine.Expected]:showGo?"GO / Follow the yellow Press key":"";
                runFeedback.color=engine.Judgment==BloomJudgment.Wrong || engine.Judgment==BloomJudgment.Miss?new Color(1,.4f,.35f):engine.Judgment==BloomJudgment.Perfect?new Color(.55f,1,.72f):new Color(1,.9f,.63f);
                int expected=challenge.CueKey;string reset=engine.Index>0 && expected==song.Notes[engine.Index-1]?" / lift out, then return":"";
                runNext.text=counting || showGo || app.Feedback.FeedbackActive(challenge.PresentationTime)?"":expected>=0?"PRESS "+(expected+1)+" / "+"ASDFGHJ"[expected]+reset:"";
                runProgress.rectTransform.sizeDelta=new Vector2(736f*engine.Index/total,3);
            }
            resultScrim.gameObject.SetActive(challenge.ResultPresentationReady);
            if(challenge.ResultsVisible && engine.Result!=null) {
                resultScrim.SetAsLastSibling();var result=engine.Result;
                resultTitle.text="Level "+song.Level+" / "+song.Title+" / "+challenge.Speed.ToString("0.00")+"x";
                resultGrade.text=result.Grade+"   "+result.Score+" / 100";
                for(int i=0;i<5;i++)stars[i].color=i<result.Stars?new Color(1,.78f,.3f):new Color(.32f,.29f,.32f);
                resultStats.text="Accuracy "+result.Accuracy.ToString("F0")+"%   /   Hit timing "+result.Timing.ToString("F0")+"%   /   Best combo "+result.MaxCombo;
                resultCounts.text="Perfect "+result.Perfect+"    Good "+result.Good+"    Miss "+result.Misses;
                resultAdvice.text=result.Advice;
                resultBest.text=result.Completed?(challenge.NewBest?"NEW PERSONAL BEST!":"Personal best: "+challenge.BestScore(song)):"Run ended early / finish the song to earn stars";
                nextLevel.interactable=BloomCatalog.NextSong(app.SelectedSongIndex)!=app.SelectedSongIndex;replayRun.interactable=app.RecordedCount>0;
            }
        }
    }
}
