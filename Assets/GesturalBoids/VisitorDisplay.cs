using UnityEngine;
using UnityEngine.UI;

namespace GesturalBoids
{
    // Keep a queued keyboard restart behind white while the operator walks
    // back into view. A stale pose or a single good Kinect frame cannot start it.
    internal struct EndingLoop
    {
        internal const float WhiteAt=4.5f, ReadyAt=WhiteAt+2f;
        internal bool queued;
        float trackedFor;
        internal bool WaitingForBody => queued && trackedFor<=0;
        internal bool Advance(float seconds,bool fresh,float dt)
        {
            trackedFor=queued && fresh ? trackedFor+dt : 0;
            return queued && seconds>=ReadyAt && trackedFor>=0.6f;
        }
        internal static float FadeIn(float seconds) => Mathf.SmoothStep(0,1,(seconds-1.35f)/(WhiteAt-1.35f));
        internal static float FadeOut(float seconds) => Mathf.SmoothStep(1,0,(seconds-0.35f)/2.65f);
    }

    // Camera-space graphics are visible in chapter captures. Operator controls,
    // setup and the Kinect room feed remain separate, above this layer.
    internal sealed class VisitorDisplay
    {
        internal const string Draw="Raise Right Hand to Draw Sword";
        internal const string Sit="Sit or Kneel";
        internal const string Still="Stillness";
        internal const string Restart="Raise Left Hand to Restart";
        readonly Canvas canvas;
        readonly Image white,track,fill;
        readonly Text cue;
        readonly Shadow shadow;
        readonly Font font;
        readonly bool ownsFont;
        int lastHeight;
        string current="";
        float opacity;

        public VisitorDisplay(Camera camera)
        {
            var root=new GameObject("Visitor cues",typeof(RectTransform),typeof(Canvas));
            root.layer=BoidPresentationStage.ArtLayer;
            root.transform.SetParent(camera.transform,false);
            canvas=root.GetComponent<Canvas>();
            canvas.renderMode=RenderMode.ScreenSpaceCamera;
            canvas.worldCamera=camera;
            canvas.planeDistance=camera.nearClipPlane+0.1f;
            canvas.sortingOrder=30000;
            // Use the station's installed serif face without redistributing system fonts.
            if(System.Array.IndexOf(Font.GetOSInstalledFontNames(),"Georgia")>=0)
                font=Font.CreateDynamicFontFromOSFont("Georgia",52);
            ownsFont=font!=null;
            if(!ownsFont)font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            white=MakeGraphic<Image>("Final white",root.transform);
            Place(white,0,0,1,1);
            cue=Label();
            shadow=cue.gameObject.AddComponent<Shadow>();
            shadow.effectColor=new Color(0,0,0,0.92f);
            track=MakeGraphic<Image>("Hold",root.transform);
            Place(track,0.39f,0.031f,0.61f,0.035f);
            fill=MakeGraphic<Image>("Progress",track.transform);
        }

        static T MakeGraphic<T>(string name,Transform parent) where T:Graphic
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(CanvasRenderer));
            go.layer=BoidPresentationStage.ArtLayer;
            go.transform.SetParent(parent,false);
            var graphic=go.AddComponent<T>();
            graphic.raycastTarget=false;
            return graphic;
        }
        Text Label()
        {
            var text=MakeGraphic<Text>("Visitor prompt",canvas.transform);
            text.font=font;
            text.alignment=TextAnchor.MiddleCenter;
            text.fontStyle=FontStyle.Normal;
            text.supportRichText=false;
            text.horizontalOverflow=HorizontalWrapMode.Wrap;
            text.resizeTextForBestFit=true;
            text.resizeTextMinSize=8;
            return text;
        }
        static void Place(Graphic target,float x0,float y0,float x1,float y1)
        {
            var rect=target.rectTransform;
            rect.anchorMin=new Vector2(x0,y0);
            rect.anchorMax=new Vector2(x1,y1);
            rect.offsetMin=rect.offsetMax=Vector2.zero;
        }
        public void Present(float veil,string message,float progress,float dt)
        {
            int height=Mathf.Max(1,canvas.worldCamera.pixelHeight);
            if(height!=lastHeight)
            {
                lastHeight=height;
                cue.resizeTextMaxSize=cue.fontSize=Mathf.Max(16,Mathf.RoundToInt(height*0.058f));
                shadow.effectDistance=new Vector2(0,-Mathf.Max(1,height*0.0025f));
            }
            white.enabled=veil>0;
            white.color=new Color(1,1,1,veil);
            // Brief fades absorb momentary changes in tracking confidence.
            if(message!=current)
            {
                opacity=Mathf.MoveTowards(opacity,0,dt*4.5f);
                if(opacity<=0)current=message;
            }
            if(current==message && current.Length>0)
                opacity=Mathf.MoveTowards(opacity,1,dt*2.5f);
            bool darkInk=veil>0.52f;
            float ink=darkInk?0.075f:1;
            cue.enabled=opacity>0;
            cue.text=current;
            shadow.enabled=!darkInk;
            cue.color=new Color(ink,ink,ink,opacity);
            Place(cue,0.035f,darkInk?0.435f:0.038f,0.965f,darkInk?0.565f:0.142f);
            track.enabled=fill.enabled=progress>=0 && opacity>0 && !darkInk;
            if(track.enabled)
            {
                track.color=new Color(1,1,1,opacity*0.23f);
                fill.color=new Color(1,1,1,opacity);
                Place(fill,0,0,Mathf.Clamp01(progress),1);
            }
        }
        public void Hide()
        {
            current="";
            opacity=0;
            cue.enabled=track.enabled=fill.enabled=false;
        }
        public void Dispose()
        {
            if(canvas!=null)Release(canvas.gameObject);
            if(ownsFont && font!=null)Release(font);
        }
        static void Release(Object resource)
        {
            if(Application.isPlaying)Object.Destroy(resource);
            else Object.DestroyImmediate(resource);
        }
    }
}
