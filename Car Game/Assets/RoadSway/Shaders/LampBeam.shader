// The beam of a street lamp at night, in the cartoon style: a soft cone of light from the lamp
// head down toward the road. It is brightest just under the lamp and fades out before it
// reaches the ground, and it fades at its edges, so it reads as light in the air (not paint on
// the road). Drawn additively; cheap on phones. HighwayWorld sets _Color each frame: the lamp
// colour times how dark it is (black by day). The cone mesh stores its height (0 at the lamp,
// 1 at the bottom) in uv.y. Lamps close to the camera fade away, so the nearest beams never
// fill the sides of the screen.
Shader "RoadSway/LampBeam" {
    Properties {
        _Color ("Light (set by the game)", Color) = (0, 0, 0, 0)
    }
    SubShader {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Pass {
            Blend One One
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "UnityCG.cginc"

            fixed4 _Color;

            struct v2f {
                float4 pos : SV_POSITION;
                half height : TEXCOORD0;
                half facing : TEXCOORD1;
                half near : TEXCOORD3;
                UNITY_FOG_COORDS(2)
            };

            v2f vert (appdata_base v) {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                half3 n = normalize(UnityObjectToWorldNormal(v.normal));
                half3 view = normalize(_WorldSpaceCameraPos - world);
                // 1 where we look straight through the beam, 0 at its outline.
                o.facing = abs(dot(n, view));
                o.height = v.texcoord.y;
                // 0 within 9 m of the camera, 1 from 30 m on.
                o.near = smoothstep(9, 30, distance(_WorldSpaceCameraPos, world));
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            fixed4 frag (v2f i) : SV_Target {
                half down = 1 - i.height;
                half strength = down * down * smoothstep(0, .35, i.facing) * i.near;
                fixed4 c = _Color * strength;
                UNITY_APPLY_FOG_COLOR(i.fogCoord, c, fixed4(0, 0, 0, 0));
                return c;
            }
            ENDCG
        }
    }
}
