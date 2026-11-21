#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using AuraCity.Core;
using AuraCity.Data;
using AuraCity.Gameplay;
using AuraCity.Systems;
using AuraCity.UI;

namespace AuraCity.Editor
{
    /// <summary>
    /// Idempotent Unity Editor setup command for Sheru Bhai: AURA CITY.
    /// Menu: Tools > Aura City > Build Prototype
    /// Creates/updates materials, ScriptableObjects, prefabs, the full Mohalla scene,
    /// and Build Settings entry inside Assets/AuraCity/ without duplicating assets or touching unrelated scenes.
    /// </summary>
    public static class AuraCityPrototypeBuilder
    {
        private const string RootFolder = "Assets/AuraCity";
        private const string MaterialsFolder = RootFolder + "/Materials";
        private const string PrefabsFolder = RootFolder + "/Prefabs";
        private const string DataFolder = RootFolder + "/ScriptableObjects";
        private const string ScenesFolder = RootFolder + "/Scenes";
        private const string MainScenePath = ScenesFolder + "/AuraCity_Mohalla.unity";

        [MenuItem("Tools/Aura City/Build Prototype")]
        public static void BuildPrototype()
        {
            EnsureFolders();
            EnsureTags();

            var mats = BuildMaterials();
            var missionConfig = BuildOrUpdateMissionConfig();
            var powerConfig = BuildOrUpdatePowerConfig();
            var rankTrack = BuildOrUpdateRankTrack();
            var catalog = BuildOrUpdateCosmeticCatalog();

            GameObject tiffinPrefab = BuildOrUpdateTiffinPrefab(mats["Steel"]);
            GameObject spoonPrefab = BuildOrUpdateSpoonPrefab(mats["Steel"]);

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            BuildLighting();

            // Core Managers
            var managersRoot = new GameObject("_Managers");
            var inputReader = managersRoot.AddComponent<AuraCityInputReader>();
            var audioManager = managersRoot.AddComponent<AuraAudioManager>();
            var scoringSystem = managersRoot.AddComponent<AuraScoringSystem>();
            scoringSystem.powerConfig = powerConfig;
            var tadbanController = managersRoot.AddComponent<TadbanController>();
            tadbanController.powerConfig = powerConfig;
            tadbanController.scoringSystem = scoringSystem;
            tadbanController.steelTiffinPrefab = tiffinPrefab;
            tadbanController.steelSpoonPrefab = spoonPrefab;

            var cosmeticApplier = managersRoot.AddComponent<CosmeticApplier>();
            cosmeticApplier.catalog = catalog;
            cosmeticApplier.rankTrack = rankTrack;

            var gameManager = managersRoot.AddComponent<AuraCityGameManager>();
            gameManager.missionConfig = missionConfig;
            gameManager.rankTrack = rankTrack;
            gameManager.scoringSystem = scoringSystem;
            gameManager.tadbanController = tadbanController;
            gameManager.cosmeticApplier = cosmeticApplier;

            // World Geometry: Mohalla Loop, Garage Courtyard, Chai Stall, Market, Sharp Turn, Ramp, Shortcut Alley
            var worldRoot = new GameObject("_MohallaWorld");
            BuildGroundAndLoop(worldRoot.transform, mats);
            Transform courtyardCenter = BuildGarageCourtyard(worldRoot.transform, mats);
            ChaiStallZone chaiStall = BuildChaiStall(worldRoot.transform, mats);
            BuildMarketStorefrontsAndPennants(worldRoot.transform, mats);
            BuildSharpTurnLandmarks(worldRoot.transform, mats);
            BuildOptionalRamp(worldRoot.transform, mats);
            BuildShortcutAlley(worldRoot.transform, mats);

            List<HazardObject> hazards = BuildHazards(worldRoot.transform, mats);
            List<NpcCrowdReactor> npcs = BuildCrowdNPCs(worldRoot.transform, mats);
            List<Transform> waypoints = BuildLoopWaypoints(worldRoot.transform);
            List<Transform> checkpoints = BuildRoadCheckpoints(worldRoot.transform, waypoints);

            // Spawn Points
            var spawnsRoot = new GameObject("_Spawns");
            Transform sheruGarageSpawn = CreateSpawn(spawnsRoot.transform, "SheruGarageSpawn", new Vector3(-34f, 0f, -31f), Quaternion.Euler(0f, 35f, 0f));
            Transform scootyGarageSpawn = CreateSpawn(spawnsRoot.transform, "ScootyGarageSpawn", new Vector3(-28f, 0.35f, -26f), Quaternion.Euler(0f, 75f, 0f));
            Transform scootyChaseStart = CreateSpawn(spawnsRoot.transform, "ScootyChaseStart", new Vector3(-16f, 0.35f, -28f), Quaternion.Euler(0f, 90f, 0f));

            // Characters & Vehicles
            SheruCharacterController sheruOnFoot = BuildSheruOnFoot(sheruGarageSpawn.position, sheruGarageSpawn.rotation, mats, cosmeticApplier);
            ScootyController scooty = BuildPinkScooty(scootyGarageSpawn.position, scootyGarageSpawn.rotation, mats, cosmeticApplier, checkpoints, out GameObject magnetVfx);
            RivalVanAI rivalVan = BuildRivalVan(new Vector3(4f, 0.2f, -28f), Quaternion.Euler(0f, 90f, 0f), mats, missionConfig, waypoints);

            sheruOnFoot.scootyTarget = scooty.transform;
            sheruOnFoot.courtyardCenter = courtyardCenter;

            // Main Camera
            var camGo = new GameObject("Main Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.fieldOfView = 60f;
            cam.nearClipPlane = 0.2f;
            cam.farClipPlane = 300f;
            camGo.AddComponent<AudioListener>();
            var followCam = camGo.AddComponent<AuraFollowCamera>();
            followCam.onFootTarget = sheruOnFoot.transform;
            followCam.scootyTarget = scooty.transform;
            followCam.scootyController = scooty;

            // Wire GameManager & Tadban
            tadbanController.scooty = scooty;
            tadbanController.rivalVan = rivalVan;
            tadbanController.chaiStall = chaiStall;
            tadbanController.followCamera = followCam;
            tadbanController.magnetBurstVfx = magnetVfx;

            gameManager.sheruOnFoot = sheruOnFoot;
            gameManager.scooty = scooty;
            gameManager.followCamera = followCam;
            gameManager.rivalVan = rivalVan;
            gameManager.chaiStall = chaiStall;
            gameManager.checkpointTracker = scooty.GetComponent<CheckpointTracker>();
            gameManager.sheruGarageSpawn = sheruGarageSpawn;
            gameManager.scootyGarageSpawn = scootyGarageSpawn;
            gameManager.scootyChaseStart = scootyChaseStart;
            gameManager.hazards = hazards;
            gameManager.npcCrowd = npcs;

            // Build Safe-Area UI & Multi-Touch Controls
            BuildUI(gameManager, scoringSystem, tadbanController, cosmeticApplier, catalog, rankTrack, scooty, rivalVan, chaiStall, sheruOnFoot);

            // Save Scene & Register in Build Settings idempotently
            EditorSceneManager.SaveScene(scene, MainScenePath);
            RegisterSceneInBuildSettings(MainScenePath);

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log($"[AuraCity] Prototype built cleanly at {MainScenePath}. Press Play to start!");
        }

        public static void BuildPrototypeBatchmode()
        {
            BuildPrototype();
            EditorApplication.Exit(0);
        }

        public static void BuildAndroidCI()
        {
            BuildPrototype();
            string apkPath = "build/Android/SheruBhai_AuraCity_Dev.apk";
            string[] args = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < args.Length - 1; i++)
            {
                if (args[i] == "-customBuildPath" && !string.IsNullOrEmpty(args[i + 1]))
                {
                    apkPath = args[i + 1];
                    break;
                }
            }
            if (!apkPath.EndsWith(".apk", System.StringComparison.OrdinalIgnoreCase))
                apkPath = Path.Combine(apkPath, "SheruBhai_AuraCity_Dev.apk");

            string dir = Path.GetDirectoryName(apkPath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                Directory.CreateDirectory(dir);

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.AllowDebugging
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[AuraCity CI] Android Build result: {report.summary.result} -> {apkPath}");
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }

        [MenuItem("Tools/Aura City/Build Android Dev APK")]
        public static void BuildAndroidDevApk()
        {
            BuildPrototype();
            string outDir = "Builds/Android";
            if (!Directory.Exists(outDir)) Directory.CreateDirectory(outDir);
            string apkPath = Path.Combine(outDir, "SheruBhai_AuraCity_Dev.apk");

            var options = new BuildPlayerOptions
            {
                scenes = new[] { MainScenePath },
                locationPathName = apkPath,
                target = BuildTarget.Android,
                options = BuildOptions.Development | BuildOptions.AllowDebugging
            };

            var report = BuildPipeline.BuildPlayer(options);
            Debug.Log($"[AuraCity] Android Dev Build result: {report.summary.result} -> {apkPath}");
        }

        private static void EnsureFolders()
        {
            string[] folders = { RootFolder, MaterialsFolder, PrefabsFolder, DataFolder, ScenesFolder };
            foreach (string f in folders)
            {
                if (!AssetDatabase.IsValidFolder(f))
                {
                    string parent = Path.GetDirectoryName(f).Replace("\\", "/");
                    string name = Path.GetFileName(f);
                    AssetDatabase.CreateFolder(parent, name);
                }
            }
        }

        private static void EnsureTags()
        {
            string[] requiredTags = { "Hazard", "Ramp", "ChaiStall", "RivalVan", "Scooty", "NPC" };
            var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
            SerializedProperty tagsProp = tagManager.FindProperty("tags");
            foreach (string t in requiredTags)
            {
                bool exists = false;
                for (int i = 0; i < tagsProp.arraySize; i++)
                {
                    if (tagsProp.GetArrayElementAtIndex(i).stringValue == t) { exists = true; break; }
                }
                if (!exists)
                {
                    int idx = tagsProp.arraySize;
                    tagsProp.InsertArrayElementAtIndex(idx);
                    tagsProp.GetArrayElementAtIndex(idx).stringValue = t;
                }
            }
            tagManager.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Dictionary<string, Material> BuildMaterials()
        {
            var dict = new Dictionary<string, Material>();
            dict["Asphalt"] = GetOrCreateMaterial("Mat_Asphalt", new Color(0.18f, 0.19f, 0.22f), 0f, 0.25f);
            dict["LaneLine"] = GetOrCreateMaterial("Mat_LaneLine", new Color(0.98f, 0.86f, 0.22f), 0f, 0.2f);
            dict["Ground"] = GetOrCreateMaterial("Mat_Ground", new Color(0.84f, 0.72f, 0.56f), 0f, 0.15f);
            dict["Sidewalk"] = GetOrCreateMaterial("Mat_Sidewalk", new Color(0.76f, 0.71f, 0.64f), 0f, 0.2f);
            dict["SheruSuit"] = GetOrCreateMaterial("Mat_SheruSuit", new Color(0.45f, 0.14f, 0.66f), 0.1f, 0.55f);
            dict["LionFur"] = GetOrCreateMaterial("Mat_LionFur", new Color(0.88f, 0.64f, 0.28f), 0f, 0.3f);
            dict["LionMane"] = GetOrCreateMaterial("Mat_LionMane", new Color(0.55f, 0.26f, 0.08f), 0f, 0.25f);
            dict["Gold"] = GetOrCreateMaterial("Mat_Gold", new Color(1f, 0.82f, 0.18f), 0.85f, 0.82f);
            dict["Helmet"] = GetOrCreateMaterial("Mat_Helmet", new Color(0.96f, 0.96f, 0.98f), 0.2f, 0.85f);
            dict["ScootyPink"] = GetOrCreateMaterial("Mat_ScootyPink", new Color(0.98f, 0.34f, 0.64f), 0.2f, 0.78f);
            dict["Tire"] = GetOrCreateMaterial("Mat_Tire", new Color(0.1f, 0.1f, 0.12f), 0f, 0.3f);
            dict["Steel"] = GetOrCreateMaterial("Mat_Steel", new Color(0.78f, 0.82f, 0.86f), 0.88f, 0.86f);
            dict["VanBody"] = GetOrCreateMaterial("Mat_VanBody", new Color(0.08f, 0.62f, 0.68f), 0.2f, 0.6f);
            dict["VanStripe"] = GetOrCreateMaterial("Mat_VanStripe", new Color(1f, 0.76f, 0.12f), 0.1f, 0.5f);
            dict["MonkeyFur"] = GetOrCreateMaterial("Mat_MonkeyFur", new Color(0.44f, 0.26f, 0.14f), 0f, 0.25f);
            dict["SamosaCrate"] = GetOrCreateMaterial("Mat_SamosaCrate", new Color(0.94f, 0.52f, 0.12f), 0.05f, 0.4f);
            dict["ChaiAwning"] = GetOrCreateMaterial("Mat_ChaiAwning", new Color(0.92f, 0.24f, 0.16f), 0f, 0.35f);
            dict["DeliveryGlow"] = GetOrCreateMaterial("Mat_DeliveryGlow", new Color(0.2f, 0.92f, 0.42f), 0.1f, 0.7f);
            dict["ShopWarm1"] = GetOrCreateMaterial("Mat_ShopSaffron", new Color(0.95f, 0.62f, 0.24f), 0f, 0.25f);
            dict["ShopWarm2"] = GetOrCreateMaterial("Mat_ShopTerracotta", new Color(0.84f, 0.38f, 0.28f), 0f, 0.25f);
            dict["ShopWarm3"] = GetOrCreateMaterial("Mat_ShopTeal", new Color(0.22f, 0.66f, 0.68f), 0f, 0.25f);
            dict["ShopWarm4"] = GetOrCreateMaterial("Mat_ShopMarigold", new Color(0.96f, 0.78f, 0.22f), 0f, 0.25f);
            dict["CrateHazard"] = GetOrCreateMaterial("Mat_CrateHazard", new Color(0.76f, 0.46f, 0.2f), 0f, 0.3f);
            dict["Puddle"] = GetOrCreateMaterial("Mat_Puddle", new Color(0.18f, 0.52f, 0.85f), 0.2f, 0.92f);
            dict["Ramp"] = GetOrCreateMaterial("Mat_Ramp", new Color(1f, 0.72f, 0.1f), 0.1f, 0.45f);
            dict["DarkWood"] = GetOrCreateMaterial("Mat_DarkWood", new Color(0.32f, 0.2f, 0.12f), 0f, 0.3f);
            return dict;
        }

        private static Material GetOrCreateMaterial(string name, Color color, float metallic, float smoothness)
        {
            string path = $"{MaterialsFolder}/{name}.mat";
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (mat == null)
            {
                mat = new Material(shader);
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (shader != null)
            {
                mat.shader = shader;
            }
            mat.SetColor("_BaseColor", color);
            mat.SetColor("_Color", color);
            mat.SetFloat("_Metallic", metallic);
            mat.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static MissionConfig BuildOrUpdateMissionConfig()
        {
            string path = $"{DataFolder}/Mission_MohallaSamosaChase.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<MissionConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<MissionConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            cfg.missionId = "mohalla_samosa_chase";
            cfg.displayName = "Mohalla Samosa Chase";
            cfg.countdownSeconds = 3f;
            cfg.timeLimitSeconds = 60f;
            cfg.vanBaseSpeed = 14.2f;
            cfg.vanCornerSpeed = 9.2f;
            cfg.reclaimDistance = 8.2f;
            cfg.reclaimDuration = 1.45f;
            cfg.basePaisaReward = 200;
            cfg.maxStylePaisaBonus = 150;
            cfg.completionAuraBonus = 120;
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static PowerConfig BuildOrUpdatePowerConfig()
        {
            string path = $"{DataFolder}/Power_TadbanMode.asset";
            var cfg = AssetDatabase.LoadAssetAtPath<PowerConfig>(path);
            if (cfg == null)
            {
                cfg = ScriptableObject.CreateInstance<PowerConfig>();
                AssetDatabase.CreateAsset(cfg, path);
            }
            EditorUtility.SetDirty(cfg);
            return cfg;
        }

        private static AuraRankTrack BuildOrUpdateRankTrack()
        {
            string path = $"{DataFolder}/AuraRankTrack_Default.asset";
            var track = AssetDatabase.LoadAssetAtPath<AuraRankTrack>(path);
            if (track == null)
            {
                track = ScriptableObject.CreateInstance<AuraRankTrack>();
                AssetDatabase.CreateAsset(track, path);
            }
            EditorUtility.SetDirty(track);
            return track;
        }

        private static CosmeticCatalog BuildOrUpdateCosmeticCatalog()
        {
            string path = $"{DataFolder}/CosmeticCatalog_Default.asset";
            var cat = AssetDatabase.LoadAssetAtPath<CosmeticCatalog>(path);
            if (cat == null)
            {
                cat = ScriptableObject.CreateInstance<CosmeticCatalog>();
                AssetDatabase.CreateAsset(cat, path);
            }
            cat.items = new List<CosmeticItem>
            {
                new CosmeticItem
                {
                    id = "suit_royal_purple",
                    displayName = "Royal Purple Boss",
                    slot = CosmeticSlot.SuitColor,
                    paisaCost = 0,
                    unlockedByDefault = true,
                    primaryColor = new Color(0.45f, 0.14f, 0.66f),
                    metallic = 0.1f,
                    smoothness = 0.55f
                },
                new CosmeticItem
                {
                    id = "suit_saffron_maharaja",
                    displayName = "Saffron Maharaja",
                    slot = CosmeticSlot.SuitColor,
                    paisaCost = 150,
                    unlockedByDefault = false,
                    primaryColor = new Color(0.95f, 0.44f, 0.08f),
                    metallic = 0.15f,
                    smoothness = 0.65f
                },
                new CosmeticItem
                {
                    id = "suit_emerald_don",
                    displayName = "Emerald Don",
                    slot = CosmeticSlot.SuitColor,
                    paisaCost = 250,
                    unlockedByDefault = false,
                    primaryColor = new Color(0.08f, 0.62f, 0.42f),
                    metallic = 0.2f,
                    smoothness = 0.68f
                },
                new CosmeticItem
                {
                    id = "scooty_bubblegum_pink",
                    displayName = "Bubblegum Pink",
                    slot = CosmeticSlot.ScootyPaint,
                    paisaCost = 0,
                    unlockedByDefault = true,
                    primaryColor = new Color(0.98f, 0.34f, 0.64f),
                    metallic = 0.2f,
                    smoothness = 0.78f
                },
                new CosmeticItem
                {
                    id = "scooty_electric_cyan",
                    displayName = "Electric Cyan Turbo",
                    slot = CosmeticSlot.ScootyPaint,
                    paisaCost = 150,
                    unlockedByDefault = false,
                    primaryColor = new Color(0.1f, 0.82f, 0.92f),
                    metallic = 0.35f,
                    smoothness = 0.85f
                },
                new CosmeticItem
                {
                    id = "scooty_gold_bling",
                    displayName = "24K Mohalla Gold",
                    slot = CosmeticSlot.ScootyPaint,
                    paisaCost = 250,
                    unlockedByDefault = false,
                    primaryColor = new Color(1f, 0.82f, 0.18f),
                    metallic = 0.78f,
                    smoothness = 0.9f
                }
            };
            EditorUtility.SetDirty(cat);
            return cat;
        }

        private static GameObject BuildOrUpdateTiffinPrefab(Material steelMat)
        {
            string path = $"{PrefabsFolder}/SteelTiffin.prefab";
            var root = new GameObject("SteelTiffin");
            for (int tier = 0; tier < 3; tier++)
            {
                var cyl = CreatePrim(PrimitiveType.Cylinder, root.transform, $"Tier_{tier}", new Vector3(0f, tier * 0.22f, 0f), new Vector3(0.36f, 0.1f, 0.36f), steelMat, false);
                UnityEngine.Object.DestroyImmediate(cyl.GetComponent<Collider>());
            }
            var handle = CreatePrim(PrimitiveType.Cube, root.transform, "Handle", new Vector3(0f, 0.62f, 0f), new Vector3(0.42f, 0.04f, 0.05f), steelMat, false);
            UnityEngine.Object.DestroyImmediate(handle.GetComponent<Collider>());

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static GameObject BuildOrUpdateSpoonPrefab(Material steelMat)
        {
            string path = $"{PrefabsFolder}/SteelSpoon.prefab";
            var root = new GameObject("SteelSpoon");
            var handle = CreatePrim(PrimitiveType.Cube, root.transform, "Handle", Vector3.zero, new Vector3(0.05f, 0.02f, 0.36f), steelMat, false);
            UnityEngine.Object.DestroyImmediate(handle.GetComponent<Collider>());
            var bowl = CreatePrim(PrimitiveType.Sphere, root.transform, "Bowl", new Vector3(0f, 0f, 0.22f), new Vector3(0.12f, 0.04f, 0.16f), steelMat, false);
            UnityEngine.Object.DestroyImmediate(bowl.GetComponent<Collider>());

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return prefab;
        }

        private static void BuildLighting()
        {
            var sunGo = new GameObject("Directional Light");
            var light = sunGo.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.92f, 0.78f);
            light.intensity = 1.25f;
            light.shadows = LightShadows.Soft;
            sunGo.transform.rotation = Quaternion.Euler(46f, -32f, 0f);
            RenderSettings.ambientLight = new Color(0.45f, 0.42f, 0.38f);
        }

        private static void BuildGroundAndLoop(Transform parent, Dictionary<string, Material> mats)
        {
            // Base warm ground plane
            CreatePrim(PrimitiveType.Cube, parent, "MohallaGround", new Vector3(0f, -0.5f, 0f), new Vector3(160f, 1f, 130f), mats["Ground"], true);

            // Outer rectangular road loop: South (-28), East (+38), North (+28), West (-38)
            // Road width = 12m
            CreatePrim(PrimitiveType.Cube, parent, "Road_South", new Vector3(0f, 0.01f, -28f), new Vector3(88f, 0.06f, 12f), mats["Asphalt"], true);
            CreatePrim(PrimitiveType.Cube, parent, "Road_North", new Vector3(0f, 0.01f, 28f), new Vector3(88f, 0.06f, 12f), mats["Asphalt"], true);
            CreatePrim(PrimitiveType.Cube, parent, "Road_East", new Vector3(38f, 0.01f, 0f), new Vector3(12f, 0.06f, 68f), mats["Asphalt"], true);
            CreatePrim(PrimitiveType.Cube, parent, "Road_West", new Vector3(-38f, 0.01f, 0f), new Vector3(12f, 0.06f, 68f), mats["Asphalt"], true);

            // Dashed road center markings for clear readability
            for (float x = -32f; x <= 32f; x += 6f)
            {
                CreatePrim(PrimitiveType.Cube, parent, "Dash_S", new Vector3(x, 0.05f, -28f), new Vector3(2.8f, 0.02f, 0.35f), mats["LaneLine"], false);
                CreatePrim(PrimitiveType.Cube, parent, "Dash_N", new Vector3(x, 0.05f, 28f), new Vector3(2.8f, 0.02f, 0.35f), mats["LaneLine"], false);
            }
            for (float z = -22f; z <= 22f; z += 6f)
            {
                CreatePrim(PrimitiveType.Cube, parent, "Dash_E", new Vector3(38f, 0.05f, z), new Vector3(0.35f, 0.02f, 2.8f), mats["LaneLine"], false);
                CreatePrim(PrimitiveType.Cube, parent, "Dash_W", new Vector3(-38f, 0.05f, z), new Vector3(0.35f, 0.02f, 2.8f), mats["LaneLine"], false);
            }

            // Outer boundary walls to keep scooty inside the mohalla
            CreatePrim(PrimitiveType.Cube, parent, "Boundary_N", new Vector3(0f, 1.5f, 44f), new Vector3(110f, 3f, 2f), mats["Sidewalk"], true);
            CreatePrim(PrimitiveType.Cube, parent, "Boundary_S", new Vector3(0f, 1.5f, -44f), new Vector3(110f, 3f, 2f), mats["Sidewalk"], true);
            CreatePrim(PrimitiveType.Cube, parent, "Boundary_E", new Vector3(54f, 1.5f, 0f), new Vector3(2f, 3f, 90f), mats["Sidewalk"], true);
            CreatePrim(PrimitiveType.Cube, parent, "Boundary_W", new Vector3(-54f, 1.5f, 0f), new Vector3(2f, 3f, 90f), mats["Sidewalk"], true);
        }

        private static Transform BuildGarageCourtyard(Transform parent, Dictionary<string, Material> mats)
        {
            var garage = new GameObject("GarageCourtyard");
            garage.transform.SetParent(parent, false);
            garage.transform.position = new Vector3(-32f, 0f, -31f);

            CreatePrim(PrimitiveType.Cube, garage.transform, "CourtyardPad", new Vector3(0f, 0.02f, 0f), new Vector3(16f, 0.06f, 14f), mats["Sidewalk"], true);
            CreatePrim(PrimitiveType.Cube, garage.transform, "GarageBuilding", new Vector3(-6f, 3f, -5.5f), new Vector3(10f, 6f, 4f), mats["ShopWarm1"], true);
            CreatePrim(PrimitiveType.Cube, garage.transform, "ShutterDoor", new Vector3(-6f, 1.8f, -3.4f), new Vector3(5.5f, 3.6f, 0.25f), mats["Steel"], true);
            CreatePrim(PrimitiveType.Cube, garage.transform, "GarageSignBoard", new Vector3(-6f, 5.2f, -3.3f), new Vector3(7f, 1.1f, 0.25f), mats["SheruSuit"], false);

            return garage.transform;
        }

        private static ChaiStallZone BuildChaiStall(Transform parent, Dictionary<string, Material> mats)
        {
            var stallRoot = new GameObject("ChaiStallZone");
            stallRoot.tag = "ChaiStall";
            stallRoot.transform.SetParent(parent, false);
            stallRoot.transform.position = new Vector3(-16f, 0f, -36.5f);

            // Stall structure & awning
            CreatePrim(PrimitiveType.Cube, stallRoot.transform, "Counter", new Vector3(0f, 0.7f, 0f), new Vector3(5.5f, 1.4f, 2f), mats["DarkWood"], true);
            CreatePrim(PrimitiveType.Cube, stallRoot.transform, "Awning", new Vector3(0f, 3.2f, 0.4f), new Vector3(6.2f, 0.35f, 3.2f), mats["ChaiAwning"], false);
            CreatePrim(PrimitiveType.Cylinder, stallRoot.transform, "PostL", new Vector3(-2.6f, 1.6f, 1.2f), new Vector3(0.18f, 1.6f, 0.18f), mats["Steel"], false);
            CreatePrim(PrimitiveType.Cylinder, stallRoot.transform, "PostR", new Vector3(2.6f, 1.6f, 1.2f), new Vector3(0.18f, 1.6f, 0.18f), mats["Steel"], false);

            // Delivery Zone Trigger on the road right in front of the Chai Stall
            var zone = stallRoot.AddComponent<ChaiStallZone>();
            var rootTrigger = stallRoot.AddComponent<BoxCollider>();
            rootTrigger.isTrigger = true;
            rootTrigger.center = new Vector3(0f, 1f, 8.5f);
            rootTrigger.size = new Vector3(9f, 3.5f, 10f);

            var glowMatPad = CreatePrim(PrimitiveType.Cube, stallRoot.transform, "DeliveryPadGlow", new Vector3(0f, 0.06f, 8.5f), new Vector3(8.5f, 0.04f, 8.5f), mats["DeliveryGlow"], false);
            zone.deliveryMarker = glowMatPad.transform;

            // Wobbling Chai Cups on counter
            for (int i = 0; i < 5; i++)
            {
                var cup = CreatePrim(PrimitiveType.Cylinder, stallRoot.transform, $"ChaiCup_{i}", new Vector3(-1.8f + i * 0.9f, 1.52f, 0.3f), new Vector3(0.22f, 0.14f, 0.22f), mats["Helmet"], false);
                zone.chaiCups.Add(cup.transform);
            }

            // Chaiwala NPC behind counter
            var chaiwala = new GameObject("ChaiwalaNPC");
            chaiwala.transform.SetParent(stallRoot.transform, false);
            chaiwala.transform.localPosition = new Vector3(0f, 0f, -1.2f);
            CreatePrim(PrimitiveType.Capsule, chaiwala.transform, "Body", new Vector3(0f, 1.0f, 0f), new Vector3(0.7f, 0.9f, 0.7f), mats["ShopWarm4"], false);
            CreatePrim(PrimitiveType.Sphere, chaiwala.transform, "Head", new Vector3(0f, 2.0f, 0f), new Vector3(0.55f, 0.55f, 0.55f), mats["LionFur"], false);
            zone.chaiwalaNpc = chaiwala.transform;

            return zone;
        }

        private static void BuildMarketStorefrontsAndPennants(Transform parent, Dictionary<string, Material> mats)
        {
            var market = new GameObject("MarketStraight");
            market.transform.SetParent(parent, false);

            Material[] shopMats = { mats["ShopWarm1"], mats["ShopWarm2"], mats["ShopWarm3"], mats["ShopWarm4"] };

            // Storefronts lining East Market Straight (x = +48) and inner East side (x = +26)
            for (int i = 0; i < 5; i++)
            {
                float z = -18f + i * 9f;
                Material m = shopMats[i % shopMats.Length];
                CreatePrim(PrimitiveType.Cube, market.transform, $"ShopOuter_{i}", new Vector3(48f, 3.5f, z), new Vector3(6f, 7f, 7.5f), m, true);
                CreatePrim(PrimitiveType.Cube, market.transform, $"SignOuter_{i}", new Vector3(44.8f, 4.8f, z), new Vector3(0.3f, 1.2f, 5.5f), mats["VanStripe"], false);

                if (i >= 1 && i <= 3)
                {
                    Material m2 = shopMats[(i + 2) % shopMats.Length];
                    CreatePrim(PrimitiveType.Cube, market.transform, $"ShopInner_{i}", new Vector3(26f, 3.2f, z), new Vector3(6f, 6.4f, 7.2f), m2, true);
                    CreatePrim(PrimitiveType.Cube, market.transform, $"AwningInner_{i}", new Vector3(29.4f, 2.8f, z), new Vector3(1.5f, 0.25f, 6.5f), mats["ChaiAwning"], false);
                }
            }

            // Overhead colorful triangular pennants across the Market Straight
            for (int row = 0; row < 4; row++)
            {
                float z = -14f + row * 10f;
                for (int p = 0; p < 7; p++)
                {
                    float x = 32f + p * 2f;
                    var flag = CreatePrim(PrimitiveType.Cube, market.transform, $"Pennant_{row}_{p}", new Vector3(x, 6.6f, z), new Vector3(0.75f, 0.75f, 0.1f), shopMats[(row + p) % shopMats.Length], false);
                    flag.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
                }
            }
        }

        private static void BuildSharpTurnLandmarks(Transform parent, Dictionary<string, Material> mats)
        {
            var landmarks = new GameObject("TurnLandmarks");
            landmarks.transform.SetParent(parent, false);

            // Bold yellow/purple corner landmark boards before NE and NW sharp turns
            Vector3[] positions = { new Vector3(45f, 2.2f, 34f), new Vector3(-45f, 2.2f, 34f), new Vector3(45f, 2.2f, -34f) };
            float[] yRots = { -45f, 45f, -135f };
            for (int i = 0; i < positions.Length; i++)
            {
                var board = CreatePrim(PrimitiveType.Cube, landmarks.transform, $"TurnLandmark_{i}", positions[i], new Vector3(5.5f, 2.2f, 0.4f), mats["Ramp"], false);
                board.transform.rotation = Quaternion.Euler(0f, yRots[i], 0f);
                CreatePrim(PrimitiveType.Cube, board.transform, "Stripe", new Vector3(0f, 0f, -0.25f), new Vector3(0.85f, 0.35f, 0.2f), mats["SheruSuit"], false);
            }
        }

        private static void BuildOptionalRamp(Transform parent, Dictionary<string, Material> mats)
        {
            // Placed on the right half of the North straight so players can choose the ramp or steer cleanly past it
            var ramp = CreatePrim(PrimitiveType.Cube, parent, "OptionalJumpRamp", new Vector3(6f, 0.55f, 31.2f), new Vector3(7.5f, 0.45f, 4.2f), mats["Ramp"], true);
            ramp.tag = "Ramp";
            ramp.transform.rotation = Quaternion.Euler(0f, 0f, -13.5f);
        }

        private static void BuildShortcutAlley(Transform parent, Dictionary<string, Material> mats)
        {
            // Colorful shortcut alley cutting diagonally across the inner NW/center quadrant
            var alley = new GameObject("ShortcutAlley");
            alley.transform.SetParent(parent, false);
            alley.transform.position = new Vector3(-14f, 0f, 4f);
            alley.transform.rotation = Quaternion.Euler(0f, 42f, 0f);

            // Road surface through the alley (7.5m wide so scooty & camera pass comfortably)
            CreatePrim(PrimitiveType.Cube, alley.transform, "AlleyRoad", new Vector3(0f, 0.02f, 0f), new Vector3(7.5f, 0.06f, 46f), mats["Asphalt"], true);
            // Warm mohalla walls flanking the alley
            CreatePrim(PrimitiveType.Cube, alley.transform, "AlleyWallL", new Vector3(-5.2f, 2.4f, 0f), new Vector3(2.2f, 4.8f, 32f), mats["ShopWarm2"], true);
            CreatePrim(PrimitiveType.Cube, alley.transform, "AlleyWallR", new Vector3(5.2f, 2.4f, 0f), new Vector3(2.2f, 4.8f, 32f), mats["ShopWarm3"], true);
        }

        private static List<HazardObject> BuildHazards(Transform parent, Dictionary<string, Material> mats)
        {
            var list = new List<HazardObject>();
            var root = new GameObject("Hazards");
            root.transform.SetParent(parent, false);

            // Crates (offset to one lane so player has plenty of room to steer around)
            Vector3[] cratePositions = { new Vector3(14f, 0.65f, -25.5f), new Vector3(35.5f, 0.65f, 6f), new Vector3(-12f, 0.65f, 25.5f) };
            for (int i = 0; i < cratePositions.Length; i++)
            {
                var go = CreatePrim(PrimitiveType.Cube, root.transform, $"CrateHazard_{i}", cratePositions[i], new Vector3(1.5f, 1.3f, 1.5f), mats["CrateHazard"], true);
                go.tag = "Hazard";
                var h = go.AddComponent<HazardObject>();
                h.hazardType = HazardType.Crate;
                list.Add(h);
            }

            // Puddles (trigger slip/slow)
            Vector3[] puddlePositions = { new Vector3(40.5f, 0.06f, -10f), new Vector3(-35.5f, 0.06f, 8f) };
            for (int i = 0; i < puddlePositions.Length; i++)
            {
                var go = CreatePrim(PrimitiveType.Cylinder, root.transform, $"PuddleHazard_{i}", puddlePositions[i], new Vector3(4.2f, 0.04f, 4.2f), mats["Puddle"], true);
                go.tag = "Hazard";
                var col = go.GetComponent<Collider>();
                if (col != null) col.isTrigger = true;
                var h = go.AddComponent<HazardObject>();
                h.hazardType = HazardType.Puddle;
                list.Add(h);
            }

            // Slow Carts (moving handcarts with clear bypass room)
            Vector3[] cartPositions = { new Vector3(35.2f, 0.8f, 16f), new Vector3(-40.5f, 0.8f, -8f) };
            Vector3[] cartPatrols = { new Vector3(0f, 0f, -8f), new Vector3(0f, 0f, 9f) };
            for (int i = 0; i < cartPositions.Length; i++)
            {
                var go = CreatePrim(PrimitiveType.Cube, root.transform, $"SlowCart_{i}", cartPositions[i], new Vector3(1.8f, 1.4f, 2.8f), mats["DarkWood"], true);
                go.tag = "Hazard";
                CreatePrim(PrimitiveType.Cube, go.transform, "Canopy", new Vector3(0f, 0.9f, 0f), new Vector3(1.05f, 0.2f, 1.05f), mats["ChaiAwning"], false);
                var h = go.AddComponent<HazardObject>();
                h.hazardType = HazardType.SlowCart;
                h.patrolEnabled = true;
                h.patrolOffset = cartPatrols[i];
                h.patrolSpeed = 2.0f;
                list.Add(h);
            }

            return list;
        }

        private static List<NpcCrowdReactor> BuildCrowdNPCs(Transform parent, Dictionary<string, Material> mats)
        {
            var list = new List<NpcCrowdReactor>();
            var root = new GameObject("MohallaCrowd");
            root.transform.SetParent(parent, false);

            Vector3[] positions =
            {
                new Vector3(43.5f, 0f, -6f),
                new Vector3(43.5f, 0f, 10f),
                new Vector3(-11f, 0f, -35f),
                new Vector3(-21f, 0f, -35f),
                new Vector3(16f, 0f, 35.5f)
            };

            Material[] shirts = { mats["ShopWarm1"], mats["ShopWarm3"], mats["ShopWarm4"], mats["ChaiAwning"], mats["ScootyPink"] };
            for (int i = 0; i < positions.Length; i++)
            {
                var npc = new GameObject($"CrowdNPC_{i}");
                npc.tag = "NPC";
                npc.transform.SetParent(root.transform, false);
                npc.transform.position = positions[i];
                CreatePrim(PrimitiveType.Capsule, npc.transform, "Body", new Vector3(0f, 0.95f, 0f), new Vector3(0.65f, 0.85f, 0.65f), shirts[i % shirts.Length], false);
                CreatePrim(PrimitiveType.Sphere, npc.transform, "Head", new Vector3(0f, 1.95f, 0f), new Vector3(0.5f, 0.5f, 0.5f), mats["LionFur"], false);
                list.Add(npc.AddComponent<NpcCrowdReactor>());
            }
            return list;
        }

        private static List<Transform> BuildLoopWaypoints(Transform parent)
        {
            var list = new List<Transform>();
            var root = new GameObject("VanWaypoints");
            root.transform.SetParent(parent, false);

            Vector3[] pts =
            {
                new Vector3(24f, 0.2f, -28f),
                new Vector3(38f, 0.2f, -22f),
                new Vector3(38f, 0.2f, 22f),
                new Vector3(28f, 0.2f, 28f),
                new Vector3(-28f, 0.2f, 28f),
                new Vector3(-38f, 0.2f, 20f),
                new Vector3(-38f, 0.2f, -20f),
                new Vector3(-24f, 0.2f, -28f)
            };

            for (int i = 0; i < pts.Length; i++)
            {
                var wp = new GameObject($"WP_{i}");
                wp.transform.SetParent(root.transform, false);
                wp.transform.position = pts[i];
                list.Add(wp.transform);
            }
            return list;
        }

        private static List<Transform> BuildRoadCheckpoints(Transform parent, List<Transform> waypoints)
        {
            var list = new List<Transform>();
            var root = new GameObject("SafeCheckpoints");
            root.transform.SetParent(parent, false);

            for (int i = 0; i < waypoints.Count; i++)
            {
                Vector3 curr = waypoints[i].position;
                Vector3 next = waypoints[(i + 1) % waypoints.Count].position;
                var cp = new GameObject($"Checkpoint_{i}");
                cp.transform.SetParent(root.transform, false);
                cp.transform.position = curr;
                cp.transform.rotation = Quaternion.LookRotation((next - curr).normalized, Vector3.up);
                list.Add(cp.transform);
            }
            return list;
        }

        private static SheruCharacterController BuildSheruOnFoot(Vector3 pos, Quaternion rot, Dictionary<string, Material> mats, CosmeticApplier applier)
        {
            var root = new GameObject("SheruBhai_OnFoot");
            root.transform.SetPositionAndRotation(pos, rot);
            var visual = BuildSheruVisualHierarchy(root.transform, mats, applier, false);
            var ctrl = root.AddComponent<SheruCharacterController>();
            ctrl.visualRoot = visual;
            return ctrl;
        }

        private static Transform BuildSheruVisualHierarchy(Transform parent, Dictionary<string, Material> mats, CosmeticApplier applier, bool withHelmet)
        {
            var visual = new GameObject("SheruVisual");
            visual.transform.SetParent(parent, false);

            // Purple suit torso & legs
            var torso = CreatePrim(PrimitiveType.Cube, visual.transform, "SuitTorso", new Vector3(0f, 1.15f, 0f), new Vector3(0.72f, 0.85f, 0.42f), mats["SheruSuit"], false);
            var legL = CreatePrim(PrimitiveType.Capsule, visual.transform, "SuitLegL", new Vector3(-0.18f, 0.45f, 0f), new Vector3(0.24f, 0.42f, 0.24f), mats["SheruSuit"], false);
            var legR = CreatePrim(PrimitiveType.Capsule, visual.transform, "SuitLegR", new Vector3(0.18f, 0.45f, 0f), new Vector3(0.24f, 0.42f, 0.24f), mats["SheruSuit"], false);
            applier.suitRenderers.Add(torso.GetComponent<Renderer>());
            applier.suitRenderers.Add(legL.GetComponent<Renderer>());
            applier.suitRenderers.Add(legR.GetComponent<Renderer>());

            // Gold chain & medallion on chest
            CreatePrim(PrimitiveType.Cylinder, visual.transform, "GoldChain", new Vector3(0f, 1.38f, 0.22f), new Vector3(0.36f, 0.04f, 0.1f), mats["Gold"], false);
            CreatePrim(PrimitiveType.Sphere, visual.transform, "GoldMedallion", new Vector3(0f, 1.24f, 0.25f), new Vector3(0.16f, 0.16f, 0.08f), mats["Gold"], false);

            // Recognizable Lion Head: Mane, Head, Ears, Muzzle, Nose
            CreatePrim(PrimitiveType.Sphere, visual.transform, "LionMane", new Vector3(0f, 1.88f, -0.04f), new Vector3(0.84f, 0.86f, 0.68f), mats["LionMane"], false);
            CreatePrim(PrimitiveType.Sphere, visual.transform, "LionHead", new Vector3(0f, 1.88f, 0.08f), new Vector3(0.56f, 0.56f, 0.54f), mats["LionFur"], false);
            CreatePrim(PrimitiveType.Sphere, visual.transform, "LionEarL", new Vector3(-0.24f, 2.22f, 0.02f), new Vector3(0.18f, 0.18f, 0.12f), mats["LionFur"], false);
            CreatePrim(PrimitiveType.Sphere, visual.transform, "LionEarR", new Vector3(0.24f, 2.22f, 0.02f), new Vector3(0.18f, 0.18f, 0.12f), mats["LionFur"], false);
            CreatePrim(PrimitiveType.Cube, visual.transform, "LionMuzzle", new Vector3(0f, 1.78f, 0.34f), new Vector3(0.28f, 0.2f, 0.22f), mats["LionFur"], false);
            CreatePrim(PrimitiveType.Sphere, visual.transform, "LionNose", new Vector3(0f, 1.84f, 0.46f), new Vector3(0.1f, 0.08f, 0.08f), mats["Tire"], false);

            if (withHelmet)
            {
                var helmet = CreatePrim(PrimitiveType.Sphere, visual.transform, "RidingHelmet", new Vector3(0f, 2.08f, 0.04f), new Vector3(0.68f, 0.44f, 0.68f), mats["Helmet"], false);
                CreatePrim(PrimitiveType.Cube, helmet.transform, "HelmetStripe", new Vector3(0f, 0.25f, 0f), new Vector3(0.22f, 0.65f, 1.02f), mats["Gold"], false);
            }

            // Golden Aura Rank-Up Payoff Ring (hidden until Rank 2+)
            var halo = CreatePrim(PrimitiveType.Cylinder, visual.transform, "GoldenAuraRing", new Vector3(0f, 0.08f, 0f), new Vector3(1.5f, 0.03f, 1.5f), mats["Gold"], false);
            halo.SetActive(false);
            applier.goldenAuraRings.Add(halo);

            return visual.transform;
        }

        private static ScootyController BuildPinkScooty(Vector3 pos, Quaternion rot, Dictionary<string, Material> mats, CosmeticApplier applier, List<Transform> checkpoints, out GameObject magnetVfx)
        {
            var root = new GameObject("SheruPinkScooty");
            root.tag = "Scooty";
            root.transform.SetPositionAndRotation(pos, rot);

            var rb = root.AddComponent<Rigidbody>();
            rb.mass = 180f;
            #if UNITY_6000_0_OR_NEWER
            rb.linearDamping = 0.25f;
            rb.angularDamping = 2.5f;
#else
            rb.drag = 0.25f;
            rb.angularDrag = 2.5f;
#endif

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 0.65f, 0f);
            col.size = new Vector3(0.95f, 1.2f, 2.1f);

            var chassis = new GameObject("ChassisVisual");
            chassis.transform.SetParent(root.transform, false);

            var body = CreatePrim(PrimitiveType.Cube, chassis.transform, "ScootyBody", new Vector3(0f, 0.55f, -0.15f), new Vector3(0.76f, 0.52f, 1.65f), mats["ScootyPink"], false);
            var apron = CreatePrim(PrimitiveType.Cube, chassis.transform, "FrontApron", new Vector3(0f, 0.92f, 0.68f), new Vector3(0.68f, 0.85f, 0.28f), mats["ScootyPink"], false);
            applier.scootyRenderers.Add(body.GetComponent<Renderer>());
            applier.scootyRenderers.Add(apron.GetComponent<Renderer>());

            CreatePrim(PrimitiveType.Cube, chassis.transform, "Seat", new Vector3(0f, 0.88f, -0.25f), new Vector3(0.62f, 0.18f, 0.95f), mats["DarkWood"], false);
            CreatePrim(PrimitiveType.Sphere, chassis.transform, "Headlight", new Vector3(0f, 1.24f, 0.82f), new Vector3(0.28f, 0.28f, 0.16f), mats["Gold"], false);

            var handlebar = new GameObject("Handlebar");
            handlebar.transform.SetParent(chassis.transform, false);
            handlebar.transform.localPosition = new Vector3(0f, 1.32f, 0.62f);
            CreatePrim(PrimitiveType.Cube, handlebar.transform, "Bar", Vector3.zero, new Vector3(0.95f, 0.08f, 0.1f), mats["Steel"], false);

            var frontWheel = CreatePrim(PrimitiveType.Cylinder, chassis.transform, "FrontWheel", new Vector3(0f, 0.34f, 0.78f), new Vector3(0.64f, 0.14f, 0.64f), mats["Tire"], false);
            frontWheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            var rearWheel = CreatePrim(PrimitiveType.Cylinder, chassis.transform, "RearWheel", new Vector3(0f, 0.34f, -0.78f), new Vector3(0.64f, 0.16f, 0.64f), mats["Tire"], false);
            rearWheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);

            // Mounted Sheru Visual (with helmet)
            var mountedSheru = new GameObject("MountedSheru");
            mountedSheru.transform.SetParent(chassis.transform, false);
            mountedSheru.transform.localPosition = new Vector3(0f, 0.38f, -0.18f);
            mountedSheru.transform.localScale = Vector3.one * 0.85f;
            BuildSheruVisualHierarchy(mountedSheru.transform, mats, applier, true);
            mountedSheru.SetActive(false);

            // Reclaimed Samosa Delivery Crate on rear rack
            var crate = CreatePrim(PrimitiveType.Cube, chassis.transform, "DeliverySamosaCrate", new Vector3(0f, 1.15f, -0.92f), new Vector3(0.66f, 0.48f, 0.56f), mats["SamosaCrate"], false);
            crate.SetActive(false);

            // Drift Smoke ParticleSystem
            var smokeGo = new GameObject("DriftSmoke");
            smokeGo.transform.SetParent(chassis.transform, false);
            smokeGo.transform.localPosition = new Vector3(0f, 0.25f, -0.95f);
            var ps = smokeGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.playOnAwake = false;
            main.startLifetime = 0.55f;
            main.startSpeed = 1.6f;
            main.startSize = 0.65f;
            main.startColor = new Color(0.95f, 0.92f, 0.88f, 0.65f);
            var emission = ps.emission;
            emission.rateOverTime = 24f;

            // Tadban Gold Magnet Burst VFX
            magnetVfx = CreatePrim(PrimitiveType.Cylinder, chassis.transform, "TadbanMagnetBurst", new Vector3(0f, 1.1f, 0f), new Vector3(3.2f, 0.08f, 3.2f), mats["Gold"], false);
            magnetVfx.SetActive(false);

            var tracker = root.AddComponent<CheckpointTracker>();
            tracker.checkpoints = checkpoints;

            var ctrl = root.AddComponent<ScootyController>();
            ctrl.chassisVisual = chassis.transform;
            ctrl.handlebarVisual = handlebar.transform;
            ctrl.frontWheel = frontWheel.transform;
            ctrl.rearWheel = rearWheel.transform;
            ctrl.mountedSheruVisual = mountedSheru;
            ctrl.deliveryCrateVisual = crate;
            ctrl.driftSmokeParticles = ps;
            return ctrl;
        }

        private static RivalVanAI BuildRivalVan(Vector3 pos, Quaternion rot, Dictionary<string, Material> mats, MissionConfig missionConfig, List<Transform> waypoints)
        {
            var root = new GameObject("RivalMonkeyVan");
            root.tag = "RivalVan";
            root.transform.SetPositionAndRotation(pos, rot);

            var col = root.AddComponent<BoxCollider>();
            col.center = new Vector3(0f, 1.1f, 0f);
            col.size = new Vector3(2.2f, 2.2f, 4.4f);

            var chassis = new GameObject("VanChassis");
            chassis.transform.SetParent(root.transform, false);

            CreatePrim(PrimitiveType.Cube, chassis.transform, "VanBox", new Vector3(0f, 1.25f, -0.4f), new Vector3(2.15f, 1.75f, 3.3f), mats["VanBody"], false);
            CreatePrim(PrimitiveType.Cube, chassis.transform, "VanCab", new Vector3(0f, 1.1f, 1.65f), new Vector3(2.0f, 1.45f, 1.25f), mats["VanStripe"], false);
            CreatePrim(PrimitiveType.Cube, chassis.transform, "RearBumper", new Vector3(0f, 0.42f, -2.18f), new Vector3(2.1f, 0.25f, 0.25f), mats["Steel"], false);

            // Monkey driver visible in cab
            var monkey = new GameObject("MonkeyDriver");
            monkey.transform.SetParent(chassis.transform, false);
            monkey.transform.localPosition = new Vector3(0f, 1.35f, 1.55f);
            CreatePrim(PrimitiveType.Sphere, monkey.transform, "MonkeyHead", Vector3.zero, new Vector3(0.55f, 0.55f, 0.55f), mats["MonkeyFur"], false);
            CreatePrim(PrimitiveType.Sphere, monkey.transform, "EarL", new Vector3(-0.32f, 0.05f, 0f), new Vector3(0.2f, 0.2f, 0.1f), mats["LionFur"], false);
            CreatePrim(PrimitiveType.Sphere, monkey.transform, "EarR", new Vector3(0.32f, 0.05f, 0f), new Vector3(0.2f, 0.2f, 0.1f), mats["LionFur"], false);

            // Stolen Samosa Crate on roof
            var crate = CreatePrim(PrimitiveType.Cube, chassis.transform, "StolenSamosaCrate", new Vector3(0f, 2.45f, -0.4f), new Vector3(1.1f, 0.72f, 0.95f), mats["SamosaCrate"], false);

            var ai = root.AddComponent<RivalVanAI>();
            ai.missionConfig = missionConfig;
            ai.waypoints = waypoints;
            ai.chassisVisual = chassis.transform;
            ai.monkeyDriverVisual = monkey.transform;
            ai.stolenCrateVisual = crate;

            // Marked steel tiffin attachment points
            Vector3[] attachOffsets =
            {
                new Vector3(1.15f, 1.5f, -0.8f),
                new Vector3(-1.15f, 1.5f, -0.8f),
                new Vector3(1.15f, 1.5f, 0.4f),
                new Vector3(-1.15f, 1.5f, 0.4f),
                new Vector3(0f, 2.25f, 0.8f)
            };
            for (int i = 0; i < attachOffsets.Length; i++)
            {
                var pt = new GameObject($"TiffinAttach_{i}");
                pt.transform.SetParent(chassis.transform, false);
                pt.transform.localPosition = attachOffsets[i];
                ai.tiffinAttachPoints.Add(pt.transform);
            }

            var bumperPt = new GameObject("SpoonBumperPoint");
            bumperPt.transform.SetParent(chassis.transform, false);
            bumperPt.transform.localPosition = new Vector3(0f, 0.48f, -2.35f);
            ai.spoonBumperPoint = bumperPt.transform;

            return ai;
        }

        private static void BuildUI(
            AuraCityGameManager gm,
            AuraScoringSystem scoring,
            TadbanController tadban,
            CosmeticApplier applier,
            CosmeticCatalog catalog,
            AuraRankTrack rankTrack,
            ScootyController scooty,
            RivalVanAI van,
            ChaiStallZone chaiStall,
            SheruCharacterController sheruOnFoot)
        {
            // EventSystem
            var esGo = new GameObject("EventSystem");
            esGo.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            esGo.AddComponent<InputSystemUIInputModule>();
#else
            esGo.AddComponent<StandaloneInputModule>();
#endif

            var canvasGo = new GameObject("AuraCityCanvas");
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            // Safe Area root container
            var safeGo = CreateUIObject("SafeAreaRoot", canvasGo.transform);
            StretchFull(safeGo.GetComponent<RectTransform>());
            safeGo.AddComponent<SafeAreaFitter>();

            var hud = canvasGo.AddComponent<AuraCityHUD>();
            hud.gameManager = gm;
            hud.scoringSystem = scoring;
            hud.tadbanController = tadban;
            hud.cosmeticApplier = applier;
            hud.cosmeticCatalog = catalog;
            hud.rankTrack = rankTrack;
            hud.scooty = scooty;
            hud.rivalVan = van;
            hud.chaiStall = chaiStall;
            hud.sheruOnFoot = sheruOnFoot;

            // --- GARAGE PANEL ---
            var garagePanel = CreateUIObject("GaragePanel", safeGo.transform);
            StretchFull(garagePanel.GetComponent<RectTransform>());
            hud.garagePanel = garagePanel;

            var topBar = CreatePanel(garagePanel.transform, "GarageTopBar", new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -120f), new Vector2(0f, 0f), new Color(0.12f, 0.06f, 0.2f, 0.85f));
            CreateText(topBar.transform, "Title", "SHERU BHAI: AURA CITY", 38, TextAnchor.MiddleLeft, new Color(1f, 0.84f, 0.2f), new Vector2(0.02f, 0.1f), new Vector2(0.45f, 0.9f));
            hud.garageCashText = CreateText(topBar.transform, "CashText", "PAISA: 0 Rs", 30, TextAnchor.MiddleRight, new Color(0.42f, 1f, 0.55f), new Vector2(0.48f, 0.5f), new Vector2(0.98f, 0.95f));
            hud.garageAuraText = CreateText(topBar.transform, "AuraText", "TOTAL AURA: 0", 26, TextAnchor.MiddleRight, Color.white, new Vector2(0.48f, 0.05f), new Vector2(0.98f, 0.5f));

            // Aura Rank Track card
            var rankCard = CreatePanel(garagePanel.transform, "RankCard", new Vector2(0.02f, 0.72f), new Vector2(0.44f, 0.86f), Vector2.zero, Vector2.zero, new Color(0.14f, 0.1f, 0.24f, 0.86f));
            hud.garageRankTitleText = CreateText(rankCard.transform, "RankTitle", "RANK: Gali Rookie", 22, TextAnchor.MiddleLeft, new Color(1f, 0.85f, 0.25f), new Vector2(0.04f, 0.55f), new Vector2(0.96f, 0.95f));
            hud.garageRankPayoffText = CreateText(rankCard.transform, "RankPayoff", "Prove yourself on the pink scooty.", 18, TextAnchor.MiddleLeft, Color.white, new Vector2(0.04f, 0.05f), new Vector2(0.96f, 0.35f));
            hud.garageRankProgressFill = CreateProgressBar(rankCard.transform, "RankBar", new Vector2(0.04f, 0.38f), new Vector2(0.96f, 0.52f), new Color(1f, 0.76f, 0.16f));

            // Cosmetic Shop Card (Right side)
            var shopCard = CreatePanel(garagePanel.transform, "CosmeticShopCard", new Vector2(0.62f, 0.28f), new Vector2(0.98f, 0.84f), Vector2.zero, Vector2.zero, new Color(0.12f, 0.08f, 0.2f, 0.88f));
            CreateText(shopCard.transform, "ShopHeader", "GARAGE STYLE SHOP (PREVIEW LIVE)", 24, TextAnchor.MiddleCenter, new Color(1f, 0.84f, 0.22f), new Vector2(0.05f, 0.84f), new Vector2(0.95f, 0.96f));

            hud.suitItemNameText = CreateText(shopCard.transform, "SuitName", "Suit: Royal Purple", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.05f, 0.68f), new Vector2(0.95f, 0.8f));
            hud.suitPrevButton = CreateButton(shopCard.transform, "SuitPrev", "<", new Vector2(0.05f, 0.52f), new Vector2(0.22f, 0.66f), new Color(0.32f, 0.2f, 0.48f), out _);
            hud.suitActionButton = CreateButton(shopCard.transform, "SuitAction", "EQUIPPED", new Vector2(0.25f, 0.52f), new Vector2(0.75f, 0.66f), new Color(0.2f, 0.68f, 0.38f), out hud.suitActionButtonText);
            hud.suitNextButton = CreateButton(shopCard.transform, "SuitNext", ">", new Vector2(0.78f, 0.52f), new Vector2(0.95f, 0.66f), new Color(0.32f, 0.2f, 0.48f), out _);

            hud.scootyItemNameText = CreateText(shopCard.transform, "ScootyName", "Scooty: Bubblegum Pink", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.05f, 0.32f), new Vector2(0.95f, 0.44f));
            hud.scootyPrevButton = CreateButton(shopCard.transform, "ScootyPrev", "<", new Vector2(0.05f, 0.16f), new Vector2(0.22f, 0.3f), new Color(0.32f, 0.2f, 0.48f), out _);
            hud.scootyActionButton = CreateButton(shopCard.transform, "ScootyAction", "EQUIPPED", new Vector2(0.25f, 0.16f), new Vector2(0.75f, 0.3f), new Color(0.94f, 0.34f, 0.62f), out hud.scootyActionButtonText);
            hud.scootyNextButton = CreateButton(shopCard.transform, "ScootyNext", ">", new Vector2(0.78f, 0.16f), new Vector2(0.95f, 0.3f), new Color(0.32f, 0.2f, 0.48f), out _);

            // Start Chase CTA & Prompt
            hud.garagePromptText = CreateText(garagePanel.transform, "GaragePrompt", "Walk to Scooty & Press E or Tap START CHASE", 24, TextAnchor.MiddleCenter, Color.white, new Vector2(0.15f, 0.14f), new Vector2(0.85f, 0.22f));
            hud.startChaseButton = CreateButton(garagePanel.transform, "StartChaseBtn", "START CHASE [E]", new Vector2(0.36f, 0.03f), new Vector2(0.64f, 0.13f), new Color(1f, 0.56f, 0.12f), out _);

            // --- COUNTDOWN PANEL ---
            var cdPanel = CreateUIObject("CountdownPanel", safeGo.transform);
            StretchFull(cdPanel.GetComponent<RectTransform>());
            hud.countdownPanel = cdPanel;
            hud.countdownText = CreateText(cdPanel.transform, "CountdownText", "3", 140, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.18f), new Vector2(0.25f, 0.35f), new Vector2(0.75f, 0.65f));
            cdPanel.SetActive(false);

