Shader "GesturalBoids/FacetedWhite"
{
    Properties { _Integration ("Shadow integration", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        float _Integration;
        struct Input { float3 worldPos; float3 worldNormal; };
        void surf(Input i, inout SurfaceOutputStandard o)
        {
            // The orthographic view direction stays constant over the whole figure.
            // Fade the pale rim to a graphite edge against the final white floor.
            float facing=saturate(dot(normalize(UNITY_MATRIX_V[2].xyz),normalize(i.worldNormal)));
            float rim=pow(1.0-facing,2.0);
            float daylight=_Integration*_Integration;
            o.Albedo=lerp(float3(0.59,0.58,0.56),float3(0.68,0.67,0.65),_Integration)
                *(1.0-0.62*rim*daylight);
            o.Metallic=0; o.Smoothness=0.16;
            o.Emission=lerp(0.035+0.07*rim,0.24*(1.0-0.82*rim),daylight);
            o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
