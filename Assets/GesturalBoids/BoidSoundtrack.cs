using System.Collections;
using UnityEngine;

namespace GesturalBoids
{
    // Alternating playlist: two DSP-scheduled voices overlap instead of jumping at file boundaries.
    public class BoidSoundtrack : MonoBehaviour
    {
        [Range(0,1)] public float masterVolume=0.4f;
        [Range(1,15)] public float crossfadeSeconds=8;
        public float openingFadeSeconds=3;
        public bool muted;
        public bool playInSetup;
        public string Status { get; private set; }="Loading soundtrack";
        public string ReviewStatus => !ready ? Status : "Music / "+VoiceStatus(0)+" / "+VoiceStatus(1)+(muted?" / muted":"");
        string VoiceStatus(int i)
        {
            var voice=voices[i];
            return "track "+(i+1)+" "+(AudioSettings.dspTime<starts[i]?"scheduled":voice.isPlaying?"playing":"stopped")+
                " "+voice.time.ToString("F1")+"s at "+Mathf.RoundToInt(voice.volume*100)+"%";
        }
        readonly AudioSource[] voices=new AudioSource[2];
        readonly AudioClip[] clips=new AudioClip[2];
        readonly double[] starts=new double[2],ends=new double[2];
        readonly float[] fadeIns=new float[2];
        GesturalBoidController owner;
        bool ready,firstSchedule;
        float sceneGain;

        void OnEnable(){StartCoroutine(Load());}
        IEnumerator Load()
        {
            owner=GetComponent<GesturalBoidController>();
            for(int i=0;i<2;i++)
            {
                if(clips[i]==null)
                {
                    var request=Resources.LoadAsync<AudioClip>("BoidsAudio/track"+(i+1));yield return request;
                    clips[i]=request.asset as AudioClip;
                }
                if(clips[i]==null||clips[i].length<2)
                {Status="Soundtrack missing or too short: track"+(i+1);Debug.LogWarning(Status);yield break;}
                if(voices[i]==null)
                {
                    var obj=new GameObject("Soundtrack / track "+(i+1));obj.transform.SetParent(transform,false);
                    voices[i]=obj.AddComponent<AudioSource>();voices[i].playOnAwake=false;voices[i].loop=false;
                    voices[i].spatialBlend=0;voices[i].priority=64;voices[i].volume=0;
                }
                voices[i].clip=clips[i];
            }
            ready=true;firstSchedule=true;SchedulePlaylist();
        }
        float Fade => Mathf.Clamp(crossfadeSeconds,0.1f,Mathf.Min(clips[0].length,clips[1].length)*0.4f);
        void SchedulePlaylist()
        {
            double start=AudioSettings.dspTime+0.5;
            Schedule(0,start,Mathf.Min(openingFadeSeconds,Fade));
            Schedule(1,ends[0]-Fade,Fade);
            sceneGain=0;firstSchedule=false;Status="Alternating track 1 / track 2 with crossfades";
        }
        void Schedule(int index,double start,float fade)
        {
            voices[index].Stop();voices[index].volume=0;
            starts[index]=start;ends[index]=start+clips[index].length;fadeIns[index]=Mathf.Max(0.1f,fade);
            voices[index].PlayScheduled(start);voices[index].SetScheduledEndTime(ends[index]);
        }
        void Update()
        {
            if(!ready)return;
            if(firstSchedule)SchedulePlaylist();
            double now=AudioSettings.dspTime;
            bool audible=!muted&&(playInSetup||owner==null||owner.Room==null||!owner.Room.SetupMode);
            sceneGain=Mathf.MoveTowards(sceneGain,audible?1:0,Time.unscaledDeltaTime/1.5f);
            for(int i=0;i<2;i++)
            {
                if(now>=ends[i])
                {
                    double next=ends[1-i]-Fade;
                    if(next<now+0.1){SchedulePlaylist();return;}
                    Schedule(i,next,Fade);
                }
                float fadeIn=Mathf.Clamp01((float)(now-starts[i])/fadeIns[i]);
                float fadeOut=Mathf.Clamp01((float)(ends[i]-now)/Fade);
                // Equal-power ramps keep perceived level smoother during the overlap.
                voices[i].volume=Mathf.Clamp01(masterVolume)*sceneGain*Mathf.Sin(fadeIn*Mathf.PI*0.5f)*Mathf.Sin(fadeOut*Mathf.PI*0.5f);
            }
        }
        void OnApplicationPause(bool paused)
        {
            if(!ready)return;
            if(paused){foreach(var voice in voices)if(voice!=null)voice.Stop();}
            else firstSchedule=true;
        }
        void OnDisable()
        {
            StopAllCoroutines();ready=false;
            foreach(var voice in voices)if(voice!=null)voice.Stop();
        }
        public void DrawControls()
        {
            GUILayout.Label("SOUNDTRACK / "+Status);
            muted=GUILayout.Toggle(muted,"Mute soundtrack");
            GUILayout.Label("Music level: "+Mathf.RoundToInt(masterVolume*100)+"%");
            masterVolume=GUILayout.HorizontalSlider(masterVolume,0,1);
            if(ready&&GUILayout.Button("Preview crossfade in a few seconds"))
            {
                double start=AudioSettings.dspTime+0.5;
                float tail=Mathf.Min(clips[0].length,Fade+4);
                Schedule(0,start,1);voices[0].time=clips[0].length-tail;
                ends[0]=start+tail;voices[0].SetScheduledEndTime(ends[0]);
                Schedule(1,ends[0]-Fade,Fade);sceneGain=0;
            }
        }
    }
}