            // --- CHASE HUD PANEL ---
            var chasePanel = CreateUIObject("ChaseHudPanel", safeGo.transform);
            StretchFull(chasePanel.GetComponent<RectTransform>());
            hud.chaseHudPanel = chasePanel;

            var hudTop = CreatePanel(chasePanel.transform, "HudTopBar", new Vector2(0.02f, 0.86f), new Vector2(0.98f, 0.98f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.06f, 0.14f, 0.72f));
            hud.auraScoreText = CreateText(hudTop.transform, "AuraScore", "AURA: 0", 30, TextAnchor.MiddleLeft, new Color(1f, 0.86f, 0.22f), new Vector2(0.02f, 0.1f), new Vector2(0.26f, 0.9f));
            hud.timerText = CreateText(hudTop.transform, "Timer", "60.0s", 46, TextAnchor.MiddleCenter, Color.white, new Vector2(0.38f, 0.05f), new Vector2(0.62f, 0.95f));
            hud.objectiveTargetText = CreateText(hudTop.transform, "TargetDist", "MONKEY VAN: 25m", 26, TextAnchor.MiddleRight, new Color(0.45f, 0.95f, 1f), new Vector2(0.64f, 0.1f), new Vector2(0.88f, 0.9f));
            hud.pauseButton = CreateButton(hudTop.transform, "PauseBtn", "II", new Vector2(0.91f, 0.12f), new Vector2(0.98f, 0.88f), new Color(0.35f, 0.25f, 0.45f), out _);

