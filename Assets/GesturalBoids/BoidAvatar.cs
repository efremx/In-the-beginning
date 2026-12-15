using System.Collections.Generic;
using UnityEngine;
using com.rfilkov.kinect;

namespace GesturalBoids
{
    // The tracked pose feeds one continuous skin and the projection on the curtain.
    public class BoidAvatar : MonoBehaviour
    {
        public bool showAvatar=true, frameCamera=true;
        public float cameraHalfHeight=2.05f;
        [Range(0,1)] public float Integration;
        readonly Vector3[] display=new Vector3[32], directions=new Vector3[32];
        readonly List<Mesh> meshes=new List<Mesh>();
        readonly List<Transform> limbs=new List<Transform>();
        readonly List<Vector2Int> joints=new List<Vector2Int>();
        readonly Transform[] palm=new Transform[2],foot=new Transform[2];
        Transform head, torso;
        Mesh chestMesh;
        Vector3[] chestProfile, chestVertices;
        GameObject root;
        Material material;
        IvoryPerformer performer;
        readonly Vector3[] filtered=new Vector3[32];
        bool filterReady;
        BoidBodyPose pose;
        GesturalBoidController owner;
        BoidPresentationStage stage;
        float yaw,pitch=11.7f,halfHeight=2.1f;
        Vector3 cameraTarget=new Vector3(0,1.3f,0);

        void Start()
        {
            owner=GetComponent<GesturalBoidController>();
            pose=owner.Pose;stage=GetComponent<BoidPresentationStage>();
            root=new GameObject("Ivory / performer");root.transform.SetParent(transform,false);
            material=new Material(Shader.Find("GesturalBoids/FacetedWhite"));
            var skin=Resources.Load<TextAsset>("IvoryFigure");
            if(skin!=null)
            {
                try { performer=new IvoryPerformer(root.transform,material,skin);return; }
                catch(System.Exception ex){Debug.LogWarning("Performer fallback: "+ex.Message);}
            }
            else Debug.LogWarning("IvoryFigure is missing. Using the previous avatar.");
            BuildFallback();
        }
        void BuildFallback()
        {
            chestMesh=Profile(
                (-0.17f,0.004f,0.004f),(-0.14f,0.110f,0.084f),(-0.06f,0.152f,0.116f),
                (0.04f,0.163f,0.126f),(0.19f,0.150f,0.115f),(0.32f,0.143f,0.110f),
                (0.45f,0.149f,0.114f),(0.63f,0.176f,0.130f),(0.76f,0.198f,0.138f),
                (0.88f,0.212f,0.132f),(0.96f,0.221f,0.116f),(1.01f,0.213f,0.100f),
                (1.06f,0.171f,0.089f),(1.105f,0.086f,0.071f),(1.13f,0.003f,0.003f));
            chestMesh.MarkDynamic();
            chestProfile=chestMesh.vertices;chestVertices=new Vector3[chestProfile.Length];
            torso=Part("Torso",chestMesh);
            Mesh oval=Oval();
            head=Part("Face",oval); head.localScale=new Vector3(0.112f,0.149f,0.122f);
            Bone(2,3,0.082f,0.067f);
            Bone(3,4,0.069f,0.069f);
            Bone(6,11,0.053f,0.053f);
            Bone(15,19,0.108f,0.108f);
            for (int s=0;s<2;s++)
            {
                int arm=6+s*5, leg=15+s*4;
                Bone(arm,arm+1,0.086f,0.061f);
                Bone(arm+1,arm+3,0.066f,0.040f);
                Bone(leg,leg+1,0.104f,0.072f);
                Bone(leg+1,leg+2,0.074f,0.043f);
                palm[s]=Part("Palm",oval);palm[s].localScale=new Vector3(0.052f,0.087f,0.041f);
                foot[s]=Part("Foot",oval);foot[s].localScale=new Vector3(0.065f,0.063f,0.130f);
            }
        }
        Transform Part(string name,Mesh mesh)
        {
            var obj=new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));obj.layer=BoidPresentationStage.ArtLayer;
            obj.transform.SetParent(root.transform,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial=material;
            return obj.transform;
        }
        void Bone(int a,int b,float r,float tip)
        {
            Mesh mesh=Profile((-0.19f,0.001f,0.001f),(-0.14f,r*0.68f,r*0.68f),(-0.08f,r*0.92f,r*0.92f),
                (0,r,r),(0.29f,r*1.02f,r*1.02f),(0.58f,r*0.52f+tip*0.48f,r*0.52f+tip*0.48f),
                (0.93f,tip,tip),(1,tip,tip),(1.085f,tip*0.80f,tip*0.80f),(1.135f,0.001f,0.001f));
            limbs.Add(Part("Tracked limb",mesh));joints.Add(new Vector2Int(a,b));
        }
        Mesh Oval()
        {
            var rings=new (float,float,float)[19];
            for(int i=0;i<rings.Length;i++)
            {
                float t=Mathf.PI*i/(rings.Length-1);
                float r=Mathf.Max(0.0001f,Mathf.Sin(t));
                rings[i]=(-Mathf.Cos(t),r,r);
            }
            return Profile(rings);
        }
        Mesh Profile(params (float y,float x,float z)[] rings)
        {
            const int sides=24;
            Vector3[] verts=new Vector3[sides*rings.Length];
            int[] tris=new int[(rings.Length-1)*sides*6];
            int k=0;
            for(int j=0;j<rings.Length;j++)
            for(int i=0;i<sides;i++)
            {
                int a=j*sides+i,b=j*sides+(i+1)%sides;
                float u=i*2*Mathf.PI/sides;
                verts[a]=new Vector3(rings[j].x*Mathf.Cos(u),rings[j].y,rings[j].z*Mathf.Sin(u));
                if(j==rings.Length-1) continue;
                tris[k++]=a;tris[k++]=a+sides;tris[k++]=b;
                tris[k++]=b;tris[k++]=a+sides;tris[k++]=b+sides;
            }
            var mesh=new Mesh{name="Smooth porcelain",vertices=verts,triangles=tris};
            mesh.RecalculateNormals();mesh.RecalculateBounds();meshes.Add(mesh);return mesh;
        }

