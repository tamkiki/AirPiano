using UnityEngine;

namespace DesertBloom
{
    // The design has a single scale on both axes at every screen size.
    [RequireComponent(typeof(Camera))]
    public sealed class BloomViewport : MonoBehaviour
    {
        public const float Aspect=1280f/720f;
        public Rect PixelBounds {get;private set;}
        public Rect RenderedStageBounds {get;private set;}
        public RectTransform Stage;
        int width,height;
        Camera view;
        public void Refresh() {
            if(view==null)view=GetComponent<Camera>();
            width=Screen.width;height=Screen.height;
            float actual=width/(float)Mathf.Max(1,height);
            Rect desired;
            if(actual>Aspect) {float w=Aspect/actual;desired=new Rect((1-w)*.5f,0,w,1);}
            else {float h=actual/Aspect;desired=new Rect(0,(1-h)*.5f,1,h);}
            if(view.rect!=desired)view.rect=desired;
            // Keep the projection stable when the editor queries this camera against its preview target.
            if(!Mathf.Approximately(view.aspect,Aspect))view.aspect=Aspect;
        }
        void LateUpdate(){if(width!=Screen.width || height!=Screen.height)Refresh();}
        // The editor can replace the Game-view render target without changing Screen dimensions.
        void OnPreCull(){Refresh();}
        // Query inside the render callback: outside rendering the editor may report a 640x480 preview target.
        void OnPostRender(){
            PixelBounds=view.pixelRect;
            if(Stage!=null){
                var rect=Stage.rect;
                var min=view.WorldToScreenPoint(Stage.TransformPoint(new Vector3(rect.xMin,rect.yMin,0)));
                var max=view.WorldToScreenPoint(Stage.TransformPoint(new Vector3(rect.xMax,rect.yMax,0)));
                RenderedStageBounds=Rect.MinMaxRect(min.x,min.y,max.x,max.y);
            }
        }
    }
}
