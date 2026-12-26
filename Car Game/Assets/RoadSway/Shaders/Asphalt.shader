Shader "RoadSway/Asphalt" {
    Properties {
        _Color("Asphalt colour",Color)=(.22,.25,.30,1)
        _MainTex("Aggregate",2D)="white"{}
        _BumpMap("Aggregate normal",2D)="bump"{}
        _BumpScale("Normal strength",Range(0,1))=.12
    }
    SubShader {
        Tags {"RenderType"="Opaque"}
        LOD 200
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf Lambert fullforwardshadows
        #include "UnityStandardUtils.cginc"
        sampler2D _MainTex,_BumpMap;
        fixed4 _Color;half _BumpScale,_HighwayNight;
        struct Input {float2 uv_MainTex;float2 uv_BumpMap;};
        void surf(Input i,inout SurfaceOutput o) {
            o.Albedo=tex2D(_MainTex,i.uv_MainTex).rgb*_Color.rgb;
            o.Normal=UnpackScaleNormal(tex2D(_BumpMap,i.uv_BumpMap),_BumpScale);
            o.Emission=o.Albedo*float3(.12,.15,.20)*(1-.85*_HighwayNight);o.Alpha=1;
        }
        ENDCG
    }
    // Phone version: no normal map. Keeps the per-light pass so headlights still pool on
    // the road at night.
    SubShader {
        Tags {"RenderType"="Opaque"}
        LOD 100
        CGPROGRAM
        #pragma surface surf Lambert nolightmap nodynlightmap nodirlightmap nometa nolppv noshadowmask
        sampler2D _MainTex;
        fixed4 _Color;half _HighwayNight;
        struct Input {float2 uv_MainTex;};
        void surf(Input i,inout SurfaceOutput o) {
            o.Albedo=tex2D(_MainTex,i.uv_MainTex).rgb*_Color.rgb;
            o.Emission=o.Albedo*float3(.12,.15,.20)*(1-.85*_HighwayNight);o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Diffuse"
}
