Shader "GesturalBoids/StageSurface"
{
    Properties
    {
        _Whiten ("Daylight", Range(0,1)) = 0
        _Opening ("House lights", Float) = 1
        _Darkness ("Withdrawal", Float) = 0
        _Center ("Pool", Vector) = (0,0,0,0)
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Lambert fullforwardshadows addshadow
        #pragma target 3.0
        float _Opening, _Darkness, _Whiten;
        float4 _Center;
        struct Input { float3 worldPos; };
        void surf(Input i, inout SurfaceOutput o)
        {
            float2 pos=i.worldPos.xz;
            float r=length(pos-_Center.xz);
            float grain=sin(pos.x*42+sin(pos.y*6))*sin(pos.y*5-pos.x*20)*0.002;
            float pool=1.0-smoothstep(0.72,2.65,r+grain);
            float spill=exp(-r*r*0.36);
            float exposure=lerp(0.12,1,_Opening)*(1-0.37*_Darkness);
            // Both materials converge on the same near-black at the fabric hem.
            float apron=1.0-smoothstep(2.3,5.67,length(pos));
            float value=(0.027+grain+pool*0.122+0.196*spill)*exposure*apron;
            o.Albedo=lerp(float3(0.91,0.94,1.0)*value,float3(0.62,0.61,0.59)*apron,_Whiten);
            float3 night=float3(0.012,0.013,0.018)+0.014*exposure*apron;
            float3 day=lerp(float3(0.974,0.966,0.950),float3(0.44,0.43,0.419),apron);
            o.Emission=lerp(night,day,_Whiten); o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