            hud.comboText = CreateText(chasePanel.transform, "ComboText", "COMBO 2x", 30, TextAnchor.MiddleLeft, new Color(0.45f, 1f, 0.68f), new Vector2(0.03f, 0.78f), new Vector2(0.35f, 0.85f));
            hud.speedText = CreateText(chasePanel.transform, "SpeedText", "0 km/h", 28, TextAnchor.MiddleRight, Color.white, new Vector2(0.74f, 0.78f), new Vector2(0.97f, 0.85f));

            // Power Meter
            hud.powerFillImage = CreateProgressBar(chasePanel.transform, "PowerBar", new Vector2(0.3f, 0.79f), new Vector2(0.7f, 0.84f), new Color(1f, 0.52f, 0.1f));
            hud.powerLabelText = CreateText(chasePanel.transform, "PowerLabel", "POWER 0%", 22, TextAnchor.MiddleCenter, Color.white, new Vector2(0.3f, 0.79f), new Vector2(0.7f, 0.84f));

            // Tadban Active Countdown
            var tadbanBox = CreatePanel(chasePanel.transform, "TadbanActiveBox", new Vector2(0.34f, 0.71f), new Vector2(0.66f, 0.78f), Vector2.zero, Vector2.zero, new Color(0.85f, 0.32f, 0.08f, 0.88f));
            hud.tadbanCountdownText = CreateText(tadbanBox.transform, "TadbanCD", "TADBAN MAGNET: 5.0s", 24, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            hud.tadbanActiveRoot = tadbanBox;
            tadbanBox.SetActive(false);

            // Reclaiming Crate Progress Bar
            var reclaimBox = CreatePanel(chasePanel.transform, "ReclaimBox", new Vector2(0.32f, 0.62f), new Vector2(0.68f, 0.7f), Vector2.zero, Vector2.zero, new Color(0.08f, 0.16f, 0.1f, 0.88f));
            hud.reclaimFillImage = CreateProgressBar(reclaimBox.transform, "ReclaimFill", new Vector2(0.04f, 0.12f), new Vector2(0.96f, 0.45f), new Color(0.28f, 0.96f, 0.42f));
            hud.reclaimLabelText = CreateText(reclaimBox.transform, "ReclaimLabel", "RECLAIMING SAMOSA CRATE...", 20, TextAnchor.MiddleCenter, Color.white, new Vector2(0.04f, 0.48f), new Vector2(0.96f, 0.95f));
            hud.reclaimBarRoot = reclaimBox;
            reclaimBox.SetActive(false);

            // Hinglish Stunt Banner & Chaiwala Quote Bubble
            hud.stuntBannerText = CreateText(chasePanel.transform, "StuntBanner", "Aura +50", 42, TextAnchor.MiddleCenter, new Color(1f, 0.86f, 0.2f), new Vector2(0.15f, 0.5f), new Vector2(0.85f, 0.6f));
            hud.stuntBannerText.gameObject.SetActive(false);

            var chaiBubble = CreatePanel(chasePanel.transform, "ChaiwalaBubble", new Vector2(0.25f, 0.39f), new Vector2(0.75f, 0.48f), Vector2.zero, Vector2.zero, new Color(0.15f, 0.08f, 0.04f, 0.92f));
            hud.chaiwalaBubbleText = CreateText(chaiBubble.transform, "ChaiwalaText", "Chaiwala: \"Bhai, chamach toh wapas kar!\"", 26, TextAnchor.MiddleCenter, new Color(1f, 0.9f, 0.6f), Vector2.zero, Vector2.one);
            hud.chaiwalaBubbleRoot = chaiBubble;
            chaiBubble.SetActive(false);

            // Off-screen Target Marker
            var markerGo = CreatePanel(chasePanel.transform, "OffscreenMarker", new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-110f, -24f), new Vector2(110f, 24f), new Color(0.95f, 0.32f, 0.12f, 0.9f));
            hud.offscreenMarker = markerGo.GetComponent<RectTransform>();
            hud.offscreenMarkerText = CreateText(markerGo.transform, "MarkerTxt", "VAN 30m", 20, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            markerGo.SetActive(false);

            // Mobile Multi-Touch Controls (Safe Area Left-Thumb Steer + Right-Thumb Brake/Drift/Tadban)
            var steerPad = CreatePanel(chasePanel.transform, "MobileSteerPad", new Vector2(0.03f, 0.05f), new Vector2(0.21f, 0.35f), Vector2.zero, Vector2.zero, new Color(1f, 1f, 1f, 0.18f));
            var knob = CreatePanel(steerPad.transform, "SteerKnob", new Vector2(0.34f, 0.34f), new Vector2(0.66f, 0.66f), Vector2.zero, Vector2.zero, new Color(1f, 0.82f, 0.2f, 0.78f));
            CreateText(steerPad.transform, "SteerLbl", "STEER", 20, TextAnchor.LowerCenter, Color.white, new Vector2(0f, 0.04f), new Vector2(1f, 0.25f));
            var steerCtrl = steerPad.AddComponent<MobileSteerControl>();
            steerCtrl.handleKnob = knob.GetComponent<RectTransform>();

            var brakeBtn = CreatePanel(chasePanel.transform, "MobileBrakeBtn", new Vector2(0.72f, 0.05f), new Vector2(0.83f, 0.21f), Vector2.zero, Vector2.zero, new Color(0.85f, 0.22f, 0.22f, 0.78f));
            CreateText(brakeBtn.transform, "BrakeLbl", "BRAKE", 22, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            brakeBtn.AddComponent<MobileHoldButton>().actionType = MobileActionType.Brake;

            var driftBtn = CreatePanel(chasePanel.transform, "MobileDriftBtn", new Vector2(0.85f, 0.05f), new Vector2(0.97f, 0.24f), Vector2.zero, Vector2.zero, new Color(0.95f, 0.32f, 0.62f, 0.82f));
            CreateText(driftBtn.transform, "DriftLbl", "DRIFT", 24, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            driftBtn.AddComponent<MobileHoldButton>().actionType = MobileActionType.Drift;

            var tadbanBtn = CreatePanel(chasePanel.transform, "MobileTadbanBtn", new Vector2(0.83f, 0.27f), new Vector2(0.97f, 0.44f), Vector2.zero, Vector2.zero, new Color(1f, 0.6f, 0.1f, 0.78f));
            CreateText(tadbanBtn.transform, "TadbanLbl", "TADBAN", 24, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            tadbanBtn.AddComponent<MobileHoldButton>().actionType = MobileActionType.Tadban;
            hud.tadbanButtonImage = tadbanBtn.GetComponent<Image>();

            chasePanel.SetActive(false);

            // --- PAUSE PANEL ---
            var pausePanel = CreatePanel(safeGo.transform, "PausePanel", new Vector2(0.3f, 0.2f), new Vector2(0.7f, 0.8f), Vector2.zero, Vector2.zero, new Color(0.1f, 0.07f, 0.18f, 0.94f));
            hud.pausePanel = pausePanel;
            CreateText(pausePanel.transform, "PauseTitle", "PAUSED", 46, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.2f), new Vector2(0.1f, 0.8f), new Vector2(0.9f, 0.95f));
            hud.resumeButton = CreateButton(pausePanel.transform, "ResumeBtn", "RESUME", new Vector2(0.18f, 0.6f), new Vector2(0.82f, 0.74f), new Color(0.2f, 0.72f, 0.36f), out _);
            hud.shakeToggleButton = CreateButton(pausePanel.transform, "ShakeToggleBtn", "Camera Shake: ON", new Vector2(0.18f, 0.42f), new Vector2(0.82f, 0.56f), new Color(0.32f, 0.28f, 0.48f), out hud.shakeToggleText);
            hud.pauseRetryButton = CreateButton(pausePanel.transform, "PauseRetryBtn", "RETRY CHASE", new Vector2(0.18f, 0.24f), new Vector2(0.82f, 0.38f), new Color(0.95f, 0.55f, 0.12f), out _);
            hud.pauseGarageButton = CreateButton(pausePanel.transform, "PauseGarageBtn", "GARAGE", new Vector2(0.18f, 0.06f), new Vector2(0.82f, 0.2f), new Color(0.45f, 0.2f, 0.62f), out _);
            pausePanel.SetActive(false);

            // --- RESULTS PANEL ---
            var resPanel = CreatePanel(safeGo.transform, "ResultsPanel", new Vector2(0.22f, 0.14f), new Vector2(0.78f, 0.86f), Vector2.zero, Vector2.zero, new Color(0.1f, 0.06f, 0.18f, 0.95f));
            hud.resultsPanel = resPanel;
            hud.resultsTitleText = CreateText(resPanel.transform, "ResTitle", "SAMOSA DELIVERED!", 42, TextAnchor.MiddleCenter, new Color(1f, 0.85f, 0.2f), new Vector2(0.05f, 0.82f), new Vector2(0.95f, 0.95f));
            hud.resultsCashText = CreateText(resPanel.transform, "ResCash", "Paisa Earned: +200 Rs", 30, TextAnchor.MiddleCenter, new Color(0.42f, 1f, 0.55f), new Vector2(0.05f, 0.66f), new Vector2(0.95f, 0.77f));
            hud.resultsAuraText = CreateText(resPanel.transform, "ResAura", "Aura Earned: +150", 30, TextAnchor.MiddleCenter, Color.white, new Vector2(0.05f, 0.54f), new Vector2(0.95f, 0.65f));
            hud.resultsComboText = CreateText(resPanel.transform, "ResCombo", "Best Combo: 3x", 26, TextAnchor.MiddleCenter, new Color(0.55f, 0.92f, 1f), new Vector2(0.05f, 0.43f), new Vector2(0.95f, 0.53f));
            hud.resultsTimeText = CreateText(resPanel.transform, "ResTime", "Mission Time: 34.2s", 26, TextAnchor.MiddleCenter, Color.white, new Vector2(0.05f, 0.33f), new Vector2(0.95f, 0.43f));
            hud.resultsRankUpText = CreateText(resPanel.transform, "ResRankUp", "RANK UP!", 26, TextAnchor.MiddleCenter, new Color(1f, 0.72f, 0.14f), new Vector2(0.05f, 0.22f), new Vector2(0.95f, 0.32f));
            hud.resultsRankUpText.gameObject.SetActive(false);

            hud.resultsRetryButton = CreateButton(resPanel.transform, "ResultsRetryBtn", "RETRY", new Vector2(0.1f, 0.05f), new Vector2(0.46f, 0.18f), new Color(1f, 0.56f, 0.12f), out _);
            hud.resultsGarageButton = CreateButton(resPanel.transform, "ResultsGarageBtn", "GARAGE", new Vector2(0.54f, 0.05f), new Vector2(0.9f, 0.18f), new Color(0.46f, 0.2f, 0.68f), out _);
            resPanel.SetActive(false);
        }

        private static void RegisterSceneInBuildSettings(string scenePath)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            bool found = false;
            for (int i = 0; i < scenes.Count; i++)
            {
                if (scenes[i].path == scenePath)
                {
                    scenes[i].enabled = true;
                    found = true;
                    break;
                }
            }
            if (!found)
                scenes.Insert(0, new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }

        private static Transform CreateSpawn(Transform parent, string name, Vector3 pos, Quaternion rot)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, rot);
            return go.transform;
        }

