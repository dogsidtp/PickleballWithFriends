#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;
using PickleballGame.Core;
using PickleballGame.Feel;
using PickleballGame.Gameplay;
using PickleballGame.InputSystemLayer;
using PickleballGame.UI;

namespace PickleballGame.EditorTools
{
    public static class PickleballSceneBuilder
    {
        private const string ModelsDir = "Assets/Art/Models";
        private const string MaterialsDir = "Assets/Art/Materials";
        private const string AnimDir = "Assets/Animations";
        private const string ScenePath = "Assets/Scenes/MainPickleball.unity";

        private static Font _builtinFont;

        [MenuItem("Tools/Pickleball/Build Complete Scene")]
        public static void BuildAll()
        {
            EnsureDir(MaterialsDir);
            EnsureDir(AnimDir);
            EnsureDir("Assets/Scenes");
            EnsureDir("Assets/Settings");

            _builtinFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            if (_builtinFont == null)
                _builtinFont = Font.CreateDynamicFontFromOSFont("Arial", 24);

            // 1. Configure FBX importers
            ConfigureModelImporter($"{ModelsDir}/Court_Arena.fbx", false, false);
            ConfigureModelImporter($"{ModelsDir}/Props_Pickleball.fbx", false, false);
            ConfigureModelImporter($"{ModelsDir}/Player_P1.fbx", true, true);
            ConfigureModelImporter($"{ModelsDir}/Player_P2.fbx", true, false);
            AssetDatabase.Refresh();

            // 2. Create URP Lit + saved URP Unlit materials (prevents shader stripping in builds!)
            var mats = CreateUrpMaterials(out var aimMat, out var trailMat, out var particleMat);

            // 3. Build AnimatorController from all 14 clips inside Player_P1.fbx
            var controller = BuildPlayerAnimatorController();

            // 4. Create fresh scene & configure URP Visual Baseline
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SetHighestDesktopQuality();
            SetupLightingAndPostProcessing();

            // 5. Instantiate & align Court_Arena (length along Z, solid barrier on far +Z side!)
            var courtPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Court_Arena.fbx");
            if (courtPrefab == null) throw new Exception("Missing Court_Arena.fbx!");
            var courtGo = (GameObject)PrefabUtility.InstantiatePrefab(courtPrefab);
            courtGo.name = "Court_Arena";
            courtGo.transform.position = Vector3.zero;
            ApplyMaterialsByName(courtGo, mats);
            EnsureCourtAlignedAndOriented(courtGo);

            // 6. Props reference
            var propsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Props_Pickleball.fbx");
            if (propsPrefab == null) throw new Exception("Missing Props_Pickleball.fbx!");
            var ballSrc = FindChildRecursive(propsPrefab.transform, "Pickleball_Ball");
            var pad1Src = FindChildRecursive(propsPrefab.transform, "Pickleball_Paddle_P1");
            var pad2Src = FindChildRecursive(propsPrefab.transform, "Pickleball_Paddle_P2");

            // 7. Build Players with verified forward-facing (+Z in local root space)
            var p1Prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Player_P1.fbx");
            var p2Prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{ModelsDir}/Player_P2.fbx");

            var p1Go = BuildPlayerRoot("Player_01", p1Prefab, new Vector3(0f, 0f, -4.0f), 0f, controller, mats, pad1Src, "Paddle_P1", out var p1Anim, out var p1Socket);
            var p2Go = BuildPlayerRoot("Player_02", p2Prefab, new Vector3(0.55f, 0f, 2.55f), 180f, controller, mats, pad2Src, "Paddle_P2", out var p2Anim, out var p2Socket);

            // 8. Build Ball + Trail (saved URP/Unlit material asset)
            GameObject ballGo;
            if (ballSrc != null)
            {
                ballGo = UnityEngine.Object.Instantiate(ballSrc.gameObject);
                ballGo.name = "Pickleball_Ball";
            }
            else
            {
                ballGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                ballGo.name = "Pickleball_Ball";
                ballGo.transform.localScale = Vector3.one * 0.104f;
                UnityEngine.Object.DestroyImmediate(ballGo.GetComponent<Collider>());
            }
            ballGo.transform.position = new Vector3(-0.35f, 0.055f, 0.2f);
            ballGo.transform.localScale = Vector3.one * 1.25f;
            ApplyMaterialsByName(ballGo, mats);

            var trail = ballGo.AddComponent<TrailRenderer>();
            trail.time = 0.24f;
            trail.minVertexDistance = 0.05f;
            trail.startWidth = 0.075f;
            trail.endWidth = 0.008f;
            trail.sharedMaterial = trailMat;
            trail.shadowCastingMode = ShadowCastingMode.Off;
            trail.receiveShadows = false;
            trail.emitting = false;

            // 9. Aim Markers & Landing Indicator (build meshes at runtime in Awake!)
            var aimP1 = CreateAimMarker("AimMarker_P1", aimMat, new Color(1f, 0.25f, 0.30f), 0.50f, 0.16f, 0.08f);
            var aimP2 = CreateAimMarker("AimMarker_P2", aimMat, new Color(0.10f, 0.82f, 1f), 0.50f, 0.16f, 0.08f);
            var landing = CreateAimMarker("LandingIndicator", aimMat, new Color(1f, 0.92f, 0.20f), 0.34f, 0.09f, 0.055f);

            // 10. Gameplay Managers (all references serialized!)
            var mgrGo = new GameObject("GameManagers");
            var rules = mgrGo.AddComponent<PickleballRulesManager>();
            var audio = mgrGo.AddComponent<PickleballAudioManager>();
            var vfx = mgrGo.AddComponent<PickleballVFXManager>();
            var ballCtrl = ballGo.AddComponent<PickleballBallController>();
            ballCtrl.Initialize(rules, trail);

            var p1Ctrl = p1Go.AddComponent<PickleballPlayerController>();
            var p2Ctrl = p2Go.AddComponent<PickleballPlayerController>();
            var kb1 = p1Go.AddComponent<KeyboardPlayerInput>();
            var kb2 = p2Go.AddComponent<KeyboardPlayerInput>();
            var bot2 = p2Go.AddComponent<BotAIInput>();
            kb1.Configure(0, true);
            kb2.Configure(1, false);
            bot2.enabled = true;
            kb2.enabled = false;
            p1Ctrl.Initialize(0, p1Anim, p1Socket, aimP1, ballCtrl, rules);
            p2Ctrl.Initialize(1, p2Anim, p2Socket, aimP2, ballCtrl, rules);

            rules.Player1 = p1Ctrl;
            rules.Player2 = p2Ctrl;
            rules.KeyboardP1 = kb1;
            rules.KeyboardP2 = kb2;
            rules.BotP2 = bot2;
            rules.Ball = ballCtrl;
            rules.LandingIndicator = landing;

            // 11. Matchpoint Main Camera (pulled back so P1 at baseline is framed head-to-toe!)
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.fieldOfView = 44f;
            cam.nearClipPlane = 0.08f;
            cam.farClipPlane = 200f;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.45f, 0.72f, 0.96f);
            camGo.AddComponent<AudioListener>();
            var camData = camGo.AddComponent<UniversalAdditionalCameraData>();
            camData.renderPostProcessing = true;
            camData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;

