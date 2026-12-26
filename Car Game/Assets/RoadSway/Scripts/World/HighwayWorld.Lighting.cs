using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadSway
{
    /// <summary>Sun, moon, sky colours, fog, street lamps and the player's headlights through the day and night.</summary>
    public sealed partial class HighwayWorld
    {
        // The soft beams under the street lamps (one shared material, see AttachStreetlight).
        Material lampBeam;
        Light sunLight;
        Light moonLight;
        Light playerHeadlight;
        Material cycleSky;
        Material streetGlow;
        ReflectionProbe environmentProbe;
        float lastLighting = -100;
        float lastReflection = -100;
        float lastReflectionDay = 1;
        public float NightAmount { get; private set; }

        void BuildCycleLights()
        {
            var moon = new GameObject("Moonlight");
            moon.transform.SetParent(transform, false);
            moonLight = moon.AddComponent<Light>();
            moonLight.type = LightType.Directional;
            // A soft blue-white moon (a stronger blue turned the yellow car olive).
            moonLight.color = new Color(.72f, .8f, 1);
            moonLight.shadows = LightShadows.Soft;
            moonLight.shadowStrength = .55f;
            moonLight.shadowBias = .015f;
            moonLight.shadowNormalBias = .06f;
            moonLight.renderMode = LightRenderMode.ForcePixel;
            moonLight.shadowResolution = LightShadowResolution.FromQualitySettings;
        }

        void AttachStreetlight(Transform pole)
        {
            if (streetGlow == null)
                streetGlow = Mat(
                    "Dimmable street lamp lenses",
                    new Color(1, .86f, .60f),
                    .25f,
                    true
                );
            foreach (var renderer in pole.GetComponentsInChildren<Renderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    if (slots[i] != null && slots[i].name.ToLowerInvariant().Contains("lamp"))
                        slots[i] = streetGlow;
                renderer.sharedMaterials = slots;
            }
            // At night each lamp shines a soft cone of light down toward the road (see the
            // LampBeam shader). No real lights and nothing painted on the road: real lights lit
            // the trees and cars in bright patches and popped on and off, and glow painted on the
            // asphalt looked muddy.
            if (lampBeam == null)
                lampBeam = new Material(Shader.Find("RoadSway/LampBeam"))
                {
                    name = "Street lamp beam",
                    color = Color.black,
                };
            var beam = new GameObject("Street lamp beam");
            beam.transform.SetParent(pole, false);
            beam.transform.localPosition = new Vector3(-2.25f, 0, 0);
            beam.AddComponent<MeshFilter>().sharedMesh = BeamMesh();
            var glow = beam.AddComponent<MeshRenderer>();
            glow.sharedMaterial = lampBeam;
            glow.shadowCastingMode = ShadowCastingMode.Off;
            glow.receiveShadows = false;
        }

        static Mesh beamMesh;

        /// <summary>The cone of a lamp beam (shared by every lamp): open at both ends, from just
        /// under the lamp head (8.25 m up) down to the road, leaning toward the middle of the
        /// road (local -x) so it lands on the hard shoulder and the edge of the outer lane, not
        /// across the whole road. uv.y is 0 at the top.</summary>
        static Mesh BeamMesh()
        {
            if (beamMesh != null)
                return beamMesh;
            const int sides = 20;
            const float top = 8.25f;
            const float bottom = .1f;
            const float topRadius = .28f;
            const float bottomRadius = 1.5f;
            var lean = new Vector3(-.7f, 0, 0);
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var uvs = new List<Vector2>();
            var triangles = new List<int>();
            // The cone's surface leans outward: its normal tilts up by the slope of the side.
            float slope = (bottomRadius - topRadius) / (top - bottom);
            for (int i = 0; i <= sides; i++)
            {
                float angle = i * Mathf.PI * 2 / sides;
                var round = new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle));
                var normal = (round + Vector3.up * slope).normalized;
                vertices.Add(round * topRadius + Vector3.up * top);
                vertices.Add(round * bottomRadius + Vector3.up * bottom + lean);
                normals.Add(normal);
                normals.Add(normal);
                uvs.Add(new Vector2(i / (float)sides, 0));
                uvs.Add(new Vector2(i / (float)sides, 1));
            }
            for (int i = 0; i < sides; i++)
            {
                int a = i * 2;
                triangles.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });
            }
            beamMesh = new Mesh { name = "Street lamp beam" };
            beamMesh.SetVertices(vertices);
            beamMesh.SetNormals(normals);
            beamMesh.SetUVs(0, uvs);
            beamMesh.SetTriangles(triangles, 0);
            beamMesh.RecalculateBounds();
            return beamMesh;
        }

        void AttachHeadlights(Transform car)
        {
            var lamp = new GameObject("Player dipped headlights");
            lamp.transform.SetParent(car, false);
            lamp.transform.localPosition = new Vector3(0, .62f, 2.05f);
            lamp.transform.localRotation = Quaternion.Euler(7, 0, 0);
            playerHeadlight = lamp.AddComponent<Light>();
            playerHeadlight.type = LightType.Spot;
            playerHeadlight.cullingMask = ~(1 << UnlitByLights | 1 << PlayerLayer);
            playerHeadlight.range = LightweightRendering ? 60 : 100;
            playerHeadlight.spotAngle = 54;
            playerHeadlight.color = new Color(.92f, .95f, 1);
            // One shadowed headlight keeps night traffic grounded; mobile skips it.
            playerHeadlight.shadows = Application.isMobilePlatform
                ? LightShadows.None
                : LightShadows.Hard;
            playerHeadlight.renderMode = LightRenderMode.ForcePixel;
            playerHeadlight.shadowBias = .015f;
            playerHeadlight.shadowNormalBias = .05f;
            playerHeadlight.shadowStrength = .65f;
            playerHeadlight.shadowResolution = LightShadowResolution.Medium;
            playerHeadlight.enabled = false;
        }

        public void SetTimeOfDay(float elapsed)
        {
            var state = DayNightCycle.Sample(elapsed);
            NightAmount = state.Night;
            // The clock is elapsed driving time, so pausing freezes the entire lighting cycle.
            Vector3 sunDirection = SkyDirection(state.SunElevation, state.SunAzimuth);
            Vector3 moonDirection = SkyDirection(state.MoonElevation, state.MoonAzimuth);
            // Both the sky disks and shadow-casting lights use these same world-space rays.
            sunLight.transform.rotation = Quaternion.LookRotation(-sunDirection, Vector3.up);
            moonLight.transform.rotation = Quaternion.LookRotation(-moonDirection, Vector3.up);
            float weatherLight = 1 - .32f * state.CloudCoverage;
            sunLight.intensity = state.Sun * weatherLight;
            sunLight.enabled = state.Sun > .005f && sunDirection.y > 0;
            sunLight.color = Color.Lerp(
                new Color(1, .56f, .30f),
                new Color(1, .97f, .91f),
                Mathf.SmoothStep(.25f, .85f, state.Daylight)
            );
            sunLight.shadowStrength = state.SunShadow * (1 - .25f * state.CloudCoverage);
            moonLight.shadowStrength = state.MoonShadow;
            sunLight.shadowBias = .015f;
            sunLight.shadowNormalBias = .06f;
            moonLight.intensity = state.Moon * weatherLight;
            moonLight.enabled = NightAmount > .01f && moonDirection.y > 0;
            bool moonDominant = NightAmount > .5f;
            sunLight.shadows = moonDominant ? LightShadows.None : LightShadows.Soft;
            moonLight.shadows = moonDominant ? LightShadows.Soft : LightShadows.None;
            RenderSettings.sun = moonDominant ? moonLight : sunLight;
            if (playerHeadlight != null)
            {
                playerHeadlight.enabled = NightAmount > .025f;
                playerHeadlight.intensity = 3 * NightAmount;
            }
            // The lamp beams brighten smoothly as night falls.
            if (lampBeam != null)
                lampBeam.color =
                    new Color(1, .84f, .5f) * .2f * Mathf.SmoothStep(0, 1, NightAmount);
            if (Mathf.Abs(elapsed - lastLighting) < .08f)
                return;
            lastLighting = elapsed;
            Shader.SetGlobalFloat("_HighwayNight", NightAmount);
            // Bright blue-white daytime haze that matches the horizon (was a flat grey).
            RenderSettings.fogColor = Color.Lerp(
                new Color(.70f, .82f, .95f),
                new Color(.035f, .055f, .095f),
                NightAmount
            );
            RenderSettings.fogStartDistance = 115;
            RenderSettings.fogEndDistance = Mathf.Lerp(285, 250, NightAmount);
            RenderSettings.ambientSkyColor = Color.Lerp(
                new Color(.16f, .21f, .34f),
                new Color(.56f, .70f, .93f),
                state.Daylight
            );
            RenderSettings.ambientEquatorColor = Color.Lerp(
                new Color(.11f, .14f, .24f),
                new Color(.40f, .48f, .58f),
                state.Daylight
            );
            RenderSettings.ambientGroundColor = Color.Lerp(
                new Color(.03f, .04f, .06f),
                new Color(.15f, .18f, .11f),
                state.Daylight
            );
            var ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(RenderSettings.ambientEquatorColor * .8f);
            ambient.AddDirectionalLight(Vector3.up, RenderSettings.ambientSkyColor, .55f);
            ambient.AddDirectionalLight(Vector3.down, RenderSettings.ambientGroundColor, .16f);
            RenderSettings.ambientProbe = ambient;
            RenderSettings.reflectionIntensity = Mathf.Lerp(.22f, 1.15f, state.Daylight);
            if (cycleSky != null)
            {
                // Deep cobalt overhead, bright blue-white at the horizon.
                Color top = Color.Lerp(
                    new Color(.009f, .018f, .055f),
                    new Color(.09f, .36f, .86f),
                    1 - NightAmount
                );
                Color horizon = Color.Lerp(
                    new Color(.035f, .055f, .10f),
                    new Color(.74f, .87f, .99f),
                    1 - NightAmount
                );
                horizon = Color.Lerp(horizon, new Color(1, .49f, .27f), state.Dusk * .68f);
                cycleSky.SetColor("_Top", top);
                cycleSky.SetColor("_Horizon", horizon);
                cycleSky.SetFloat("_Night", NightAmount);
                cycleSky.SetFloat("_SunVisible", Mathf.Clamp01(state.Sun / 1.12f));
                cycleSky.SetFloat(
                    "_MoonVisible",
                    Mathf.SmoothStep(0, 1, Mathf.InverseLerp(.55f, .9f, NightAmount))
                );
                cycleSky.SetVector("_SunDirection", sunDirection);
                cycleSky.SetVector("_MoonDirection", moonDirection);
                cycleSky.SetFloat("_CloudCoverage", state.CloudCoverage);
                cycleSky.SetFloat("_CloudDrift", state.CloudDrift);
            }
            headlamp.SetColor(
                "_EmissionColor",
                new Color(.95f, .96f, 1) * Mathf.Lerp(.25f, 1.35f, NightAmount)
            );
            tail.SetColor(
                "_EmissionColor",
                new Color(1, .01f, .015f) * Mathf.Lerp(.55f, 1.05f, NightAmount)
            );
            if (streetGlow != null)
                streetGlow.SetColor(
                    "_EmissionColor",
                    new Color(1, .69f, .30f) * Mathf.Lerp(.02f, 2, NightAmount)
                );
            if (environmentProbe != null)
            {
                environmentProbe.intensity = RenderSettings.reflectionIntensity;
                if (
                    Mathf.Abs(state.Daylight - lastReflectionDay) > .13f
                    && Mathf.Abs(elapsed - lastReflection) > 25
                )
                {
                    environmentProbe.timeSlicingMode =
                        ReflectionProbeTimeSlicingMode.IndividualFaces;
                    environmentProbe.RenderProbe();
                    lastReflection = elapsed;
                    lastReflectionDay = state.Daylight;
                }
            }
        }

        static Vector3 SkyDirection(float elevation, float azimuth)
        {
            float e = elevation * Mathf.Deg2Rad;
            float a = azimuth * Mathf.Deg2Rad;
            return new Vector3(
                Mathf.Sin(a) * Mathf.Cos(e),
                Mathf.Sin(e),
                Mathf.Cos(a) * Mathf.Cos(e)
            );
        }
    }
}
