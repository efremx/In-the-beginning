Shader "GesturalBoids/BirdInk"
{
    Properties
    {
        _Color ("Ink color", Color) = (1,1,1,1)
        _Metallic ("Metal", Range(0,1)) = 0.04
        _Glossiness ("Polish", Range(0,1)) = 0.23
        _Glow ("Revival light", Range(0,2)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull Back
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        fixed4 _Color;
        half _Metallic, _Glossiness, _Glow;
        struct Input { float3 worldNormal; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            // The overhead pool and key overlap on the tops of the wings.
            // Keep the camber legible in that pool as the birds bank.
            float top=smoothstep(0.12,0.94,normalize(i.worldNormal).y);
            o.Albedo=_Color.rgb*(1.0-0.37*top); o.Metallic=_Metallic;
            o.Smoothness=_Glossiness; o.Alpha=1;
            o.Emission=_Color.rgb*(_Glow+0.09);
        }
        ENDCG
    }
    FallBack "Diffuse"
}