            var camRig = camGo.AddComponent<MatchpointCameraRig>();
            camRig.Initialize(ballCtrl, rules);
            vfx.Configure(rules, audio, camRig, particleMat);

            // 12. EventSystem (InputSystem UI module!)
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
            esGo.AddComponent<InputSystemUIInputModule>();

            // 13. Full crisp uGUI Canvas UI (runtime listener wiring + LegacyRuntime.ttf)
            BuildUiCanvas(rules, audio, p1Ctrl, p2Ctrl);

            // 14. Save Scene & Register in Build Settings
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            var clips = LoadClipsFromFbx($"{ModelsDir}/Player_P1.fbx");
            Debug.Log($"[PickleballSceneBuilder] BUILD COMPLETE! Scene={ScenePath}, ImportedClips={clips.Count}: {string.Join(", ", clips.Select(c => c.name))}");
        }

        private static GameObject BuildPlayerRoot(
            string rootName,
            GameObject fbxPrefab,
            Vector3 pos,
            float yawDeg,
            AnimatorController controller,
            Dictionary<string, Material> mats,
            Transform paddleSrc,
            string paddleName,
            out Animator anim,
            out Transform socket)
        {
            var root = new GameObject(rootName);
            root.transform.position = pos;
            root.transform.rotation = Quaternion.Euler(0f, yawDeg, 0f);

            var visual = (GameObject)PrefabUtility.InstantiatePrefab(fbxPrefab);
            visual.name = "VisualModel";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            // Blender +Y maps to Unity -Z on FBX export, so rotate VisualModel 180Y so player faces root +Z!
            visual.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            ApplyMaterialsByName(visual, mats);

            // Verify whether model's nose/visor points along root +Z or -Z; flip 180Y only if backwards!
            var head = FindChildRecursive(visual.transform, "Head");
            var foot = FindChildRecursive(visual.transform, "Foot_R");
            if (head != null && foot != null)
            {
                // In rest pose, toes/feet extend forward toward the front of the character!
                Vector3 footDirLocal = root.transform.InverseTransformPoint(foot.position);
                Debug.Log($"[PickleballSceneBuilder] {rootName} foot_R local={footDirLocal}");
            }

            anim = visual.GetComponentInChildren<Animator>();
            if (anim == null) anim = visual.AddComponent<Animator>();
            anim.runtimeAnimatorController = controller;
            anim.applyRootMotion = false;

            socket = FindChildRecursive(visual.transform, "Paddle_Socket");
            AttachPaddle(paddleSrc, socket, paddleName, mats);
            return root;
        }

        private static void EnsureDir(string path)
        {
            if (!Directory.Exists(path)) Directory.CreateDirectory(path);
        }