        void Frame(BirdRestorationEncounter e)
        {
            var cam=Camera.main;
            if (!frameCamera || cam==null) return;
            bool showing=e!=null && !owner.Room.SetupMode;
            if(showing && e.Paused) return;
            float ease=1-Mathf.Exp(-3.3f*Time.deltaTime);
            Vector3 target=showing ? e.ShotCenter : new Vector3(0,1.3f,0);
            cameraTarget=Vector3.Lerp(cameraTarget,target,ease);
            yaw=Mathf.Lerp(yaw,showing?e.ShotYaw:0,ease);
            pitch=Mathf.Lerp(pitch,showing?e.ShotPitch:11.7f,ease);
            float size=showing?e.ShotSize:2.1f;
            size=Mathf.Max(size,2.05f/Mathf.Max(cam.aspect,0.55f));
            halfHeight=Mathf.Lerp(halfHeight,size+Mathf.Max(0,cameraHalfHeight-2.1f),ease);
            Quaternion view=Quaternion.Euler(pitch,yaw,0);
            cam.orthographic=true;cam.orthographicSize=halfHeight;
            // The low rear angle used to put the bottom of the near plane below the
            // deck. Back up along the orthographic axis without changing framing.
            float distance=Mathf.Lerp(7.15f,11.9f,Mathf.InverseLerp(10,4.7f,pitch));
            cam.transform.SetPositionAndRotation(cameraTarget-view*Vector3.forward*distance,view);
        }

