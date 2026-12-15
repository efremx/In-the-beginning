using UnityEngine;
using UnityEngine.Rendering;

namespace GesturalBoids
{
    // All effects run on encounter time. No per-contact GameObjects or particle allocations.
    internal sealed class FlockLightEffects
    {
        const int Flakes = 7, Motes = 22;
        readonly Mesh field, flakes;
        readonly Material light;
        readonly Transform hand, world;
        readonly MeshRenderer scatter;
        readonly Vector3[] vertices;
        readonly Color32[] colors;
        readonly float[] emitted;
        readonly Vector3[] origins;
        readonly LineRenderer[] fallback;
        int count;

        public FlockLightEffects(Transform anchor, Transform parent, Material trace, int birdCount)
        {
            hand = anchor;
            world = parent;
            Shader shader = Resources.Load<Shader>("FlockLight");
            if (shader != null && shader.isSupported)
            {
                light = new Material(shader);
                field = new Mesh { name = "Five threads / a single column of light" };
                field.vertices = new[] { new Vector3(-0.36f,-0.3f,0), new Vector3(0.36f,-0.3f,0),
                    new Vector3(0.36f,1.4f,0), new Vector3(-0.36f,1.4f,0) };
                field.triangles = new[] { 0,1,2, 0,2,3 };
                field.bounds = new Bounds(Vector3.zero, Vector3.one * 3);
                Render("Flock / light", hand, field, light);
            }
            else
            {
                Debug.LogWarning("FlockLight unavailable. Using the plain light fallback.");
                fallback = new LineRenderer[1];
                for (int s = 0; s < fallback.Length; s++)
                {
                    var line = new GameObject("Light", typeof(LineRenderer)).GetComponent<LineRenderer>();
                    line.transform.SetParent(hand,false);
                    line.useWorldSpace = false;
                    line.sharedMaterial = trace;
                    line.positionCount = 4;
                    line.startWidth = 0.07f;
                    line.endWidth = 0.012f;
                    fallback[s] = line;
                }
            }

            emitted = new float[birdCount];
            origins = new Vector3[birdCount];
            int capacity = birdCount * Flakes + Motes;
            vertices = new Vector3[capacity * 4];
            colors = new Color32[vertices.Length];
            var indices = new int[capacity * 6];
            for (int i=0; i<capacity; i++)
            {
                int k=i*6, v=i*4;
                indices[k]=v; indices[k+1]=v+1; indices[k+2]=v+2;
                indices[k+3]=v; indices[k+4]=v+2; indices[k+5]=v+3;
            }
            flakes = new Mesh { name = "Drifting flecks / pooled feathers" };
            flakes.MarkDynamic();
            flakes.vertices=vertices; flakes.colors32=colors; flakes.triangles=indices;
            scatter=Render("Flock / shed feathers", parent, flakes, trace);
            Reset();
        }

        static MeshRenderer Render(string name, Transform parent, Mesh mesh, Material material)
        {
            var obj = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
            obj.layer = BoidPresentationStage.ArtLayer;
            obj.transform.SetParent(parent,false);
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            var renderer = obj.GetComponent<MeshRenderer>();
            renderer.sharedMaterial=material;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            return renderer;
        }

        public void Reset()
        {
            for (int i=0; i<emitted.Length; i++) emitted[i]=-100;
            scatter.enabled=false;
            if (light!=null) light.SetFloat("_Form",0);
        }
        public void Shed(int index, Vector3 position, float clock)
        {
            emitted[index]=clock;
            origins[index]=position;
        }

        public void Tick(float clock, float form, Camera camera)
        {
            if (light!=null) { light.SetFloat("_Clock",clock); light.SetFloat("_Form",form); }
            if (camera==null) return;
            Vector3 right=camera.transform.right, up=camera.transform.up;
            Vector3 side=Vector3.Cross(hand.up,camera.transform.forward).normalized;
            if (side.sqrMagnitude<0.01f) side=right;
            if (fallback!=null)
                for (int i=0; i<fallback.Length; i++)
                {
                    var line=fallback[i];
                    line.enabled=form>0.01f;
                    for(int j=0;j<4;j++)line.SetPosition(j,Vector3.up*(0.4f*j*form));
                }
            count=0;
            if (form>0.02f)
                for (int i=0; i<Motes; i++)
                {
                    float t=Mathf.Repeat(clock*(0.9f+0.13f*(i%4))+i*0.618f,1);
                    float along=Mathf.Repeat(i*0.4142f,1)*0.88f+t*0.14f;
                    float spread=0.071f-0.04f*along+t*0.065f;
                    Vector3 p=hand.position+hand.up*(along*1.15f*form)+side*((i%2==0?-1:1)*spread);
                    float fade=Mathf.Sin(t*Mathf.PI)*form;
                    Add(p,hand.up*0.026f*fade,side*0.006f*fade,new Color(1,0.99f,0.96f,fade*0.80f));
                }
            for (int i=0; i<emitted.Length; i++)
            {
                float age=clock-emitted[i];
                if (age<0 || age>0.75f) continue;
                for (int j=0; j<Flakes; j++)
                {
                    float t=Mathf.Clamp01(age/(0.44f+0.05f*j));
                    float angle=i*1.91f+j*2.4f;
                    Vector3 direction=right*Mathf.Cos(angle)+up*Mathf.Sin(angle);
                    Vector3 p=origins[i]+direction*((2*t-t*t)*(0.17f+0.037f*j))+up*(t*0.19f-t*t*0.36f);
                    float spin=angle+3.5f*t;
                    Vector3 a=right*Mathf.Cos(spin)+up*Mathf.Sin(spin);
                    Vector3 b=up*Mathf.Cos(spin)-right*Mathf.Sin(spin);
                    Color tint=j<2?Color.white:new Color(0.85f,0.025f,0.045f);
                    tint.a=1-t*t;
                    Add(p,a*((1-t)*0.075f),b*((1-t)*0.018f),tint);
                }
            }
            scatter.enabled=count>0;
            if (count==0) return;
            System.Array.Clear(vertices,count,vertices.Length-count);
            flakes.vertices=vertices; flakes.colors32=colors;
            flakes.RecalculateBounds();
        }
        void Add(Vector3 p, Vector3 length, Vector3 halfWidth, Color tint)
        {
            vertices[count]=world.InverseTransformPoint(p-length);
            vertices[count+1]=world.InverseTransformPoint(p+halfWidth);
            vertices[count+2]=world.InverseTransformPoint(p+length);
            vertices[count+3]=world.InverseTransformPoint(p-halfWidth*0.6f);
            for (int j=0; j<4; j++) colors[count++]=tint;
        }
        public void Dispose()
        {
            if (field!=null) Object.Destroy(field);
            if (light!=null) Object.Destroy(light);
            if (flakes!=null) Object.Destroy(flakes);
        }
    }
}
