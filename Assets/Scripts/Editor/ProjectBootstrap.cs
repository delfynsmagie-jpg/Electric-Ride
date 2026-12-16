using System;
using System.Collections.Generic;
using System.IO;
using ElectricRide.Core;
using ElectricRide.Scooter;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ElectricRide.EditorTools
{
    /// <summary>
    /// Makes the repository a complete, buildable Unity project without anyone opening the
    /// editor: URP assets, material templates (so the right shader variants ship), the City
    /// scene, scooter spec assets, Android player settings, input handling and app icon.
    /// Run by CI before tests and builds; also available from the menu.
    /// </summary>
    public static class ProjectBootstrap
    {
        public const string ScenePath = "Assets/Scenes/City/City.unity";
        public const string ApplicationId = "com.delfynsmagie.electricride";
        const string SettingsDir = "Assets/Settings";
        const string MaterialsDir = "Assets/Resources/ElectricRide/Materials";
        const string ScootersDir = "Assets/Resources/ElectricRide/Scooters";
        const string IconPath = "Assets/Art/Icon/AppIcon.png";

        [MenuItem("Electric Ride/Bootstrap project")]
        public static void Run()
        {
            try
            {
                EnsureFolders();
                ConfigurePlayerSettings();
                ConfigureInputHandling();
                ConfigureRenderPipeline();
                CreateMaterialTemplates();
                CreateScooterSpecAssets();
                CreateIcon();
                CreateRiderController(RiderModel, RiderController);
                CreateRiderController(RiderModelF, RiderControllerF);
                CreateScene();
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                Debug.Log("[Bootstrap] Project ready.");
            }
            catch (Exception e)
            {
                Debug.LogException(e);
                if (Application.isBatchMode) EditorApplication.Exit(1);
                throw;
            }
        }

        static void EnsureFolders()
        {
            foreach (var dir in new[] { SettingsDir, MaterialsDir, ScootersDir, "Assets/Scenes/City", "Assets/Art/Icon" })
                Directory.CreateDirectory(dir);
            AssetDatabase.Refresh();
        }

        const string LogoPath = "Assets/Resources/ElectricRide/Art/logo_electric_ride.png";

        static void ConfigurePlayerSettings()
        {
            PlayerSettings.companyName = "Delfyns";
            PlayerSettings.productName = "Electric Ride";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, ApplicationId);
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
            PlayerSettings.allowedAutorotateToPortrait = false;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = true;
            PlayerSettings.allowedAutorotateToLandscapeRight = true;
            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Minimal);
            try { PlayerSettings.SplashScreen.showUnityLogo = false; } catch (Exception) { /* not allowed on some licences */ }
            PlayerSettings.SplashScreen.backgroundColor = new Color(0.01f, 0.025f, 0.07f);
            // our logo on the start-up screen, before the in-game loading screen
            AssetDatabase.ImportAsset(LogoPath, ImportAssetOptions.ForceUpdate);
            var logo = AssetDatabase.LoadAssetAtPath<Sprite>(LogoPath);
            if (logo != null)
            {
                PlayerSettings.SplashScreen.show = true;
                PlayerSettings.SplashScreen.logos = new[] { PlayerSettings.SplashScreenLogo.Create(2f, logo) };
                PlayerSettings.SplashScreen.drawMode = PlayerSettings.SplashScreen.DrawMode.AllSequential;
                PlayerSettings.SplashScreen.animationMode = PlayerSettings.SplashScreen.AnimationMode.Dolly;
            }
            if (string.IsNullOrEmpty(PlayerSettings.bundleVersion) || PlayerSettings.bundleVersion.StartsWith("0.1"))
                PlayerSettings.bundleVersion = "0.2.0";
        }

        static void ConfigureInputHandling()
        {
            // 2 = both the Input System package and the legacy manager. Takes effect on the next editor start,
            // which is why CI runs the bootstrap in its own editor session before tests and builds.
            var assets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset");
            if (assets == null || assets.Length == 0) return;
            var so = new SerializedObject(assets[0]);
            var p = so.FindProperty("activeInputHandler");
            if (p != null && p.intValue != 2)
            {
                p.intValue = 2;
                so.ApplyModifiedPropertiesWithoutUndo();
                Debug.Log("[Bootstrap] Active input handling set to Both.");
            }
        }

        static void ConfigureRenderPipeline()
        {
            var urp = GraphicsSettings.defaultRenderPipeline as UniversalRenderPipelineAsset;
            if (urp == null)
            {
                urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(SettingsDir + "/ER_URP.asset");
            }
            if (urp == null)
            {
                string rendererPath = SettingsDir + "/ER_Renderer.asset";
                // Prefer URP's own factory (same as the editor menu: fills every default resource).
                ScriptableRendererData renderer = CreateRendererWithUrpFactory(rendererPath);
                if (renderer == null)
                {
                    renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                    AssetDatabase.CreateAsset(renderer, rendererPath);
                }
                var ppd = FindPostProcessData();
                if (ppd != null)
                {
                    var so = new SerializedObject(renderer);
                    var prop = so.FindProperty("postProcessData");
                    if (prop != null)
                    {
                        prop.objectReferenceValue = ppd;
                        so.ApplyModifiedPropertiesWithoutUndo();
                    }
                }
                urp = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(urp, SettingsDir + "/ER_URP.asset");
                Debug.Log("[Bootstrap] Created URP asset.");
            }
            urp.shadowDistance = 70f;
            urp.shadowCascadeCount = 2;
            urp.msaaSampleCount = 2;
            urp.renderScale = 1f;
            urp.supportsHDR = true;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(current, false);
            AssetDatabase.SaveAssets();
        }

        static ScriptableRendererData CreateRendererWithUrpFactory(string path)
        {
            try
            {
                var method = typeof(UniversalRenderPipelineAsset).GetMethod("CreateRendererAsset",
                    System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
                var rendererType = typeof(UniversalRenderPipelineAsset).Assembly.GetType("UnityEngine.Rendering.Universal.RendererType");
                if (method == null || rendererType == null) return null;
                var parameters = method.GetParameters();
                var args = new object[parameters.Length];
                for (int i = 0; i < parameters.Length; i++)
                {
                    if (i == 0) args[i] = path;
                    else if (parameters[i].ParameterType == rendererType) args[i] = Enum.Parse(rendererType, "UniversalRenderer");
                    else if (parameters[i].ParameterType == typeof(bool)) args[i] = false;
                    else args[i] = parameters[i].HasDefaultValue ? parameters[i].DefaultValue : null;
                }
                var data = method.Invoke(null, args) as ScriptableRendererData;
                if (data != null) Debug.Log("[Bootstrap] Renderer created with URP's factory.");
                return data;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Bootstrap] URP renderer factory unavailable, using fallback: " + e.Message);
                return null;
            }
        }

        static UnityEngine.Object FindPostProcessData()
        {
            var direct = AssetDatabase.LoadAssetAtPath<ScriptableObject>("Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (direct != null) return direct;
            foreach (var guid in AssetDatabase.FindAssets("t:PostProcessData"))
            {
                var o = AssetDatabase.LoadAssetAtPath<ScriptableObject>(AssetDatabase.GUIDToAssetPath(guid));
                if (o != null) return o;
            }
            Debug.LogWarning("[Bootstrap] PostProcessData not found: post-processing may be disabled.");
            return null;
        }

        static void CreateMaterialTemplates()
        {
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            if (lit == null) throw new Exception("URP Lit shader not found.");
            SaveMaterial(MaterialLibrary.LitName, lit, m => { });
            SaveMaterial(MaterialLibrary.LitNormalName, lit, m =>
            {
                var flat = new Texture2D(4, 4, TextureFormat.RGBA32, false, true);
                var px = new Color32[16];
                for (int i = 0; i < 16; i++) px[i] = new Color32(128, 128, 255, 255);
                flat.SetPixels32(px);
                flat.Apply();
                string path = MaterialsDir + "/FlatNormal.asset";
                AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(flat, path);
                m.SetTexture("_BumpMap", flat);
                m.EnableKeyword("_NORMALMAP");
            });
            SaveMaterial(MaterialLibrary.EmissiveName, lit, m =>
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", Color.white);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            });
            SaveMaterial(MaterialLibrary.GlassName, lit, m =>
            {
                MaterialLibrary.SetupTransparent(m);
                m.SetColor("_BaseColor", new Color(0.75f, 0.85f, 0.9f, 0.25f));
                m.SetFloat("_Smoothness", 0.92f);
            });
            var particles = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (particles != null) SaveMaterial(MaterialLibrary.ParticleName, particles, MaterialLibrary.SetupParticle);
            else Debug.LogWarning("[Bootstrap] URP particle shader not found: no smoke");
            var skyShader = Shader.Find("Skybox/Procedural");
            if (skyShader != null)
            {
                SaveMaterial(MaterialLibrary.SkyName, skyShader, m =>
                {
                    m.SetFloat("_SunDisk", 2f);
                    m.SetFloat("_SunSize", 0.045f);
                    m.SetFloat("_SunSizeConvergence", 6f);
                    m.SetFloat("_AtmosphereThickness", 0.82f);
                    m.SetColor("_SkyTint", new Color(0.42f, 0.56f, 0.82f));
                    m.SetColor("_GroundColor", new Color(0.45f, 0.47f, 0.5f));
                    m.SetFloat("_Exposure", 1.15f);
                });
            }
        }

        static void SaveMaterial(string name, Shader shader, Action<Material> setup)
        {
            string path = MaterialsDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.shader = shader;
            setup(mat);
            EditorUtility.SetDirty(mat);
        }

        static void CreateScooterSpecAssets()
        {
            foreach (var spec in ScooterCatalog.CreateDefaults())
            {
                string path = ScootersDir + "/" + spec.id + ".asset";
                var existing = AssetDatabase.LoadAssetAtPath<ScooterSpec>(path);
                if (existing != null)
                {
                    EditorUtility.CopySerialized(spec, existing);
                    existing.name = spec.id;
                    EditorUtility.SetDirty(existing);
                }
                else
                {
                    spec.name = spec.id;
                    AssetDatabase.CreateAsset(spec, path);
                }
            }
        }

        const string IconDir = "Assets/Art/Icon/";

        /// <summary>Imports one of the icon pictures made by tools/make_logo.py from the game's logo.</summary>
        static Texture2D ImportIcon(string file, bool transparent)
        {
            string path = IconDir + file;
            if (!File.Exists(path))
            {
                Debug.Log("[Bootstrap] Missing icon " + path);
                return null;
            }
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(path) is TextureImporter importer)
            {
                importer.textureType = TextureImporterType.Default;
                importer.npotScale = TextureImporterNPOTScale.None;
                importer.mipmapEnabled = false;
                importer.alphaIsTransparency = transparent;
                importer.maxTextureSize = 1024;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>
        /// App icons from the game's logo: the default icon (Windows, older Android) and, on
        /// Android, the adaptive icon (night-blue background + the badge in the launcher's
        /// safe area), the round icon and the legacy one.
        /// </summary>
        static void CreateIcon()
        {
            var icon = ImportIcon("AppIcon.png", false);
            if (icon != null) PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
#if UNITY_ANDROID
            var background = ImportIcon("AppIconBackground.png", false);
            var foreground = ImportIcon("AppIconForeground.png", true);
            var round = ImportIcon("AppIconRound.png", true);
            SetAndroidIcons(UnityEditor.Android.AndroidPlatformIconKind.Adaptive, background, foreground);
            SetAndroidIcons(UnityEditor.Android.AndroidPlatformIconKind.Round, round);
            SetAndroidIcons(UnityEditor.Android.AndroidPlatformIconKind.Legacy, icon);
#endif
            Debug.Log("[Bootstrap] App icons set from the logo.");
        }

#if UNITY_ANDROID
        static void SetAndroidIcons(PlatformIconKind kind, params Texture2D[] layers)
        {
            foreach (var t in layers)
                if (t == null) return;
            try
            {
                var icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (var icon in icons)
                {
                    var set = new Texture2D[icon.maxLayerCount];
                    for (int i = 0; i < set.Length; i++) set[i] = layers[Mathf.Min(i, layers.Length - 1)];
                    icon.SetTextures(set);
                }
                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
                Debug.Log("[Bootstrap] Android " + kind + " icons: " + icons.Length + " sizes");
            }
            catch (Exception e)
            {
                Debug.Log("[Bootstrap] Android " + kind + " icons not set: " + e.Message);
            }
        }
#endif

        const string RiderModel = "Assets/Resources/ElectricRide/Characters/Rider.fbx";
        const string RiderController = "Assets/Resources/ElectricRide/Characters/RiderController.controller";
        const string RiderModelF = "Assets/Resources/ElectricRide/Characters/RiderF.fbx";
        const string RiderControllerF = "Assets/Resources/ElectricRide/Characters/RiderControllerF.controller";

        /// <summary>
        /// Animator controller of a character model: a locomotion blend tree (Idle, Walk, Run
        /// and a faster Run for the sprint, by speed in m/s), a Jump state while airborne and a
        /// Ride state, with the IK pass enabled for the riding pose.
        /// </summary>
        static void CreateRiderController(string RiderModel, string RiderController)
        {
            if (!File.Exists(RiderModel))
            {
                Debug.LogWarning("[Bootstrap] no character model, the procedural rider will be used");
                return;
            }
            AssetDatabase.ImportAsset(RiderModel, ImportAssetOptions.ForceUpdate);
            var clips = new Dictionary<string, AnimationClip>();
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(RiderModel))
                if (o is AnimationClip c && !c.name.StartsWith("__preview__")) clips[c.name] = c;
            Debug.Log("[Bootstrap] rider clips: " + string.Join(", ", clips.Keys));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(RiderModel);
            var animator = model != null ? model.GetComponent<Animator>() : null;
            var avatar = animator != null ? animator.avatar : null;
            Debug.Log($"[Bootstrap] rider avatar: {(avatar != null ? avatar.name : "none")}, human {(avatar != null && avatar.isHuman)}, valid {(avatar != null && avatar.isValid)}");
            if (!clips.TryGetValue("Idle", out var idle) || !clips.TryGetValue("Walk", out var walk) || !clips.TryGetValue("Run", out var run))
            {
                Debug.LogError("[Bootstrap] the rider clips Idle, Walk and Run are missing");
                return;
            }
            AssetDatabase.DeleteAsset(RiderController);
            var controller = UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(RiderController);
            controller.AddParameter("Speed", AnimatorControllerParameterType.Float);
            controller.AddParameter("Riding", AnimatorControllerParameterType.Bool);
            controller.AddParameter("Crash", AnimatorControllerParameterType.Trigger);
            var layers = controller.layers;
            layers[0].iKPass = true;
            controller.layers = layers;
            var sm = controller.layers[0].stateMachine;
            var tree = new UnityEditor.Animations.BlendTree
            {
                name = "Locomotion",
                blendType = UnityEditor.Animations.BlendTreeType.Simple1D,
                blendParameter = "Speed",
                useAutomaticThresholds = false,
                hideFlags = HideFlags.HideInHierarchy
            };
            AssetDatabase.AddObjectToAsset(tree, controller);
            tree.AddChild(idle, 0f);
            tree.AddChild(walk, 1.35f);
            tree.AddChild(run, 4.6f);
            tree.AddChild(run, 7.8f);
            // the sprint: the same run, faster strides
            var kids = tree.children;
            kids[3].timeScale = 1.45f;
            tree.children = kids;
            controller.AddParameter("Airborne", AnimatorControllerParameterType.Bool);
            var loco = sm.AddState("Locomotion");
            loco.motion = tree;
            var ride = sm.AddState("Ride");
            ride.motion = idle;
            ride.iKOnFeet = false;
            sm.defaultState = loco;
            // jump: legs tucked while in the air, back to walking on landing
            if (clips.TryGetValue("Jump", out var jumpClip))
            {
                var jump = sm.AddState("Jump");
                jump.motion = jumpClip;
                jump.speed = 0.85f;
                var up = loco.AddTransition(jump);
                up.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Airborne");
                up.hasExitTime = false;
                up.duration = 0.08f;
                var land = jump.AddTransition(loco);
                land.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0f, "Airborne");
                land.hasExitTime = false;
                land.duration = 0.12f;
                var jumpToRide = jump.AddTransition(ride);
                jumpToRide.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Riding");
                jumpToRide.hasExitTime = false;
                jumpToRide.duration = 0.2f;
            }
            else Debug.LogWarning("[Bootstrap] no Jump clip in " + RiderModel);
            var toRide = loco.AddTransition(ride);
            toRide.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Riding");
            toRide.hasExitTime = false;
            toRide.duration = 0.3f;
            var toLoco = ride.AddTransition(loco);
            toLoco.AddCondition(UnityEditor.Animations.AnimatorConditionMode.IfNot, 0f, "Riding");
            toLoco.hasExitTime = false;
            toLoco.duration = 0.3f;
            // crash: thrown off the scooter, lands face down, gets back up
            if (clips.TryGetValue("Fall", out var fall) && clips.TryGetValue("GetUp", out var getUp))
            {
                var fallState = sm.AddState("Fall");
                fallState.motion = fall;
                var getUpState = sm.AddState("GetUp");
                getUpState.motion = getUp;
                getUpState.speed = 1.35f;
                var crash = sm.AddAnyStateTransition(fallState);
                crash.AddCondition(UnityEditor.Animations.AnimatorConditionMode.If, 0f, "Crash");
                crash.hasExitTime = false;
                crash.duration = 0.12f;
                crash.canTransitionToSelf = false;
                var rise = fallState.AddTransition(getUpState);
                rise.hasExitTime = true;
                rise.exitTime = 1f;
                rise.duration = 0.45f;
                var back = getUpState.AddTransition(loco);
                back.hasExitTime = true;
                back.exitTime = 0.94f;
                back.duration = 0.3f;
            }
            else Debug.LogWarning("[Bootstrap] no Fall/GetUp clips: crashes will not be animated");
            EditorUtility.SetDirty(controller);
            AssetDatabase.SaveAssets();
            Debug.Log("[Bootstrap] rider controller created");
        }

        static void CreateScene()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var game = new GameObject("Game");
            game.AddComponent<GameBootstrap>();
            var sky = AssetDatabase.LoadAssetAtPath<Material>(MaterialsDir + "/" + MaterialLibrary.SkyName + ".mat");
            if (sky != null) RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.66f, 0.82f);
            RenderSettings.ambientEquatorColor = new Color(0.62f, 0.6f, 0.56f);
            RenderSettings.ambientGroundColor = new Color(0.3f, 0.28f, 0.25f);
            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            Debug.Log("[Bootstrap] Scene saved: " + ScenePath);
        }
    }
}
