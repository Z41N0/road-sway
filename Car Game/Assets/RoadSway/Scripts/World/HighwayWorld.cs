using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace RoadSway
{
    /// <summary>Small recycled highway tiles keep coordinates and object counts bounded.</summary>
    public sealed partial class HighwayWorld : MonoBehaviour
    {
        const float TileLength = 80;
        readonly List<Transform> tiles = new List<Transform>();
        readonly List<Material> materials = new List<Material>();
        Material asphalt;
        Material line;
        Material yellowLine;
        Material shoulder;
        Material metal;
        Material dark;
        Material rubber;
        Material leaf;
        Material leafLight;
        Material bark;
        Material stone;
        Material concrete;
        Material trim;
        Material sand;
        Material building;
        Material glass;
        Material tail;
        Material headlamp;
        Material alloy;
        Material amber;
        Cubemap environment;
        float menuTravel;
        int[] tileOrder = { 0, 1, 2, 3, 4, 5, 6, 7 };
        public Material Paint { get; private set; }

        /// <summary>Phones get lighter geometry, no prop shadows and no realtime reflection probe.</summary>
        public static bool LightweightRendering => Application.isMobilePlatform || forceLightweight;

        // On a PC, the -mobileProfile command-line argument renders exactly like a phone (for testing).
        static readonly bool forceLightweight =
            System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-mobileProfile") >= 0;

        /// <summary>Builds the world over several frames so a loading screen can animate.</summary>
        public IEnumerator BuildSteps(Shader skyShader, System.Action<float> progress)
        {
            asphalt = Mat("Asphalt", new Color(.18f, .2f, .245f), .06f);
            asphalt.shader = Shader.Find("RoadSway/Asphalt");
            line = Mat("Lane markings", new Color(.957f, .961f, .965f));
            // Both road edges are painted yellow (the UI's gold); the lane dashes are white.
            yellowLine = Mat("Yellow edge line", new Color(1, .76f, .08f));
            asphalt.mainTexture = Resources.Load<Texture2D>("Surfaces/Asphalt");
            asphalt.mainTextureScale = new Vector2(24, 176);
            asphalt.SetTexture("_BumpMap", Resources.Load<Texture2D>("Surfaces/AsphaltNormal"));
            asphalt.SetTextureScale("_BumpMap", new Vector2(24, 176));
            asphalt.EnableKeyword("_NORMALMAP");
            asphalt.SetFloat("_BumpScale", .12f);
            asphalt.SetFloat("_Reflectance", .003f);
            asphalt.SetFloat("_SpecularHighlights", 0);
            asphalt.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            tail = Mat("Ruby LED", new Color(1, .018f, .025f), .7f, true);
            headlamp = Mat("Ivory LED", new Color(1, .88f, .64f), .5f, true);
            alloy = Mat("Machined alloy", new Color(.55f, .60f, .69f), .8f);
            alloy.SetFloat("_Metallic", .75f);
            shoulder = Mat("Shoulder", new Color(.22f, .245f, .29f));
            metal = Mat("Barrier steel", new Color(.66f, .71f, .79f), .6f);
            metal.SetFloat("_Metallic", .8f);
            // Car parts: near-black plastic and tyres (these numbers look much lighter on
            // screen than they read), white enamel for truck boxes, and the bright brake lamps.
            dark = Mat("Black trim", new Color(.011f, .014f, .02f), .35f);
            dark.SetFloat("_Bounce", .04f);
            rubber = Mat("Tyre rubber", new Color(.016f, .017f, .02f));
            rubber.SetFloat("_Bounce", .04f);
            trim = Mat("White enamel", new Color(.93f, .94f, .96f), .8f);
            trim.SetFloat("_Bounce", .22f);
            BrakeLamp = Mat("Brake lamps", new Color(1, .1f, .06f), .7f, true);
            BrakeLamp.SetColor("_EmissionColor", new Color(2.2f, .2f, .12f));
            // The roadside (models from Tools/make_roadside.py): clean, vivid cartoon colours.
            leaf = Mat("Leaves", new Color(.11f, .46f, .07f));
            leaf.shader = Shader.Find("RoadSway/Foliage");
            leafLight = Mat("Sunlit leaves", new Color(.3f, .62f, .08f));
            leafLight.shader = leaf.shader;
            bark = Mat("Bark", new Color(.27f, .16f, .08f));
            stone = Mat("Roadside stone", new Color(.56f, .52f, .44f));
            concrete = Mat("Concrete barrier", new Color(.57f, .61f, .69f));
            // The ground: a cartoon grass texture (Tools/make_grass_texture.py) in big patches.
            sand = Mat("Valley grass", new Color(.2f, .56f, .09f));
            sand.mainTexture = Resources.Load<Texture2D>("Surfaces/Grass");
            sand.mainTextureScale = new Vector2(14, 3);
            // Phones: the wide grass verge and hills draw after the road, cars and roadside,
            // so the depth test skips the large hidden areas under them instead of shading them.
            if (LightweightRendering)
                sand.renderQueue = 2010;
            building = Mat("Coastal architecture", new Color(.39f, .46f, .60f));
            amber = Mat("Amber markers", new Color(1f, .38f, .015f), .65f, true);
            glass = Mat("Tinted glass", new Color(.012f, .022f, .05f, 1), .94f);
            glass.shader = Shader.Find("RoadSway/VehicleGlass");
            glass.renderQueue = (int)RenderQueue.Geometry;
            // The title's gold: bright yellow on the upper body shading to orange-gold low down,
            // little metal (which darkens the colour), full clear coat.
            Paint = Mat("Player paint", new Color(1, .86f, .06f), 0.88f);
            Paint.SetColor("_PaintLow", new Color(1, .5f, .02f));
            Paint.SetFloat("_PaintBlend", 1);
            Paint.SetFloat("_Metallic", .08f);
            Paint.SetFloat("_Bounce", .22f);
            Paint.SetFloat("_ClearCoat", .9f);
            // At dusk and night the player's car keeps a soft glow of its own, so it stays a
            // clear yellow instead of turning dark olive.
            Paint.SetFloat("_NightFill", .24f);
            // A light underbody shade only: with the cartoon lighting more looked muddy.
            Paint.SetFloat("_BodyOcclusion", .45f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(.63f, .68f, .73f);
            RenderSettings.fogStartDistance = 100;
            RenderSettings.fogEndDistance = 285;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(.52f, .63f, .80f);
            RenderSettings.ambientEquatorColor = new Color(.34f, .41f, .52f);
            RenderSettings.ambientGroundColor = new Color(.12f, .13f, .105f);
            // A procedurally constructed scene has no baked light-probe data.
            // Supply SH explicitly so Standard materials receive sky and ground bounce.
            var ambient = new SphericalHarmonicsL2();
            ambient.AddAmbientLight(new Color(.19f, .23f, .30f));
            ambient.AddDirectionalLight(Vector3.up, new Color(.48f, .59f, .8f), .55f);
            ambient.AddDirectionalLight(Vector3.down, new Color(.24f, .23f, .15f), .16f);
            RenderSettings.ambientProbe = ambient;
            if (skyShader != null)
            {
                var sky = new Material(skyShader) { name = "Dusk highway sky" };
                sky.SetColor("_Top", new Color(.09f, .36f, .86f));
                sky.SetColor("_Horizon", new Color(1f, .62f, .34f));
                materials.Add(sky);
                RenderSettings.skybox = sky;
                cycleSky = sky;
            }
            environment = new Cubemap(128, TextureFormat.RGBAHalf, true)
            {
                name = "Sunset sky reflections",
                filterMode = FilterMode.Trilinear,
            };
            for (int face = 0; face < 6; face++)
            {
                var pixels = new Color[128 * 128];
                for (int y = 0; y < 128; y++)
                for (int x = 0; x < 128; x++)
                {
                    float u = (x + .5f) / 64 - 1;
                    float v = (y + .5f) / 64 - 1;
                    Vector3 direction =
                        face == 0 ? new Vector3(1, -v, -u)
                        : face == 1 ? new Vector3(-1, -v, u)
                        : face == 2 ? new Vector3(u, 1, v)
                        : face == 3 ? new Vector3(u, -1, -v)
                        : face == 4 ? new Vector3(u, -v, 1)
                        : new Vector3(-u, -v, -1);
                    direction.Normalize();
                    Color horizon = new Color(.85f, .65f, .46f);
                    Color sky = new Color(.23f, .43f, .78f);
                    Color color =
                        direction.y > 0
                            ? Color.Lerp(horizon, sky, Mathf.Sqrt(direction.y))
                            : Color.Lerp(
                                new Color(.14f, .20f, .13f),
                                new Color(.055f, .065f, .075f),
                                -direction.y
                            );
                    float cloud = Mathf.PerlinNoise(
                        direction.x * 5 + 8,
                        direction.z * 5 + direction.y * 9
                    );
                    if (direction.y > 0)
                        color = Color.Lerp(
                            color,
                            new Color(.9f, .8f, .72f),
                            Mathf.SmoothStep(.55f, .8f, cloud) * .28f
                        );
                    pixels[y * 128 + x] = color;
                }
                environment.SetPixels(pixels, (CubemapFace)face);
            }
            environment.Apply(true, false);
            Shader.SetGlobalTexture("_HighwayEnvironment", environment);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = environment;
            var sunObject = new GameObject("Golden hour sun");
            sunObject.transform.SetParent(transform, false);
            var sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.renderMode = LightRenderMode.ForcePixel;
            sun.color = new Color(1, .93f, .84f);
            sun.intensity = 1.12f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = .82f;
            sun.shadowBias = .025f;
            sun.shadowNormalBias = .12f;
            sun.shadowResolution = LightShadowResolution.VeryHigh;
            sunObject.transform.rotation = Quaternion.Euler(32, 222, 0);
            RenderSettings.sun = sun;
            sunLight = sun;

            progress?.Invoke(.05f);
            yield return null;
            for (int i = 0; i < 8; i++)
            {
                BuildTile(i);
                progress?.Invoke(.05f + .7f * (i + 1) / 8);
                yield return null;
            }
            BuildSkyline();
            if (LightweightRendering)
            {
                // Phones use the precomputed sky cubemap; re-rendering the scene six times
                // into a 256px HDR probe stalled the GPU.
                RenderSettings.reflectionIntensity = 1.15f;
                BuildCycleLights();
                SetTimeOfDay(0);
                progress?.Invoke(.8f);
                yield break;
            }
            // Capture the actual sky and roadside once; shared by every pooled vehicle.
            var probeObject = new GameObject("Highway environment reflections");
            probeObject.transform.SetParent(transform, false);
            probeObject.transform.position = new Vector3(0, 3, 35);
            var probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Realtime;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode = ReflectionProbeTimeSlicingMode.AllFacesAtOnce;
            probe.resolution = 256;
            probe.hdr = true;
            probe.intensity = 1.15f;
            probe.size = new Vector3(900, 160, 1400);
            probe.center = new Vector3(0, 0, 280);
            probe.nearClipPlane = .3f;
            probe.farClipPlane = 500;
            probe.boxProjection = false;
            probe.RenderProbe();
            environmentProbe = probe;
            RenderSettings.reflectionIntensity = 1.15f;
            BuildCycleLights();
            SetTimeOfDay(0);
            progress?.Invoke(.8f);
        }

        void BuildSkyline()
        {
            var skyline = new GameObject("Distant city / fixed horizon").transform;
            skyline.SetParent(transform, false);
            for (int i = 0; i < 26; i++)
            {
                float x = (i - 12.5f) * 13;
                float height = 7 + (i * 17) % 20;
                if (Mathf.Abs(x) < 23)
                    height *= .35f;
                var tower = Cube(
                    skyline,
                    "Skyline tower",
                    new Vector3(x, height * .5f, 370 + (i % 4) * 12),
                    new Vector3(7 + i % 3 * 2, height, 8),
                    building
                );
                tower.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                for (int floor = 2; floor < height - 1; floor += 3)
                    Cube(
                        skyline,
                        "Distant window band",
                        new Vector3(x, floor, 365.9f + (i % 4) * 12),
                        new Vector3(6 + i % 3 * 2, .35f, .04f),
                        glass
                    );
                if (i % 3 == 0)
                    Cube(
                        skyline,
                        "Stepped crown",
                        new Vector3(x, height + 1.5f, 370 + (i % 4) * 12),
                        new Vector3(5, 3, 6),
                        building
                    );
            }
            if (LightweightRendering)
                MergeStatic(skyline, renderer => false);
            else
                StaticBatchingUtility.Combine(skyline.gameObject);
        }

        /// <summary>The layer of everything beside the road (barrier, guardrail, trees, rocks, grass,
        /// streetlights): the player's headlights light only the road and the traffic, so the
        /// roadside never flares up bright at night.</summary>
        public const int UnlitByLights = 12;

        /// <summary>Layers of the traffic cars and of the player's car. The street lamps light
        /// neither (lamps passing overhead made bright patches slide over the low-poly bodies);
        /// the player's headlights light the traffic ahead but not the player's own car.</summary>
        public const int TrafficLayer = 13;
        public const int PlayerLayer = 14;

        static void SetLayer(GameObject root, int layer)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                t.gameObject.layer = layer;
        }

        static readonly HashSet<string> RoadSurface = new HashSet<string>
        {
            "Tarmac",
            "Hard shoulder",
            "Edge line",
            "Lane dash",
        };

        /// <summary>Phone path: merges every static mesh under root (outside LOD groups) into one
        /// renderer per material and receive-shadows flag. None of them cast shadows.</summary>
        static void MergeStatic(Transform root, System.Func<Renderer, bool> receives)
        {
            var groups = new Dictionary<(Material, bool, int), List<CombineInstance>>();
            var merged = new List<MeshRenderer>();
            var toLocal = root.worldToLocalMatrix;
            foreach (var renderer in root.GetComponentsInChildren<MeshRenderer>())
            {
                if (!renderer.enabled || renderer.GetComponentInParent<LODGroup>() != null)
                    continue;
                var filter = renderer.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                if (mesh == null || !mesh.isReadable)
                    continue;
                bool receive = receives(renderer);
                var materials = renderer.sharedMaterials;
                for (int sub = 0; sub < mesh.subMeshCount && sub < materials.Length; sub++)
                {
                    var key = (materials[sub], receive, renderer.gameObject.layer);
                    if (!groups.TryGetValue(key, out var parts))
                        groups[key] = parts = new List<CombineInstance>();
                    parts.Add(
                        new CombineInstance
                        {
                            mesh = mesh,
                            subMeshIndex = sub,
                            transform = toLocal * renderer.transform.localToWorldMatrix,
                        }
                    );
                }
                merged.Add(renderer);
            }
            foreach (var group in groups)
            {
                var mesh = new Mesh
                {
                    name = "Merged " + group.Key.Item1.name,
                    indexFormat = IndexFormat.UInt32,
                };
                mesh.CombineMeshes(group.Value.ToArray(), true, true);
                mesh.UploadMeshData(true);
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root, false);
                go.layer = group.Key.Item3;
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = group.Key.Item1;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = group.Key.Item2;
                renderer.lightProbeUsage = LightProbeUsage.Off;
                renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            foreach (var renderer in merged)
            {
                var filter = renderer.GetComponent<MeshFilter>();
                Destroy(renderer);
                if (filter != null)
                    Destroy(filter);
            }
        }

        /// <summary>Places one roadside model (made by Tools/make_roadside.py): "Tree0".."Tree2",
        /// "Bush", "Rock", "GrassTuft", "Barrier" or "Streetlight".</summary>
        void Prop(Transform parent, string asset, Vector3 position, Vector3 scale, float angle = 0)
        {
            bool tree = asset.StartsWith("Tree");
            var prop = tree ? TreeProp(parent, asset) : RoadsideModel(asset, parent);
            if (prop == null)
            {
                Debug.LogError(
                    "Missing roadside model: " + asset + ". Run Tools/make_roadside.py."
                );
                return;
            }
            prop.transform.localPosition = position;
            prop.transform.localScale = scale;
            prop.transform.localRotation = Quaternion.Euler(0, angle, 0);
            // Small plants never cast visible shadows at speed. On phones no roadside model
            // casts: only vehicles draw into the shadow map.
            bool small = asset == "GrassTuft" || asset == "Bush";
            if (small || LightweightRendering)
                foreach (var renderer in prop.GetComponentsInChildren<Renderer>())
                {
                    renderer.shadowCastingMode = ShadowCastingMode.Off;
                    renderer.receiveShadows = asset != "GrassTuft" && !LightweightRendering;
                }
            if (asset == "GrassTuft")
            {
                // Grass tufts are hard to see far away: they fade out there (not pop).
                var group = prop.AddComponent<LODGroup>();
                group.SetLODs(new[] { new LOD(.015f, prop.GetComponentsInChildren<Renderer>()) });
                group.RecalculateBounds();
                group.fadeMode = LODFadeMode.CrossFade;
                group.animateCrossFading = true;
            }
            if (asset == "Streetlight")
                AttachStreetlight(prop.transform);
        }

        /// <summary>Loads a roadside model and gives its parts the game's materials.</summary>
        GameObject RoadsideModel(string asset, Transform parent)
        {
            var model = Resources.Load<GameObject>("Roadside/" + asset);
            if (model == null)
                return null;
            var prop = Instantiate(model, parent);
            prop.name = asset;
            foreach (var renderer in prop.GetComponentsInChildren<Renderer>())
            {
                var slots = renderer.sharedMaterials;
                for (int i = 0; i < slots.Length; i++)
                    slots[i] = RoadsideMaterial(slots[i]);
                renderer.sharedMaterials = slots;
            }
            return prop;
        }

        /// <summary>The game's material for a part of a roadside model, chosen by the name the
        /// model file gives that part. (The streetlight's "Lamp" keeps its name: the lighting
        /// code swaps it for the lamp that glows at night.)</summary>
        Material RoadsideMaterial(Material source)
        {
            if (source == null)
                return stone;
            string n = source.name;
            if (n.Contains("LeafLight"))
                return leafLight;
            if (n.Contains("Leaf"))
                return leaf;
            if (n.Contains("Bark"))
                return bark;
            if (n.Contains("Stone"))
                return stone;
            if (n.Contains("Concrete"))
                return concrete;
            if (n.Contains("Steel"))
                return metal;
            return source;
        }

        /// <summary>A tree: the full model nearby, the simple "_Far" model in the distance, with
        /// a soft dissolve between the two.</summary>
        GameObject TreeProp(Transform parent, string asset)
        {
            var root = new GameObject(asset);
            root.transform.SetParent(parent, false);
            var near = RoadsideModel(asset, root.transform);
            var far = RoadsideModel(asset + "_Far", root.transform);
            if (near == null || far == null)
            {
                Destroy(root);
                return null;
            }
            var group = root.AddComponent<LODGroup>();
            group.SetLODs(
                new[]
                {
                    // The simple tree takes over far out in the haze, where the change is hard to see.
                    new LOD(.03f, near.GetComponentsInChildren<Renderer>()),
                    new LOD(.006f, far.GetComponentsInChildren<Renderer>()),
                }
            );
            group.RecalculateBounds();
            group.fadeMode = LODFadeMode.CrossFade;
            group.animateCrossFading = true;
            LODGroup.crossFadeAnimationDuration = .5f;
            return root;
        }

        void BuildTile(int index)
        {
            var tile = new GameObject("Highway tile " + index).transform;
            tile.SetParent(transform, false);
            tiles.Add(tile);
            Cube(tile, "Grass verge", new Vector3(0, -.4f, 40), new Vector3(420, .5f, 80), sand);
            for (int side = -1; side <= 1; side += 2)
            {
                for (int k = 0; k < 7; k++)
                {
                    float z = 3 + k * 11 + (index % 3) * 2;
                    Prop(
                        tile,
                        "Tree" + ((index + k) % 3),
                        new Vector3(side * (10 + (k * 7 + index * 3) % 16), -.1f, z),
                        Vector3.one * (1.25f + (k % 3) * .32f),
                        index * 41 + k * 67
                    );
                    if (k % 2 == 0)
                        Prop(
                            tile,
                            "Rock",
                            new Vector3(side * (10 + (index + k) % 7), 0, z + 7),
                            Vector3.one * (.7f + k * .15f),
                            k * 73
                        );
                }
                for (int g = 0; g < 25; g += LightweightRendering ? 2 : 1)
                    Prop(
                        tile,
                        "GrassTuft",
                        new Vector3(side * (8.0f + (g * 7 % 11)), 0, g * 3.2f),
                        new Vector3(1.6f, 1, 1.6f),
                        g * 47
                    );
                for (int z = 22; z < 80; z += 20)
                    Prop(
                        tile,
                        "Bush",
                        new Vector3(side * 9.5f, 0, z),
                        Vector3.one * (1 + z % 3 * .15f),
                        z * 7
                    );
                for (int z = 12; z < 80; z += 40)
                    Prop(
                        tile,
                        "Streetlight",
                        new Vector3(side * 7.5f, 0, z),
                        Vector3.one,
                        side < 0 ? 180 : 0
                    );
                for (int k = 0; k < 3; k++)
                {
                    var hill = Primitive(
                        tile,
                        PrimitiveType.Sphere,
                        "Gentle grassy hill",
                        new Vector3(side * (38 + k * 26), -2, 15 + k * 27),
                        new Vector3(43, 10 + (index + k) % 4 * 2, 48),
                        sand
                    );
                    hill.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
                }
            }
            // Overhead sign gantries were removed: they blocked the view of the road ahead.
            // The run is always three lanes; the unused five-lane copy is no longer built.
            foreach (var renderer in tile.GetComponentsInChildren<Renderer>())
                if (!RoadSurface.Contains(renderer.name))
                    renderer.gameObject.layer = UnlitByLights;
            if (LightweightRendering)
            {
                // Phones: ~120 static pieces per tile become one mesh per material, so culling
                // and submission handle a handful of renderers instead of hundreds. Only the
                // driving surface receives shadows; nothing static casts them.
                BuildRoad(tile, 3);
                MergeStatic(tile, renderer => RoadSurface.Contains(renderer.name));
            }
            else
            {
                StaticBatchingUtility.Combine(tile.gameObject);
                BuildRoad(tile, 3);
            }
        }

        GameObject BuildRoad(Transform tile, int laneCount)
        {
            var road = new GameObject(laneCount + " lane road");
            road.transform.SetParent(tile, false);
            float half = laneCount * 1.8f;
            Cube(
                road.transform,
                "Tarmac",
                new Vector3(0, -.08f, 40),
                new Vector3(half * 2, .14f, 80),
                asphalt
            );
            for (int side = -1; side <= 1; side += 2)
            {
                Cube(
                    road.transform,
                    "Hard shoulder",
                    new Vector3(side * (half + .45f), -.08f, 40),
                    new Vector3(.9f, .14f, 80),
                    shoulder
                );
                Cube(
                    road.transform,
                    "Edge line",
                    new Vector3(side * (half - .12f), .012f, 40),
                    new Vector3(.14f, .025f, 80),
                    yellowLine
                );
                for (int block = 0; block < 20; block++)
                    Prop(
                        road.transform,
                        "Barrier",
                        new Vector3(side * (half + .95f), 0, block * 4 + 2),
                        Vector3.one
                    );
                Cube(
                    road.transform,
                    "Steel guardrail",
                    new Vector3(side * (half + .95f), 1.0f, 40),
                    new Vector3(.13f, .23f, 80),
                    metal
                );
                Cube(
                    road.transform,
                    "Lower rail",
                    new Vector3(side * (half + .95f), .75f, 40),
                    new Vector3(.12f, .12f, 80),
                    metal
                );
                for (int z = 0; z < 80; z += 8)
                    Cube(
                        road.transform,
                        "Rail post",
                        new Vector3(side * (half + .95f), .48f, z),
                        new Vector3(.15f, .96f, .18f),
                        metal
                    );
            }
            for (int boundary = 1; boundary < laneCount; boundary++)
            for (int z = 0; z < 80; z += 10)
                Cube(
                    road.transform,
                    "Lane dash",
                    new Vector3((boundary - laneCount * .5f) * 3.6f, .012f, z + 3),
                    new Vector3(.13f, .025f, 5),
                    line
                );
            foreach (var renderer in road.GetComponentsInChildren<Renderer>())
                if (renderer.sharedMaterial == metal || renderer.sharedMaterial == concrete)
                    renderer.gameObject.layer = UnlitByLights;
            if (!LightweightRendering)
                StaticBatchingUtility.Combine(road);
            return road;
        }

        /// <summary>Moves the recycled road tiles so the road looks <paramref name="distance"/> metres long.</summary>
        public void Step(float distance)
        {
            for (int i = 0; i < tiles.Count; i++)
                tiles[i].localPosition = new Vector3(
                    0,
                    0,
                    RoadMath.TilePosition(tileOrder[i], distance, TileLength, tiles.Count)
                );
        }

        public float MenuDistance
        {
            get { return menuTravel; }
        }

        public void BeginRoute(RunVariation variation)
        {
            tileOrder = (int[])variation.TileOrder.Clone();
            menuTravel = variation.RoadOffset;
            Step(menuTravel);
            SetTimeOfDay(variation.TimeOfDay);
        }

        public void StepMenu(float dt, float speed = 14)
        {
            menuTravel += dt * speed;
            Step(menuTravel);
        }

        Material Mat(string name, Color color, float smoothness = 0, bool emission = false)
        {
            var material = new Material(Shader.Find("RoadSway/HighwayLit"))
            {
                name = name,
                color = color,
                enableInstancing = true,
            };
            material.SetFloat("_Glossiness", smoothness);
            if (emission)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", color * 0.65f);
            }
            materials.Add(material);
            return material;
        }

        static Transform Cube(
            Transform parent,
            string name,
            Vector3 position,
            Vector3 scale,
            Material material
        )
        {
            return Primitive(parent, PrimitiveType.Cube, name, position, scale, material);
        }

        static Transform Primitive(
            Transform parent,
            PrimitiveType type,
            string name,
            Vector3 position,
            Vector3 scale,
            Material material
        )
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;
            go.transform.localScale = scale;
            Destroy(go.GetComponent<Collider>());
            go.GetComponent<Renderer>().sharedMaterial = material;
            return go.transform;
        }

        void OnDestroy()
        {
            foreach (var material in materials)
                if (material != null)
                    Destroy(material);
            if (environment != null)
                Destroy(environment);
        }
    }
}
