// The dark cartoon outline around the cars: the same near-black as the outlines of the buttons
// and the title (UiPaint.Outline), so the 3D cars and the UI look like one game.
// The car's outline mesh (baked by LodArtBuilder) is drawn slightly inflated with only its back
// faces, and pushed a little away from the camera, so it only shows as a rim around the car's
// silhouette and never through the paint.
Shader "RoadSway/CarOutline" {
    Properties {
        _Color ("Outline colour", Color) = (.035, .05, .075, 1)
        _Width ("Width (metres)", Float) = .035
        _Push ("Push away from the camera (metres)", Float) = .1
    }
    SubShader {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" }
        Pass {
            Cull Front
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile _ LOD_FADE_CROSSFADE
            #include "UnityCG.cginc"

            fixed4 _Color;
            float _Width;
            float _Push;

            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct v2f { float4 pos : SV_POSITION; UNITY_FOG_COORDS(0) };

            v2f vert (appdata v) {
                v2f o;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world += UnityObjectToWorldNormal(v.normal) * _Width;
                float3 view = mul(UNITY_MATRIX_V, float4(world, 1)).xyz;
                view.z -= _Push; // the camera looks down -z
                o.pos = mul(UNITY_MATRIX_P, float4(view, 1));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target {
                #ifdef LOD_FADE_CROSSFADE
                UnityApplyDitherCrossFade(i.pos.xy);
                #endif
                fixed4 c = _Color;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
