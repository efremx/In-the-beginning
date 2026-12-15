using System.IO;
using UnityEngine;

namespace GesturalBoids
{
    // A single closed skin. Independent world-space bone frames let the torso
    // settle while both palms still go to their own live targets.
    sealed class IvoryPerformer
    {
        readonly Transform[] bones;
        readonly Vector3[] axes;
        readonly Quaternion[] rest;
        readonly float[] lengths;
        readonly SkinnedMeshRenderer skin;
        readonly Mesh mesh;
        Quaternion facing=Quaternion.identity;
        bool swap,posed;

        static Vector3 Point(BinaryReader reader) =>
            new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());

        public IvoryPerformer(Transform root,Material porcelain,TextAsset asset)
        {
            using var stream=new MemoryStream(asset.bytes,false);
            using var data=new BinaryReader(stream);
            if(data.ReadUInt32()!=0x31525649)throw new InvalidDataException("Unknown performer mesh version");
            int count=data.ReadInt32(),elements=data.ReadInt32(),n=data.ReadInt32();
            if(n!=13 || count<1 || count>65535 || elements<3 || elements%3!=0 ||
               stream.Length!=16L+n*24+count*24+elements*2L)
                throw new InvalidDataException("Incomplete performer mesh");
            bones=new Transform[n]; axes=new Vector3[n];rest=new Quaternion[n];lengths=new float[n];
            var bind=new Matrix4x4[n];
            for(int i=0;i<n;i++)
            {
                Vector3 origin=Point(data),axis=Point(data)-origin;
                axes[i]=axis.normalized; lengths[i]=axis.magnitude;
                rest[i]=Quaternion.FromToRotation(Vector3.up,axes[i]);
                bind[i]=Matrix4x4.TRS(origin,rest[i],Vector3.one).inverse;
            }
            var vertices=new Vector3[count];
            var weights=new BoneWeight[count];
            var triangles=new int[elements];
            for(int i=0;i<count;i++)vertices[i]=Point(data);
            for(int i=0;i<count;i++)weights[i]=new BoneWeight{boneIndex0=data.ReadByte(),boneIndex1=data.ReadByte(),
                boneIndex2=data.ReadByte(),boneIndex3=data.ReadByte()};
            for(int i=0;i<count;i++)
            {
                float a=data.ReadUInt16(),b=data.ReadUInt16(),c=data.ReadUInt16(),d=data.ReadUInt16();
                float sum=a+b+c+d;
                weights[i].weight0=a/sum;weights[i].weight1=b/sum;
                weights[i].weight2=c/sum;weights[i].weight3=d/sum;
            }
            for(int i=0;i<elements;i++)triangles[i]=data.ReadUInt16();
            mesh=new Mesh{name="Porcelain / continuous skin",vertices=vertices,triangles=triangles,
                bindposes=bind,boneWeights=weights};
            mesh.RecalculateNormals();mesh.RecalculateBounds();
            for(int i=0;i<n;i++)
            {
                bones[i]=new GameObject("Performer bone "+i).transform;
                bones[i].SetParent(root,false);
            }
            root.gameObject.layer=BoidPresentationStage.ArtLayer;
            skin=root.gameObject.AddComponent<SkinnedMeshRenderer>();
            skin.enabled=false;skin.sharedMesh=mesh;skin.bones=bones;skin.sharedMaterial=porcelain;
            skin.rootBone=root;skin.localBounds=new Bounds(Vector3.up*1.2f,new Vector3(10,7,10));
            skin.quality=SkinQuality.Bone4;skin.updateWhenOffscreen=true;
        }

        void Place(int i,Vector3 p,Quaternion rotation,float length,float width=1)
        {
            bones[i].SetPositionAndRotation(p,rotation*rest[i]);
            bones[i].localScale=new Vector3(width,length,width);
        }

        Quaternion Fit(int i,Vector3 p,Vector3 end,Quaternion basis,float minimum,float maximum)
        {
            var axis=end-p;
            var from=basis*axes[i];
            var rotation=axis.sqrMagnitude>0.00001f ? Quaternion.FromToRotation(from,axis)*basis : basis;
            Place(i,p,rotation,Mathf.Clamp(axis.magnitude/lengths[i],minimum,maximum));
            return rotation;
        }

        public void Pose(Vector3[] p,float ground)
        {
            // The body is symmetric. Choose the visual sides once from a reliable
            // shoulder span, including when mirroring is toggled at the station.
            float span=p[11].x-p[6].x;
            if(Mathf.Abs(span)>0.16f)swap=span<0;
            var pelvis=Vector3.Lerp(p[0],(p[15]+p[19])*0.5f,0.65f);
            var collar=(p[6]+p[11])*0.5f;
            var spine=collar-pelvis;
            var right=(p[11]-p[6])*(swap?-1:1);
            var back=Vector3.Cross(right,spine);
            if(back.sqrMagnitude>0.0005f)
            {
                var turn=Quaternion.LookRotation(back,spine);
                facing=posed ? Quaternion.Slerp(facing,turn,1-Mathf.Exp(-18*Time.deltaTime)) : turn;
            }
            float width=Mathf.Clamp(right.magnitude/0.38f,0.86f,1.14f);
            Place(0,pelvis,facing,Mathf.Clamp(spine.magnitude/lengths[0],0.72f,1.33f),width);
            var skull=p[4];
            // Preserve a little neck even when the sensor compresses the head and shoulders.
            var up=facing*Vector3.up;
            skull+=up*Mathf.Clamp(0.173f-Vector3.Dot(skull-collar,up),0,0.075f);
            var neck=Fit(1,collar,skull,facing,0.66f,1.36f);
            Place(2,skull,Quaternion.Slerp(facing,neck,0.48f),1);
            Vector3 flat=Vector3.ProjectOnPlane(facing*Vector3.forward,Vector3.up);
            var floorFrame=flat.sqrMagnitude>0.01f?Quaternion.LookRotation(flat):Quaternion.identity;
            for(int side=0;side<2;side++)
            {
                int slot=swap ? 1-side : side, arm=6+slot*5,leg=15+slot*4,b=3+side*5;
                // Move from the fitted shoulder into the actual elbow and palm.
                var shoulder=Vector3.Lerp(collar+facing*Vector3.right*((side*2-1)*0.19f*width),p[arm],0.65f);
                var upper=Fit(b,shoulder,p[arm+1],facing,0.63f,1.39f);
                Fit(b+1,p[arm+1],p[arm+3],upper,0.56f,1.29f);
                var hip=Vector3.Lerp(pelvis+floorFrame*Vector3.right*((side*2-1)*0.093f*width),p[leg],0.70f);
                var ankle=p[leg+2];
                ankle.y=Mathf.Max(ground+0.089f,ankle.y);
                Fit(b+2,hip,p[leg+1],floorFrame,0.60f,1.27f);
                Fit(b+3,p[leg+1],ankle,floorFrame,0.57f,1.30f);
                float toeOut=(side*2-1)*9;
                Place(b+4,ankle,floorFrame*Quaternion.Euler(0,toeOut,0),1);
            }
            if(!posed){skin.enabled=true;posed=true;}
        }
        public void Dispose()
        {
            if(mesh==null)return;
            if(Application.isPlaying)Object.Destroy(mesh);
            else Object.DestroyImmediate(mesh);
        }
    }
}