        private static GameObject CreatePrim(PrimitiveType type, Transform parent, string name, Vector3 localPos, Vector3 localScale, Material mat, bool keepCollider)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = localScale;
            if (mat != null) go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!keepCollider)
            {
                var col = go.GetComponent<Collider>();
                if (col != null) UnityEngine.Object.DestroyImmediate(col);
            }
            return go;
        }

        private static GameObject CreateUIObject(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        private static GameObject CreatePanel(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax, Color color)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = go.AddComponent<Image>();
            img.color = color;
            return go;
        }

        private static Text CreateText(Transform parent, string name, string content, int fontSize, TextAnchor align, Color color, Vector2 anchorMin, Vector2 anchorMax)
        {
            var go = CreateUIObject(name, parent);
            var rt = go.GetComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            var txt = go.AddComponent<Text>();
            txt.text = content;
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.fontStyle = FontStyle.Bold;
            txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
            return txt;
        }

        private static Button CreateButton(Transform parent, string name, string label, Vector2 anchorMin, Vector2 anchorMax, Color bgColor, out Text labelText)
        {
            var go = CreatePanel(parent, name, anchorMin, anchorMax, Vector2.zero, Vector2.zero, bgColor);
            var btn = go.AddComponent<Button>();
            labelText = CreateText(go.transform, "Label", label, 24, TextAnchor.MiddleCenter, Color.white, Vector2.zero, Vector2.one);
            return btn;
        }

        private static Image CreateProgressBar(Transform parent, string name, Vector2 anchorMin, Vector2 anchorMax, Color fillColor)
        {
            var bg = CreatePanel(parent, name, anchorMin, anchorMax, Vector2.zero, Vector2.zero, new Color(0.15f, 0.15f, 0.2f, 0.9f));
            var fillGo = CreatePanel(bg.transform, "Fill", Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, fillColor);
            var img = fillGo.GetComponent<Image>();
            img.type = Image.Type.Filled;
            img.fillMethod = Image.FillMethod.Horizontal;
            img.fillAmount = 0f;
            return img;
        }
    }
}
#endif
