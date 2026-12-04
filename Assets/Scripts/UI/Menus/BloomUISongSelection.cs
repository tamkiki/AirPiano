using TMPro;
using UnityEngine;
using UnityEngine.UI;
namespace DesertBloom {
    public sealed partial class BloomUI {
        RectTransform libraryScrim,libraryContent;
        TMP_Text libraryStatus,libraryHeading,libraryHelp;
        bool songLibraryForFree;
        Button browseSongs;
        Button gameSpeed;float librarySpeed=1;
        public Button SpeedButton=>gameSpeed;
        public Button BrowseSongsButton=>browseSongs;
        public bool LibraryVisible=>libraryScrim.gameObject.activeSelf;
        public void CloseSongLibrary(){libraryScrim.gameObject.SetActive(false);}
        void InitializeSongLibrary() {
            var sidebar=Panel(transform,"Song library",12,360,198,338);
            browseSongs=Action(sidebar,"Browse songs",12,32,174,OpenLevelSelection,30);
            gameSpeed=Action(sidebar,"Game speed",12,216,174,app.Challenge.CycleSpeed,28);
            startRun=Action(sidebar,"Start challenge",12,254,174,StartSelectedChallenge,30);
            offset=Action(sidebar,"Air timing offset",12,291,174,app.Challenge.CycleOffset,24);
            libraryScrim=Panel(transform,"Browse song library",0,0,1280,720);libraryScrim.GetComponent<Image>().color=new Color(.025f,.04f,.07f,.88f);libraryScrim.GetComponent<Image>().raycastTarget=true;
            var panel=Panel(libraryScrim,"Library dialog",278,110,724,510);panel.GetComponent<Image>().color=new Color(.09f,.10f,.14f,1);
            libraryHeading=Label(panel,"Library heading",22,12,540,34,"1  CHOOSE YOUR LEVEL",23,TextAlignmentOptions.MidlineLeft);
            Action(panel,"Close",608,15,94,()=>libraryScrim.gameObject.SetActive(false),30);
            libraryHelp=Label(panel,"Level guide",22,62,680,30,"Choose a level. Guidance previews it without scoring. Start begins a scored run.",13,TextAlignmentOptions.MidlineLeft);
            var viewport=Rect(panel,"Song list viewport",22,106,680,308);Component<RectMask2D>(viewport.gameObject);
            var scroll=Component<ScrollRect>(viewport.gameObject);scroll.viewport=viewport;scroll.horizontal=false;scroll.movementType=ScrollRect.MovementType.Clamped;scroll.scrollSensitivity=30;
            var catcher=Component<Image>(viewport.gameObject);catcher.color=new Color(1,1,1,.015f);catcher.raycastTarget=true;
            libraryContent=Rect(viewport,"Songs",0,0,680,300);scroll.content=libraryContent;
            var bar=Image(viewport,"Song scrollbar",668,0,10,308,new Color(1,1,1,.08f));bar.raycastTarget=true;
            var handle=Image(bar.transform,"Scroll handle",0,0,10,60,new Color(1,.82f,.56f,.6f));handle.raycastTarget=true;
            handle.rectTransform.sizeDelta=Vector2.zero;handle.rectTransform.anchoredPosition=Vector2.zero;handle.rectTransform.pivot=new Vector2(.5f,.5f);
            var scrollbar=Component<Scrollbar>(bar.gameObject);scrollbar.direction=Scrollbar.Direction.BottomToTop;scrollbar.handleRect=handle.rectTransform;scrollbar.targetGraphic=handle;
            scroll.verticalScrollbar=scrollbar;scroll.verticalScrollbarVisibility=ScrollRect.ScrollbarVisibility.AutoHide;
            libraryStatus=Label(panel,"Library status",22,447,680,42,"Selecting a level does not start the game. You decide when to begin.",12,TextAlignmentOptions.MidlineLeft);
            libraryScrim.gameObject.SetActive(false);RebuildSongRows();
        }
        public void OpenFreeSongSelection(){
            if(app.Challenge.Active || app.Replay)return;
            DismissMenus();songLibraryForFree=true;SetLibraryContext();RefreshSongLibrary();
            libraryScrim.gameObject.SetActive(true);libraryScrim.SetAsLastSibling();ReleaseTextFocus();
        }
        void SetLibraryContext(){
            libraryHeading.text=songLibraryForFree?"Choose a song":"Choose your level";
            libraryHelp.text=songLibraryForFree?"Choose a song for Practice and Guidance. Free Mode has no score.":"Choose a level. Guidance previews it without scoring. Start begins a scored run.";
            libraryStatus.text=songLibraryForFree?"Your recording is kept. Turn on Practice or press Guidance after choosing.":"Selecting a level does not start the game. You decide when to begin.";
        }
        void RebuildSongRows() {
            librarySpeed=app.Challenge.Speed;
            levels.Clear();
            for(int i=0;i<BloomSongs.All.Length;i++) {
                int index=i;var song=BloomSongs.All[i];
                var row=Action(libraryContent,"Song "+i,4,0,660,()=>{app.SelectSong(index,songLibraryForFree);libraryScrim.gameObject.SetActive(false);ReleaseTextFocus();},48);
                var text=row.GetComponentInChildren<TMP_Text>();text.fontSize=12;text.alignment=TextAlignmentOptions.MidlineLeft;text.margin=new Vector4(10,0,6,0);text.enableWordWrapping=true;
                if(BloomCatalog.MainRank(song)>0){var chart=new BloomChart(song,app.Challenge.Profile,app.Challenge.Speed);text.text=song.Title+"  /  Level "+song.Level+"\nHighlight / "+chart.Duration.ToString("F0")+" s / "+(60d/chart.MeanInterval).ToString("F0")+" notes/min / "+chart.ZoneCount+" zones";}
                else text.text=song.Title+"  /  Level "+song.Level+"\n"+song.Composer+"  /  "+song.Category+"  /  "+song.Notes.Length+" notes";
                levels.Add(row);
            }

        }
        void RefreshSongLibrary() {
            if(levels.Count!=BloomSongs.All.Length || librarySpeed!=app.Challenge.Speed)RebuildSongRows();
            var song=app.SelectedSong;var chart=app.Challenge.Chart;
            browseSongs.interactable=!app.Challenge.Active;startRun.interactable=app.SelectedSong.Available;demo.interactable=app.SelectedSong.Available;
            if(app.Challenge.Active)libraryScrim.gameObject.SetActive(false);
            for(int i=0;i<levels.Count;i++) {
                levels[i].gameObject.SetActive(true);((RectTransform)levels[i].transform).anchoredPosition=new Vector2(4,-i*58);
                levels[i].GetComponent<Image>().color=i==app.SelectedSongIndex?active:idle;
            }
            libraryContent.sizeDelta=new Vector2(680,308);

        }
    }
}
