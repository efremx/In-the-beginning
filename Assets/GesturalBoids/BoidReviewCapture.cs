using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace GesturalBoids
{
    // Camera-only frames. Keep text diagnostics running during pauses without recording the room.
    [DefaultExecutionOrder(500)]
    public class BoidReviewCapture : MonoBehaviour
    {
        public bool captureChapterFrames=true;
        const int EventLimit=240;
        readonly Queue<string> events=new Queue<string>();
        GesturalBoidController owner;
        BoidSoundtrack music;
        string directory, chapter, lastEvent;
        float nextStatus, contactAt=-1;
        int lastCount, milestone;
        bool mainFrame, contactFrame, warningShown, wasPaused, wasSetup, wasTracked, hadHand;
        string lastIssue;
        bool issuePending;
        Task saveFrame;

        void Start()
        {
            owner=GetComponent<GesturalBoidController>();
            music=GetComponent<BoidSoundtrack>();
            directory=Path.GetFullPath(Path.Combine(Application.dataPath,"../Temp/BoidsReview"));
            try
            {
                Directory.CreateDirectory(directory);
                string path=Path.Combine(directory,"recent-events.txt");
                if (File.Exists(path))
                    foreach (var entry in File.ReadLines(path)) Remember(entry);
                Log("Play started");
            }
            catch (Exception e) { Warn(e); }
        }

        void OnEnable() { Application.logMessageReceived+=OnLog; }
        void OnLog(string message, string trace, LogType type)
        {
            if (type==LogType.Log || string.IsNullOrEmpty(message) || message.StartsWith("Boids review export")) return;
            if (type==LogType.Warning && !(trace?.Contains("Assets/GesturalBoids/")??false)) return;
            string first=message.Split('\n')[0];
            string issue=type+" / "+first.Substring(0,Math.Min(260,first.Length));
            if (issue==lastIssue) return;
            lastIssue=issue;
            Remember(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+"  "+issue);
            issuePending=true;
        }

        void LateUpdate()
        {
            if (owner==null || owner.Encounter==null || owner.Room==null) return;
            var encounter=owner.Encounter;
            bool setup=owner.Room.SetupMode;
            string current=encounter.ReviewState;
            bool changed=current!=chapter;
            if (changed)
            {
                chapter=current;
                mainFrame=false;
                milestone=0;
                if (chapter=="Fight" || chapter=="Roost") { contactAt=-1; contactFrame=false; }
            }
            if (encounter.Restored>lastCount && !encounter.EndingPreview && !contactFrame && contactAt<0)
                contactAt=Time.unscaledTime+0.12f;
            bool countChanged=lastCount!=encounter.Restored;
            lastCount=encounter.Restored;

            bool trackingChanged=wasPaused!=encounter.Paused || wasSetup!=setup ||
                wasTracked!=owner.BodyTracked || hadHand!=owner.Pose.WeaponHandLive;
            if (changed || countChanged || trackingChanged || Time.unscaledTime>=nextStatus)
            {
                wasPaused=encounter.Paused; wasSetup=setup;
                wasTracked=owner.BodyTracked; hadHand=owner.Pose.WeaponHandLive;
                nextStatus=Time.unscaledTime+1;
                WriteStatus(setup,encounter);
            }
            if (saveFrame!=null && saveFrame.IsCompleted)
            {
                if (saveFrame.IsFaulted) Warn(saveFrame.Exception.GetBaseException());
                saveFrame=null;
            }
            if (setup || saveFrame!=null) return;
            if (Input.GetKeyDown(KeyCode.F9)) { Capture("Manual"); return; }
            if (!captureChapterFrames || encounter.Paused) return;
            if (chapter=="Roost" && !encounter.FlockReady) return;

            // A paused chapter cannot overwrite a good frame. Use simulation time, since
            // assembly used to finish before the old two-second timer could fire.
            string frame=null;
            if (contactAt>=0 && Time.unscaledTime>=contactAt)
            {
                frame="FirstContact"; contactFrame=true; contactAt=-1;
            }
            else if (!mainFrame && encounter.ChapterTime>=encounter.CaptureDelay)
            { frame=chapter; mainFrame=true; }
            else if (milestone==0)
            {
                if (chapter=="Shadow" && encounter.ChapterTime>=4.25f) frame="Turn";
                if (chapter=="Recognition" && encounter.ChapterTime>=2.35f) frame="Release";
                if (chapter=="Meditation" && encounter.MeditationProgress>=0.5f) frame="Revival";
                if (chapter=="Gathering" && encounter.ChapterTime>=encounter.gatheringSeconds*0.88f) frame="LightOrbit";
                if (chapter=="Integrating" && encounter.Absorbed>=15) frame="Homecoming";
                if (chapter=="Victory" && encounter.ChapterTime>=EndingLoop.WhiteAt+0.25f) frame="Daylight";
                if (frame!=null) milestone++;
            }
            if (frame!=null) Capture(frame);
        }

        void WriteStatus(bool setup, BirdRestorationEncounter encounter)
        {
            string source=owner.Pose.previewOnly || !owner.useKinect ? "mouse preview" : "Kinect";
            string state=setup ? "Setup" : encounter.RestartQueued ? "restart queued" : encounter.Paused ? "paused" : "running";
            string controls=owner.usePhoneOrientation && owner.Phone.HasOrientation ? "phone rotation" : "forearm";
            string entry=chapter+" / "+state+" / "+source+(encounter.EndingPreview?" / ending preview":"")+
                " / "+(owner.BodyTracked?"body live":"body absent")+" / "+(owner.Pose.WeaponHandLive?"hand live":"hand absent")+
                " / "+controls+" / down "+encounter.Restored+" / returned "+encounter.Absorbed+
                " / stillness "+Mathf.FloorToInt(encounter.MeditationProgress*10)*10+"%";
            try
            {
                if (entry!=lastEvent || issuePending) { Log(entry); lastEvent=entry; issuePending=false; }
                string data=DateTime.Now.ToString("s")+"\n"+entry+"\nChapter time: "+encounter.ChapterTime.ToString("F2")+
                    "s\n"+owner.Pose.Status+" / frame age "+owner.Pose.FrameAge.ToString("F2")+"s\n"+
                    "View "+encounter.ShotYaw.ToString("F0")+" degrees / shadow "+encounter.ShadowReveal.ToString("F2")+
                    " / sync "+encounter.ShadowLink.ToString("F2")+"\n"+
                    (music!=null?music.ReviewStatus:"No soundtrack")+"\n"+owner.Room.Performance+
                    " / flock CPU "+owner.LastFlockMilliseconds.ToString("F2")+" ms";
                File.WriteAllText(Path.Combine(directory,"latest-state.txt"),data);
            }
            catch (Exception e) { Warn(e); }
        }
        void Remember(string entry)
        {
            events.Enqueue(entry);
            while (events.Count>EventLimit) events.Dequeue();
        }
        void Log(string entry)
        {
            Remember(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff")+"  "+entry);
            File.WriteAllLines(Path.Combine(directory,"recent-events.txt"),events);
        }
        void OnDisable()
        {
            Application.logMessageReceived-=OnLog;
            if (directory==null) return;
            try { Log("Play capture stopped"); }
            catch (Exception e) { Warn(e); }
        }
        void Warn(Exception error)
        {
            if (warningShown) return;
            warningShown=true;
            Debug.LogWarning("Boids review export unavailable: "+error.Message);
        }
        void Capture(string name)
        {
            Camera camera=Camera.main;
            if (camera==null) return;
            RenderTexture previousTarget=camera.targetTexture, previousActive=RenderTexture.active;
            float previousAspect=camera.aspect;
            int height=Mathf.Min(900,Mathf.RoundToInt(1920/Mathf.Max(0.1f,previousAspect)));
            int width=Mathf.Clamp(Mathf.RoundToInt(height*previousAspect),1,1920);
            RenderTexture target=null;
            Texture2D image=null;
            try
            {
                target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32);
                camera.targetTexture=target; camera.aspect=previousAspect; camera.Render();
                RenderTexture.active=target;
                image=new Texture2D(width,height,TextureFormat.RGBA32,false);
                image.ReadPixels(new Rect(0,0,width,height),0,0,false);
                byte[] pixels=image.GetRawTextureData();
                string path=Path.Combine(directory,name+".png");
                // Only the owned byte array and thread-safe encoder leave Unity's main thread.
                saveFrame=Task.Run(()=>
                {
                    byte[] png=ImageConversion.EncodeArrayToPNG(pixels,GraphicsFormat.R8G8B8A8_UNorm,(uint)width,(uint)height);
                    File.WriteAllBytes(path,png);
                });
            }
            catch (Exception e) { Warn(e); }
            finally
            {
                camera.targetTexture=previousTarget; camera.aspect=previousAspect;
                RenderTexture.active=previousActive;
                if (target!=null) RenderTexture.ReleaseTemporary(target);
                if (image!=null) Destroy(image);
            }
        }
    }
}
