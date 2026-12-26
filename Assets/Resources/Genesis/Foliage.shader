Shader "Genesis/Foliage"
{
    Properties
    {
        _MainTex ("Cutout atlas", 2D) = "white" {}
        _Color ("Color", Color) = (.85,.87,.80,1)
        _Cutoff ("Alpha cutoff", Range(0,1)) = .44
        _Bend ("Wind amplitude", Range(0,0.2)) = .043
        _VertexShade ("Branch light variation", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" }
        Cull Off
        CGPROGRAM
        #pragma surface surf Lambert vertex:gust alphatest:_Cutoff addshadow
        #pragma target 3.0
        sampler2D _MainTex;
        half _Bend,_VertexShade;
        fixed4 _Color;
        struct Input { float2 uv_MainTex; fixed4 paint:COLOR; };
        void gust(inout appdata_full v)
        {
            float3 p=mul(unity_ObjectToWorld,float4(0,0,0,1)).xyz;
            float sway=sin(_Time.y*1.36+p.x*.23+p.z*.27)*.8+sin(_Time.y*2.92+p.z*.82)*.32;
            v.vertex.x+=sway*(saturate(v.vertex.y)*.7+saturate(v.vertex.y*.18)*.7)*_Bend;
            v.vertex.z+=sway*(saturate(v.vertex.y)*.7+saturate(v.vertex.y*.18)*.7)*_Bend*.5;
        }
        void surf(Input i,inout SurfaceOutput o)
        {
            half4 t=tex2D(_MainTex,i.uv_MainTex)*_Color;
            o.Albedo=t.rgb*lerp(1,i.paint.r,_VertexShade);
            o.Emission=o.Albedo*.13;
            o.Alpha=t.a;
        }
        ENDCG
    }
    FallBack "Transparent/Cutout/VertexLit"
}