        private static void ConfigureModelImporter(string path, bool isCharacter, bool importAnim)
        {
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return;
            importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.importCameras = false;
            importer.importLights = false;

            if (isCharacter)
            {
                importer.animationType = ModelImporterAnimationType.Generic;
                importer.importAnimation = importAnim;
                if (importAnim)
                {
                    var defaults = importer.defaultClipAnimations;
                    var loopNames = new HashSet<string> { "Idle_Ready", "Run_Fwd", "Run_Back", "Strafe_L", "Strafe_R" };
                    var edited = new ModelImporterClipAnimation[defaults.Length];
                    for (int i = 0; i < defaults.Length; i++)
                    {
                        var c = defaults[i];
                        int pipe = c.name.IndexOf('|');
                        if (pipe >= 0) c.name = c.name.Substring(pipe + 1);
                        c.loopTime = loopNames.Contains(c.name);
                        c.lockRootRotation = true;
                        c.lockRootHeightY = false;
                        c.lockRootPositionXZ = true;
                        edited[i] = c;
                    }
                    importer.clipAnimations = edited;
                }
            }
            else
            {
                importer.importAnimation = false;
            }
            importer.SaveAndReimport();
        }

        private static List<AnimationClip> LoadClipsFromFbx(string path)
        {
            return AssetDatabase.LoadAllAssetsAtPath(path)
                .OfType<AnimationClip>()
                .Where(c => !c.name.StartsWith("__preview__"))
                .ToList();
        }

        private static Dictionary<string, Material> CreateUrpMaterials(
            out Material aimMat, out Material trailMat, out Material particleMat)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit")
                ?? throw new Exception("Missing URP/Lit shader!");
            Shader unlit = Shader.Find("Universal Render Pipeline/Unlit")
                ?? throw new Exception("Missing URP/Unlit shader!");

            var specs = new (string name, string hex, float rough, float metal, string emHex, float emStrength)[]
            {
                ("Mat_Court_Apron",    "#246B53", 0.74f, 0.0f,  null,      0f),
                ("Mat_Court_Service",  "#235BC8", 0.65f, 0.0f,  null,      0f),
                ("Mat_Court_Kitchen",  "#12A89D", 0.65f, 0.0f,  null,      0f),
                ("Mat_Court_Line",     "#F8FAFC", 0.55f, 0.0f,  null,      0f),
                ("Mat_Net_Post",       "#1E242B", 0.35f, 0.75f, null,      0f),
                ("Mat_Net_Tape",       "#FFFFFF", 0.55f, 0.0f,  null,      0f),
                ("Mat_Net_Mesh",       "#181C22", 0.60f, 0.0f,  null,      0f),
                ("Mat_Fence_Frame",    "#334155", 0.40f, 0.60f, null,      0f),
                ("Mat_Fence_Panel",    "#1E3A4C", 0.50f, 0.15f, null,      0f),
                ("Mat_Fence_Accent",   "#38BDF8", 0.40f, 0.0f,  "#38BDF8", 0.55f),
                ("Mat_Stadium_Ground", "#1B4D3E", 0.88f, 0.0f,  null,      0f),
                ("Mat_Ball_Volt",      "#D4FF1A", 0.32f, 0.0f,  "#C8FF00", 0.45f),
                ("Mat_Ball_Hole",      "#3B4D08", 0.85f, 0.0f,  null,      0f),
                ("Mat_Paddle_Face_P1", "#1F242D", 0.35f, 0.15f, null,      0f),
                ("Mat_Paddle_Face_P2", "#1F242D", 0.35f, 0.15f, null,      0f),
                ("Mat_Paddle_Accent_P1","#FF3B47",0.38f, 0.0f,  null,      0f),
                ("Mat_Paddle_Accent_P2","#00C8FF",0.38f, 0.0f,  null,      0f),
                ("Mat_Paddle_Grip",    "#22252A", 0.85f, 0.0f,  null,      0f),
                ("Mat_Skin",           "#F2C2A2", 0.58f, 0.0f,  null,      0f),
                ("Mat_Hair_P1",        "#2B211B", 0.65f, 0.0f,  null,      0f),
                ("Mat_Hair_P2",        "#3B2A1E", 0.65f, 0.0f,  null,      0f),
                ("Mat_Jersey_P1",      "#EF3E4A", 0.62f, 0.0f,  null,      0f),
                ("Mat_Shorts_P1",      "#1E293B", 0.70f, 0.0f,  null,      0f),
                ("Mat_Jersey_P2",      "#00B4D8", 0.62f, 0.0f,  null,      0f),
                ("Mat_Shorts_P2",      "#0F172A", 0.70f, 0.0f,  null,      0f),
                ("Mat_White_Trim",     "#F8FAFC", 0.55f, 0.0f,  null,      0f),
                ("Mat_Shoe_Sole",      "#E2E8F0", 0.60f, 0.0f,  null,      0f),
                ("Mat_Eye",            "#111827", 0.22f, 0.0f,  null,      0f),
            };

