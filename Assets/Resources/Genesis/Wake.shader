Shader "Genesis/Wake"
{
    Properties { _Strength ("Wake strength", Range(0,1)) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+5" }
        Pass
        {
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            half _Strength;
            struct Input { float4 vertex:POSITION; float2 uv:TEXCOORD0; };
            struct Output { float4 vertex:SV_POSITION; float2 uv:TEXCOORD0; UNITY_FOG_COORDS(1) };
            Output vert(Input i)
            {
                Output o;
                o.vertex=UnityObjectToClipPos(i.vertex);
                o.uv=i.uv;
                UNITY_TRANSFER_FOG(o,o.vertex);
                return o;
            }
            fixed4 frag(Output i):SV_Target
            {
                float aft=1-i.uv.y;
                float across=abs(2*i.uv.x-1);
                float arms=1-smoothstep(.015,.09+.04*aft,abs(across-.14-aft*.69));
                float churn=(1-smoothstep(.045,.30,across))*(1-smoothstep(.13,.76,aft));
                float waves=.42+.58*smoothstep(-.15,.68,sin(aft*34+across*11-_Time.y*5));
                float fade=smoothstep(0,.09,aft)*(1-smoothstep(.45,1,aft));
                fixed4 color=fixed4(.43,.58,.57,_Strength*fade*waves*(.43*arms+.28*churn));
                UNITY_APPLY_FOG(i.fogCoord,color);
                return color;
            }
            ENDCG
        }
    }
}

