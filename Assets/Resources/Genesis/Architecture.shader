Shader "Genesis/Architecture"
{
    Properties
    {
        _Color ("Tint", Color) = (1,1,1,1)
        _MainTex ("Surface", 2D) = "white" {}
        [Normal] _BumpMap ("Relief", 2D) = "bump" {}
        _BumpStrength ("Relief Strength", Range(0,1)) = .55
        _Glossiness ("Smoothness", Range(0,1)) = .15
        _Metallic ("Metal", Range(0,1)) = 0
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        #include "UnityStandardUtils.cginc"
        sampler2D _MainTex, _BumpMap;
        half _Glossiness, _Metallic, _BumpStrength;
        fixed4 _Color;
        struct Input { float2 uv_MainTex; float4 color:COLOR; };
        void surf(Input i,inout SurfaceOutputStandard o)
        {
            o.Albedo=tex2D(_MainTex,i.uv_MainTex).rgb*_Color.rgb*i.color.rgb;
            o.Normal=UnpackScaleNormal(tex2D(_BumpMap,i.uv_MainTex),_BumpStrength);
            o.Smoothness=_Glossiness;
            o.Metallic=_Metallic;
            o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}