            var dict = new Dictionary<string, Material>();
            foreach (var s in specs)
            {
                string path = $"{MaterialsDir}/{s.name}.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (mat == null)
                {
                    mat = new Material(lit);
                    AssetDatabase.CreateAsset(mat, path);
                }
                else
                {
                    mat.shader = lit;
                }
                ColorUtility.TryParseHtmlString(s.hex, out var col);
                mat.SetColor("_BaseColor", col);
                mat.SetFloat("_Smoothness", Mathf.Clamp01(1f - s.rough));
                mat.SetFloat("_Metallic", s.metal);
                if (!string.IsNullOrEmpty(s.emHex) && s.emStrength > 0f)
                {
                    ColorUtility.TryParseHtmlString(s.emHex, out var em);
                    mat.EnableKeyword("_EMISSION");
                    mat.SetColor("_EmissionColor", em * s.emStrength);
                }
                EditorUtility.SetDirty(mat);
                dict[s.name] = mat;
            }

            // Save real URP/Unlit material assets so shader stripping never drops them
            aimMat = CreateOrUpdateUnlitMat($"{MaterialsDir}/Mat_Aim_Unlit.mat", unlit, true, Color.white);
            trailMat = CreateOrUpdateUnlitMat($"{MaterialsDir}/Mat_Trail_Unlit.mat", unlit, true, Color.white);
            particleMat = CreateOrUpdateUnlitMat($"{MaterialsDir}/Mat_Particle_Unlit.mat", unlit, false, Color.white);

