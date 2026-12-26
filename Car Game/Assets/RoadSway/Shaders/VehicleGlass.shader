// Car windows in the cartoon style of the app icon: tinted glass inside a dark rubber frame.
// Upright windows are deep navy, windows that face up (the rear window, the windscreen) pick up
// the blue of the sky, and one broad soft band of light lies across each window.
// The frame uses the "distance to the window's edge" that Tools/make_cars.py stores in each
// window's UVs (in metres). Cheap: no textures, no reflection probes.
Shader "RoadSway/VehicleGlass" {
    Properties {
        _Color ("Glass tint (upright windows)", Color) = (.012, .022, .05, 1)
        _SkyTint ("Sky reflection (windows facing up)", Color) = (.03, .115, .34, 1)
        _Frame ("Window frame", Color) = (.006, .008, .012, 1)
        _FrameWidth ("Frame width (metres)", Float) = .045
    }
    SubShader {
        Tags { "Queue"="Geometry" "RenderType"="Opaque" }
        Pass {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "UnityCG.cginc"

            fixed4 _Color;
            fixed4 _SkyTint;
            fixed4 _Frame;
            half _FrameWidth;
            half _HighwayNight;

            struct v2f {
                float4 pos : SV_POSITION;
                half3 normal : TEXCOORD0;
                half3 view : TEXCOORD1;
                float3 local : TEXCOORD2;
                half2 edge : TEXCOORD3;
                UNITY_FOG_COORDS(4)
            };

            v2f vert (appdata_base v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.view = _WorldSpaceCameraPos - world;
                o.local = v.vertex.xyz;
                o.edge = v.texcoord.xy;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target {
                #ifdef LOD_FADE_CROSSFADE
                UnityApplyDitherCrossFade(i.pos.xy); // fades with the car's detail levels
                #endif
                half3 n = normalize(i.normal);
                half3 view = normalize(i.view);
                if (dot(n, view) < 0) n = -n;
                half daylight = 1 - .85 * _HighwayNight;
                // More sky in windows that face up.
                half up = saturate(n.y * 1.2 + .08);
                half3 colour = lerp(_Color.rgb, _SkyTint.rgb * daylight, up);
                // One broad, soft diagonal band of light and a thin one beside it.
                half slant = frac((i.local.x * .5 + i.local.y + i.local.z * .42) * .55);
                half band = smoothstep(.12, .3, slant) * (1 - smoothstep(.42, .6, slant));
                half line2 = smoothstep(.67, .69, slant) * (1 - smoothstep(.73, .75, slant));
                colour += (band * .55 + line2 * .4) * half3(.06, .1, .17) * daylight * (.5 + up);
                // A soft bright rim where the glass turns away from the camera.
                half rim = 1 - saturate(dot(n, view));
                colour += rim * rim * rim * half3(.05, .08, .13) * daylight;
                // The dark rubber frame around the window.
                half inside = smoothstep(_FrameWidth * .75, _FrameWidth, min(i.edge.x, i.edge.y));
                colour = lerp(_Frame.rgb, colour, inside);
                fixed4 c = fixed4(colour, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
