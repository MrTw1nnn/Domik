using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the playable "Khrushchevka" scene: model + colliders + night lighting + snow + PS1/VHS camera.
public static class KhrushchevkaBuilder
{
    const string FbxPath = "Assets/Models/khrushchevka_unity.fbx";
    const string ScenePath = "Assets/Scenes/Khrushchevka.unity";

    static readonly Dictionary<string, string> MatTex = new Dictionary<string, string>
    {
        {"Concrete", "tex_concrete"}, {"ConcreteLight", "tex_concrete"}, {"Plinth", "tex_plinth"},
        {"Roof", "tex_roof"}, {"Asphalt", "tex_asphalt"}, {"Snow", "tex_snow"},
        {"Grass", "tex_grass"}, {"Wood", "tex_wood"}, {"Door", "tex_door"},
        {"Rust", "tex_rust"}, {"Board", "tex_board"}, {"Panel", "tex_panel"},
        {"Pavement", "tex_pave"}, {"GlassDark", "tex_win_dark"}, {"GlassLit", "tex_win_lit"},
        {"GlassLit2", "tex_win_lit2"}, {"GlassTV", "tex_win_tv"}, {"GlassPink", "tex_win_pink"},
    };

    static readonly Dictionary<string, float> Emissive = new Dictionary<string, float>
    {
        {"GlassLit", 2.4f}, {"GlassLit2", 2.0f}, {"GlassTV", 1.6f}, {"GlassPink", 1.7f},
        {"LampGlow", 8f}, {"WindowGlowSoft", 2.5f},
    };

    [MenuItem("Khrushchevka/Build Scene")]
    public static void Build()
    {
        ConfigureInput();
        ConfigureModelImporter();
        ConfigureTextures();
        AssetDatabase.Refresh();
        ConfigureMaterials();
        AssetDatabase.Refresh();

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // --- render settings: dark winter night, fog ---
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.055f, 0.075f, 0.12f);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Exponential;
        RenderSettings.fogDensity = 0.022f;
        RenderSettings.fogColor = new Color(0.045f, 0.06f, 0.095f);
        RenderSettings.skybox = null;

        // --- model ---
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(FbxPath);
        if (prefab == null)
        {
            Debug.LogError("BUILD_FAIL: fbx not found at " + FbxPath);
            return;
        }
        var model = Object.Instantiate(prefab);
        model.name = "Khrushchevka";
        model.transform.position = Vector3.zero;