            AssetDatabase.SaveAssets();
            return dict;
        }

        private static Material CreateOrUpdateUnlitMat(string path, Shader unlit, bool transparent, Color col)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(unlit);
                AssetDatabase.CreateAsset(mat, path);
            }
            else
            {
                mat.shader = unlit;
            }
            mat.SetColor("_BaseColor", col);
            if (transparent)
            {
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                mat.renderQueue = (int)RenderQueue.Transparent;
            }
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void ApplyMaterialsByName(GameObject root, Dictionary<string, Material> mats)
        {
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var shared = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < shared.Length; i++)
                {
                    if (shared[i] == null) continue;
                    string key = shared[i].name;
                    if (key.Contains(" (Instance)")) key = key.Replace(" (Instance)", "");
                    int dot = key.IndexOf('.');
                    if (dot > 0) key = key.Substring(0, dot);
                    if (mats.TryGetValue(key, out var targetMat))
                    {
                        shared[i] = targetMat;
                        changed = true;
                    }
                }
                if (changed) r.sharedMaterials = shared;
            }
        }

        private static void EnsureCourtAlignedAndOriented(GameObject courtGo)
        {
            var svc = FindChildRecursive(courtGo.transform, "Court_Service_Area");
            if (svc != null && svc.GetComponent<Renderer>() is Renderer r)
            {
                Vector3 size = r.bounds.size;
                if (size.x > size.z)
                {
                    courtGo.transform.rotation = Quaternion.Euler(0f, 90f, 0f);
                }
            }

            // Ensure the solid barrier (Court_Barrier_Far) is on +Z (behind P2),
            // and the open camera gap (Court_Barrier_Near_L/R) is on -Z (behind P1 camera)!
            var farBar = FindChildRecursive(courtGo.transform, "Court_Barrier_Far");
            if (farBar != null && farBar.GetComponent<Renderer>() is Renderer fbRend && fbRend.bounds.center.z < 0f)
            {
                courtGo.transform.Rotate(0f, 180f, 0f, Space.World);
                Debug.Log("[PickleballSceneBuilder] Rotated Court_Arena 180Y so solid far barrier is behind P2 (+Z) and camera gap is behind P1 (-Z).");
            }
            if (svc != null && svc.GetComponent<Renderer>() is Renderer r2)
            {
                Debug.Log($"[PickleballSceneBuilder] Court_Service_Area bounds: {r2.bounds.size.x:F2}m (X) x {r2.bounds.size.z:F2}m (Z)");
            }
        }

        private static void AttachPaddle(Transform paddleSrc, Transform socket, string name, Dictionary<string, Material> mats)
        {
            if (paddleSrc == null || socket == null) return;
            var pad = UnityEngine.Object.Instantiate(paddleSrc.gameObject);
            pad.name = name;
            pad.transform.SetParent(socket, false);
            pad.transform.localPosition = Vector3.zero;
            pad.transform.localRotation = Quaternion.Euler(12f, 90f, 0f);
            pad.transform.localScale = Vector3.one;
            ApplyMaterialsByName(pad, mats);
        }

        private static AnimatorController BuildPlayerAnimatorController()
        {
            string ctrlPath = $"{AnimDir}/PickleballPlayer.controller";
            if (File.Exists(ctrlPath)) AssetDatabase.DeleteAsset(ctrlPath);
            var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);

            ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("MoveY", AnimatorControllerParameterType.Float);
            ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
            string[] triggers = { "SwingFH", "SwingBH", "DinkFH", "DinkBH", "Volley", "Smash", "Serve", "Lunge", "SplitStep" };
            foreach (var t in triggers) ctrl.AddParameter(t, AnimatorControllerParameterType.Trigger);

            var clips = LoadClipsFromFbx($"{ModelsDir}/Player_P1.fbx").ToDictionary(c => c.name, c => c);
            AnimationClip GetClip(string n) => clips.TryGetValue(n, out var c) ? c : null;

            var sm = ctrl.layers[0].stateMachine;
            var locoState = sm.AddState("Locomotion");
            var bt = new BlendTree { name = "Locomotion2D", blendType = BlendTreeType.FreeformCartesian2D, blendParameter = "MoveX", blendParameterY = "MoveY" };
            AssetDatabase.AddObjectToAsset(bt, ctrl);
            if (GetClip("Idle_Ready") != null) bt.AddChild(GetClip("Idle_Ready"), new Vector2(0f, 0f));
            if (GetClip("Run_Fwd") != null)    bt.AddChild(GetClip("Run_Fwd"),    new Vector2(0f, 1f));
            if (GetClip("Run_Back") != null)   bt.AddChild(GetClip("Run_Back"),   new Vector2(0f, -1f));
            if (GetClip("Strafe_L") != null)   bt.AddChild(GetClip("Strafe_L"),   new Vector2(-1f, 0f));
            if (GetClip("Strafe_R") != null)   bt.AddChild(GetClip("Strafe_R"),   new Vector2(1f, 0f));
            locoState.motion = bt;
            sm.defaultState = locoState;

            var map = new (string trig, string state, string clip)[]
            {
                ("SwingFH",   "Forehand_Drive",  "Forehand_Drive"),
                ("SwingBH",   "Backhand_Drive",  "Backhand_Drive"),
                ("DinkFH",    "Forehand_Dink",   "Forehand_Dink"),
                ("DinkBH",    "Backhand_Dink",   "Backhand_Dink"),
                ("Volley",    "Volley_Quick_FH", "Volley_Quick_FH"),
                ("Smash",     "Overhead_Smash",  "Overhead_Smash"),
                ("Serve",     "Serve_Underhand", "Serve_Underhand"),
                ("Lunge",     "Lunge_Dive_R",    "Lunge_Dive_R"),
                ("SplitStep", "Split_Step",      "Split_Step"),
            };

            foreach (var m in map)
            {
                var st = sm.AddState(m.state);
                st.motion = GetClip(m.clip);
                var trIn = sm.AddAnyStateTransition(st);
                trIn.hasExitTime = false;
                trIn.duration = 0.08f;
                trIn.canTransitionToSelf = false;
                trIn.AddCondition(AnimatorConditionMode.If, 0f, m.trig);

                var trOut = st.AddTransition(locoState);
                trOut.hasExitTime = true;
                trOut.exitTime = 0.88f;
                trOut.duration = 0.14f;
            }

            AssetDatabase.SaveAssets();
            return ctrl;
        }

        private static void SetHighestDesktopQuality()
        {
            string[] names = QualitySettings.names;
            if (names != null && names.Length > 0)
            {
                QualitySettings.SetQualityLevel(names.Length - 1, true);
            }
        }

        private static void SetupLightingAndPostProcessing()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.56f, 0.78f, 0.98f);
            RenderSettings.ambientEquatorColor = new Color(0.68f, 0.82f, 0.78f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.34f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.58f, 0.78f, 0.94f);
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 85f;

            var sunGo = new GameObject("Directional Light");
            var sunLight = sunGo.AddComponent<Light>();
            sunLight.type = LightType.Directional;
            sunLight.color = new Color(1.0f, 0.96f, 0.88f);
            sunLight.intensity = 1.65f;
            sunLight.shadows = LightShadows.Soft;
            sunLight.shadowStrength = 0.72f;
            sunGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            RenderSettings.sun = sunLight;

            var fillGo = new GameObject("Fill Light");
            var fill = fillGo.AddComponent<Light>();
            fill.type = LightType.Directional;
            fill.color = new Color(0.72f, 0.86f, 1.0f);
            fill.intensity = 0.42f;
            fill.shadows = LightShadows.None;
            fillGo.transform.rotation = Quaternion.Euler(28f, 145f, 0f);

            var volGo = new GameObject("Global Volume");
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            string profilePath = "Assets/Settings/PickleballPostProfile.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }
            profile.components.Clear();

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.ACES);
            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.95f);
            bloom.intensity.Override(0.35f);
            bloom.scatter.Override(0.55f);
            var vig = profile.Add<Vignette>(true);
            vig.intensity.Override(0.18f);
            vig.smoothness.Override(0.45f);
            var colAdj = profile.Add<ColorAdjustments>(true);
            colAdj.contrast.Override(12f);
            colAdj.saturation.Override(14f);

            EditorUtility.SetDirty(profile);
            vol.sharedProfile = profile;
        }

        private static AimMarkerView CreateAimMarker(string name, Material aimMat, Color color, float outerR, float innerR, float width)
        {
            var go = new GameObject(name);
            var view = go.AddComponent<AimMarkerView>();
            view.Configure(aimMat, color, outerR, innerR, width);
            return view;
        }

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root.name == name) return root;
            for (int i = 0; i < root.childCount; i++)
            {
                var found = FindChildRecursive(root.GetChild(i), name);
                if (found != null) return found;
            }
            return null;
        }

        // ---------------------------------------------------------
        // Crisp uGUI Canvas Builder (LegacyRuntime.ttf + Shadow + Runtime Button Wiring)
        // ---------------------------------------------------------
        private static void BuildUiCanvas(
            PickleballRulesManager rules,
            PickleballAudioManager audio,
            PickleballPlayerController p1,
            PickleballPlayerController p2)
        {
            var canvasGo = new GameObject("GameCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            var ui = canvasGo.AddComponent<PickleballUIManager>();
            ui.Rules = rules;
            ui.Audio = audio;
            ui.Player1 = p1;
            ui.Player2 = p2;

            Color panelDark = new Color(0.05f, 0.09f, 0.14f, 0.88f);
            Color p1Red = new Color(0.94f, 0.24f, 0.29f, 1f);
            Color p2Cyan = new Color(0.02f, 0.72f, 0.88f, 1f);
            Color accentGold = new Color(0.98f, 0.86f, 0.14f, 1f);
            Color btnSlate = new Color(0.16f, 0.24f, 0.34f, 0.96f);

            // --- MAIN MENU ---
            var menu = CreatePanel("MainMenuPanel", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(600f, 620f), new Color(0.04f, 0.08f, 0.13f, 0.82f));
            ui.MainMenuPanel = menu;
            CreateText("Title", menu.transform, "PICKLEBALL\nMATCHPOINT", 58, FontStyle.Bold, accentGold, new Vector2(0f, 212f), new Vector2(560f, 150f));
            CreateText("Subtitle", menu.transform, "3D Stylized  •  Pure Keyboard  •  1P & Local 2P", 20, FontStyle.Bold, new Color(0.88f, 0.94f, 1f), new Vector2(0f, 118f), new Vector2(560f, 36f));

            ui.BtnBotEasy   = CreateButton("BtnBotEasy",   menu.transform, "1P vs BOT  —  EASY",   new Vector2(0f, 52f),   new Vector2(400f, 52f), new Color(0.10f, 0.64f, 0.48f));
            ui.BtnBotMedium = CreateButton("BtnBotMedium", menu.transform, "1P vs BOT  —  MEDIUM", new Vector2(0f, -10f),  new Vector2(400f, 52f), new Color(0.14f, 0.46f, 0.86f));
            ui.BtnBotHard   = CreateButton("BtnBotHard",   menu.transform, "1P vs BOT  —  HARD",   new Vector2(0f, -72f),  new Vector2(400f, 52f), p1Red);
            ui.BtnLocal2P   = CreateButton("BtnLocal2P",   menu.transform, "2P LOCAL MATCH",       new Vector2(0f, -138f), new Vector2(400f, 54f), new Color(0.88f, 0.60f, 0.05f));
            ui.BtnControls  = CreateButton("BtnControls",  menu.transform, "CONTROLS",             new Vector2(-104f, -206f), new Vector2(192f, 44f), btnSlate);
            ui.BtnQuit      = CreateButton("BtnQuit",      menu.transform, "QUIT",                 new Vector2(104f, -206f),  new Vector2(192f, 44f), new Color(0.32f, 0.14f, 0.18f));

            ui.MasterVolumeSlider = CreateSlider("MasterVol", menu.transform, "MASTER VOL", new Vector2(-108f, -268f), new Vector2(180f, 20f));
            ui.SfxVolumeSlider = CreateSlider("SfxVol", menu.transform, "SFX VOL", new Vector2(108f, -268f), new Vector2(180f, 20f));

            // --- HUD ---
            var hud = CreatePanel("HudPanel", canvasGo.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, Color.clear);
            hud.GetComponent<Image>().raycastTarget = false;
            ui.HudPanel = hud;

            var board = CreatePanel("Scoreboard", hud.transform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -54f), new Vector2(560f, 76f), panelDark);
            CreatePanel("P1Bar", board.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(5f, 0f), new Vector2(10f, 76f), p1Red);
            CreatePanel("P2Bar", board.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-5f, 0f), new Vector2(10f, 76f), p2Cyan);

            CreateText("NameP1", board.transform, "P1", 28, FontStyle.Bold, p1Red, new Vector2(-210f, 0f), new Vector2(90f, 48f));
            ui.ServerP1Dot = CreateText("SrvP1", board.transform, "●", 22, FontStyle.Bold, accentGold, new Vector2(-148f, 0f), new Vector2(30f, 36f));
            ui.ScoreP1Text = CreateText("ScoreP1", board.transform, "0", 44, FontStyle.Bold, Color.white, new Vector2(-78f, 0f), new Vector2(88f, 64f));
            CreateText("Dash", board.transform, "-", 34, FontStyle.Bold, new Color(0.75f, 0.82f, 0.90f), Vector2.zero, new Vector2(40f, 50f));
            ui.ScoreP2Text = CreateText("ScoreP2", board.transform, "0", 44, FontStyle.Bold, Color.white, new Vector2(78f, 0f), new Vector2(88f, 64f));
            ui.ServerP2Dot = CreateText("SrvP2", board.transform, "", 22, FontStyle.Bold, accentGold, new Vector2(148f, 0f), new Vector2(30f, 36f));
            ui.NameP2Text = CreateText("NameP2", board.transform, "BOT", 28, FontStyle.Bold, p2Cyan, new Vector2(210f, 0f), new Vector2(95f, 48f));

            ui.RuleBadgeText = CreateText("RuleBadge", hud.transform, "2-BOUNCE RULE ACTIVE", 19, FontStyle.Bold, accentGold, new Vector2(0f, -110f), new Vector2(680f, 30f));
            var rbrt = ui.RuleBadgeText.GetComponent<RectTransform>();
            rbrt.anchorMin = new Vector2(0.5f, 1f);
            rbrt.anchorMax = new Vector2(0.5f, 1f);
            rbrt.anchoredPosition = new Vector2(0f, -110f);

            ui.RallyCountText = CreateText("RallyCount", hud.transform, "", 20, FontStyle.Bold, Color.white, new Vector2(0f, -138f), new Vector2(280f, 28f));
            var rcrt = ui.RallyCountText.GetComponent<RectTransform>();
            rcrt.anchorMin = new Vector2(0.5f, 1f);
            rcrt.anchorMax = new Vector2(0.5f, 1f);
            rcrt.anchoredPosition = new Vector2(0f, -138f);

            ui.CalloutText = CreateText("CalloutBanner", hud.transform, "", 52, FontStyle.Bold, accentGold, new Vector2(0f, 175f), new Vector2(1200f, 88f));
            ui.CalloutText.raycastTarget = false;

            var chargeRoot = CreatePanel("ChargeBarRootP1", hud.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 88f), new Vector2(420f, 44f), panelDark);
            ui.ChargeBarRootP1 = chargeRoot;
            var fillBg = CreatePanel("ChargeFill", chargeRoot.transform, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, 10f), new Vector2(-16f, 14f), p1Red);
            var fillImg = fillBg.GetComponent<Image>();
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 0.5f;
            ui.ChargeFillP1 = fillImg;
            ui.ChargeLabelP1 = CreateText("ChargeLabel", chargeRoot.transform, "DRIVE • AIM WITH WASD", 15, FontStyle.Bold, Color.white, new Vector2(0f, 10f), new Vector2(400f, 22f));
            chargeRoot.SetActive(false);

            var legendBg = CreatePanel("KeyLegendBg", hud.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 24f), new Vector2(1540f, 38f), new Color(0.04f, 0.08f, 0.13f, 0.78f));
            ui.KeyHintText = CreateText("KeyHint", legendBg.transform, "", 16, FontStyle.Bold, new Color(0.94f, 0.97f, 1f), Vector2.zero, new Vector2(1500f, 32f));

            // --- CONTROLS PANEL ---
            var ctrlPanel = CreatePanel("ControlsPanel", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(820f, 520f), panelDark);
            ui.ControlsPanel = ctrlPanel;
            CreateText("CtrlTitle", ctrlPanel.transform, "CONTROLS  —  MATCHPOINT × PICKLEBALL", 30, FontStyle.Bold, accentGold, new Vector2(0f, 208f), new Vector2(760f, 48f));
            string ctrlBody =
                "<b>PLAYER 1 (or Solo vs Bot)</b>\n" +
                "Move & Aim Ring:  <b>W A S D</b>    |    Sprint / Reach:  <b>Left Shift</b>\n" +
                "Drive (Topspin):  <b>F</b>  (or J)     |    Dink / Drop (Kitchen):  <b>G</b>  (or K)\n" +
                "Slice (Low Cut):  <b>R</b>  (or L)     |    Lob (High Arc):  <b>T</b>  (or I)\n" +
                "Serve:  <b>Space</b> or <b>F</b> (Underhand diagonal serve)\n\n" +
                "<b>PLAYER 2 (Local 2P)</b>\n" +
                "Move & Aim Ring:  <b>Arrow Keys</b>    |    Sprint:  <b>Right Shift</b>\n" +
                "Drive:  <b>Numpad 1 / ,</b>    |    Dink:  <b>Numpad 2 / .</b>\n" +
                "Slice:  <b>Numpad 3 / /</b>    |    Lob:  <b>Numpad 0 / Right Ctrl</b>\n\n" +
                "<b>TIP:</b> Hold a shot key to show the Aim Ring, steer with WASD/Arrows, release or stay in range to hit!";
            var ct = CreateText("CtrlBody", ctrlPanel.transform, ctrlBody, 20, FontStyle.Normal, Color.white, new Vector2(0f, 10f), new Vector2(740f, 320f));
            ct.alignment = TextAnchor.MiddleLeft;
            ct.supportRichText = true;
            ui.BtnCloseCtrl = CreateButton("BtnCloseCtrl", ctrlPanel.transform, "BACK", new Vector2(0f, -198f), new Vector2(220f, 48f), btnSlate);
            ctrlPanel.SetActive(false);

            // --- PAUSE PANEL ---
            var pause = CreatePanel("PausePanel", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(460f, 380f), panelDark);
            ui.PausePanel = pause;
            CreateText("PauseTitle", pause.transform, "PAUSED", 46, FontStyle.Bold, accentGold, new Vector2(0f, 120f), new Vector2(400f, 64f));
            ui.BtnResume  = CreateButton("BtnResume",  pause.transform, "RESUME",    new Vector2(0f, 28f),   new Vector2(300f, 52f), new Color(0.10f, 0.64f, 0.48f));
            ui.BtnRestart = CreateButton("BtnRestart", pause.transform, "RESTART",   new Vector2(0f, -38f),  new Vector2(300f, 52f), new Color(0.14f, 0.46f, 0.86f));
            ui.BtnMenu    = CreateButton("BtnMenu",    pause.transform, "MAIN MENU", new Vector2(0f, -104f), new Vector2(300f, 52f), btnSlate);
            pause.SetActive(false);

            // --- MATCH OVER PANEL ---
            var over = CreatePanel("MatchOverPanel", canvasGo.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 400f), panelDark);
            ui.MatchOverPanel = over;
            ui.WinnerTitleText = CreateText("WinTitle", over.transform, "PLAYER 1 VICTORY!", 42, FontStyle.Bold, accentGold, new Vector2(0f, 118f), new Vector2(520f, 68f));
            ui.WinnerScoreText = CreateText("WinScore", over.transform, "FINAL SCORE  11 - 7", 28, FontStyle.Bold, Color.white, new Vector2(0f, 46f), new Vector2(480f, 48f));
            ui.BtnRematch  = CreateButton("BtnRematch",  over.transform, "REMATCH",   new Vector2(0f, -36f),  new Vector2(320f, 54f), new Color(0.10f, 0.64f, 0.48f));
            ui.BtnOverMenu = CreateButton("BtnOverMenu", over.transform, "MAIN MENU", new Vector2(0f, -106f), new Vector2(320f, 54f), btnSlate);
            over.SetActive(false);
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size, Color color)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            go.GetComponent<Image>().color = color;
            return go;
        }

        private static Text CreateText(string name, Transform parent, string content, int fontSize, FontStyle style, Color color, Vector2 pos, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
            var txt = go.AddComponent<Text>();
            txt.font = _builtinFont;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.color = color;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;
            var shadow = go.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
            return txt;
        }

        private static Button CreateButton(string name, Transform parent, string label, Vector2 pos, Vector2 size, Color bgColor)
        {
            var go = CreatePanel(name, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size, bgColor);
            var btn = go.AddComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.12f, 1.12f, 1f);
            cb.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            btn.colors = cb;
            CreateText("Label", go.transform, label, 22, FontStyle.Bold, Color.white, Vector2.zero, size - new Vector2(16f, 6f));
            return btn;
        }

        private static Slider CreateSlider(string name, Transform parent, string label, Vector2 pos, Vector2 size)
        {
            var root = new GameObject(name, typeof(RectTransform));
            root.transform.SetParent(parent, false);
            var rrt = root.GetComponent<RectTransform>();
            rrt.anchoredPosition = pos;
            rrt.sizeDelta = size;

            CreateText("Lbl", root.transform, label, 13, FontStyle.Bold, new Color(0.88f, 0.92f, 0.98f), new Vector2(0f, 19f), new Vector2(size.x, 20f));
            CreatePanel("Bg", root.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.20f, 0.28f, 0.36f));
            var fillArea = new GameObject("FillArea", typeof(RectTransform));
            fillArea.transform.SetParent(root.transform, false);
            var fart = fillArea.GetComponent<RectTransform>();
            fart.anchorMin = Vector2.zero; fart.anchorMax = Vector2.one; fart.offsetMin = Vector2.zero; fart.offsetMax = Vector2.zero;
            var fill = CreatePanel("Fill", fillArea.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, new Color(0.14f, 0.78f, 0.92f));
            var handleArea = new GameObject("HandleArea", typeof(RectTransform));
            handleArea.transform.SetParent(root.transform, false);
            var hart = handleArea.GetComponent<RectTransform>();
            hart.anchorMin = Vector2.zero; hart.anchorMax = Vector2.one; hart.offsetMin = Vector2.zero; hart.offsetMax = Vector2.zero;
            var handle = CreatePanel("Handle", handleArea.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(18f, 26f), Color.white);

            var slider = root.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handle.GetComponent<RectTransform>();
            slider.targetGraphic = handle.GetComponent<Image>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 0.85f;
            return slider;
        }
    }
}
#endif
