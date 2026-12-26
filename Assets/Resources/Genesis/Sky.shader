Shader "Genesis/Sky"
{
    Properties { _Sky ("Sky radiance", 2D) = "grey" {} }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _Sky;
            struct v2f { float4 position:SV_POSITION; float3 direction:TEXCOORD0; };
            v2f vert(float4 vertex:POSITION)
            {
                v2f o;
                o.position=UnityObjectToClipPos(vertex);
                o.direction=vertex.xyz;
                return o;
            }
            half4 frag(v2f i):SV_Target
            {
                float3 d=normalize(i.direction);
                float2 uv=float2(atan2(d.z,d.x)/6.2831853+.5,asin(clamp(d.y,-1,1))/3.1415927+.5);
                half3 radiance=tex2D(_Sky,uv).rgb*.57;
                return half4(radiance/(1+radiance),1);
            }
            ENDCG
        }
    }
}
