Shader "Genesis/Figure"
{
    Properties
    {
        _Color ("Dye", Color) = (1,1,1,1)
        _Glossiness ("Smoothness", Range(0,1)) = .15
        _Metallic ("Metal", Range(0,1)) = 0
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Face culling", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" }
        Cull [_Cull]
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        #pragma multi_compile_instancing
        half _Glossiness, _Metallic;
        fixed4 _Color;
        struct Input { float4 color:COLOR; };
        void surf(Input i,inout SurfaceOutputStandard o)
        {
            o.Albedo=i.color.rgb*lerp(float3(1,1,1),_Color.rgb,i.color.a);
            o.Smoothness=_Glossiness;
            o.Metallic=_Metallic;
            o.Alpha=1;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
