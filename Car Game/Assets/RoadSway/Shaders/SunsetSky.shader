Shader "RoadSway/SunsetSky"
{
    Properties
    {
        _Top ("Sky zenith", Color) = (0.12, 0.27, 0.36, 1)
        _Horizon ("Warm horizon", Color) = (0.9, 0.67, 0.43, 1)
        _Night ("Night amount",Range(0,1))=0
        _SunVisible ("Sun brightness",Range(0,1))=1
        _MoonVisible ("Moon brightness",Range(0,1))=0
        _SunDirection ("Sun direction",Vector)=(.567,.530,.630,0)
        _MoonDirection ("Moon direction",Vector)=(-.3,.6,.4,0)
        _CloudCoverage ("Cloud cover",Range(0,1))=.06
        _CloudDrift ("Cloud travel",Float)=0
    }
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
            struct appdata { float4 vertex : POSITION; };
            struct v2f { float4 position : SV_POSITION; float3 direction : TEXCOORD0; };
            float4 _Top, _Horizon;
            float4 _SunDirection,_MoonDirection;
            float _Night,_SunVisible,_MoonVisible,_CloudCoverage,_CloudDrift;
            float SkyHash(float2 coord) { return frac(sin(dot(coord,float2(127.1,311.7)))*43758.5453); }
            float CloudNoise(float2 coord) {
                float2 cell=floor(coord), blend=frac(coord);blend=blend*blend*(3-2*blend);
                return lerp(lerp(SkyHash(cell),SkyHash(cell+float2(1,0)),blend.x),lerp(SkyHash(cell+float2(0,1)),SkyHash(cell+1),blend.x),blend.y);
            }
            float Puff(float2 position,float2 center,float2 radius) {
                float2 q=(position-center)/radius;
                return exp2(-dot(q,q)*3);
            }
            float CloudBank(float3 ray) {
                // Sparse high, thin layers; broad smooth shapes avoid noisy mottling.
                float yaw=atan2(ray.x,ray.z)/6.2831853;
                float cloud=0;
                for(int band=0;band<2;band++) {
                    float u=yaw*14+_CloudDrift*.12+band*3.37;
                    // Neighbour banks overlap naturally across longitude cells.
                    for(int neighbour=-1;neighbour<=1;neighbour++) {
                    float cell=floor(u)+neighbour,x=u-cell-.5;
                    float seed=SkyHash(float2(cell,band+11));
                    float y=ray.y-(.18+band*.17+seed*.095)-.007*sin(x*5+seed*6);
                    float2 p=float2(x,y);
                    float shape=max(Puff(p,float2(-.20,0),float2(.26,.012)),Puff(p,float2(.05,.005),float2(.29,.022)));
                    shape=max(shape,Puff(p,float2(.28,.002),float2(.22,.014)));
                    shape*=lerp(.5,1,CloudNoise(float2(u*3,ray.y*35)));
                    float presence=smoothstep(.12+seed*.55,.28+seed*.55,_CloudCoverage);
                    cloud=max(cloud,shape*presence);
                    }
                }
                return cloud;
            }
            v2f vert(appdata v)
            {
                v2f o; o.position = UnityObjectToClipPos(v.vertex); o.direction = v.vertex.xyz; return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 ray = normalize(i.direction);
                float height = saturate(ray.y);
                float3 color = lerp(_Horizon.rgb, _Top.rgb, pow(saturate(height*3.2), 0.6));
                float sun = dot(ray, normalize(_SunDirection.xyz));
                color += pow(saturate(sun), 30) * float3(0.24, 0.12, 0.035)*_SunVisible;
                color = lerp(color, float3(1, 0.91, 0.67), smoothstep(0.99988, 0.99994, sun)*_SunVisible);
                // Uniform branches: moon, stars and clouds cost nothing while invisible
                // (cloud presence is exactly zero at coverage <= .12).
                UNITY_BRANCH if(_MoonVisible>0) {
                    float moon=dot(ray,normalize(_MoonDirection.xyz));
                    color+=float3(.30,.38,.55)*pow(saturate(moon),100)*_MoonVisible*.16;
                    float moonDisk=smoothstep(.99982,.99991,moon);
                    float moonTexture=CloudNoise(ray.xz*460)*.12+CloudNoise(ray.xy*850)*.08;
                    color=lerp(color,float3(.82,.87,1)*(1-moonTexture),moonDisk*_MoonVisible);
                }
                UNITY_BRANCH if(_Night>0) {
                    float2 stars=ray.xz/max(.08,ray.y)*95;
                    float star=step(.993,SkyHash(floor(stars)))*(1-smoothstep(.025,.11,length(frac(stars)-.5)));
                    color+=star*float3(.65,.76,1)*_Night*smoothstep(.08,.3,height);
                }
                UNITY_BRANCH if(_CloudCoverage>.12) {
                    float wisps=CloudBank(ray);
                    float sunset=pow(saturate(dot(ray,normalize(_SunDirection.xyz))),8)*(1-_SunDirection.y)*_SunVisible;
                    float3 dayCloud=lerp(float3(.81,.87,.94),float3(1,.78,.61),sunset*.45);
                    float3 cloudColor=lerp(dayCloud,float3(.055,.075,.115),_Night);
                    color=lerp(color,cloudColor,wisps*.28);
                }
                color=lerp(unity_FogColor.rgb,color,smoothstep(0,.06,height));
                return fixed4(color, 1);
            }
            ENDCG
        }
    }
    Fallback Off
}
