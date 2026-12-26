Shader "Genesis/ContactShadow"
{
    SubShader
    {
        Tags { "Queue"="Transparent-25" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma target 3.0
            #include "UnityCG.cginc"

            struct Input
            {
                float4 vertex:POSITION;
                float2 uv:TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Output { float4 pos:SV_POSITION; float2 offset:TEXCOORD0; };
            Output vert(Input v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.offset=v.uv*2-1;
                return o;
            }
            fixed4 frag(Output i):SV_Target
            {
                float radius=dot(i.offset,i.offset);
                float opacity=.27*(1-smoothstep(.08,.86,radius))+.24*(1-smoothstep(.02,.30,radius));
                return fixed4(.012,.017,.022,opacity);
            }
            ENDCG
        }
    }
}
