Shader "GesturalBoids/ShadowTheatre"
{
    Properties
    {
        _Opening ("House lights", Float) = 1
        _Whiten ("Daylight", Float) = 0
        _Reveal ("Screen", Float) = 0
        _Darkness ("Withdrawal", Float) = 0
        _Clock ("Time", Float) = 0
        _Wind ("Air movement", Float) = 0.18
        _Wave ("Release", Float) = 0
        _Center ("Pool", Vector) = (0,1,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Pass
        {
            Cull Off ZWrite On
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            float _Opening, _Whiten, _Reveal, _Darkness, _Clock, _Wind, _Wave;
            float4 _Center;
            float4 _Pose[16];
            struct Varyings
            {
                float4 position:SV_POSITION;
                float3 p:TEXCOORD0;
                float4 cloth:TEXCOORD1;
                float4 air:TEXCOORD2;
                float3 rest:TEXCOORD3;
            };

            // Integer angular frequencies keep the wrap continuous. Air moves
            // along the rail. The pinned top, belly and hem respond in sequence.
            Varyings vert(float4 vertex:POSITION)
            {
                Varyings o;
                o.rest=vertex.xyz;
                float a=atan2(vertex.x,vertex.z), h=vertex.y;
                float free=1-smoothstep(0.0,2.98,h);
                float bottom=exp(-2.35*h);
                float belly=exp(-1.20*(h-0.89)*(h-0.89));
                float time=_Clock;
                float delay=0.63*free+0.23*bottom;
                float wind=saturate(_Wind)*(1-0.86*_Reveal);
                float strength=(0.07+0.93*sqrt(wind))*(1-0.82*_Reveal);
                float sweep=5*a-1.34*(time-delay)+0.32*sin(3*a-0.55*time)+0.15*h;
                float pulse=0.5+0.5*cos(sweep);
                float gust=pulse*pulse*(0.88+0.12*sin(3*a-0.87*time+1.4));
                float roll=strength*sin(9*a-2.12*(time-delay)-0.67*h+0.6*sin(sweep));
                float ripple=strength*sin(17*a-3.87*(time-delay)+1.76*h+0.69*roll);
                float flutter=sin(34*a-6.3*time-3.4*h+1.6*ripple+0.78*roll);
                // The last gust crosses the front once and dies at both endpoints.
                float front=6.25*sin(a)+7.3-14.6*_Wave+0.65*bottom-0.36*h;
                float surge=sin(UNITY_PI*_Wave)*exp(-0.29*front*front)*smoothstep(0,0.6,cos(a));
                float pressure=strength*(0.11+0.93*gust+0.08*roll)+0.83*surge;
                float sway=0.31+0.13*sin(3*a-0.84*time+0.43*h);
                float drag=free*(0.77*pressure+strength*sway+0.067*ripple+0.083*roll);
                float bow=(0.37*free+0.79*belly)*pressure;
                float flick=bottom*strength*(0.54*ripple+0.46*flutter);
                float lift=free*(0.32*pressure*pressure+0.18*pressure+0.063*strength*(1+roll)+0.081*flick);

                // Fixed gathers split into narrow pleats higher up. Pressure
                // flattens the folds over a billow and bunches them in its wake.
                float gather=12*a+0.69*sin(7*a)+0.34*h;
                float fold=78*a+1.65*sin(11*a+0.22*h)+0.98*sin(21*a-0.35*h)
                    +0.52*sin(37*a+0.23*h)+free*(0.85*sin(gather)+0.45*roll+0.45*ripple);
                float fan=sin(34*a+3.4*h+1.2*sin(gather)+1.52*roll*free);
                float wrinkles=sin(48*a+10.5*h+2.3*roll+2.4*sin(gather-0.93*h)+1.4*flick);
                float slack=free*(0.42+0.32*roll+0.24*cos(gather));
                fold+=0.65*bottom*fan+0.57*flick+slack*(0.77*fan+0.40*wrinkles);
                float fullness=(0.83+0.17*sin(gather)+0.12*cos(27*a+0.55*h))*(1-0.53*bow);
                float fine=sin(2*fold+0.83*sin(15*a-0.74*h)+0.56*fan);
                float pleat=sin(fold+0.30*sin(fold+0.35))+fine*(0.28-0.20*free);
                float radius=6.25-0.67*smoothstep(-0.1,0.9,cos(a))-bow
                    +0.096*pleat*fullness+0.087*sin(gather)-0.085*bottom-0.056*flick;
                float azimuth=a+drag/6.25;
                vertex.xz=radius*float2(sin(azimuth),cos(azimuth));
                vertex.y+=0.026+0.012*sin(gather)+0.009*pleat+lift;
                o.position=UnityObjectToClipPos(vertex);
                o.p=vertex.xyz;
                o.cloth=float4(sin(fold),cos(fold),fullness,fine);
                o.air=float4(bow,slack*(0.62*fan+0.38*wrinkles),roll,sin(gather));
                return o;
            }

            // Soft tapered distances blend a projected pose into the cloth itself.
            float bone(float2 p, float3 a, float3 b)
            {
                float2 v=b.xy-a.xy;
                float t=saturate(dot(p-a.xy,v)/max(0.00001,dot(v,v)));
                return length(p-a.xy-v*t)-lerp(a.z,b.z,t);
            }
            float joinSoft(float a, float b, float k)
            {
                float h=saturate(0.5+0.5*(b-a)/k);
                return lerp(b,a,h)-k*h*(1-h);
            }
            float silhouette(float2 p)
            {
                float2 head=(p-_Pose[0].xy)*float2(1.0,0.79);
                float d=length(head)-_Pose[0].z;
                d=joinSoft(d,bone(p,float3(_Pose[0].xy,_Pose[1].z*0.81),_Pose[1].xyz),0.053);
                d=joinSoft(d,bone(p,_Pose[1].xyz,_Pose[2].xyz),0.064);
                d=joinSoft(d,bone(p,_Pose[2].xyz,_Pose[3].xyz),0.076);
                d=joinSoft(d,bone(p,_Pose[4].xyz,_Pose[7].xyz),0.12);
                d=joinSoft(d,bone(p,_Pose[10].xyz,_Pose[13].xyz),0.13);
                [unroll] for (int j=4;j<=13;j+=3)
                {
                    float limb=bone(p,_Pose[j].xyz,_Pose[j+1].xyz);
                    float3 end=_Pose[j+2].xyz;
                    limb=joinSoft(limb,bone(p,_Pose[j+1].xyz,float3(end.xy,end.z*0.78)),0.042);
                    float2 axis=end.xy-_Pose[j+1].xy;
                    axis/=max(length(axis),0.001);
                    if (j>=10) axis=float2(j==10?-0.45:0.45,-0.67);
                    float3 palm=float3(end.xy+axis*end.z*0.88,end.z*0.82);
                    limb=joinSoft(limb,bone(p,end,palm),0.023);
                    d=joinSoft(d,limb,0.068);
                }
                return 1.0-smoothstep(-0.018,0.036,d);
            }
            float4 frag(Varyings i):SV_Target
            {
                float3 p=i.p;
                // Reject the entire near half. A pleat's reverse face otherwise
                // crosses the camera during the orbit, even with backface culling.
                clip(dot(p.xz,-UNITY_MATRIX_V[2].xz));
                float h=i.rest.y;
                float2 wave=normalize(i.cloth.xy+0.000001);
                float f=wave.x, side=wave.y, tension=i.cloth.z, fine=i.cloth.w;
                float bow=i.air.x, fan=i.air.y, roll=i.air.z, group=i.air.w;
                float upper=smoothstep(0.08,2.25,h);
                float split=(0.16+0.32*upper)*fine;
                float face=saturate(0.50-0.40*f+0.20*side-0.18*split);
                float recess=smoothstep(0.08,1.06,f+split);
                float grazing=pow(saturate(0.51+0.41*side-0.235*f-0.29*split),6);
                float ridge=pow(saturate(0.56-0.38*f-0.14*side+0.17*split),5);
                float folds=(0.10+0.44*face+0.28*grazing+0.17*ridge)*(1-0.82*recess);
                float clothLight=lerp(0.42,folds,saturate(1.16*tension));
                float silk=clothLight*(0.89-0.22*group+0.27*fan+0.093*roll);
                // Lift the light across each broad curve, leaving the deepest
                // creases dark. Keep the central area quieter behind the birds.
                float spread=smoothstep(0.9,4.7,abs(p.x));
                float exposure=(0.18+0.135*spread+0.085*upper)*(1+0.44*bow);
                float seam=0.019*exp(-h*32)+0.018*exp(-abs(h-0.044)*170);
                float grain=frac(52.982*frac(dot(i.rest,float3(19.36,47.123,21.725))))-0.5;
                float shine=(silk*exposure+0.063*bow+grain*0.011+seam)
                    *(0.64+0.36*smoothstep(0.0,0.45,h));
                float3 night=float3(0.012,0.013,0.018);
                float3 cloth=float3(0.89,0.927,1)*shine;
                cloth*=lerp(0.15,1.0,_Opening)*(1-0.67*_Darkness);
                if (_Reveal>0.001 && p.z<0)
                {
                    float2 ray=(p.xy-_Center.xy)*float2(0.42,0.48);
                    float wash=exp(-dot(ray,ray)*0.8)*smoothstep(0.0,2.0,-p.z);
                    float2 surface=p.xy+float2(0.008*f,0.003*side);
                    float shadow=silhouette(surface);
                    float3 screen=float3(0.91,0.88,0.83)*wash*(0.76+0.085*silk);
                    cloth+=_Reveal*screen*smoothstep(0.0,0.39,h);
                    cloth*=1.0-_Reveal*0.968*shadow;
                }
                float3 dawn=float3(0.974,0.966,0.950)*(1.0-smoothstep(0,0.46,h)*(0.045-0.04*silk));
                return float4(lerp(night+cloth,dawn,_Whiten),1);
            }
            ENDCG
        }
    }
}
