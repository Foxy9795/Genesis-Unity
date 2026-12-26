Shader "Genesis/Footpath"
{
    Properties { _Soil ("Compacted soil", 2D) = "white" {} }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent-2" }
        Pass
        {
            Cull Off
            ZWrite Off
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            sampler2D _Soil;
            struct Input { float4 vertex:POSITION; float3 normal:NORMAL; float2 uv:TEXCOORD0; };
            struct Output { float4 vertex:SV_POSITION; float3 world:TEXCOORD0; float2 path:TEXCOORD1;
                float shade:TEXCOORD2; UNITY_FOG_COORDS(3) };
            float3 _GenesisSun;
            Output vert(Input i)
            {
                Output o;
                o.vertex=UnityObjectToClipPos(i.vertex);
                o.world=mul(unity_ObjectToWorld,i.vertex).xyz;
                o.path=i.uv;
                o.shade=.65+.35*abs(dot(normalize(UnityObjectToWorldNormal(i.normal)),normalize(_GenesisSun)));
                UNITY_TRANSFER_FOG(o,o.vertex);
                return o;
            }
            fixed4 frag(Output i):SV_Target
            {
                clip(i.world.y-.045);
                half3 grain=tex2D(_Soil,i.world.xz*.62).rgb;
                float edge=abs(i.path.y*2-1);
                float fade=1-smoothstep(.52,.98,edge+(grain.g-.30)*.27);
                float rut=1-smoothstep(.048,.19,abs(edge-.36));
                fixed4 color=fixed4(grain*half3(.87,.77,.58)*(1-.16*rut)*i.shade,
                    .83*fade*smoothstep(0,.67,i.path.x));
                UNITY_APPLY_FOG(i.fogCoord,color);
                return color;
            }
            ENDCG
        }
    }
}

