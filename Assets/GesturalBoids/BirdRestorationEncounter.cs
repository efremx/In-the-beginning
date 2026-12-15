using System.Collections.Generic;
using UnityEngine;
using com.rfilkov.kinect;

namespace GesturalBoids
{
    public class BirdRestorationEncounter : MonoBehaviour
    {
        const int Count = 20, SwordCount = 5;
        enum Phase { Roost, Assembly, Resistance, Fight, Recognition, Shadow, Meditation, Gathering, Integrating, Victory, Reprise }
        enum Motion { Orbit, Climb, Warning, Dive, Recover, Returning, Falling, Grounded, Rising, Absorbing }
        class Bird
        {
            public Transform root, left, right;
            public Renderer[] renderers;
            public Vector3 previous, start;
            public bool restored;
            public Motion motion;
            public float progress;
            public Vector3 ground;
            public Vector3 flightVelocity;
            public float size;
            public TrailRenderer lightTrail;
            public bool absorptionStarted, fusionStarted;
            public Quaternion fallRotation;
            public float orbitCorrection;
        }
        public float blockRadius = 0.22f;
        public float assemblySeconds = 4.6f;
        const float RecognitionSeconds=4.8f, ShadowSeconds=20f, RepriseSeconds=5.6f, FallSeconds=1.7f;
        const float ReddenSeconds=4.8f, ReturnInterval=0.30f, ReturnDuration=3.5f;
        const float ArrivalSeconds=8, HomeSeconds=(Count-1)*ReturnInterval+ReturnDuration;
        float entrance, settled, darkness;
        bool callQueued;
        public bool showStoryText=true;
        // Phase-driven air movement. Values remain continuous through holds and pauses.
        public float CurtainWind
        {
            get
            {
                switch(phase)
                {
                    case Phase.Assembly: return Mathf.SmoothStep(0.18f,0.46f,ChapterTime/assemblySeconds);
                    case Phase.Resistance: return Mathf.SmoothStep(0.46f,0.87f,ChapterTime/ReddenSeconds);
                    case Phase.Fight: return 0.87f;
                    case Phase.Recognition: return Mathf.SmoothStep(0.87f,0.045f,ChapterTime/RecognitionSeconds);
                    case Phase.Shadow: return 0.045f;
                    case Phase.Meditation: return Mathf.SmoothStep(0.045f,0.17f,settled);
                    case Phase.Gathering: return Mathf.SmoothStep(0.17f,0.32f,GatherAmount);
                    case Phase.Integrating: return Mathf.SmoothStep(0.32f,0.03f,ChapterTime/HomeSeconds);
                    case Phase.Victory: return 0.03f;
                    case Phase.Reprise: return Mathf.SmoothStep(0.03f,0.18f,ChapterTime/RepriseSeconds);
                    default: return 0.18f;
                }
            }
        }
        public float CurtainWave => phase==Phase.Integrating ? Mathf.Clamp01((ChapterTime-HomeSeconds+4)/4) : 0;
        const float LightScale = 0.46f;
        public float maximumSwingBonus = 0.14f;
        public float meditationSeconds = 18;
        public bool allowStandingMeditation;
        public float gatheringSeconds=7;
        public bool InProgress => phase != Phase.Roost && phase != Phase.Victory;
        public bool SwordEquipped => phase == Phase.Assembly || phase == Phase.Resistance || phase == Phase.Fight;
        public bool CanCallSword => (phase == Phase.Roost && !callQueued) || (phase == Phase.Victory && !ending.queued);
        public bool CanGestureStart => CanCallSword && (phase!=Phase.Victory || ChapterTime>=EndingLoop.ReadyAt);
        public bool RestartQueued => ending.queued;
        public bool AwaitingRestart => phase==Phase.Victory;
        public string ReviewState => phase.ToString();
        public float ChapterTime => clock - phaseStart;
        public float MeditationProgress => meditation;
        public int Absorbed => absorbed;
        public bool EndingPreview { get; private set; }
        public bool Paused => InProgress && (suspended || !RequiredTracking);
        public float CaptureDelay => phase == Phase.Assembly ? assemblySeconds * 0.69f :
            phase == Phase.Recognition ? 4.45f : phase == Phase.Victory ? 9.4f :
            phase == Phase.Shadow ? 14.5f : phase == Phase.Resistance ? 3.6f :
            phase == Phase.Roost ? ArrivalSeconds :
            phase == Phase.Meditation ? 0.8f : phase == Phase.Fight ? 0.65f : 1.8f;
        public int Restored { get; private set; }
        public int HitsReceived { get; private set; }
        public string Message { get; private set; } = "Twenty birds. One flock. Call five into a blade.";
        GesturalBoidController owner;
        readonly Bird[] birds = new Bird[Count];
        readonly List<Mesh> meshes = new List<Mesh>();
        MaterialPropertyBlock properties;
        Material ink, lineMaterial;
        FlockLightEffects lightEffects;
        BoidPresentationStage presentation;
        TrailRenderer swingTrail;
        Transform sword, content;
        LineRenderer warning;
        Phase phase;
        float clock, visualClock, phaseStart, nextAttack, flash, startAt = -1;
        bool swordHistory, suspended;
        float flockPulseAt = -100;
        int attacker = -1;
        Vector3 attackStart, attackTarget, previousTip;
        // The light is symmetric about the tracked axis. Roll never shifts the graphic sideways.
        static readonly Vector3[] BladeCurve = { Vector3.up * 0.11f, Vector3.up * 1.20f };
        readonly Vector3[] previousCurve = new Vector3[BladeCurve.Length];
        float gatherClock,loweredFor;
        bool reachedStillness;
        EndingLoop ending;
        VisitorDisplay display;
        Vector3 circleCenter;
        public bool FlockReady => entrance>=ArrivalSeconds;
        public float SceneTime => clock;
        public float Opening => phase==Phase.Roost ? Mathf.SmoothStep(0,1,entrance/4.2f) : 1;
        public float Darkness => darkness;
        public float ShadowLink => phase==Phase.Meditation ? Mathf.SmoothStep(0,1,settled/0.54f) : 0;
        public float ShadowReveal => phase==Phase.Shadow ? Mathf.SmoothStep(0,1,(ChapterTime-8)/4.9f) :
            phase==Phase.Meditation ? 1-Mathf.SmoothStep(0,1,(settled-0.42f)/0.21f) : 0;
        float Rear => phase==Phase.Shadow ? Mathf.SmoothStep(0,1,ChapterTime/8) :
            phase==Phase.Meditation ? 1-Mathf.SmoothStep(0,1,(settled-0.64f)/0.72f) :
            phase==Phase.Gathering ? 1-Mathf.SmoothStep(0,1,0.5f+ChapterTime/(2*Mathf.Max(1,gatheringSeconds))) : 0;
        float Aftermath => phase==Phase.Recognition ? Mathf.SmoothStep(0,1,ChapterTime/RecognitionSeconds) :
            phase==Phase.Shadow ? 1-Mathf.SmoothStep(0,1,ChapterTime/8) : 0;
        float Close => phase==Phase.Meditation ? Mathf.SmoothStep(0,1,settled) :
            phase==Phase.Gathering || phase==Phase.Integrating || phase==Phase.Victory ? 1 : 0;
        public float ShotYaw => Rear*180;
        public float ShotPitch => Mathf.Lerp(11.5f+Aftermath*12,4.7f,Rear);
        public float ShotSize => phase==Phase.Roost ? Mathf.Lerp(2.60f,2.11f,Mathf.SmoothStep(0,1,entrance/ArrivalSeconds)) :
            phase==Phase.Reprise ? Mathf.SmoothStep(1.78f,2.11f,ChapterTime/RepriseSeconds) :
            Mathf.Lerp(Mathf.Lerp(2.11f,1.78f,Close),2.29f,Rear);
        public Vector3 CameraCenter => Vector3.Lerp(owner.Body,circleCenter,0.68f*Aftermath);
        public Vector3 ShotCenter
        {
            get
            {
                Vector3 p=CameraCenter;
                float y=Mathf.Lerp(floorLevel+1.29f,Mathf.Clamp(owner.Body.y+0.41f,floorLevel+0.92f,floorLevel+1.55f),Close);
                y=Mathf.Lerp(Mathf.Lerp(y,floorLevel+0.90f,Aftermath),floorLevel+1.53f,Rear);
                float drift=0.064f*Mathf.Sin(0.36f*clock)*(1-Rear);
                float follow=Mathf.Lerp(0.48f,1,Mathf.Max(Aftermath,Mathf.Max(Rear,Close)));
                return new Vector3(Mathf.Clamp(p.x,-1.45f,1.45f)*follow+0.26f*Rear+drift,
                    y+0.028f*Mathf.Sin(clock*0.28f),Mathf.Clamp(p.z,-1.4f,1.4f)*follow);
            }
        }
        float swingSpeed, standingHeight = 1.35f, meditation, stillFor, motionSpeed, whiteRoom;
        Vector3 previousBody, previousHand, previousOther;
        int absorbed;
        bool motionHistory;
        float floorLevel, meditationPreviewAt = -1;
        string meditationCue = VisitorDisplay.Sit;
        Quaternion SwordRotation => owner.usePhoneOrientation&&owner.Phone.HasOrientation ? owner.Phone.Orientation : ArmRotation();
        public float CameraFloor => floorLevel;
        Vector3 BladeTip => sword.TransformPoint(BladeCurve[1]);
        Vector3 FusionPoint(int index) => sword.TransformPoint(Vector3.up * Mathf.Lerp(0.08f,1.12f,index/(SwordCount-1f)));
        float FormLight => phase == Phase.Fight || phase == Phase.Resistance ? 1 :
            phase == Phase.Assembly ? Mathf.SmoothStep(0,1,Mathf.InverseLerp(0.29f,1,ChapterTime/Mathf.Max(0.1f,assemblySeconds))) :
            phase == Phase.Recognition ? 1-Mathf.SmoothStep(0,1,(ChapterTime-0.6f)/1.4f) : 0;
        bool RequiredTracking => !owner.Pose.CenterPending && (owner.Pose.previewOnly || !owner.useKinect || (owner.BodyTracked && (!SwordEquipped || (owner.Pose.WeaponHandLive && owner.Pose.FrameAge<0.2f))));

