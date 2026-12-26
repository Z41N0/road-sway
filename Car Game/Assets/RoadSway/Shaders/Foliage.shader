Shader "RoadSway/Foliage"
{
    Properties { _Color("Leaf color",Color)=(.3,.48,.16,1) }
    SubShader {
        Tags { "RenderType"="Opaque" }
        LOD 200
        CGPROGRAM
        #pragma surface surf Standard fullforwardshadows addshadow
        #pragma target 3.0
        #pragma multi_compile _ LOD_FADE_CROSSFADE
        struct Input { float4 color : COLOR; float4 screenPos; };
        fixed4 _Color;
        half _HighwayNight;
        void surf(Input i,inout SurfaceOutputStandard o) {
            #ifdef LOD_FADE_CROSSFADE
            // Detail levels dissolve into each other (dithered) instead of popping.
            UnityApplyDitherCrossFade(i.screenPos.xy/max(i.screenPos.w,1e-4)*_ScreenParams.xy);
            #endif
            o.Albedo=_Color.rgb*i.color.rgb;
            o.Metallic=0;o.Smoothness=.18;
            o.Occlusion=saturate(i.color.r+.25);
            o.Emission=o.Albedo*.12*(1-.85*_HighwayNight);
        }
        ENDCG
    }
    // Phone version: one light, no PBR, and cartoon lighting like the cars (HighwayLit): the
    // sunlit side of a crown is one bright tone with a soft-but-clear edge to the shaded side.
    SubShader {
        Tags { "RenderType"="Opaque" }
        LOD 100
        CGPROGRAM
        #pragma surface surf ToonLeaf noforwardadd nolightmap nodynlightmap nodirlightmap nometa nolppv noshadowmask
        #pragma multi_compile _ LOD_FADE_CROSSFADE
        struct Input { float4 color : COLOR; float4 screenPos; };
        fixed4 _Color;
        half _HighwayNight;
        half4 LightingToonLeaf(SurfaceOutput s, half3 lightDir, half atten) {
            half lit = smoothstep(-.1, .35, dot(s.Normal, lightDir)) * atten;
            return half4(s.Albedo * _LightColor0.rgb * lerp(.6, 1.08, lit), 1);
        }
        void surf(Input i,inout SurfaceOutput o) {
            #ifdef LOD_FADE_CROSSFADE
            UnityApplyDitherCrossFade(i.screenPos.xy/max(i.screenPos.w,1e-4)*_ScreenParams.xy);
            #endif
            o.Albedo=_Color.rgb*i.color.rgb*lerp(1,saturate(i.color.r+.25),.5);
            o.Emission=_Color.rgb*i.color.rgb*.12*(1-.85*_HighwayNight);
        }
        ENDCG
    }
    Fallback "Standard"
}
