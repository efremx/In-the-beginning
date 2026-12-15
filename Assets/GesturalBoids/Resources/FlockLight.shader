Shader "GesturalBoids/FlockLight"
{
    Properties
    {
        _Form ("Gathered light", Range(0,1)) = 1
        _Clock ("Encounter time", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent+5" "RenderType"="Transparent" "DisableBatching"="True" }
        Cull Off ZWrite Off Blend SrcAlpha OneMinusSrcAlpha
        Pass
        {
            CGPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            float _Form, _Clock;
            struct Varyings
            {
                float4 position : SV_POSITION;
                float2 local : TEXCOORD0;
                float projection : TEXCOORD1;
            };

            // View-aligned cross section keeps the light round during wrist rotation.
            Varyings vert(float4 vertex : POSITION)
            {
                Varyings o;
                float3 hand = UnityObjectToViewPos(float3(0,0,0));
                float3 axis = normalize(mul((float3x3)UNITY_MATRIX_MV, float3(0,1,0)));
                float projected = length(axis.xy);
                float2 up = projected > 0.0001 ? axis.xy / projected : float2(0,1);
                float2 across = float2(up.y, -up.x);
                float2 p = vertex.xy;
                float3 view = hand;
                view.xy += across * p.x + up * p.y;
                view.z += axis.z * clamp(p.y / max(projected,0.12),0,1.2) - 0.015;
                o.position = mul(UNITY_MATRIX_P, float4(view,1));
                o.local = p;
                o.projection = projected;
                return o;
            }

            float hash21(float2 p)
            {
                float3 v = frac(p.xyx * float3(0.1031,0.1030,0.0973));
                v += dot(v, v.yzx + 33.33);
                return frac((v.x + v.y) * v.z);
            }
            float noise(float2 p)
            {
                float2 cell = floor(p), a = frac(p);
                a = a*a*(3.0-2.0*a);
                return lerp(lerp(hash21(cell), hash21(cell+float2(1,0)), a.x),
                            lerp(hash21(cell+float2(0,1)), hash21(cell+1.0), a.x), a.y);
            }

            float4 frag(Varyings i) : SV_Target
            {
                float2 p = i.local;
                float facing=smoothstep(0.04,0.29,i.projection);
                float y=p.y/max(0.11,i.projection);
                float h=saturate(y/1.20);
                float time=_Clock*0.68;
                float veil=noise(float2(p.x*19,y*3.8-time*1.8));
                float thread=noise(float2(p.x*66+veil*2.7,y*7-time*2.4));
                float bend=0.011*sin(y*7.4-time*3.0)*sin(h*3.14);
                float x=abs(p.x-bend);
                float spread=lerp(0.047,0.014,h*h)*(0.80+0.40*veil);
                float radius=x/max(0.005,spread);
                float brush=exp(-radius*radius);
                float tail=1.0-smoothstep(1.02,1.29,y+(thread-0.5)*0.13);
                float start=smoothstep(-0.08,0.08,y);
                float rise=1.0-smoothstep(_Form*1.57-0.25,_Form*1.57+0.02,y+0.05*thread);
                float plume=exp(-x*13.0)*(0.18+0.42*veil+0.14*thread);
                float light=brush+plume;
                // Five wandering hairlines quote the birds' paths into the hand.
                [unroll] for(int k=0;k<5;k++)
                {
                    float f=k*1.25664;
                    float strand=sin(6.7*y+f-2.1*time)*0.079*(1.0-0.74*h)+bend;
                    light+=0.40*exp(-abs(p.x-strand)*210.0)*(0.45+0.55*thread);
                }
                float palm=exp(-length(p)*16.0)*(1.22+0.13*sin(time*5.2));
                float alpha=max(palm,light*tail*start*rise*facing);
                return float4(1,0.995,0.968+0.032*brush,saturate(alpha)*smoothstep(0,0.15,_Form));
            }
            ENDCG
        }
    }
}