        void LateUpdate()
        {
            if(pose==null || root==null)return;
            var e=owner.Encounter;
            Frame(e);
            material.SetFloat("_Integration",Integration);
            bool visible=showAvatar && (pose.EverTracked || pose.previewOnly || !owner.useKinect);
            if(root.activeSelf!=visible)root.SetActive(visible);
            if(!visible || (e!=null && (e.Paused || owner.Room.SetupMode))){filterReady=false;return;}
            // Solve each branch from its parent. A missing ankle can never remain pinned in world space
            // while its hip moves, and every segment has a plausible maximum length.
            display[(int)KinectInterop.JointType.SpineChest] = pose.Joint(KinectInterop.JointType.SpineChest);
            Solve(0,2,0.32f,0.56f,Vector3.down); Solve(3,2,0.10f,0.24f,Vector3.up); Solve(4,3,0.10f,0.22f,Vector3.up);
            Solve(6,2,0.16f,0.30f,Vector3.left); Solve(7,6,0.20f,0.42f,new Vector3(-0.4f,-1,0)); Solve(9,7,0.18f,0.43f,new Vector3(-0.1f,-1,0));
            Solve(11,2,0.16f,0.30f,Vector3.right); Solve(12,11,0.20f,0.42f,new Vector3(0.4f,-1,0)); Solve(14,12,0.18f,0.43f,new Vector3(0.1f,-1,0));
            Solve(15,0,0.09f,0.18f,Vector3.left); Solve(16,15,0.30f,0.53f,Vector3.down); Solve(17,16,0.28f,0.53f,Vector3.down);
            Solve(19,0,0.09f,0.18f,Vector3.right); Solve(20,19,0.30f,0.53f,Vector3.down); Solve(21,20,0.28f,0.53f,Vector3.down);
            // This extra settling is visual only. Hands retain their live response.
            if(filterReady && (filtered[2]-display[2]).sqrMagnitude<0.36f)
            {
                float legs=1-Mathf.Exp(-14*Time.deltaTime);
                float spine=1-Mathf.Exp(-21*Time.deltaTime);
                float elbow=1-Mathf.Exp(-42*Time.deltaTime);
                for(int j=0;j<=21;j++)
                {
                    if(j==9||j==14)continue;
                    display[j]=Vector3.Lerp(filtered[j],display[j],j>=15 ? legs : j==7||j==12 ? elbow : spine);
                }
            }
            System.Array.Copy(display,filtered,display.Length);
            filterReady=true;
            if(performer!=null)performer.Pose(display,e!=null?e.CameraFloor:0);
            else FitFallback(e);
            if(stage!=null && e!=null)stage.Project(display,e,yaw);
        }
        void FitFallback(BirdRestorationEncounter e)
        {
            FitTorso();
            for(int i=0;i<limbs.Count;i++)
            {
                Vector3 start=display[joints[i].x],axis=display[joints[i].y]-start;
                limbs[i].position=start;
                if (axis.sqrMagnitude>0.00001f) limbs[i].rotation=Quaternion.FromToRotation(Vector3.up,axis);
                limbs[i].localScale=new Vector3(1,Mathf.Max(0.001f,axis.magnitude),1);
            }
            head.position=display[4];head.rotation=torso.rotation;
            for(int s=0;s<2;s++)
            {
                int h=9+s*5, ankle=17+s*4;
                Vector3 direction=(display[h]-display[h-2]).normalized;
                palm[s].position=display[h]+direction*0.012f;
                if (direction.sqrMagnitude>0.01f)palm[s].rotation=Quaternion.FromToRotation(Vector3.up,direction);
                Vector3 p=display[ankle];
                float floor=e!=null?e.CameraFloor:0;
                p.y=Mathf.Max(floor+0.059f,p.y-0.044f);
                foot[s].position=p+Vector3.back*0.054f;
            }
        }

        void FitTorso()
        {
            // SpineChest is well below the shoulder line on an Azure Kinect. Anchor
            // the upper rings to both arm roots, even when only one arm is raised.
            Vector3 spine=(display[6]+display[11])*0.5f-display[0];
            if(spine.sqrMagnitude<0.04f)spine=display[2]-display[0];
            Vector3 across=(display[11]-display[6])*0.5f;
            Vector3 forward=Vector3.Cross(across,spine);
            torso.position=display[0];
            if(forward.sqrMagnitude>0.00001f)torso.rotation=Quaternion.LookRotation(forward,spine);
            float height=spine.magnitude;
            Vector3 shoulder=Quaternion.Inverse(torso.rotation)*across;
            float width=Mathf.Clamp(shoulder.x,0.164f,0.275f)/0.205f;
            float slope=Mathf.Clamp(shoulder.y,-0.115f,0.115f)/0.205f;
            for(int i=0;i<chestProfile.Length;i++)
            {
                Vector3 p=chestProfile[i];
                float blend=Mathf.SmoothStep(0,1,(p.y-0.38f)/0.57f);
                chestVertices[i]=new Vector3(p.x*Mathf.Lerp(1,width,blend),
                    p.y*height+p.x*slope*blend,p.z);
            }
            chestMesh.vertices=chestVertices;
            chestMesh.RecalculateNormals();
            chestMesh.RecalculateBounds();
        }

        void Solve(int joint, int parent, float minimum, float maximum, Vector3 fallback)
        {
            var delta = pose.Joints[joint] - display[parent];
            bool live = pose.JointLive((KinectInterop.JointType)joint) || !pose.EverTracked || pose.previewOnly;
            if (live && delta.sqrMagnitude > 0.0001f)
            {
                directions[joint] = delta.normalized;
                display[joint] = display[parent] + delta.normalized * Mathf.Clamp(delta.magnitude, minimum, maximum);
            }
            else
            {
                var direction = directions[joint].sqrMagnitude > 0.1f ? directions[joint] : fallback.normalized;
                display[joint] = display[parent] + direction * ((minimum + maximum) * 0.5f);
            }
            if((joint==16||joint==17||joint==20||joint==21)&&GetComponent<GesturalBoidController>().Calibration.Ready)
                display[joint].y=Mathf.Max(0.06f,display[joint].y);
        }
        void OnDestroy()
        {
            performer?.Dispose();
            if(root!=null)Destroy(root);
            if(material!=null)Destroy(material);
            foreach(var mesh in meshes)if(mesh!=null)Destroy(mesh);
        }
    }
}
