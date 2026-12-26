Shader "Genesis/Terrain"
{
    Properties
    {
        _Meadow ("Meadow", 2D) = "white" {}
        _Cliff ("Rock", 2D) = "white" {}
        _Beach ("Sand", 2D) = "white" {}
        _Snow ("Snow", 2D) = "white" {}
        _Grain ("Grass relief", 2D) = "bump" {}
        _CliffNormal ("Stone relief", 2D) = "bump" {}
        _BeachNormal ("Sand relief", 2D) = "bump" {}
        _ForestFloor ("Forest litter", 2D) = "white" {}
        _ForestRelief ("Forest litter relief", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        LOD 300
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow vertex:terrainVertex
        #pragma target 3.0
        sampler2D _Meadow, _Cliff, _Beach, _Snow, _Grain, _CliffNormal, _BeachNormal, _ForestFloor, _ForestRelief;
        struct Input { float3 worldPos; float3 worldNormal; float4 color:COLOR; half2 groundExposure; INTERNAL_DATA };
        void terrainVertex(inout appdata_full v,out Input o)
        {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            o.groundExposure=v.texcoord1.xy;
        }
        float2 turn(float2 p) { return float2(dot(p,float2(.77,.638)),dot(p,float2(-.638,.77))); }
        void meadowPatch(float2 p,float2 dx,float2 dy,float2 cell,out half3 color,out half2 relief)
        {
            float2 offset=frac(sin(float2(dot(cell,float2(13.17,81.41)),dot(cell,float2(53.67,17.33))))*14517.7);
            float quarter=floor(offset.x*4);
            float2 axis=quarter==0?float2(1,0):quarter==1?float2(0,1):quarter==2?float2(-1,0):float2(0,-1);
            float2 ortho=float2(-axis.y,axis.x);
            float2 uv=float2(dot(p,axis),dot(p,ortho))+offset;
            float2 du=float2(dot(dx,axis),dot(dx,ortho)),dv=float2(dot(dy,axis),dot(dy,ortho));
            color=tex2Dgrad(_Meadow,uv,du,dv).rgb;
            half2 n=UnpackNormal(tex2Dgrad(_Grain,uv,du,dv)).xy;
            relief=n.x*axis+n.y*ortho;
        }
        void surf(Input i,inout SurfaceOutputStandard o)
        {
            float2 p=i.worldPos.xz;
            float px=max(length(ddx(p)),length(ddy(p)));
            float fineDetail=1-smoothstep(.18,.95,px);
            float2 fine=p*.39;
            float2 broad=turn(p)*.095;
            half3 meadow=half3(.146,.195,.065);
            half2 grain=0;
            float2 dx=ddx(fine),dy=ddy(fine);
            if(fineDetail>.015)
            {
                float2 lattice=float2(p.x*.29-p.y*.1674,p.y*.3348);
                float2 cell=floor(lattice),f=frac(lattice);
                bool lower=f.x+f.y<1;
                float3 weights=lower?float3(1-f.x-f.y,f.x,f.y):float3(f.x+f.y-1,1-f.x,1-f.y);
                weights*=weights;weights/=max(.001,dot(weights,1));
                half3 a,b,c;half2 na,nb,nc;
                meadowPatch(fine,dx,dy,cell+(lower?0:1),a,na);
                meadowPatch(fine,dx,dy,cell+(lower?float2(1,0):float2(0,1)),b,nb);
                meadowPatch(fine,dx,dy,cell+(lower?float2(0,1):float2(1,0)),c,nc);
                meadow=a*weights.x+b*weights.y+c*weights.z;
                grain=(na*weights.x+nb*weights.y+nc*weights.z)*.53;
            }
            half3 pasture=tex2D(_Meadow,broad+float2(.41,.13)).rgb;
            half3 grass=lerp(half3(.129,.178,.060),pasture,1-smoothstep(.55,2.8,px));
            grass=max(grass+(meadow-half3(.146,.195,.065))*fineDetail*.88,.012);
            float damp=i.groundExposure.y;
            grass*=lerp(half3(.97,.88,.65),half3(.61,.76,.67),saturate(damp*.8+i.color.r*.65));
            float woodland=smoothstep(.28,.74,i.color.r+(pasture.g-.18)*.60);
            half meadowBreakup=tex2D(_Meadow,turn(p)*.051+float2(.17,.44)).g;
            half growth=smoothstep(.12,.34,meadowBreakup);
            half3 roughMeadow=lerp(half3(.85,.77,.55),half3(.74,.96,.71),growth);
            grass*=lerp(half3(1,1,1),roughMeadow,(1-woodland)*.60);
            float leafCover=woodland*lerp(.28,.83,smoothstep(.12,.36,meadowBreakup));
            half2 floorRelief=0;
            if(leafCover>.015)
            {
                float2 floorUv=turn(p)*.61;
                float change=smoothstep(.13,.35,pasture.g);
                half3 broadLitter=lerp(half3(.123,.097,.067),half3(.158,.151,.097),saturate(pasture.g*3.6));
                half3 litter=broadLitter;
                float closeLitter=1-smoothstep(.16,.78,px);
                if(closeLitter>.025)
                {
                    half3 a=tex2D(_ForestFloor,floorUv).rgb;
                    half3 b=tex2D(_ForestFloor,turn(floorUv)*.83+float2(.35,.22)).rgb;
                    litter=lerp(broadLitter,lerp(a,b,change)*half3(.82,.85,.77),closeLitter);
                }
                grass=lerp(grass,litter,leafCover);
                if(fineDetail>.01)floorRelief=UnpackNormal(tex2D(_ForestRelief,floorUv)).xy*.41;
            }
            float2 orthogonal=turn(p);
            float3 weights=pow(abs(WorldNormalVector(i,float3(0,0,1))),5);
            weights/=max(.0001,dot(weights,1));
            half3 cliffs=tex2D(_Cliff,orthogonal*.149).rgb*weights.y;
            cliffs+=tex2D(_Cliff,turn(i.worldPos.xy)*float2(.183,.245)).rgb*weights.z;
            cliffs+=tex2D(_Cliff,turn(i.worldPos.zy)*float2(.183,.245)).rgb*weights.x;
            cliffs=lerp(half3(.24,.256,.23),cliffs*half3(.71,.75,.80),1-smoothstep(.64,2.0,px));

            half3 sediment=tex2D(_Beach,turn(p)*.54).rgb*half3(.94,.80,.61);
            half3 wetSilt=sediment*half3(.51,.64,.58);
            sediment=lerp(sediment,wetSilt,saturate((damp-.27)*1.18));
            half3 snow=tex2D(_Snow,p*.25).rgb*half3(.97,1.0,1.04);
            o.Albedo=lerp(grass,cliffs,i.color.g);
            o.Albedo=lerp(o.Albedo,sediment,i.color.b);
            o.Albedo=lerp(o.Albedo,snow,i.color.a);
            half2 rock=UnpackNormal(tex2D(_CliffNormal,orthogonal*.149)).xy*.62;
            half2 bank=UnpackNormal(tex2D(_BeachNormal,orthogonal*.54)).xy*.23;
            half2 relief=lerp(lerp(lerp(grain,floorRelief,leafCover),rock,i.color.g),bank,i.color.b)*(1-i.color.a*.80);
            o.Normal=normalize(half3(relief*fineDetail,1));
            o.Smoothness=lerp(.12,.30,i.color.b*damp);
            o.Occlusion=lerp(.98,.83,i.color.r)*i.groundExposure.x;
        }
        ENDCG
    }
    FallBack "Diffuse"
}
