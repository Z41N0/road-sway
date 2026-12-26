Shader "RoadSway/HighwayLit" {
    Properties {
        _Color("Base colour",Color)=(1,1,1,1)
        _MainTex("Surface",2D)="white"{}
        _BumpMap("Surface normal",2D)="bump"{}
        _BumpScale("Normal strength",Range(0,2))=1
        _Metallic("Metallic",Range(0,1))=0
        _Glossiness("Smoothness",Range(0,1))=.3
        _ClearCoat("Clear coat",Range(0,1))=0
        _BodyOcclusion("Underbody occlusion",Range(0,1))=0
        _Bounce("Diffuse sky bounce",Range(0,1))=.12
        _NightFill("Own glow at night (keeps cars readable)",Range(0,1))=0
        _Reflectance("Dielectric reflectance",Range(0,1))=.04
        _EmissionColor("Emission",Color)=(0,0,0,0)
        _PaintLow("Paint at the bottom (gradient)",Color)=(1,1,1,1)
        _PaintBlend("Paint gradient strength",Range(0,1))=0
        _PaintSpan("Paint gradient span (bottom y, top y)",Vector)=(.25,1.15,0,0)
    }
    SubShader {
        Tags {"RenderType"="Opaque"}
        LOD 300
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf StandardSpecular fullforwardshadows addshadow vertex:vert
        #pragma multi_compile _ LOD_FADE_CROSSFADE
        #include "UnityStandardUtils.cginc"
        sampler2D _MainTex,_BumpMap;
        fixed4 _Color,_EmissionColor,_PaintLow;
        float4 _PaintSpan;
        half _Metallic,_Glossiness,_BumpScale,_Bounce,_Reflectance,_ClearCoat,_BodyOcclusion,_PaintBlend,_NightFill;
        samplerCUBE _HighwayEnvironment;
        half _HighwayNight;
        struct Input {float2 uv_MainTex;float2 uv_BumpMap;float3 worldRefl;float3 viewDir;float3 localPosition;float4 screenPos; INTERNAL_DATA };
        void vert(inout appdata_full v,out Input o) {UNITY_INITIALIZE_OUTPUT(Input,o);o.localPosition=v.vertex.xyz;}
        void surf(Input i,inout SurfaceOutputStandardSpecular o) {
            #ifdef LOD_FADE_CROSSFADE
            UnityApplyDitherCrossFade(i.screenPos.xy/max(i.screenPos.w,1e-4)*_ScreenParams.xy);
            #endif
            // Optional vertical paint gradient (the player's yellow-to-gold body).
            half rise=saturate((i.localPosition.y-_PaintSpan.x)/max(.01,_PaintSpan.y-_PaintSpan.x));
            fixed3 paint=lerp(_Color.rgb,lerp(_PaintLow.rgb,_Color.rgb,rise),_PaintBlend);
            o.Albedo=tex2D(_MainTex,i.uv_MainTex).rgb*paint;
            o.Normal=UnpackScaleNormal(tex2D(_BumpMap,i.uv_BumpMap),_BumpScale);
            o.Specular=lerp(_Reflectance.xxx,o.Albedo,_Metallic);o.Smoothness=_Glossiness;
            o.Albedo*=1-_Metallic*.55;
            // Low diffuse fill represents bounce from the unbaked moving environment.
            // Compile emission and normal support directly for runtime-created materials.
            float3 reflection=WorldReflectionVector(i,o.Normal);
            float3 reflected=texCUBElod(_HighwayEnvironment,float4(reflection,(1-_Glossiness)*6)).rgb;
            float fresnel=.15+.85*pow(1-saturate(dot(normalize(i.viewDir),o.Normal)),5);
            o.Emission=_EmissionColor.rgb+o.Albedo*_Bounce*float3(.85,.92,1)+reflected*fresnel*_Glossiness*(_Metallic+.12);
            float coatFresnel=.04+.96*pow(1-saturate(dot(normalize(i.viewDir),o.Normal)),5);
            o.Emission+=texCUBElod(_HighwayEnvironment,float4(reflection,.2)).rgb*coatFresnel*_ClearCoat;
            o.Emission=_EmissionColor.rgb+(o.Emission-_EmissionColor.rgb)*(1-.82*_HighwayNight)+o.Albedo*_NightFill*_HighwayNight;
            float cavity=lerp(1,saturate(.35+i.localPosition.y*.65),_BodyOcclusion);
            o.Occlusion=cavity;o.Albedo*=cavity;o.Emission*=cavity;
            o.Alpha=1;
        }
        ENDCG
    }
    // Phone version (RoadSwayGame caps this shader at LOD 150 on mobile): the same
    // colours, sky reflection and sun highlight, computed per vertex where it is smooth
    // anyway; one cubemap fetch, no normal map, no PBR BRDF and no per-light passes.
    SubShader {
        Tags {"RenderType"="Opaque"}
        LOD 150
        CGPROGRAM
        #pragma target 3.0
        #pragma surface surf HighwayMobile vertex:vert halfasview noforwardadd nolightmap nodynlightmap nodirlightmap nometa nolppv noshadowmask
        #pragma multi_compile _ LOD_FADE_CROSSFADE
        sampler2D _MainTex;
        fixed4 _Color,_EmissionColor,_PaintLow;
        float4 _PaintSpan;
        half _Metallic,_Glossiness,_Bounce,_Reflectance,_ClearCoat,_BodyOcclusion,_HighwayNight,_PaintBlend,_NightFill;
        samplerCUBE _HighwayEnvironment;
        struct Input {float2 uv_MainTex;half3 refl;half3 shade;float4 screenPos;};
        void vert(inout appdata_full v,out Input o) {
            UNITY_INITIALIZE_OUTPUT(Input,o);
            float3 world=mul(unity_ObjectToWorld,v.vertex).xyz;
            half3 n=UnityObjectToWorldNormal(v.normal);
            half3 view=normalize(_WorldSpaceCameraPos-world);
            o.refl=reflect(-view,n);
            half grazing=1-saturate(dot(view,n));half f5=grazing*grazing;f5*=f5*grazing;
            o.shade=half3(f5,lerp(1,saturate(.35+v.vertex.y*.65),_BodyOcclusion),saturate((v.vertex.y-_PaintSpan.x)/max(.01,_PaintSpan.y-_PaintSpan.x)));
        }
        // Cartoon lighting, matching the UI's bold flat colours: the sunlit side is one bright
        // tone with a crisp edge to the shaded side, and the highlight is a clean sharp spot
        // (like the shine on the buttons) instead of a soft realistic glow.
        half4 LightingHighwayMobile(SurfaceOutput s,half3 lightDir,half3 halfDir,half atten) {
            half nl=max(0,dot(s.Normal,lightDir));
            half lit=smoothstep(0,.32,nl*atten);
            half light=lerp(.56,1,lit)*(.9+.1*nl);
            half exponent=exp2(10*s.Specular+1);
            half spec=pow(max(0,dot(s.Normal,halfDir)),exponent);
            spec=smoothstep(.35,.5,spec)*s.Gloss*1.4*lit;
            return half4((s.Albedo*light+spec)*_LightColor0.rgb,1);
        }
        void surf(Input i,inout SurfaceOutput o) {
            #ifdef LOD_FADE_CROSSFADE
            UnityApplyDitherCrossFade(i.screenPos.xy/max(i.screenPos.w,1e-4)*_ScreenParams.xy);
            #endif
            fixed3 paint=lerp(_Color.rgb,lerp(_PaintLow.rgb,_Color.rgb,i.shade.z),_PaintBlend);
            fixed3 albedo=tex2D(_MainTex,i.uv_MainTex).rgb*paint;
            half3 specColor=lerp(_Reflectance.xxx,albedo,_Metallic);
            albedo*=1-_Metallic*.55;
            half lod=lerp((1-_Glossiness)*6,.2,saturate(_ClearCoat*2));
            half3 env=texCUBElod(_HighwayEnvironment,float4(i.refl,lod)).rgb;
            // Grazing clear-coat reflection is interpolated per vertex across large panels; at
            // full strength it washed whole panels white. Keep a soft sheen instead.
            half reflection=(.15+.85*i.shade.x)*_Glossiness*(_Metallic+.12)+(.04+.6*i.shade.x)*_ClearCoat*.5;
            half3 emission=albedo*_Bounce*half3(.85,.92,1)+env*reflection;
            half cavity=i.shade.y;
            o.Albedo=albedo*cavity;
            o.Emission=(_EmissionColor.rgb+emission*(1-.82*_HighwayNight)+albedo*_NightFill*_HighwayNight)*cavity;
            o.Specular=_Glossiness;o.Gloss=dot(specColor,half3(.333,.333,.333))*cavity;
            o.Alpha=1;
        }
        ENDCG
    }
    Fallback "Standard"
}
