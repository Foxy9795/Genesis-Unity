Shader "Genesis/Atmosphere"
{
    Properties { _Color ("Color", Color) = (.6,.7,.75,.2) }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Back
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            fixed4 _Color;
            struct input { float4 vertex:POSITION; float3 normal:NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct output { float4 position:SV_POSITION; float3 view:TEXCOORD0; float3 normal:TEXCOORD1; float3 world:TEXCOORD2; };
            output vert(input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                output o;
                o.position=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.view=_WorldSpaceCameraPos-o.world;
                return o;
            }
            fixed4 frag(output i):SV_Target
            {
                float facing=abs(dot(normalize(i.normal),normalize(i.view)));
                float density=.72+.17*sin(dot(i.world,float3(2.53,3.81,1.66))+_Time.y*.76)
                    +.10*sin(dot(i.world,float3(-5.12,2.62,3.65))-_Time.y*.88);
                return fixed4(_Color.rgb*(.84+density*.24),_Color.a*pow(facing,2.22)*density);
            }
            ENDCG
        }
    }
}
