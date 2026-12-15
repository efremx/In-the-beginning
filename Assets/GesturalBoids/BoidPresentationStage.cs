using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace GesturalBoids
{
    // Built-in-renderer presentation only. Never reads or changes sensor/input settings.
    public class BoidPresentationStage : MonoBehaviour
    {
        public const int ArtLayer=30;
        readonly List<Material> owned=new List<Material>();
        Transform stage;
        Light key,fill,rim,heart;
        Material floor,curtain;
        Mesh drape;
        Vector3 pool;
        // Head, neck, chest, pelvis, then two arms and two legs in triples.
        static readonly int[] Joints={4,3,2,0,6,7,9,11,12,14,15,16,17,19,20,21};
        static readonly float[] Radii={0.111f,0.070f,0.182f,0.148f,0.091f,0.066f,0.057f,0.091f,0.066f,0.057f,
            0.102f,0.080f,0.056f,0.102f,0.080f,0.056f};
        const int Samples=48;
        readonly Vector3[,] history=new Vector3[Samples,16];
        readonly float[] times=new float[Samples];
        readonly Vector4[] projection=new Vector4[16];
        int newest, available;
        float lastSample=-1;
        ShadowQuality previousShadows;
        ShadowResolution previousResolution;
        float previousDistance;
        int previousPixels;
        Color previousAmbient;
        AmbientMode previousAmbientMode;
        bool initialized;

        public void Initialize()
        {
            if(initialized)return;
            initialized=true;
            if(Application.isPlaying)ConfigureLighting();
            BuildStage();
        }
        void ConfigureLighting()
        {
            previousShadows=QualitySettings.shadows;previousResolution=QualitySettings.shadowResolution;
            previousDistance=QualitySettings.shadowDistance;previousPixels=QualitySettings.pixelLightCount;
            previousAmbient=RenderSettings.ambientLight;previousAmbientMode=RenderSettings.ambientMode;
            QualitySettings.shadows=ShadowQuality.All;QualitySettings.shadowResolution=ShadowResolution.High;
            QualitySettings.shadowDistance=22;QualitySettings.pixelLightCount=Mathf.Max(4,previousPixels);
            RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(0.17f,0.17f,0.19f);
        }
        void BuildStage()
        {
            stage=new GameObject("Theatre / pool of light").transform;
            stage.SetParent(transform,false);
            floor=new Material(Shader.Find("GesturalBoids/StageSurface"));owned.Add(floor);
            var deck=GameObject.CreatePrimitive(PrimitiveType.Cube);
            deck.name="Dark satin floor";deck.layer=ArtLayer;
            deck.transform.SetParent(stage,false);deck.transform.localPosition=new Vector3(0,-0.075f,0);
            deck.transform.localScale=new Vector3(32,0.14f,32);
            Release(deck.GetComponent<Collider>());
            var surface=deck.GetComponent<MeshRenderer>();surface.sharedMaterial=floor;
            surface.shadowCastingMode=ShadowCastingMode.Off;surface.receiveShadows=true;
            BuildCurtain();

            key=Lamp("Moving key / bird shadows",LightType.Directional,Vector3.zero,1.12f);
            key.shadows=LightShadows.Soft;key.shadowStrength=0.86f;key.shadowBias=0.021f;key.shadowNormalBias=0.12f;
            key.shadowResolution=LightShadowResolution.High;
            fill=Lamp("Overhead pool",LightType.Spot,Vector3.up*5.8f,2);
            fill.range=9;fill.spotAngle=45;fill.innerSpotAngle=20;
            fill.color=new Color(1,0.97f,0.91f);
            rim=Lamp("Silk / rim",LightType.Spot,Vector3.zero,4);
            rim.range=10;rim.spotAngle=68;rim.innerSpotAngle=34;
            heart=Lamp("Light within",LightType.Point,Vector3.zero,0);heart.range=3.3f;
            heart.color=new Color(1,0.96f,0.90f);
        }

        // One closed sheet all the way around the stage. The final column joins
        // the first, so even the strongest gust cannot part the cloth at center.
        public static Mesh CurtainMesh()
        {
            const int columns=1024, rows=60;
            var points=new Vector3[columns*rows];
            var triangles=new int[6*columns*(rows-1)];
            int k=0;
            for(int i=0;i<columns;i++)
            {
                float angle=i*2*Mathf.PI/columns;
                var rail=new Vector3(Mathf.Sin(angle),0,Mathf.Cos(angle))*6.25f;
                for(int j=0;j<rows;j++)
                {
                    // Spend the vertical resolution on the visible, loose lower drop.
                    float t=j/(rows-1f);
                    int v=i*rows+j,next=((i+1)%columns)*rows+j;
                    points[v]=rail+Vector3.up*(2*t+8*t*t*t);
                    if(j==rows-1)continue;
                    triangles[k++]=v;triangles[k++]=v+1;triangles[k++]=next;
                    triangles[k++]=next;triangles[k++]=v+1;triangles[k++]=next+1;
                }
            }
            var fabric=new Mesh{name="Continuous wind drape",vertices=points,triangles=triangles};
            fabric.bounds=new Bounds(Vector3.up*4.8f,new Vector3(15,12,15));
            return fabric;
        }

        void BuildCurtain()
        {
            drape=CurtainMesh();
            var wall=new GameObject("Velvet / shadow screen",typeof(MeshFilter),typeof(MeshRenderer));
            wall.layer=ArtLayer;wall.transform.SetParent(stage,false);
            wall.GetComponent<MeshFilter>().sharedMesh=drape;
            var renderer=wall.GetComponent<MeshRenderer>();renderer.shadowCastingMode=ShadowCastingMode.Off;
            var shader=Resources.Load<Shader>("ShadowTheatre");
            if(shader==null || !shader.isSupported)
            {
                Debug.LogError("ShadowTheatre shader unavailable. Check the theatre import.");
                renderer.sharedMaterial=floor;
                return;
            }
            curtain=new Material(shader);owned.Add(curtain);renderer.sharedMaterial=curtain;
            curtain.SetVectorArray("_Pose",projection);
        }

        Light Lamp(string name,LightType type,Vector3 position,float intensity)
        {
            var lamp=new GameObject(name,typeof(Light)).GetComponent<Light>();lamp.transform.SetParent(stage,false);
            lamp.transform.localPosition=position;lamp.type=type;lamp.intensity=intensity;lamp.color=new Color(0.96f,0.97f,1);
            lamp.cullingMask=1<<ArtLayer;lamp.shadows=LightShadows.None;return lamp;
        }
        public void Present(float floorY,Vector3 body,float integration,float whiten,BirdRestorationEncounter e)
        {
            if(!initialized)return;
            stage.position=Vector3.up*floorY;
            float opening=e.Opening, dark=e.Darkness, reveal=e.ShadowReveal;
            Vector3 center=e.CameraCenter;
            center.y=floorY;
            pool=Vector3.Lerp(pool,center,1-Mathf.Exp(-1.3f*Time.deltaTime));
            Illuminate(body,integration,whiten,opening,dark,reveal,e.SceneTime,e.CurtainWind,e.CurtainWave);
        }
        internal void Illuminate(Vector3 body,float integration,float whiten,float opening,float dark,float reveal,float time,float wind,float wave)
        {
            floor.SetVector("_Center",pool);
            floor.SetFloat("_Opening",opening);floor.SetFloat("_Darkness",dark);
            floor.SetFloat("_Whiten",whiten);
            if(curtain!=null)
            {
                curtain.SetFloat("_Opening",opening);curtain.SetFloat("_Darkness",dark);
                curtain.SetFloat("_Reveal",reveal);curtain.SetFloat("_Clock",time);
                curtain.SetFloat("_Whiten",whiten);
                curtain.SetFloat("_Wind",wind);
                curtain.SetFloat("_Wave",wave);
            }
            float gain=Mathf.Lerp(0.13f,1,opening);
            key.intensity=gain*Mathf.Lerp(0.96f-0.42f*dark,0.91f,whiten);
            key.shadowStrength=Mathf.Lerp(0.79f,0.96f,dark);
            fill.transform.position=pool+Vector3.up*5.8f;
            fill.transform.rotation=Quaternion.Euler(90,0,0);
            fill.intensity=gain*(2.28f-1.34f*dark)*(1-whiten);
            rim.intensity=gain*(2.85f+reveal*1.5f)*(1-whiten);
            heart.transform.position=body+Vector3.back*0.38f;
            heart.intensity=0.75f*integration*(1-whiten);
        }

        // Called after the avatar has solved its bounded joints and placed the camera.
        // Sample in simulation time. A tracking pause holds the same silhouette on screen.
        public void Project(Vector3[] pose, BirdRestorationEncounter e, float yaw)
        {
            if(!initialized)return;
            ProjectPose(pose,yaw,e.SceneTime,e.Darkness,e.CameraFloor,e.ShadowReveal,e.ShadowLink);
        }
        internal void ProjectPose(Vector3[] pose,float yaw,float clock,float dark,float floorY,float reveal,float link)
        {
            key.transform.rotation=Quaternion.Euler(51-14*dark,yaw-31,0);
            rim.transform.position=pool+Quaternion.Euler(0,yaw,0)*new Vector3(-1.3f,3.9f,2.3f);
            rim.transform.LookAt(pool+Vector3.up);
            if (curtain==null) return;
            if(clock<lastSample)available=0;
            if(available==0 || clock-lastSample>=1f/60f)
            {
                newest=(newest+1)%Samples; times[newest]=lastSample=clock;
                for(int k=0;k<16;k++)history[newest,k]=pose[Joints[k]];
                available=Mathf.Min(available+1,Samples);
            }
            if(reveal<=0)return;
            float target=clock-0.56f*(1-link);
            int a=newest,b=newest;
            for(int k=1;k<available && times[a]>target;k++)
            { b=a; a=(a+Samples-1)%Samples; }
            float fraction=Mathf.InverseLerp(times[a],times[b],target);
            Vector3 chest=Vector3.Lerp(history[a,2],history[b,2],fraction);
            float height=Mathf.Max(1.62f,Mathf.Lerp(history[a,0].y,history[b,0].y,fraction)-floorY+0.16f);
            float scale=Mathf.Lerp(Mathf.Min(1.72f,2.88f/height),1,link);
            float x=chest.x+0.68f*(1-link);
            for(int k=0;k<16;k++)
            {
                var p=Vector3.Lerp(history[a,k],history[b,k],fraction);
                var xy=new Vector2(x+(p.x-chest.x)*scale,(p.y-floorY)*scale);
                // Offset for the sloping orthographic view so the linked shadow lines up
                // with the player before the camera leaves the rear of the stage.
                xy.y-=link*0.51f;
                projection[k]=new Vector4(xy.x,xy.y,Radii[k]*scale,0);
            }
            curtain.SetVectorArray("_Pose",projection);
            curtain.SetVector("_Center",new Vector4(x,1.45f,0,0));
        }
        static void Release(Object asset)
        {
            if(asset==null)return;
            if(Application.isPlaying)Destroy(asset);
            else DestroyImmediate(asset);
        }
        void OnDestroy() => ReleaseStage();
        internal void ReleaseStage()
        {
            if(!initialized)return;
            initialized=false;
            if(Application.isPlaying)
            {
                QualitySettings.shadows=previousShadows;QualitySettings.shadowResolution=previousResolution;
                QualitySettings.shadowDistance=previousDistance;QualitySettings.pixelLightCount=previousPixels;
                RenderSettings.ambientMode=previousAmbientMode;RenderSettings.ambientLight=previousAmbient;
            }
            if(stage!=null)Release(stage.gameObject);
            Release(drape);
            foreach(var material in owned)Release(material);
            owned.Clear();
        }
    }
}
