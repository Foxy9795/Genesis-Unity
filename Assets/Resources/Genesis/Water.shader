Shader "Genesis/Water"
{
    Properties
    {
        _Shallow ("Shallow water", Color) = (.22,.49,.40,1)
        _Deep ("Deep water", Color) = (.02,.12,.18,1)
        _Sky ("Sky radiance", 2D) = "grey" {}
        _Ripples ("Ripple normals", 2D) = "bump" {}
        _Detail ("Shallow light detail", Float) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" }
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
            sampler2D _Sky, _Ripples;
            fixed4 _Shallow, _Deep;
            half _Detail;
            float3 _GenesisSun;
            struct input { float4 vertex:POSITION; float4 color:COLOR; };
            struct output { float4 pos:SV_POSITION; float3 world:TEXCOORD0; float4 data:COLOR; UNITY_FOG_COORDS(1) };
            output vert(input v)
            {
                output o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.data=v.color;
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            fixed4 frag(output i):SV_Target
            {
                // The water plane has no visible contribution above this contour.
                clip(i.data.r-.015);
                float2 p=i.world.xz;
                float footprint=max(length(ddx(p)),length(ddy(p)));
                float river=saturate(i.data.a);
                float2 flow=normalize(float2(i.data.b,1));
                float2 drift=float2(.012,-.006)*_Time.y;
                float2 across=float2(flow.y,-flow.x);
                float2 oceanUv=float2(dot(p,float2(.015,.006)),dot(p,float2(-.004,.011)));
                float2 streamUv=float2(dot(p,across)*.105,dot(p,flow)*.023);
                float2 streamTravel=float2(0,_Time.y*.026);
                float2 swellUv=lerp(oceanUv-drift,streamUv-streamTravel,river);
                float2 swell=UnpackNormal(tex2D(_Ripples,swellUv)).xy;
                float2 crossUv=float2(dot(p,float2(.020,-.021)),dot(p,float2(.018,.017)));
                float2 rippleUv=lerp(crossUv+drift*.63,streamUv*2.11-streamTravel*1.65,river);
                float2 ripples=UnpackNormal(tex2D(_Ripples,rippleUv+swell*.028)).xy;
                float2 slope=swell*lerp(.108,.083,river)+ripples*.071*(1-smoothstep(.17,1.14,footprint));
                slope=lerp(slope,across*slope.x+flow*slope.y,river);
                float3 n=normalize(float3(-slope.x,1,-slope.y));
                float3 view=normalize(_WorldSpaceCameraPos-i.world);
                float3 sun=normalize(_GenesisSun);
                float3 reflected=reflect(-view,n);
                reflected.y=max(.04,reflected.y);
                float2 uv=float2(atan2(reflected.z,reflected.x)/6.2831853+.5,
                    asin(clamp(reflected.y,-1,1))/3.1415927+.5);
                float3 sky=min(2.6,tex2D(_Sky,uv).rgb)*.61;
                sky=sky/(1+sky);
                float facing=saturate(dot(n,view));
                float fresnel=.022+.978*pow(1-facing,5);
                float spec=pow(saturate(dot(n,normalize(sun+view))),lerp(134,98,river))*.37;
                float depth=max(0,i.data.r);
                float absorption=1-exp(-depth*.57/max(.26,facing));
                float3 shallow=lerp(_Shallow.rgb, _Shallow.rgb*float3(1.11,1.02,.78),river*.58);
                float3 water=lerp(shallow,_Deep.rgb,absorption)*(1+slope.x*.96+slope.y*.64);
                if(_Detail>.5&&depth<1.75&&footprint<.9&&i.data.g<.5)
                {
                    float2 under=p+slope*(1.6+depth);
                    float a=sin(dot(under,float2(1.42,.58))+swell.x*2.9+_Time.y*.79);
                    float b=sin(dot(under,float2(-.62,1.28))+ripples.y*2.1-_Time.y*.64);
                    float strength=smoothstep(.05,.24,depth)*(1-smoothstep(.53,1.75,depth));
                    float detail=lerp(pow(1-abs(a*b),7),saturate(.5+ripples.x)*.43,river);
                    water+=half3(.041,.061,.043)*detail*strength*(1-smoothstep(.15,.9,footprint));
                }
                float reflection=saturate(fresnel*.94+.06+river*.11*swell.y);
                float3 color=lerp(water,sky,reflection);
                color+=spec*float3(1.00,.87,.63);
                float edge=smoothstep(.07,.18,depth)*(1-smoothstep(.21,.51,depth));
                float breakers=smoothstep(.29,.88,swell.y+sin(depth*6.4+dot(p,float2(.37,.08))-_Time.y*1.15)*.31+ripples.x*.4);
                float foam=edge*breakers*.25*(1-river*.97);
                color=lerp(color,float3(.62,.69,.66),foam*(1-i.data.g*.48));
                float wetEdge=smoothstep(.015,lerp(.22,.155,river),depth);
                float opacity=(absorption+(1-absorption)*(.16+fresnel*.62+i.data.g*.24+river*.10))*wetEdge;
                fixed4 result=fixed4(color,saturate(opacity));
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
}