        public void Initialize(GesturalBoidController controller)
        {
            owner = controller;
            properties = new MaterialPropertyBlock();
            content = new GameObject("Twenty birds / restoration encounter").transform;
            content.SetParent(transform, false);
            ink = new Material(Shader.Find("GesturalBoids/BirdInk"));
            lineMaterial = new Material(Shader.Find("Sprites/Default"));
            presentation=GetComponent<BoidPresentationStage>();
            if(presentation==null)presentation=gameObject.AddComponent<BoidPresentationStage>();
            presentation.Initialize();
            if(GetComponent<BoidReviewCapture>()==null)gameObject.AddComponent<BoidReviewCapture>();
            Mesh body=FlightBody();
            Mesh left=FeatherWing(-1),right=FeatherWing(1);
            Mesh tail=TailFan();
            for (int i = 0; i < Count; i++)
            {
                var root = new GameObject("Bird " + (i + 1) + (i < SwordCount ? " / loyal sword bird" : " / flock")).transform;
                root.SetParent(content, false); root.localScale = Vector3.one * (0.65f + (i % 4) * 0.06f) * 1.25f;
                var bodyPart = Part("Body", root, body, Color.gray);
                var l = Part("Left wing", root, left, Color.gray); var r = Part("Right wing", root, right, Color.gray);
                var t=Part("Forked tail",root,tail,Color.gray);
                birds[i] = new Bird { root = root, left = l, right = r, renderers = new[] { bodyPart.GetComponent<Renderer>(), l.GetComponent<Renderer>(), r.GetComponent<Renderer>(),t.GetComponent<Renderer>() } };
                birds[i].size = root.localScale.x;
                var trail=new GameObject("Revival / light trace",typeof(TrailRenderer)).GetComponent<TrailRenderer>();
                trail.transform.SetParent(root,false);trail.sharedMaterial=lineMaterial;trail.time=0.30f;
                trail.startWidth=0.035f;trail.endWidth=0;trail.minVertexDistance=0.035f;
                trail.startColor=new Color(1,1,1,0.7f);trail.endColor=new Color(1,1,1,0);
                trail.emitting=false;trail.autodestruct=false;birds[i].lightTrail=trail;
            }
            sword = new GameObject("Five birds / held light").transform;
            sword.SetParent(content,false);
            lightEffects = new FlockLightEffects(sword,content,lineMaterial,Count);
            swingTrail = new GameObject("Swing trace",typeof(TrailRenderer)).GetComponent<TrailRenderer>();
            swingTrail.transform.SetParent(sword,false); swingTrail.transform.localPosition = BladeCurve[BladeCurve.Length-1];
            swingTrail.sharedMaterial = lineMaterial; swingTrail.time = 0.11f; swingTrail.startWidth = 0.045f; swingTrail.endWidth = 0;
            swingTrail.startColor = new Color(1,1,1,0.6f); swingTrail.endColor = new Color(1,1,1,0); swingTrail.emitting = false;
            warning = new GameObject("Incoming dive / warning line", typeof(LineRenderer)).GetComponent<LineRenderer>();
            warning.transform.SetParent(content, false); warning.sharedMaterial = lineMaterial;
            warning.positionCount = 2; warning.startWidth = 0.016f; warning.endWidth = 0.006f;
            warning.startColor = warning.endColor = new Color(0.9f,0.02f,0.025f,0.8f);
            warning.enabled = false;
            if (Camera.main != null) Camera.main.backgroundColor = new Color(0.09f,0.09f,0.105f);
            ResetEncounter();
        }
        Transform Part(string name, Transform parent, Mesh mesh, Color tint)
        {
            var part = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer)); part.transform.SetParent(parent, false);
            part.layer=BoidPresentationStage.ArtLayer;
            part.GetComponent<MeshFilter>().sharedMesh = mesh; var renderer = part.GetComponent<MeshRenderer>(); renderer.sharedMaterial = ink;
            renderer.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.TwoSided;renderer.receiveShadows=true;
            Tint(renderer, tint); return part.transform;
        }
        void Tint(Renderer renderer, Color tint) { properties.SetColor("_Color", tint); renderer.SetPropertyBlock(properties); }
        void TintBird(Bird bird, Color tint)
        {
            float glow = phase==Phase.Gathering ? 0.42f*GatherAmount : phase==Phase.Integrating ? 0.42f : 0;
            if (bird.motion==Motion.Falling) glow=0.48f*(1-Mathf.Clamp01(bird.progress/0.19f));
            if (bird.motion==Motion.Grounded && CircleLit) glow=0.11f+0.36f*RecognitionPulse(bird);
            properties.SetFloat("_Glow",bird.restored?glow:0);
            foreach (var renderer in bird.renderers) Tint(renderer, tint);
        }
        public void ResetEncounter()
        {
            phase = Phase.Roost; Restored = HitsReceived = 0; attacker = -1; startAt = -1; clock = phaseStart = 0;
            swordHistory = suspended = false; flash = 0; sword.gameObject.SetActive(false); warning.enabled = false;
            flockPulseAt=-100;
            entrance=settled=darkness=loweredFor=0;callQueued=reachedStillness=false;ending=default;
            display?.Hide();
            EndingPreview=false;
            lightEffects.Reset();
            meditation = stillFor = whiteRoom = swingSpeed = 0; absorbed = 0; motionHistory = false; standingHeight = Mathf.Max(0.5f,owner.Body.y);
            meditationPreviewAt = -1; floorLevel = owner.Calibration.Ready || !owner.BodyTracked ? 0 : owner.Body.y - 1.35f;
            if(swingTrail!=null){swingTrail.Clear();swingTrail.emitting=false;}
            var avatar=owner.GetComponent<BoidAvatar>();if(avatar!=null)avatar.Integration=0;
            for (int i = 0; i < Count; i++) { birds[i].restored = false; birds[i].motion = Motion.Orbit; birds[i].root.localScale=Vector3.one*birds[i].size;birds[i].flightVelocity=Vector3.zero; birds[i].root.gameObject.SetActive(true); birds[i].root.position = Orbit(i);birds[i].lightTrail.Clear();birds[i].lightTrail.emitting=false; }
            owner.form = GesturalBoidController.Form.Swarm;
            Message = "Twenty birds circle your chest. Call five into a blade.";
            UpdateAppearance();
        }
        public void ScheduleStart() { if (!InProgress) startAt = Time.unscaledTime + 8; }
        public void Suspend()
        { suspended = true; swordHistory = false;  if (swingTrail != null) { swingTrail.emitting=false; swingTrail.Clear(); } if (warning != null) warning.enabled = false; }
        public void EquipSword()
        {
            if (InProgress) return;
            if (phase == Phase.Victory)
            {
                startAt=-1;
                ending.queued=true;
                owner.EnterPresentationMode();
                return;
            }
            if (entrance<ArrivalSeconds) { startAt=-1; callQueued=true; return; }
            BeginAssembly();
        }
        void BeginAssembly()
        {
            callQueued=false; startAt = -1; phase = Phase.Assembly; phaseStart = clock;
            owner.EnterPresentationMode();
            floorLevel = owner.Calibration.Ready ? 0 : owner.Body.y - 1.35f;
            circleCenter=owner.Body;
            sword.SetPositionAndRotation(owner.Hand,SwordRotation);
            sword.gameObject.SetActive(true);
            for (int i = 0; i < SwordCount; i++) birds[i].fusionStarted=false;
            owner.form = GesturalBoidController.Form.Sword;
            Message = "Five birds answer. The others are watching.";
        }
        Quaternion ArmRotation()
        {
            var elbow = owner.Pose.Joint(owner.leftHanded ? KinectInterop.JointType.ElbowLeft : KinectInterop.JointType.ElbowRight);
            var direction = owner.Hand - elbow;
            return direction.sqrMagnitude > 0.01f ? Quaternion.FromToRotation(Vector3.up, direction.normalized) : Quaternion.identity;
        }
        float GatherAmount => phase==Phase.Integrating?1:Mathf.SmoothStep(0,1,ChapterTime/Mathf.Max(1,gatheringSeconds));
        float OrbitAngle(int i) => visualClock*(0.38f+(i%5)*0.045f)+i*2.39996f;
        float LightAngle(int i) => (visualClock-gatherClock)*0.52f + i*(2*Mathf.PI/Count);
        Vector3 Orbit(int i)
        {
            float angle=OrbitAngle(i);
            float radius = 0.95f + (i % 4) * 0.17f + Mathf.Sin(visualClock*0.45f+i)*0.18f;
            float level = 0.25f+(i%5-2)*0.30f;
            if(phase==Phase.Fight)
            {
                float t=clock-flockPulseAt;
                float pulse=t<0?0:t<0.14f?Mathf.SmoothStep(0,1,t/0.14f):1-Mathf.SmoothStep(0,1,(t-0.14f)/1.05f);
                radius+=pulse*0.38f;
                level+=pulse*0.08f;
            }
            if(phase==Phase.Meditation || phase==Phase.Gathering || phase==Phase.Integrating)level=0.55f+(i%4)*0.16f;
            float bob=Mathf.Sin(visualClock*0.7f+i*1.7f)*0.18f;
            if(phase==Phase.Gathering||phase==Phase.Integrating)
            {
                // Resolve the crowded white cluster into two staggered, evenly spaced flights.
                float gather=GatherAmount;
                angle=LightAngle(i)+birds[i].orbitCorrection*(1-gather);
                radius=Mathf.Lerp(radius,i%2==0?0.84f:1.04f,gather);
                level=Mathf.Lerp(level+ bob,0.79f+(i%2==0?-0.20f:0.20f)+Mathf.Sin(angle*2)*0.11f,gather);
                bob=0;
            }
            return owner.Body + new Vector3(Mathf.Cos(angle)*radius,level+bob,Mathf.Sin(angle)*radius*0.7f);
        }

        void DrawIn(int index, Bird bird, float assembled, float dt)
        {
            // Keep steering until this bird's turn. Match its incoming velocity at takeoff,
            // then draw a separate arc to the moving light and fold into it.
            float t=Mathf.Clamp01((assembled-index*0.115f)/0.54f);
            if (t<=0)
            {
                bird.root.position=Vector3.SmoothDamp(bird.root.position,Orbit(index),ref bird.flightVelocity,0.32f,4,dt);
                return;
            }
            if (!bird.fusionStarted)
            {
                bird.start=bird.root.position;
                bird.fusionStarted=true;
                bird.lightTrail.Clear();
            }
            float u=1-t;
            Vector3 launch=bird.start+Vector3.ClampMagnitude(bird.flightVelocity,2)*assemblySeconds*0.18f;
            Vector3 arrival=FusionPoint(index);
            Vector3 bend=arrival+new Vector3(index%2==0?-0.42f:0.42f,0.38f,0.14f*(index-2));
            bird.root.position=bird.start*(u*u*u)+launch*(3*u*u*t)+bend*(3*u*t*t)+arrival*(t*t*t);
            bird.root.localScale=Vector3.one*bird.size*Mathf.SmoothStep(1,0.001f,(t-0.40f)/0.55f);
            bird.lightTrail.emitting=t<0.93f;
        }
        public void Tick(float dt)
        {
            if (owner == null) return;
            flash = Mathf.Max(0, flash - dt);
            if(meditationPreviewAt>=0&&Time.unscaledTime>=meditationPreviewAt)
            {
                float baseline=standingHeight;ResetEncounter();standingHeight=Mathf.Max(standingHeight,baseline);phase=Phase.Fight;floorLevel=owner.Calibration.Ready?0:owner.Body.y-1.35f;
                EndingPreview=true; circleCenter=owner.Body;
                sword.SetPositionAndRotation(owner.Hand,SwordRotation);
                sword.gameObject.SetActive(true);
                for(int i=SwordCount;i<Count;i++)DownBird(i,birds[i]);
                BeginRecognition();owner.EnterPresentationMode();
            }
            if (startAt >= 0 && Time.unscaledTime >= startAt) EquipSword();
            bool live = RequiredTracking;
            if(phase==Phase.Victory)
            {
                bool fresh=live && (owner.Pose.previewOnly || !owner.useKinect || owner.Pose.FrameAge<0.2f);
                if(ending.Advance(ChapterTime,fresh,dt))
                {
                    // Reset out of sight, then let the pose and camera settle behind white.
                    ResetEncounter();
                    phase=Phase.Reprise;
                    entrance=ArrivalSeconds;
                    whiteRoom=1;
                    owner.EnterPresentationMode();
                }
            }
            if (!live && InProgress) { Suspend(); return; }
            if (suspended)
            {
                if (attacker >= 0 && (birds[attacker].motion == Motion.Dive || birds[attacker].motion == Motion.Warning))
                { var bird = birds[attacker]; bird.motion = Motion.Climb; bird.progress = 0; bird.start = bird.root.position; }
                suspended = false;
            }
            if(phase==Phase.Roost && live)
            {
                entrance=Mathf.Min(ArrivalSeconds,entrance+dt);
                if(callQueued && entrance>=ArrivalSeconds)BeginAssembly();
            }
            float flockTempo=phase==Phase.Gathering ? Mathf.Lerp(0.85f,3.05f,GatherAmount):phase==Phase.Integrating?3.05f:0.85f;
            visualClock+=dt*flockTempo;
            clock += dt;
            if((phase==Phase.Roost||phase==Phase.Fight)&&owner.BodyTracked)standingHeight=Mathf.Max(standingHeight,owner.Body.y);
            if (SwordEquipped || (phase==Phase.Recognition && ChapterTime<2 && owner.Pose.WeaponHandLive))
                sword.SetPositionAndRotation(owner.Hand,SwordRotation);
            float tipSpeed=swordHistory?Vector3.Distance(previousTip,BladeTip)/Mathf.Max(dt,0.001f):0;
            swingSpeed=Mathf.Lerp(swingSpeed,Mathf.Min(8,tipSpeed),1-Mathf.Exp(-12*dt));
            swingTrail.emitting=phase==Phase.Fight&&swingSpeed>1.2f;
            warning.enabled = false;
            UpdateRitual(dt);
            float assembled = Mathf.Clamp01((clock - phaseStart) / Mathf.Max(0.1f, assemblySeconds));
            if (phase == Phase.Assembly && assembled >= 1)
            {
                phase=Phase.Resistance;phaseStart=clock;
                for (int i = 0; i < SwordCount; i++) birds[i].root.gameObject.SetActive(false);
                Message="The flock changes colour. The light stays white.";
            }
            if (phase==Phase.Resistance && ChapterTime>=ReddenSeconds)
            {
                phase=Phase.Fight;phaseStart=clock;nextAttack=clock+3.2f;
                Message="Move the light through the red flock.";
            }
            for (int i = 0; i < Count; i++)
            {
                var bird = birds[i]; if (!bird.root.gameObject.activeSelf) continue;
                if (bird.motion!=Motion.Returning && !(i<SwordCount && phase==Phase.Assembly))
                    bird.lightTrail.emitting=(phase==Phase.Gathering||phase==Phase.Integrating)&&bird.restored;
                bird.previous = bird.root.position;
                Color tint = bird.restored ? Color.white : new Color(0.62f,0.64f,0.65f);
                if (phase==Phase.Roost && entrance<ArrivalSeconds)
                {
                    float t=Mathf.SmoothStep(0,1,(entrance-0.5f-i*0.19f)/3.72f);
                    Vector3 start=owner.Body+new Vector3(-0.36f, floorLevel-owner.Body.y+0.08f,0.40f);
                    bird.root.position=Vector3.Lerp(start,Orbit(i),t)+Vector3.up*(Mathf.Sin(t*Mathf.PI)*0.32f);
                    bird.root.localScale=Vector3.one*bird.size*Mathf.Max(0.0001f,t);
                }
                else if (i < SwordCount && phase == Phase.Assembly)
                {
                    DrawIn(i,bird,assembled,dt);
                    if (bird.fusionStarted) tint=Color.white;
                }
                else if (phase==Phase.Reprise)
                {
                    float t=Mathf.SmoothStep(0,1,(ChapterTime-i*0.075f)/3.94f);
                    bird.root.position=Vector3.Lerp(owner.Body,Orbit(i),t);
                    bird.root.localScale=Vector3.one*bird.size*Mathf.Max(0.001f,t);
                }
                else if (bird.motion == Motion.Falling || bird.motion == Motion.Grounded || bird.motion == Motion.Rising || bird.motion == Motion.Absorbing)
                    UpdateHealingBird(i,bird,dt);
                else if (bird.motion==Motion.Returning) ReleaseBird(i,bird);
                else if (i == attacker) UpdateAttacker(i, bird, dt);
                else bird.root.position = Vector3.SmoothDamp(bird.root.position,Orbit(i),ref bird.flightVelocity,phase==Phase.Gathering?0.18f:0.32f,phase==Phase.Gathering?7:4,dt);
                if (i>=SwordCount && !bird.restored && (phase==Phase.Resistance || phase==Phase.Fight))
                {
                    float corruption=phase==Phase.Fight?1:Mathf.SmoothStep(0,1,(ChapterTime-(i-SwordCount)*0.18f)/2.25f);
                    tint = Color.Lerp(tint, new Color(0.95f,0.015f,0.025f), corruption);
                }
                if (phase==Phase.Gathering)
                    bird.root.localScale=Vector3.one*bird.size*Mathf.Lerp(1,LightScale,GatherAmount);
                if (bird.restored) tint=RestorationTint(bird);
                TintBird(bird, tint);
                Vector3 velocity = bird.root.position - bird.previous;
                if (bird.motion==Motion.Falling)
                {
                    float t=Mathf.Clamp01(bird.progress/FallSeconds);
                    bird.root.rotation=Quaternion.Slerp(bird.fallRotation,RestRotation(i),Mathf.SmoothStep(0,1,t))
                        *Quaternion.Euler(0,0,(i%2==0?1:-1)*65*Mathf.Sin(Mathf.PI*t));
                }
                else if(bird.motion==Motion.Grounded)bird.root.rotation=RestRotation(i);
                else if (velocity.sqrMagnitude > 0.000001f) bird.root.rotation = Quaternion.Slerp(bird.root.rotation,Quaternion.LookRotation(velocity, Mathf.Abs(Vector3.Dot(velocity.normalized, Vector3.up)) > 0.95f ? Vector3.forward : Vector3.up),1-Mathf.Exp(-8*dt));
                if (bird.motion==Motion.Returning && bird.progress>0.65f)
                {
                    float settle=Mathf.SmoothStep(0,1,(bird.progress-0.65f)/0.35f);
                    bird.root.rotation=Quaternion.Slerp(bird.fallRotation,RestRotation(i),settle);
                }
                float glide=0.5f+0.5f*Mathf.Sin(clock*1.57f+i*1.8f);
                float wing=6+Mathf.Sin(clock*(7.4f+0.21f*(i%5))+i*2.3f)*Mathf.Lerp(5,35,glide);
                if(bird.motion==Motion.Falling)wing=Mathf.Lerp(wing,-12,Mathf.SmoothStep(0,1,bird.progress/0.45f));
                if(bird.motion==Motion.Returning)wing=Mathf.Lerp(wing,-12,Mathf.SmoothStep(0,1,(bird.progress-0.6f)/0.4f));
                if(bird.motion==Motion.Grounded)wing=-12;
                bird.left.localRotation = Quaternion.Euler(0,0,wing); bird.right.localRotation = Quaternion.Euler(0,0,-wing);
            }
            // Circling birds remain hittable too, using the physical blade rather than an auto-cut.
            if(phase==Phase.Fight&&swingSpeed>1.3f)
            {
                for(int i=SwordCount;i<Count;i++)
                    if(!birds[i].restored&&HitsBlade(birds[i],StrikeRadius))DownBird(i,birds[i]);
            }
            if (phase == Phase.Fight && attacker < 0 && clock >= nextAttack)
            {
                for (int i = SwordCount; i < Count; i++)
                    if (!birds[i].restored && clock - phaseStart > (i - SwordCount) * 1.3f + 3)
                    { attacker = i; birds[i].motion = Motion.Climb; birds[i].progress = 0; birds[i].start = birds[i].root.position; Message = "A red bird breaks orbit. Ready your blade."; break; }
            }
            if (phase == Phase.Fight && Restored == Count - SwordCount) BeginRecognition();
            lightEffects.Tick(clock,FormLight,Camera.main);
            previousTip = BladeTip;
            for(int i=0;i<BladeCurve.Length;i++)previousCurve[i]=sword.TransformPoint(BladeCurve[i]);
            swordHistory = phase == Phase.Fight;
            UpdateAppearance();
        }
        void UpdateAttacker(int index, Bird bird, float dt)
        {
            float difficulty = Restored / 15f;
            bird.progress += dt;
            float side = index % 2 == 0 ? -1 : 1;
            if (bird.motion == Motion.Climb)
            {
                var perch = owner.Body + new Vector3(side * 1.15f, 1.45f, -0.12f);
                bird.root.position = Vector3.Lerp(bird.start, perch, Mathf.SmoothStep(0,1,bird.progress / 1.3f));
                if (bird.progress >= 1.3f) { bird.motion = Motion.Warning; bird.progress = 0; bird.start = bird.root.position; Message = "Incoming dive / strike across the red line."; }
            }
            else if (bird.motion == Motion.Warning)
            {
                bird.root.position = bird.start + Vector3.up * Mathf.Sin(visualClock * 5) * 0.035f;
                warning.enabled = true; warning.SetPosition(0, bird.root.position); warning.SetPosition(1, owner.Body - Vector3.up * 0.12f);
                if (bird.progress >= Mathf.Lerp(1.5f,0.9f,difficulty))
                { bird.motion = Motion.Dive; bird.progress = 0; attackStart = bird.root.position; attackTarget = owner.Body - Vector3.up * 0.12f; bird.start = attackTarget + (attackTarget - attackStart).normalized * 0.7f; }
            }
            else if (bird.motion == Motion.Dive)
            {
                float duration = Mathf.Lerp(1.2f,0.85f,difficulty);
                bird.root.position = Vector3.Lerp(attackStart, bird.start, bird.progress / duration);
                bool blocked = HitsBlade(bird,StrikeRadius);
                if (blocked)
                {
                    DownBird(index,bird);return;
                }
                if (SegmentDistance(bird.previous,bird.root.position,owner.Body - Vector3.up * 0.12f,owner.Body - Vector3.up * 0.12f) < 0.2f)
                { HitsReceived++; flash = 0.22f; Message = "Hit / recover and watch the next dive. No reset penalty."; Recover(bird,false); }
                else if (bird.progress >= duration) { Message = "Dodged / the bird remains corrupted."; Recover(bird,false); }
            }
            else if (bird.motion == Motion.Recover)
            {
                bird.root.position = Vector3.Lerp(bird.start, Orbit(index), Mathf.SmoothStep(0,1,bird.progress / 1.2f));
                if (bird.progress >= 1.2f) { bird.motion = Motion.Orbit; attacker = -1; nextAttack = clock + Mathf.Lerp(2.3f,1.1f,difficulty); }
            }
            if((bird.motion==Motion.Climb||bird.motion==Motion.Warning)&&swingSpeed>1.3f&&HitsBlade(bird,StrikeRadius))DownBird(index,bird);
        }
        float StrikeRadius => blockRadius + Mathf.InverseLerp(1.2f,4.5f,swingSpeed)*maximumSwingBonus;
        void DownBird(int index,Bird bird)
        {
            if(bird.restored)return;
            if(phase==Phase.Fight)flockPulseAt=clock;
            bird.restored=true;Restored++;bird.motion=Motion.Falling;bird.progress=0;bird.start=bird.root.position;
            bird.fallRotation=bird.root.rotation;
            bird.ground=RestPlace(index);
            if (!EndingPreview) lightEffects.Shed(index,bird.start,clock);
            if(index==attacker){warning.enabled=false;attacker=-1;nextAttack=clock+1.8f;}
            Message="STRUCK / "+Restored+" of 15 grounded. Their story is not finished.";
        }
        void Recover(Bird bird, bool restored)
        { bird.motion = Motion.Recover; bird.progress = 0; bird.start = bird.root.position; }
        // Each of the five returns to a gap between three members of the original flock.
        static int RestSlot(int i) => i<SwordCount ? i*4 : (i-SwordCount)/3*4+1+(i-SwordCount)%3;
        static Quaternion RestRotation(int i) => Quaternion.Euler(0,90-RestSlot(i)*18,8);
        Vector3 RestPlace(int index)
        {
            int slot=RestSlot(index);
            float angle=slot*Mathf.PI*2/Count;
            float radius=slot%2==0 ? 1.52f : 0.95f;
            return new Vector3(circleCenter.x+Mathf.Cos(angle)*radius,floorLevel+0.053f,circleCenter.z+Mathf.Sin(angle)*radius*0.82f);
        }
        bool CircleLit => phase==Phase.Recognition || (phase==Phase.Shadow && ChapterTime<3.1f);
        float RecognitionPulse(Bird bird)
        {
            float a=Mathf.Atan2(bird.ground.z-circleCenter.z,bird.ground.x-circleCenter.x);
            float t=ChapterTime-4.3f+(phase==Phase.Shadow?RecognitionSeconds:0);
            return Mathf.Pow(0.5f+0.5f*Mathf.Cos(a-t*2.4f),5)*Mathf.SmoothStep(0,1,t*2)*Mathf.SmoothStep(1,0,(t-2.7f)/0.8f);
        }
        Color RestorationTint(Bird bird)
        {
            var red=new Color(0.36f,0.018f,0.032f);
            var pearl=new Color(0.84f,0.86f,0.89f);
            switch (bird.motion)
            {
                case Motion.Falling: return Color.Lerp(Color.white,red,Mathf.SmoothStep(0,1,bird.progress/0.24f));
                case Motion.Returning: return Color.Lerp(pearl,red,Mathf.SmoothStep(0,1,(bird.progress-0.45f)/0.45f));
                case Motion.Grounded: return CircleLit ? Color.Lerp(red,new Color(0.92f,0.025f,0.04f),RecognitionPulse(bird)) : red;
                case Motion.Rising: return Color.Lerp(red,pearl,Mathf.SmoothStep(0,1,bird.progress/0.68f));
                default: return pearl;
            }
        }
        void BeginRecognition()
        {
            phase=Phase.Recognition; phaseStart=clock; meditation=stillFor=0; motionHistory=false;
            warning.enabled=false; attacker=-1; swingTrail.emitting=false;
            for (int i=0; i<SwordCount; i++)
            {
                var b=birds[i];
                b.progress=0; b.restored=true; b.motion=Motion.Returning;
                b.flightVelocity=Vector3.zero; b.ground=RestPlace(i);
                b.root.position=FusionPoint(i); b.root.localScale=Vector3.one*0.001f;
                b.root.gameObject.SetActive(true); b.lightTrail.Clear(); b.lightTrail.emitting=false;
            }
            owner.form=GesturalBoidController.Form.Swarm;
            Message="The five return to the same circle.";
        }
        void ReleaseBird(int index, Bird bird)
        {
            float elapsed=ChapterTime-0.64f-(SwordCount-1-index)*0.26f;
            if (elapsed<=0) { bird.root.position=FusionPoint(index); return; }
            if (bird.progress<=0) { bird.start=FusionPoint(index); bird.lightTrail.Clear(); }
            float t=bird.progress=Mathf.Clamp01(elapsed/2.6f);
            if (t<=0.65f) bird.fallRotation=bird.root.rotation;
            bird.lightTrail.emitting=t<0.58f;
            bird.root.localScale=Vector3.one*bird.size*Mathf.SmoothStep(0.001f,1,t/0.35f);
            Vector3 arc=new Vector3(index%2==0?-0.26f:0.26f,0.60f,0.12f*(index-2));
            float ease=Mathf.SmoothStep(0,1,t);
            bird.root.position=Vector3.Lerp(bird.start,bird.ground,ease)+arc*Mathf.Sin(ease*Mathf.PI);
            if (t>=1) { bird.motion=Motion.Grounded; bird.progress=0; }
        }
        void UpdateRitual(float dt)
        {
            float bodySpeed=motionHistory?Vector3.Distance(owner.Body,previousBody)/Mathf.Max(dt,0.001f):0;
            float handSpeed=motionHistory?Mathf.Max(Vector3.Distance(owner.Hand,previousHand),Vector3.Distance(owner.OtherHand,previousOther))/Mathf.Max(dt,0.001f):0;
            motionSpeed=Mathf.Lerp(motionSpeed,Mathf.Max(bodySpeed,handSpeed*0.65f),1-Mathf.Exp(-4*dt));
            previousBody=owner.Body;previousHand=owner.Hand;previousOther=owner.OtherHand;motionHistory=true;
            if (phase==Phase.Reprise)
            {
                whiteRoom=Mathf.SmoothStep(1,0,ChapterTime/3.9f);
                if (ChapterTime>=RepriseSeconds)
                {
                    // A restart returns to the quiet flock. Drawing is a separate choice.
                    phase=Phase.Roost;
                    phaseStart=clock;
                    Message=VisitorDisplay.Draw;
                }
            }
            else if (phase==Phase.Recognition)
            {
                if (ChapterTime>=2 && sword.gameObject.activeSelf) sword.gameObject.SetActive(false);
                if (ChapterTime>=RecognitionSeconds)
                {
                    phase=Phase.Shadow;phaseStart=clock;
                    Message="The light moves behind you.";
                }
            }
            else if (phase==Phase.Shadow)
            {
                if(ChapterTime>=ShadowSeconds)
                {
                    phase=Phase.Meditation; phaseStart=clock; stillFor=0;
                    meditationCue=VisitorDisplay.Sit;
                    Message="Hold still to bring all twenty home.";
                }
            }
            else if(phase==Phase.Meditation)
            {
                bool handsLive=owner.Pose.previewOnly||!owner.useKinect||(owner.Pose.WeaponHandLive&&owner.Pose.OtherHandLive);
                bool lowered=allowStandingMeditation||owner.Body.y<standingHeight-0.28f;
                // Advance the caption once. A noisy joint must not switch it back.
                loweredFor=lowered?loweredFor+dt:0;
                if(loweredFor>=0.33f)reachedStillness=true;
                bool resting=owner.Hand.y<owner.Body.y-0.12f&&owner.OtherHand.y<owner.Body.y-0.12f&&Vector3.Distance(owner.Hand,owner.OtherHand)<0.8f;
                bool calm=handsLive&&lowered&&resting&&motionSpeed<0.28f;
                stillFor=calm?stillFor+dt:0;
                meditationCue=!lowered?VisitorDisplay.Sit:!handsLive?"Keep both hands in view":
                    !resting?"Rest your hands in your lap":"Hold still";
                if(calm&&stillFor>=2)meditation=Mathf.Clamp01(meditation+dt/Mathf.Max(5,meditationSeconds));
                else meditation=Mathf.Max(0,meditation-dt*0.01f);
                settled=Mathf.Max(settled,meditation);
                if(meditation>=1)
                {
                    phase=Phase.Gathering;phaseStart=clock;gatherClock=visualClock;
                    for (int i=0;i<Count;i++)
                        birds[i].orbitCorrection=Mathf.DeltaAngle(LightAngle(i)*Mathf.Rad2Deg,OrbitAngle(i)*Mathf.Rad2Deg)*Mathf.Deg2Rad;
                    Message="What you could not silence becomes light.";
                }
            }
            else if(phase==Phase.Gathering&&clock-phaseStart>=Mathf.Max(1,gatheringSeconds))
            {
                phase=Phase.Integrating;phaseStart=clock;absorbed=0;
                for(int i=0;i<Count;i++)
                {
                    birds[i].motion=Motion.Absorbing;birds[i].absorptionStarted=false;birds[i].root.gameObject.SetActive(true);
                }
                Message="INTEGRATION / what you fought was also yours.";
            }
            else if(phase==Phase.Integrating&&absorbed==Count)
            {phase=Phase.Victory;phaseStart=clock;Message="WHOLE / shadow and light return to one body.";}
            else if(phase==Phase.Victory)
            {
                whiteRoom=Mathf.SmoothStep(0,1,ChapterTime/EndingLoop.WhiteAt);
            }
        }
        void UpdateHealingBird(int index,Bird bird,float dt)
        {
            bird.progress+=dt;
            if(bird.motion==Motion.Falling)
            {
                float t=Mathf.Clamp01(bird.progress/FallSeconds);
                float ease=Mathf.SmoothStep(0,1,t);
                var p=Vector3.Lerp(bird.start,bird.ground,ease);
                p.y=Mathf.Lerp(bird.start.y,bird.ground.y,t*t)+Mathf.Sin(t*Mathf.PI)*0.16f;
                bird.root.position=p;
                if(t>=1){bird.motion=Motion.Grounded;bird.progress=0;}
            }
            else if(bird.motion==Motion.Grounded)
            {
                bird.root.position=bird.ground;
                if(phase==Phase.Meditation&&meditation>=(RestSlot(index)+1)*0.86f/Count)
                {bird.motion=Motion.Rising;bird.progress=0;bird.start=bird.ground;}
            }
            else if(bird.motion==Motion.Rising)
            {
                float t=Mathf.Clamp01(bird.progress/2);
                bird.root.position=Vector3.Lerp(bird.start,Orbit(index),Mathf.SmoothStep(0,1,t))+Vector3.up*Mathf.Sin(t*Mathf.PI)*0.3f;
                if(t>=1){bird.motion=Motion.Orbit;bird.flightVelocity=Vector3.zero;}
            }
            else if(bird.motion==Motion.Absorbing)
            {
                float elapsed=clock-phaseStart-index*ReturnInterval;
                if(elapsed<0)
                {
                    bird.root.position=Vector3.SmoothDamp(bird.root.position,Orbit(index),ref bird.flightVelocity,0.18f,7,dt);return;
                }
                if(!bird.absorptionStarted)
                {
                    bird.absorptionStarted=true;bird.start=bird.root.position;
                    bird.flightVelocity=Vector3.ClampMagnitude(bird.flightVelocity,2.5f);
                }
                float t=Mathf.Clamp01(elapsed/ReturnDuration),t2=t*t,t3=t2*t;
                float envelope=Mathf.Sin(t*Mathf.PI);envelope*=envelope;
                var spiral=new Vector3(Mathf.Cos(t*9+index),Mathf.Sin(t*9+index),0)*envelope*0.20f;
                bird.root.position=(2*t3-3*t2+1)*bird.start+(t3-2*t2+t)*bird.flightVelocity*ReturnDuration+(-2*t3+3*t2)*owner.Body+spiral;
                bird.root.localScale=Vector3.one*bird.size*LightScale*Mathf.Max(0.001f,1-t);
                if(t>=1){bird.root.gameObject.SetActive(false);absorbed++;}
            }
        }
        void UpdateAppearance()
        {
            float integration=0;
            switch(phase)
            {
                case Phase.Reprise: integration=whiteRoom;break;
                case Phase.Meditation: integration=meditation*0.22f;break;
                case Phase.Gathering: integration=Mathf.Lerp(0.22f,0.38f,GatherAmount);break;
                case Phase.Integrating: integration=Mathf.SmoothStep(0.38f,1,ChapterTime/HomeSeconds);break;
                case Phase.Victory: integration=1;break;
            }
            float dim=phase==Phase.Fight ? Restored/15f :
                phase==Phase.Recognition || phase==Phase.Shadow ? 1 : phase==Phase.Meditation ? 1-settled : 0;
            darkness=Mathf.Lerp(darkness,dim,1-Mathf.Exp(-1.8f*Time.deltaTime));
            var avatar=owner.GetComponent<BoidAvatar>();if(avatar!=null)avatar.Integration=integration;
            if(presentation!=null)presentation.Present(floorLevel,owner.Body,integration,whiteRoom,this);
            if(Camera.main!=null)Camera.main.backgroundColor=Color.Lerp(new Color(0.026f,0.026f,0.032f),Color.white,whiteRoom);
        }
        public void DrawHUD()
        {
            var soundtrack=GetComponent<BoidSoundtrack>();if(soundtrack!=null)soundtrack.DrawControls();
            showStoryText=GUILayout.Toggle(showStoryText,"Show large visitor prompts (T)");
            GUILayout.Label(ChapterTitle());
            GUILayout.Label(Message);
            if (SwordEquipped) GUILayout.Label("Grounded " + Restored + "/15 / hits received " + HitsReceived+" / swing reach +"+Mathf.RoundToInt((StrikeRadius-blockRadius)*100)+"cm");
            if(phase==Phase.Meditation)
            {GUILayout.Label(meditationCue+"\nStillness "+Mathf.RoundToInt(meditation*100)+"%");allowStandingMeditation=GUILayout.Toggle(allowStandingMeditation,"Allow still standing meditation instead");}
            if(phase==Phase.Integrating)GUILayout.Label(absorbed+" / 20 birds welcomed home");
            if (InProgress && (owner.Pose.CenterPending || !(owner.Pose.previewOnly || !owner.useKinect || (owner.BodyTracked && (!SwordEquipped || owner.Pose.WeaponHandLive))))) GUILayout.Label(owner.Pose.CenterPending ? "PAUSED / centering player" : "PAUSED / return to tracking view");
            if (startAt >= 0) GUILayout.Label("Sword call in " + Mathf.CeilToInt(Mathf.Max(0,startAt - Time.unscaledTime)) + "s / step into position");
            if(meditationPreviewAt>=0)GUILayout.Label("Ending preview in "+Mathf.CeilToInt(Mathf.Max(0,meditationPreviewAt-Time.unscaledTime))+"s / step back");
            if (!InProgress && GUILayout.Button(phase == Phase.Victory ? "New encounter in 8 seconds" : "Call sword in 8 seconds")) ScheduleStart();
            GUILayout.Label("Right hand to draw, left hand to restart after the white hold. Space also works. Rest both hands low in your lap during stillness.");
            if(GUILayout.Button("Preview shadow and ending in 8 seconds"))meditationPreviewAt=Time.unscaledTime+8;
            if (GUILayout.Button("Reset encounter to quiet flock")) ResetEncounter();
        }
        string ChapterTitle()
        {
            switch (phase)
            {
                case Phase.Roost: case Phase.Reprise: return "I  /  BELONGING";
                case Phase.Assembly: case Phase.Resistance: case Phase.Fight: return "II  /  RESISTANCE";
                case Phase.Recognition: return "III  /  RECOGNITION";
                case Phase.Shadow: return "IV  /  THE SHADOW";
                case Phase.Meditation: return "V  /  STILLNESS";
                default: return "VI  /  INTEGRATION";
            }
        }
        string VisitorCue(out float progress)
        {
            progress=-1;
            switch(phase)
            {
                case Phase.Roost:
                    if(callQueued || startAt>=0 || owner.Pose.CenterPending)return "";
                    if(owner.CallProgress>0)progress=owner.CallProgress;
                    return VisitorDisplay.Draw;
                case Phase.Shadow:
                    return !allowStandingMeditation && ChapterTime>=ShadowSeconds-2.5f?VisitorDisplay.Sit:"";
                case Phase.Meditation:
                    if(!reachedStillness && !allowStandingMeditation)return VisitorDisplay.Sit;
                    progress=meditation;
                    return VisitorDisplay.Still;
                case Phase.Victory:
                    return ChapterTime>=EndingLoop.ReadyAt && !ending.queued?VisitorDisplay.Restart:"";
                default:return "";
            }
        }
        void LateUpdate()
        {
            if(owner==null||owner.Room==null)return;
            if(display==null)
            {
                var camera=Camera.main;
                if(camera==null)return;
                display=new VisitorDisplay(camera);
            }
            float veil=phase==Phase.Victory?EndingLoop.FadeIn(ChapterTime):
                phase==Phase.Reprise?EndingLoop.FadeOut(ChapterTime):0;
            bool cues=showStoryText && !owner.Room.SetupMode && !owner.ShowingDiagnostics;
            if(!cues)display.Hide();
            float progress=-1;
            string message=cues?VisitorCue(out progress):"";
            display.Present(veil,message,progress,Time.unscaledDeltaTime);
        }
        void OnGUI()
        {
            if(flash<=0||owner?.Room==null||owner.Room.SetupMode)return;
            var previous=GUI.color;
            GUI.color=new Color(0.7f,0,0,flash*0.8f);
            GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),Texture2D.whiteTexture);
            GUI.color=previous;
        }
        bool HitsBlade(Bird bird,float radius)
        {
            for(int i=0;i<BladeCurve.Length-1;i++)
            {
                Vector3 currentA=sword.TransformPoint(BladeCurve[i]),currentB=sword.TransformPoint(BladeCurve[i+1]);
                for(int sample=0;sample<=4;sample++)
                {
                    float t=sample/4f;
                    Vector3 a=swordHistory?Vector3.Lerp(previousCurve[i],currentA,t):currentA;
                    Vector3 b=swordHistory?Vector3.Lerp(previousCurve[i+1],currentB,t):currentB;
                    if(SegmentDistance(bird.previous,bird.root.position,a,b)<=radius)return true;
                }
            }
            return false;
        }
        // Sweep a continuous volume from the back of the bird to the beak.
        Mesh FlightBody()
        {
            var rings=new (float z,float y,float width,float height)[]{
                (-0.19f,0.004f,0.002f,0.003f),(-0.13f,0,0.027f,0.024f),(-0.065f,0,0.049f,0.041f),
                (0.015f,0,0.054f,0.049f),(0.07f,0.005f,0.043f,0.040f),(0.095f,0.021f,0.032f,0.032f),
                (0.121f,0.034f,0.034f,0.034f),(0.144f,0.035f,0.027f,0.026f),(0.155f,0.031f,0.016f,0.013f),
                (0.193f,0.021f,0.001f,0.001f)};
            var verts=new List<Vector3>();var indices=new List<int>();
            const int sides=16;
            for(int n=0;n<rings.Length;n++)
            for(int s=0;s<sides;s++)
            {
                float a=s*2*Mathf.PI/sides;
                var r=rings[n];
                verts.Add(new Vector3(r.width*Mathf.Cos(a),r.y+r.height*Mathf.Sin(a),r.z));
                if(n==0)continue;
                int k=(n-1)*sides+s, j=(n-1)*sides+(s+1)%sides;
                indices.AddRange(new[]{k,j,k+sides,k+sides,j,j+sides});
            }
            return FlightMesh("Tapered body",verts,indices);
        }
        // Cambered, two-sided wing with curved primary feathers. Both surfaces have their
        // own normals so banking reveals a soft underside without flat black triangles.
        static void Patch(List<Vector3> verts,List<int> indices,int columns,int rows,
            System.Func<float,float,Vector3> point,bool reverse)
        {
            for(int face=0;face<2;face++)
            {
                int start=verts.Count;
                for(int x=0;x<=columns;x++)
                for(int y=0;y<=rows;y++)
                {
                    verts.Add(point((float)x/columns,(float)y/rows));
                    if(x==columns||y==rows)continue;
                    int a=start+x*(rows+1)+y,b=a+1,c=a+rows+1,d=c+1;
                    if(reverse==(face==0))indices.AddRange(new[]{a,c,b,b,c,d});
                    else indices.AddRange(new[]{a,b,c,b,d,c});
                }
            }
        }
        Mesh FeatherWing(float side)
        {
            var verts=new List<Vector3>();var indices=new List<int>();
            Vector3 Wing(float u,float v)
            {
                float front=0.052f+0.058f*Mathf.Sin(u*3.8f)-0.089f*u*u;
                float span=0.152f*(1-u*u)+0.018f;
                return new Vector3(side*(0.009f+0.365f*u),0.016f+0.055f*Mathf.Sin(u*3.9f)
                    +0.018f*Mathf.Sin(v*Mathf.PI)*(1-u),front-(1-v)*span);
            }
            Patch(verts,indices,16,6,Wing,side<0);
            for(int i=0;i<8;i++)
            {
                float u=0.065f+i*0.119f;
                Patch(verts,indices,6,5,(t,v)=>
                {
                    float start=u+(v-0.5f)*0.168f*Mathf.Sqrt(Mathf.Max(0.0001f,1-t*t));
                    Vector3 p=Wing(Mathf.Clamp01(start),0.28f);
                    float sweep=t*t;
                    p.x+=side*sweep*(0.034f+0.047f*u);
                    p.z-=t*(0.132f+u*0.025f);
                    p.y-=sweep*(0.026f+0.026f*u+0.002f*i);
                    return p;
                },side<0);
            }
            return FlightMesh("Curved primaries",verts,indices);
        }
        Mesh TailFan()
        {
            var verts=new List<Vector3>();var indices=new List<int>();
            for(int i=-2;i<=2;i++)
            {
                float f=i/2f;
                Patch(verts,indices,6,4,(u,v)=>new Vector3(f*(0.018f+0.061f*u)+(v-0.5f)*0.045f*(1-0.45f*u),
                    0.005f+0.025f*u*u-0.013f*f*f,-0.103f-u*(0.119f+0.057f*Mathf.Abs(f))),false);
            }
            return FlightMesh("Splayed tail",verts,indices);
        }
        Mesh FlightMesh(string label,List<Vector3> vertices,List<int> indices)
        {
            var mesh=new Mesh{name=label};
            mesh.SetVertices(vertices);mesh.SetTriangles(indices,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            meshes.Add(mesh);return mesh;
        }
        static float SegmentDistance(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 u=b-a,v=d-c,w=a-c; float uu=Vector3.Dot(u,u),vv=Vector3.Dot(v,v),uv=Vector3.Dot(u,v),uw=Vector3.Dot(u,w),vw=Vector3.Dot(v,w);
            float s=0,t=0,den=uu*vv-uv*uv;
            if (uu<0.000001f && vv<0.000001f) return Vector3.Distance(a,c);
            if (uu<0.000001f) t=Mathf.Clamp01(vw/vv);
            else if(vv<0.000001f) s=Mathf.Clamp01(-uw/uu);
            else { s=den>0.000001f?Mathf.Clamp01((uv*vw-vv*uw)/den):0; t=(uv*s+vw)/vv; if(t<0){t=0;s=Mathf.Clamp01(-uw/uu);}else if(t>1){t=1;s=Mathf.Clamp01((uv-uw)/uu);} }
            return Vector3.Distance(a+u*s,c+v*t);
        }
        void OnDestroy()
        { display?.Dispose();if(content!=null)Destroy(content.gameObject);foreach(var mesh in meshes)if(mesh!=null)Destroy(mesh);if(ink!=null)Destroy(ink);if(lineMaterial!=null)Destroy(lineMaterial);lightEffects?.Dispose(); }
    }
}