        int colliders = 0;
        foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
        {
            if (mf.GetComponent<Collider>() == null)
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                colliders++;
            }
        }
        var bounds = GetBounds(model);

        // --- moon ---
        var moonGo = new GameObject("MoonLight");
        var moon = moonGo.AddComponent<Light>();
        moon.type = LightType.Directional;
        moon.color = new Color(0.55f, 0.66f, 1f);
        moon.intensity = 1.9f;
        moon.shadows = LightShadows.Soft;
        moonGo.transform.rotation = Quaternion.Euler(32f, 148f, 0f);

        // --- street lamps (light sources are not part of the mesh export) ---
        // Blender (x, y, z) -> Unity (x, z, -y)
        var lampSpots = new[]
        {
            new Vector3(-4.4f, 5.75f, 11.0f),
            new Vector3(14.2f, 5.75f, 8.7f),
            new Vector3(-14.9f, 5.75f, 9.5f),
        };
        foreach (var p in lampSpots)
        {
            var lg = new GameObject("StreetLamp");
            lg.transform.position = p;
            var l = lg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(0.80f, 0.88f, 1f);
            l.intensity = 5.5f;
            l.range = 22f;
            l.shadows = LightShadows.None;
        }

        // warm bulbs above the entrances
        foreach (var ex in new[] { -8.95f, -0.35f, 8.25f })
        {
            var eg = new GameObject("EntranceLamp");
            eg.transform.position = new Vector3(ex, 2.05f, 6.35f);
            var l = eg.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.72f, 0.45f);
            l.intensity = 1.6f;
            l.range = 7f;
            l.shadows = LightShadows.None;
        }

        // --- snow ---
        CreateSnow(model.transform.position);

        // --- player ---
        float spawnZ = 18f;
        var player = new GameObject("Player");
        player.transform.position = new Vector3(0f, 0.5f, spawnZ);

        var cc = player.AddComponent<CharacterController>();
        cc.height = 1.75f;
        cc.radius = 0.32f;
        cc.center = new Vector3(0f, 0.9f, 0f);
        cc.slopeLimit = 45f;
        cc.stepOffset = 0.45f;

        var camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0f, 1.62f, 0f);
        var cam = camGo.AddComponent<Camera>();
        cam.fieldOfView = 68f;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 400f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.02f, 0.03f, 0.05f);
        camGo.AddComponent<AudioListener>();

        var fx = camGo.AddComponent<VhsPostFx>();
        fx.shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/Shaders/VhsPS1.shader");
        fx.width = 384;
        fx.height = 216;
        fx.Rebuild();

        var fps = player.AddComponent<FirstPersonController>();
        fps.cameraTransform = camGo.transform;
        fps.lookAtOnStart = bounds.center + Vector3.up * 6f;

        // --- scene is saved with the player facing the block ---
        EditorSceneManager.MarkSceneDirty(scene);
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        AssetDatabase.SaveAssets();

        Debug.Log(string.Format("BUILD_OK colliders={0} boundsMin={1} boundsMax={2} spawn={3}",
            colliders, bounds.min, bounds.max, player.transform.position));

        // two probe renders to find out which side the facade is on
        CaptureFrom(cam, new Vector3(0f, 3.5f, 24f), new Vector3(0f, 7f, 0f), "capture_pz.png");
        CaptureFrom(cam, new Vector3(0f, 3.5f, -24f), new Vector3(0f, 7f, 0f), "capture_nz.png");

        var rp = UnityEngine.Rendering.GraphicsSettings.defaultRenderPipeline;
        Debug.Log(string.Format("DIAG rp={0} fxShader={1} postfxCalls={2} children={3}",
            rp == null ? "builtin" : rp.GetType().Name,
            fx.shader != null ? fx.shader.name : "NULL",
            VhsPostFx.Calls, model.transform.childCount));
        foreach (var mr in model.GetComponentsInChildren<MeshRenderer>())
            Debug.Log("DIAG mesh=" + mr.name + " mat=" + (mr.sharedMaterial != null ? mr.sharedMaterial.name : "null")
                      + " tex=" + (mr.sharedMaterial != null && mr.sharedMaterial.mainTexture != null
                          ? mr.sharedMaterial.mainTexture.name : "none"));
    }

    static void CaptureFrom(Camera cam, Vector3 pos, Vector3 target, string file)
    {
        // particles do not advance in edit mode — force a couple of simulated seconds
        foreach (var ps in Object.FindObjectsOfType<ParticleSystem>())
            ps.Simulate(4f, true, true);

        var t = cam.transform;
        Vector3 prevPos = t.position;
        Quaternion prevRot = t.rotation;
        t.position = pos;
        t.rotation = Quaternion.LookRotation((target - pos).normalized, Vector3.up);

        int w = 960, h = 540;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.Default);
        var prevRT = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prevRT;

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        var outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", file));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Debug.Log("CAPTURE_OK " + outPath);

        t.position = prevPos;
        t.rotation = prevRot;
        Object.DestroyImmediate(tex);
        Object.DestroyImmediate(rt);
    }

    static Bounds GetBounds(GameObject go)
    {
        var rs = go.GetComponentsInChildren<Renderer>();
        if (rs.Length == 0) return new Bounds(Vector3.zero, Vector3.one);
        var b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    // Make sure the old Input Manager is available (the controller uses Input.GetAxis).
    static void ConfigureInput()
    {
        var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
        if (assets == null || assets.Length == 0) return;
        var so = new SerializedObject(assets[0]);
        var prop = so.FindProperty("activeInputHandler");
        if (prop != null && prop.intValue == 1)   // 1 = new Input System only
        {
            prop.intValue = 2;                    // 2 = both
            so.ApplyModifiedProperties();
            AssetDatabase.SaveAssets();
            Debug.Log("INPUT: switched Active Input Handling to Both");
        }
    }

    // Materials as external assets so the edits below survive.
    static void ConfigureModelImporter()
    {
        var mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
        if (mi == null) return;
        mi.materialImportMode = ModelImporterMaterialImportMode.ImportStandard;
        mi.materialLocation = ModelImporterMaterialLocation.External;
        mi.meshCompression = ModelImporterMeshCompression.Off;
        mi.importNormals = ModelImporterNormals.Import;
        mi.importAnimation = false;
        mi.importCameras = false;
        mi.importLights = false;
        mi.SaveAndReimport();
    }

    static void ConfigureTextures()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            ti.textureType = TextureImporterType.Default;
            ti.filterMode = FilterMode.Point;                  // PS1: no filtering
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 256;
            ti.mipmapEnabled = true;
            ti.wrapMode = TextureWrapMode.Repeat;
            ti.anisoLevel = 0;
            ti.SaveAndReimport();
        }
    }

    static void ConfigureMaterials()
    {
        // texture assets keyed by lowercase name
        var textures = new Dictionary<string, Texture2D>();
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Textures" }))
        {
            var p = AssetDatabase.GUIDToAssetPath(guid);
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
            if (t != null) textures[Path.GetFileNameWithoutExtension(p).ToLowerInvariant()] = t;
        }

        var keys = new List<string>(textures.Keys);
        keys.Sort((a, b) => b.Length.CompareTo(a.Length));   // prefer the longest match

        int assigned = 0, emissive = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material"))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.StartsWith("Assets/")) continue;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            if (mat.shader == null || mat.shader.name != "Standard")
                mat.shader = Shader.Find("Standard");

            string n = mat.name.ToLowerInvariant();
            Texture2D tex = null;
            foreach (var k in keys)
            {
                if (k == "snow_particle") continue;
                if (n.Contains(k) || k.Contains(n))
                {
                    tex = textures[k];
                    break;
                }
            }

            if (tex != null)
            {
                mat.mainTexture = tex;
                mat.mainTextureScale = Vector2.one;
                mat.mainTextureOffset = Vector2.zero;
                assigned++;
            }

            mat.SetFloat("_Glossiness", 0.05f);
            mat.SetFloat("_Metallic", 0f);

            bool isEmissive = n.Contains("lit") || n.Contains("tv") || n.Contains("pink")
                              || n.Contains("glow") || n.Contains("lamp");
            if (isEmissive)
            {
                mat.EnableKeyword("_EMISSION");
                if (tex != null) mat.SetTexture("_EmissionMap", tex);
                mat.SetColor("_EmissionColor", new Color(1f, 1f, 1f) * 1.9f);
                mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                emissive++;
            }
            EditorUtility.SetDirty(mat);
        }
        Debug.Log(string.Format("MATERIALS assigned_tex={0} emissive={1}", assigned, emissive));
    }

    static void CreateSnow(Vector3 center)
    {
        var go = new GameObject("Snow");
        go.transform.position = center + Vector3.up * 12f;
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.duration = 4f;
        main.startLifetime = 12f;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.07f);
        main.startColor = new Color(0.85f, 0.9f, 1f, 0.85f);
        main.maxParticles = 6000;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 0f;

        var em = ps.emission;
        em.rateOverTime = 1400f;

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(60f, 1f, 60f);

        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(-0.45f, 0.15f);
        vel.y = new ParticleSystem.MinMaxCurve(-1.9f, -1.1f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.2f, 0.2f);

        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.5f;
        noise.frequency = 0.3f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        var shader = Shader.Find("Khr/Particle");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var snowMat = new Material(shader) { name = "SnowParticle" };
        snowMat.mainTexture = SnowTexture();
        renderer.material = snowMat;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.alignment = ParticleSystemRenderSpace.View;

        // keep particle material as an asset so it survives the scene save
        var matPath = "Assets/Materials/SnowParticle.mat";
        Directory.CreateDirectory("Assets/Materials");
        if (!AssetDatabase.LoadAssetAtPath<Material>(matPath))
            AssetDatabase.CreateAsset(snowMat, matPath);
        renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(matPath);

        ps.Play();
    }

    static Texture2D SnowTexture()
    {
        const string path = "Assets/Textures/snow_particle.png";
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing != null) return existing;

        int s = 32;
        var tex = new Texture2D(s, s, TextureFormat.RGBA32, false);
        var px = new Color32[s * s];
        for (int y = 0; y < s; y++)
            for (int x = 0; x < s; x++)
            {
                float dx = (x + 0.5f) / s * 2f - 1f;
                float dy = (y + 0.5f) / s * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01(1f - d);
                a = a * a;
                px[y * s + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(px);
        tex.Apply();
        Directory.CreateDirectory("Assets/Textures");
        File.WriteAllBytes(path, tex.EncodeToPNG());
        AssetDatabase.ImportAsset(path);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.alphaIsTransparency = true;
        imp.textureCompression = TextureImporterCompression.Uncompressed;
        imp.filterMode = FilterMode.Bilinear;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    // Renders a preview PNG from the scene camera (used for verification).
    public static void Capture()
    {
        EditorSceneManager.OpenScene(ScenePath);
        var cam = Camera.main;
        if (cam == null) { Debug.LogError("CAPTURE_FAIL: no main camera"); return; }

        int w = 1280, h = 720;
        var rt = new RenderTexture(w, h, 24, RenderTextureFormat.Default);
        var prev = cam.targetTexture;
        cam.targetTexture = rt;
        cam.Render();
        cam.targetTexture = prev;

        RenderTexture.active = rt;
        var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;

        var outPath = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "capture.png"));
        File.WriteAllBytes(outPath, tex.EncodeToPNG());
        Debug.Log("CAPTURE_OK " + outPath);
    }
}
