#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using TMPro;
using AshenCrown.Audio;
using AshenCrown.Battle;
using AshenCrown.Core;
using AshenCrown.Overworld;
using AshenCrown.UI;

public class GameProjectBuilder
{
    private static TMP_FontAsset mainFont;
    private static Sprite uiPanelSprite;
    private static Sprite uiButtonSprite;
    private static Sprite uiBarFillSprite;
    private static Material particleMat;

    [MenuItem("Tools/Build Full JRPG (Ashen Crown) + EXE")]
    public static void BuildAllAndCompile()
    {
        Debug.Log("=== [AshenCrown] Starting full JRPG project build ===");

        ConfigureProjectSettings();
        ImportTMPIfNeeded();
        PrepareFontsAndSprites();
        CreateAnimations();

        // Build UI & World Prefabs
        var prefabs = CreatePrefabs();

        // Build Scenes
        BuildMainMenuScene(prefabs);
        BuildLocationScene(1, "Loc1_AshenWoods", "Локация I: Пепельный Лес", prefabs);
        BuildLocationScene(2, "Loc2_FleshCatacombs", "Локация II: Катакомбы Плоти", prefabs);
        BuildLocationScene(3, "Loc3_SunkenCathedral", "Локация III: Затонувший Собор", prefabs);
        BuildLocationScene(4, "Loc4_AbyssalThrone", "Локация IV: Тронный Зал Безумия", prefabs);

        EditorBuildSettings.scenes = new[]
        {
            new EditorBuildSettingsScene("Assets/Scenes/MainMenu.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Loc1_AshenWoods.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Loc2_FleshCatacombs.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Loc3_SunkenCathedral.unity", true),
            new EditorBuildSettingsScene("Assets/Scenes/Loc4_AbyssalThrone.unity", true)
        };

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Compile Windows Standalone EXE
        string buildDir = "Z:/unity/Build_AshenCrown";
        if (!Directory.Exists(buildDir)) Directory.CreateDirectory(buildDir);
        string exePath = buildDir + "/AshenCrown.exe";

        var options = new BuildPlayerOptions
        {
            scenes = new[]
            {
                "Assets/Scenes/MainMenu.unity",
                "Assets/Scenes/Loc1_AshenWoods.unity",
                "Assets/Scenes/Loc2_FleshCatacombs.unity",
                "Assets/Scenes/Loc3_SunkenCathedral.unity",
                "Assets/Scenes/Loc4_AbyssalThrone.unity"
            },
            locationPathName = exePath,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        };

        var report = BuildPipeline.BuildPlayer(options);
        Debug.Log("=== [AshenCrown] Build finished with result: " + report.summary.result + " ===");
        if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
        {
            throw new Exception("Build failed: " + report.summary.result);
        }
    }

    private static void ConfigureProjectSettings()
    {
        PlayerSettings.productName = "Ashen Crown";
        PlayerSettings.companyName = "DarkFantasyStudio";
        PlayerSettings.defaultScreenWidth = 1280;
        PlayerSettings.defaultScreenHeight = 720;
        PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
        PlayerSettings.resizableWindow = true;

        // Add Sorting Layers cleanly
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty sortingLayers = tagManager.FindProperty("m_SortingLayers");
        string[] desiredLayers = { "Default", "Background", "Floor", "EncounterZone", "Interactables", "Characters", "Effects", "UI" };
        sortingLayers.ClearArray();
        for (int i = 0; i < desiredLayers.Length; i++)
        {
            sortingLayers.InsertArrayElementAtIndex(i);
            var entry = sortingLayers.GetArrayElementAtIndex(i);
            entry.FindPropertyRelative("name").stringValue = desiredLayers[i];
            entry.FindPropertyRelative("uniqueID").intValue = i == 0 ? 0 : (1000 + i);
        }
        tagManager.ApplyModifiedProperties();
    }

    private static void ImportTMPIfNeeded()
    {
        if (!Directory.Exists("Assets/TextMesh Pro"))
        {
            string pkg = "Library/PackageCache/com.unity.textmeshpro@3.0.7/Package Resources/TMP Essential Resources.unitypackage";
            if (File.Exists(pkg))
            {
                AssetDatabase.ImportPackage(pkg, false);
                AssetDatabase.Refresh();
            }
        }
    }

    private static void PrepareFontsAndSprites()
    {
        // Configure all pixel-art sprites for crisp 64 PPU Point filtering
        string[] pngs = Directory.GetFiles("Assets/ArtAssets", "*.png", SearchOption.AllDirectories);
        foreach (string p in pngs)
        {
            string unityPath = p.Replace("\\", "/");
            TextureImporter imp = AssetImporter.GetAtPath(unityPath) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spritePixelsPerUnit = 64f;
                bool isHandDrawn = unityPath.Contains("/Enemies/")
                    || unityPath.Contains("/Bosses/")
                    || unityPath.Contains("/BattleBackgrounds/")
                    || unityPath.Contains("/BattleEffects/")
                    || unityPath.Contains("HeroPortrait")
                    || unityPath.Contains("DropShadow")
                    || unityPath.Contains("LightHalo")
                    || unityPath.Contains("Vignette")
                    || unityPath.Contains("BattleStart");
                imp.filterMode = isHandDrawn ? FilterMode.Bilinear : FilterMode.Point;
                imp.textureCompression = TextureImporterCompression.Uncompressed;
                if (unityPath.EndsWith("GothicPanel.png"))
                {
                    imp.spriteBorder = new Vector4(14, 14, 14, 14);
                }
                else if (unityPath.EndsWith("GothicButton.png"))
                {
                    imp.spriteBorder = new Vector4(10, 10, 10, 10);
                }
                else if (unityPath.EndsWith("RichFog.png"))
                {
                    imp.wrapMode = TextureWrapMode.Repeat;
                }
                imp.SaveAndReimport();
            }
        }

        // Create Dynamic Cyrillic TMP Font Asset from Georgia.ttf
        string fontPath = "Assets/Fonts/Georgia SDF.asset";
        mainFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(fontPath);
        if (mainFont == null)
        {
            Font ttf = AssetDatabase.LoadAssetAtPath<Font>("Assets/Fonts/Georgia.ttf");
            if (ttf != null)
            {
                mainFont = TMP_FontAsset.CreateFontAsset(ttf);
                mainFont.name = "Georgia SDF";
                AssetDatabase.CreateAsset(mainFont, fontPath);
                if (mainFont.material != null)
                {
                    mainFont.material.name = "Georgia SDF Material";
                    AssetDatabase.AddObjectToAsset(mainFont.material, mainFont);
                }
                if (mainFont.atlasTexture != null)
                {
                    mainFont.atlasTexture.name = "Georgia SDF Atlas";
                    AssetDatabase.AddObjectToAsset(mainFont.atlasTexture, mainFont);
                }
                EditorUtility.SetDirty(mainFont);
                AssetDatabase.SaveAssets();
            }
        }

        uiPanelSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ArtAssets/UI/GothicPanel.png");
        uiButtonSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ArtAssets/UI/GothicButton.png");
        uiBarFillSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/ArtAssets/UI/BarFillWhite.png");

        // Ensure subfolders exist in AssetDatabase
        foreach (string folder in new[] { "Assets/Prefabs/Effects", "Assets/Prefabs/Overworld", "Assets/Prefabs/UI", "Assets/Animations/Player", "Assets/Animations/Battle" })
        {
            Directory.CreateDirectory(folder);
        }
        AssetDatabase.Refresh();

        // Particle material
        Texture2D pTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ArtAssets/UI/ParticleSoft.png");
        Shader pShader = Shader.Find("Particles/Standard Unlit");
        if (pShader == null) pShader = Shader.Find("Sprites/Default");
        particleMat = new Material(pShader);
        if (particleMat.HasProperty("_Mode")) particleMat.SetFloat("_Mode", 2f);
        particleMat.mainTexture = pTex;
        AssetDatabase.CreateAsset(particleMat, "Assets/Prefabs/Effects/AshParticleMat.mat");
    }

    private static void CreateAnimations()
    {
        // 1. Player Overworld Animator Controller
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath("Assets/Animations/Player/PlayerOverworld.controller");
        ctrl.AddParameter("IsMoving", AnimatorControllerParameterType.Bool);
        ctrl.AddParameter("MoveX", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("MoveY", AnimatorControllerParameterType.Float);

        Sprite d1 = LoadSprite("Assets/ArtAssets/Player/Hero_down_1.png");
        Sprite d2 = LoadSprite("Assets/ArtAssets/Player/Hero_down_2.png");
        Sprite u1 = LoadSprite("Assets/ArtAssets/Player/Hero_up_1.png");
        Sprite u2 = LoadSprite("Assets/ArtAssets/Player/Hero_up_2.png");
        Sprite s1 = LoadSprite("Assets/ArtAssets/Player/Hero_side_1.png");
        Sprite s2 = LoadSprite("Assets/ArtAssets/Player/Hero_side_2.png");

        var clipIdle = CreateSpriteAnim("Assets/Animations/Player/HeroIdle.anim", new[] { d1 }, 2f, true);
        var clipDown = CreateSpriteAnim("Assets/Animations/Player/HeroWalkDown.anim", new[] { d1, d2 }, 6f, true);
        var clipUp = CreateSpriteAnim("Assets/Animations/Player/HeroWalkUp.anim", new[] { u1, u2 }, 6f, true);
        var clipSide = CreateSpriteAnim("Assets/Animations/Player/HeroWalkSide.anim", new[] { s1, s2 }, 6f, true);

        var sm = ctrl.layers[0].stateMachine;
        var stIdle = sm.AddState("Idle"); stIdle.motion = clipIdle;
        var stDown = sm.AddState("WalkDown"); stDown.motion = clipDown;
        var stUp = sm.AddState("WalkUp"); stUp.motion = clipUp;
        var stSide = sm.AddState("WalkSide"); stSide.motion = clipSide;
        sm.defaultState = stIdle;

        // Transitions
        var tToDown = stIdle.AddTransition(stDown); tToDown.AddCondition(AnimatorConditionMode.If, 0, "IsMoving"); tToDown.AddCondition(AnimatorConditionMode.Less, -0.1f, "MoveY"); tToDown.hasExitTime = false; tToDown.duration = 0f;
        var tToUp = stIdle.AddTransition(stUp); tToUp.AddCondition(AnimatorConditionMode.If, 0, "IsMoving"); tToUp.AddCondition(AnimatorConditionMode.Greater, 0.1f, "MoveY"); tToUp.hasExitTime = false; tToUp.duration = 0f;
        var tToSide = stIdle.AddTransition(stSide); tToSide.AddCondition(AnimatorConditionMode.If, 0, "IsMoving"); tToSide.hasExitTime = false; tToSide.duration = 0f;

        foreach (var st in new[] { stDown, stUp, stSide })
        {
            var back = st.AddTransition(stIdle);
            back.AddCondition(AnimatorConditionMode.IfNot, 0, "IsMoving");
            back.hasExitTime = false;
            back.duration = 0f;
        }

        // Cross-transitions when changing direction while moving
        var dToUp = stDown.AddTransition(stUp); dToUp.AddCondition(AnimatorConditionMode.Greater, 0.2f, "MoveY"); dToUp.hasExitTime = false; dToUp.duration = 0f;
        var uToDown = stUp.AddTransition(stDown); uToDown.AddCondition(AnimatorConditionMode.Less, -0.2f, "MoveY"); uToDown.hasExitTime = false; uToDown.duration = 0f;

        // 2. Enemy Battle Arena Animator (Hit Shake)
        var battleCtrl = AnimatorController.CreateAnimatorControllerAtPath("Assets/Animations/Battle/EnemyArena.controller");
        battleCtrl.AddParameter("Hit", AnimatorControllerParameterType.Trigger);

        var arenaIdle = new AnimationClip { frameRate = 30 };
        var idleCurve = AnimationCurve.EaseInOut(0f, 1f, 1f, 1.02f);
        idleCurve.AddKey(2f, 1f);
        arenaIdle.SetCurve("", typeof(RectTransform), "m_LocalScale.x", idleCurve);
        arenaIdle.SetCurve("", typeof(RectTransform), "m_LocalScale.y", idleCurve);
        var idleSet = AnimationUtility.GetAnimationClipSettings(arenaIdle); idleSet.loopTime = true; AnimationUtility.SetAnimationClipSettings(arenaIdle, idleSet);
        AssetDatabase.CreateAsset(arenaIdle, "Assets/Animations/Battle/ArenaIdle.anim");

        var arenaHit = new AnimationClip { frameRate = 60 };
        var shakeX = new AnimationCurve(
            new Keyframe(0f, 0f), new Keyframe(0.05f, -18f), new Keyframe(0.10f, 18f),
            new Keyframe(0.15f, -10f), new Keyframe(0.20f, 10f), new Keyframe(0.26f, 0f));
        arenaHit.SetCurve("", typeof(RectTransform), "m_AnchoredPosition.x", shakeX);
        var hitSet = AnimationUtility.GetAnimationClipSettings(arenaHit); hitSet.loopTime = false; AnimationUtility.SetAnimationClipSettings(arenaHit, hitSet);
        AssetDatabase.CreateAsset(arenaHit, "Assets/Animations/Battle/ArenaHit.anim");

        var bsm = battleCtrl.layers[0].stateMachine;
        var bIdle = bsm.AddState("Idle"); bIdle.motion = arenaIdle;
        var bHit = bsm.AddState("Hit"); bHit.motion = arenaHit;
        bsm.defaultState = bIdle;
        var toHit = bIdle.AddTransition(bHit); toHit.AddCondition(AnimatorConditionMode.If, 0, "Hit"); toHit.hasExitTime = false; toHit.duration = 0f;
        var hitDone = bHit.AddTransition(bIdle); hitDone.hasExitTime = true; hitDone.exitTime = 0.95f; hitDone.duration = 0.05f;
    }

    private static AnimationClip CreateSpriteAnim(string path, Sprite[] sprites, float fps, bool loop)
    {
        var clip = new AnimationClip { frameRate = fps };
        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        var keys = new ObjectReferenceKeyframe[sprites.Length];
        for (int i = 0; i < sprites.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = sprites[i] };
        }
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        var settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        AssetDatabase.CreateAsset(clip, path);
        return clip;
    }

    private class PrefabPack
    {
        public GameObject bonfire;
        public GameObject chest;
        public GameObject loreNote;
        public GameObject portal;
        public GameObject bossOverworld;
        public GameObject relicShrine;
        public GameObject ashParticles;
        public GameObject enemyCard;
        public GameObject submenuBtn;
    }

    private static PrefabPack CreatePrefabs()
    {
        var pack = new PrefabPack();

        // Ambient Ash ParticleSystem Prefab
        GameObject ashObj = new GameObject("AmbientAshParticles");
        var ps = ashObj.AddComponent<ParticleSystem>();
        var main = ps.main;
        main.startLifetime = 4.5f;
        main.startSpeed = 0.6f;
        main.startSize = 0.14f;
        main.startColor = new Color(0.85f, 0.78f, 0.78f, 0.45f);
        main.maxParticles = 120;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(24f, 14f, 1f);
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.x = new ParticleSystem.MinMaxCurve(-0.4f);
        vel.y = new ParticleSystem.MinMaxCurve(-0.5f);
        var rend = ashObj.GetComponent<ParticleSystemRenderer>();
        rend.material = particleMat;
        rend.sortingLayerName = "Effects";
        pack.ashParticles = PrefabUtility.SaveAsPrefabAsset(ashObj, "Assets/Prefabs/Effects/AmbientAshParticles.prefab");
        UnityEngine.Object.DestroyImmediate(ashObj);

        // Bonfire Prefab
        pack.bonfire = CreateInteractablePrefab("Bonfire", "Assets/ArtAssets/Environment/Bonfire_Lit.png", InteractableKind.Bonfire, new Color(1f, 0.45f, 0.15f, 0.9f), "Assets/Prefabs/Overworld/Bonfire.prefab");
        pack.chest = CreateInteractablePrefab("Chest", "Assets/ArtAssets/Environment/Chest_Closed.png", InteractableKind.Chest, new Color(1f, 0.85f, 0.35f, 0.9f), "Assets/Prefabs/Overworld/Chest.prefab");
        pack.loreNote = CreateInteractablePrefab("LoreNote", "Assets/ArtAssets/Environment/LoreNote.png", InteractableKind.LoreNote, Color.clear, "Assets/Prefabs/Overworld/LoreNote.prefab");
        pack.portal = CreateInteractablePrefab("LocationPortal", "Assets/ArtAssets/Environment/Portal_Locked.png", InteractableKind.LocationPortal, new Color(0.7f, 0.3f, 1f, 0.8f), "Assets/Prefabs/Overworld/LocationPortal.prefab");
        pack.bossOverworld = CreateInteractablePrefab("BossEncounter", "Assets/ArtAssets/Environment/Boss1_Overworld.png", InteractableKind.BossEncounter, new Color(0.9f, 0.15f, 0.2f, 0.8f), "Assets/Prefabs/Overworld/BossEncounter.prefab");
        pack.relicShrine = CreateInteractablePrefab("RelicShrine", "Assets/ArtAssets/Environment/RelicShrine.png", InteractableKind.RelicShrine, new Color(0.5f, 0.85f, 1f, 0.9f), "Assets/Prefabs/Overworld/RelicShrine.prefab");

        // UI Prefabs: Enemy Card (transparent card over backdrop + ground shadow + readable nameplate)
        GameObject card = new GameObject("EnemyCardPrefab", typeof(RectTransform), typeof(Image), typeof(Button));
        card.GetComponent<RectTransform>().sizeDelta = new Vector2(260, 275);
        card.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0f);

        GameObject eShadow = new GameObject("EnemyShadow", typeof(RectTransform), typeof(Image));
        eShadow.transform.SetParent(card.transform, false);
        var shRt = eShadow.GetComponent<RectTransform>();
        shRt.anchorMin = new Vector2(0.5f, 0.5f); shRt.anchorMax = new Vector2(0.5f, 0.5f);
        shRt.anchoredPosition = new Vector2(0f, -24f);
        shRt.sizeDelta = new Vector2(180f, 52f);
        var shImg = eShadow.GetComponent<Image>();
        shImg.sprite = LoadSprite("Assets/ArtAssets/UI/DropShadow.png");
        shImg.color = new Color(0f, 0f, 0f, 0.72f);
        shImg.raycastTarget = false;

        GameObject eSprite = new GameObject("EnemySprite", typeof(RectTransform), typeof(Image));
        eSprite.transform.SetParent(card.transform, false);
        var esRt = eSprite.GetComponent<RectTransform>();
        esRt.anchorMin = new Vector2(0.5f, 0.58f); esRt.anchorMax = new Vector2(0.5f, 0.58f);
        esRt.sizeDelta = new Vector2(210, 195);
        eSprite.GetComponent<Image>().preserveAspect = true;

        GameObject plate = new GameObject("NamePlateBg", typeof(RectTransform), typeof(Image));
        plate.transform.SetParent(card.transform, false);
        var plRt = plate.GetComponent<RectTransform>();
        plRt.anchoredPosition = new Vector2(0, -84); plRt.sizeDelta = new Vector2(228, 72);
        var plImg = plate.GetComponent<Image>();
        plImg.sprite = uiPanelSprite;
        plImg.type = Image.Type.Sliced;
        plImg.color = new Color(0.75f, 0.72f, 0.78f, 0.88f);
        plImg.raycastTarget = false;

        var nameTxt = CreateTMP("NameText", card.transform, "Enemy", 14, TextAlignmentOptions.Center, new Vector2(0, -61), new Vector2(222, 24));
        CreateBar("HpBarBg", "HpFill", card.transform, new Vector2(0, -85), new Vector2(205, 14), new Color(0.78f, 0.12f, 0.16f, 1f));
        CreateTMP("HpText", card.transform, "100/100", 12, TextAlignmentOptions.Center, new Vector2(0, -85), new Vector2(205, 16));
        CreateBar("AtbBarBg", "AtbFill", card.transform, new Vector2(0, -106), new Vector2(205, 10), new Color(0.88f, 0.72f, 0.22f, 1f));

        pack.enemyCard = PrefabUtility.SaveAsPrefabAsset(card, "Assets/Prefabs/UI/EnemyCardPrefab.prefab");
        UnityEngine.Object.DestroyImmediate(card);

        // UI Prefab: Submenu Button
        GameObject sBtn = CreateStyledButton("SubmenuButtonPrefab", null, "Действие", new Vector2(0, 0), new Vector2(540, 38));
        pack.submenuBtn = PrefabUtility.SaveAsPrefabAsset(sBtn, "Assets/Prefabs/UI/SubmenuButtonPrefab.prefab");
        UnityEngine.Object.DestroyImmediate(sBtn);

        return pack;
    }

    private static GameObject CreateInteractablePrefab(string name, string spritePath, InteractableKind kind, Color pColor, string savePath)
    {
        GameObject go = new GameObject(name);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = LoadSprite(spritePath);
        sr.sortingLayerName = "Interactables";

        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = new Vector2(1.1f, 1.1f);

        var inter = go.AddComponent<OverworldInteractable>();
        inter.kind = kind;
        if (kind == InteractableKind.Chest) inter.openedSprite = LoadSprite("Assets/ArtAssets/Environment/Chest_Open.png");
        if (kind == InteractableKind.LocationPortal) inter.activePortalSprite = LoadSprite("Assets/ArtAssets/Environment/Portal_Active.png");

        var ys = go.AddComponent<YSortRenderer>();
        ys.isStaticProp = (kind != InteractableKind.BossEncounter);
        ys.yOffset = -0.2f;

        if (kind == InteractableKind.Bonfire || kind == InteractableKind.BossEncounter || kind == InteractableKind.LocationPortal || kind == InteractableKind.RelicShrine)
        {
            string haloPath = kind == InteractableKind.BossEncounter
                ? "Assets/ArtAssets/UI/LightHalo_Red.png"
                : (kind == InteractableKind.Bonfire ? "Assets/ArtAssets/UI/LightHalo_Warm.png" : "Assets/ArtAssets/UI/LightHalo_Blue.png");
            AddLightHalo(go.transform, haloPath, kind == InteractableKind.Bonfire ? 3.8f : 3.2f,
                kind == InteractableKind.Bonfire ? new Color(1f, 0.65f, 0.30f, 0.45f)
                : (kind == InteractableKind.BossEncounter ? new Color(1f, 0.2f, 0.25f, 0.38f) : new Color(0.45f, 0.8f, 1f, 0.38f)));
        }

        if (kind == InteractableKind.BossEncounter)
        {
            AddDropShadow(go.transform, new Vector3(0f, -0.34f, 0f), 1.15f);
        }

        if (pColor.a > 0f)
        {
            GameObject pObj = new GameObject("BurstParticles");
            pObj.transform.SetParent(go.transform, false);
            var ps = pObj.AddComponent<ParticleSystem>();
            var m = ps.main;
            m.playOnAwake = false;
            m.loop = false;
            m.duration = 0.6f;
            m.startLifetime = 0.8f;
            m.startSpeed = 2.2f;
            m.startSize = 0.16f;
            m.startColor = pColor;
            var em = ps.emission;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 18) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.35f;
            var pr = pObj.GetComponent<ParticleSystemRenderer>();
            pr.material = particleMat; pr.sortingLayerName = "Effects";
            inter.interactParticles = ps;
        }

        GameObject saved = PrefabUtility.SaveAsPrefabAsset(go, savePath);
        UnityEngine.Object.DestroyImmediate(go);
        return saved;
    }

    // =========================================================================
    // MAIN MENU SCENE
    // =========================================================================
    private static void BuildMainMenuScene(PrefabPack prefabs)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // Camera
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.transform.position = new Vector3(0, 0, -10);
        var cam = camObj.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 5f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.04f, 0.07f, 1f);
        camObj.AddComponent<AudioListener>();

        // Persistent Singletons
        new GameObject("GameSession").AddComponent<GameSession>();
        CreateAudioManagerObject();

        // Ambient Ash
        PrefabUtility.InstantiatePrefab(prefabs.ashParticles);

        // EventSystem
        CreateEventSystem();

        // Canvas
        var canvasObj = CreateCanvas("MainMenuCanvas");
        var ctrl = canvasObj.AddComponent<MainMenuController>();

        // Gothic Backdrop Image + Drifting Fog + Dark Vignette
        GameObject bgImgObj = new GameObject("Backdrop", typeof(RectTransform), typeof(Image));
        bgImgObj.transform.SetParent(canvasObj.transform, false);
        var bgRt = bgImgObj.GetComponent<RectTransform>();
        bgRt.anchorMin = Vector2.zero; bgRt.anchorMax = Vector2.one; bgRt.sizeDelta = Vector2.zero;
        var bgImg = bgImgObj.GetComponent<Image>();
        bgImg.sprite = LoadSprite("Assets/ArtAssets/BattleBackgrounds/MainMenuBg.png");
        bgImg.color = new Color(0.62f, 0.54f, 0.60f, 1f);

        AddFogAndVignette(canvasObj.transform, 0.14f, 0.85f);

        // Title
        ctrl.titleText = CreateTMP("TitleText", canvasObj.transform, "<b>ASHEN CROWN</b>\n<size=24><color=#cc6666>Пепельная Корона — Dark Fantasy ATB JRPG</color></size>", 60, TextAlignmentOptions.Center, new Vector2(0, 165), new Vector2(960, 150));

        // Buttons
        var playBtn = CreateStyledButton("PlayButton", canvasObj.transform, "НАЧАТЬ ПУТЬ", new Vector2(0, -10), new Vector2(320, 56));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(playBtn.GetComponent<Button>().onClick, ctrl.OnPlayClicked);

        var guideBtn = CreateStyledButton("GuideButton", canvasObj.transform, "ПРАВИЛА И УПРАВЛЕНИЕ", new Vector2(0, -82), new Vector2(320, 50));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(guideBtn.GetComponent<Button>().onClick, ctrl.OnToggleGuideClicked);

        var quitBtn = CreateStyledButton("QuitButton", canvasObj.transform, "ВЫХОД", new Vector2(0, -150), new Vector2(320, 48));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(quitBtn.GetComponent<Button>().onClick, ctrl.OnQuitClicked);

        // Guide Panel
        GameObject guidePanel = CreatePanel("GuidePanel", canvasObj.transform, new Vector2(0, 0), new Vector2(820, 480));
        ctrl.guidePanel = guidePanel;
        CreateTMP("GuideText", guidePanel.transform,
            "<b>ЦЕЛЬ ИГРЫ:</b>\n" +
            "Пройдите 4 проклятые локации, сокрушите их Владык и свергните Короля Пепла.\n\n" +
            "<b>УПРАВЛЕНИЕ:</b>\n" +
            "• <b>WASD / Стрелки</b> — шаг; <b>Shift</b> — спринт; <b>E / Пробел</b> — осмотр и боссы\n" +
            "• <b>Tab / I / Esc</b> — персонаж, инвентарь, экипировка и прокачка\n" +
            "• <b>В бою:</b> <b>[1–5]</b> — действия (и <b>[1–9]</b> в подменю), <b>[A / D]</b> — цель, <b>[Esc]</b> — назад\n\n" +
            "<b>МЕХАНИКА БОЯ (ATB):</b>\n" +
            "• Навык <b>Выстрел (BREAK!)</b> сбивает шкалу ATB и прерывает ульту босса!\n" +
            "• Через <b>ПРЕДМЕТЫ</b> в бою можно бесплатно сменить оружие/броню без траты хода.\n" +
            "• У <b>Матери Воронов</b> сперва бейте слуг; у <b>Палача</b> отсекайте части тела.\n" +
            "• Против <b>Бессмертного Епископа</b> найдите <i>Освящённый серебряный клинок</i> в Соборе.",
            19, TextAlignmentOptions.TopLeft, new Vector2(0, 25), new Vector2(760, 360));
        var closeGuide = CreateStyledButton("CloseGuideBtn", guidePanel.transform, "ЗАКРЫТЬ", new Vector2(0, -195), new Vector2(220, 44));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeGuide.GetComponent<Button>().onClick, ctrl.OnToggleGuideClicked);
        guidePanel.SetActive(false);

        EditorSceneManager.SaveScene(scene, "Assets/Scenes/MainMenu.unity");
    }

    // =========================================================================
    // LOCATION SCENES (1..4)
    // =========================================================================
    private static void BuildLocationScene(int locIndex, string sceneName, string locTitle, PrefabPack prefabs)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        CreateEventSystem();

        // Camera (Zoomed closer for crisp RPG Maker pixel scale!)
        GameObject camObj = new GameObject("Main Camera");
        camObj.tag = "MainCamera";
        camObj.transform.position = new Vector3(-13, 0, -10);
        var cam = camObj.AddComponent<Camera>();
        cam.orthographic = true; cam.orthographicSize = 3.7f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.03f, 0.05f, 1f);
        camObj.AddComponent<AudioListener>();
        var camFollow = camObj.AddComponent<CameraFollow2D>();
        camFollow.minBounds = new Vector2(-9.5f, -5.2f);
        camFollow.maxBounds = new Vector2(9.5f, 5.2f);

        // Ambient Ash
        PrefabUtility.InstantiatePrefab(prefabs.ashParticles);

        // Build 32x18 Multi-Room Map with Black Souls II Props
        BuildLocationMap(locIndex, prefabs);

        // Player
        GameObject player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(-13f, 0f, 0f);
        var sr = player.AddComponent<SpriteRenderer>();
        sr.sprite = LoadSprite("Assets/ArtAssets/Player/Hero_down_1.png");
        sr.sortingLayerName = "Characters";

        var rb = player.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var col = player.AddComponent<BoxCollider2D>();
        col.size = new Vector2(0.65f, 0.65f);

        var anim = player.AddComponent<Animator>();
        anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Player/PlayerOverworld.controller");

        var ctrl = player.AddComponent<PlayerOverworldController>();
        ctrl.locationIndex = locIndex;
        ctrl.animator = anim;
        ctrl.spriteRenderer = sr;

        var playerSort = player.AddComponent<YSortRenderer>();
        playerSort.isStaticProp = false;
        playerSort.yOffset = -0.32f;

        AddDropShadow(player.transform, new Vector3(0f, -0.36f, 0f), 0.9f);
        AddLightHalo(player.transform, "Assets/ArtAssets/UI/LightHalo_Warm.png", 4.6f, new Color(1f, 0.85f, 0.65f, 0.22f), false);

        // Dust particle trail under player feet
        GameObject dust = new GameObject("StepDust");
        dust.transform.SetParent(player.transform, false);
        dust.transform.localPosition = new Vector3(0f, -0.35f, 0f);
        var dps = dust.AddComponent<ParticleSystem>();
        var dm = dps.main; dm.startLifetime = 0.4f; dm.startSpeed = 0.4f; dm.startSize = 0.14f; dm.startColor = new Color(0.55f, 0.5f, 0.48f, 0.45f);
        var dem = dps.emission; dem.rateOverTime = 10f; dem.enabled = false;
        var drend = dust.GetComponent<ParticleSystemRenderer>(); drend.material = particleMat; drend.sortingLayerName = "Effects";
        ctrl.stepParticles = dps;

        camFollow.target = player.transform;

        // Systems: SpriteLibrary, ATBBattleManager, OverworldHUD, BattleUI
        GameObject sysObj = new GameObject("LocationSystems");
        PopulateSpriteLibrary(sysObj.AddComponent<SpriteLibrary>());
        sysObj.AddComponent<ATBBattleManager>();

        BuildOverworldAndBattleUI(locTitle, prefabs);

        EditorSceneManager.SaveScene(scene, $"Assets/Scenes/{sceneName}.unity");
    }

    private static void BuildLocationMap(int locIndex, PrefabPack prefabs)
    {
        Sprite floorMapSp = LoadSprite($"Assets/ArtAssets/Environment/Loc{locIndex}_FloorMap.png");
        Sprite wallTopSp = LoadSprite($"Assets/ArtAssets/Environment/Loc{locIndex}_WallTop.png");
        Sprite wallFrontSp = LoadSprite($"Assets/ArtAssets/Environment/Loc{locIndex}_WallFront.png");

        GameObject mapRoot = new GameObject("EnvironmentMap");

        // Single seamless pre-composited RPG Floor + Roads + Shadows + Decals
        GameObject floorObj = new GameObject($"Loc{locIndex}_FloorMap");
        floorObj.transform.SetParent(mapRoot.transform, false);
        floorObj.transform.position = Vector3.zero;
        var fsr = floorObj.AddComponent<SpriteRenderer>();
        fsr.sprite = floorMapSp;
        fsr.sortingLayerName = "Floor";
        fsr.sortingOrder = -100;

        int halfW = 16, halfH = 9;
        System.Func<int, int, bool> isDungeonWallCell = (gx, gy) =>
        {
            if (gx == -halfW || gx == halfW || gy == -halfH || gy == halfH) return true;
            if (locIndex == 1) return false;
            if (gx == -7 && Mathf.Abs(gy) >= 2 && Mathf.Abs(gy) <= 6) return true;
            if (gx == 1 && Mathf.Abs(gy) >= 2 && Mathf.Abs(gy) <= 6) return true;
            if (gx == 8 && Mathf.Abs(gy) >= 3 && Mathf.Abs(gy) <= 7) return true;
            return false;
        };

        for (int gx = -halfW; gx <= halfW; gx++)
        {
            for (int gy = -halfH; gy <= halfH; gy++)
            {
                if (!isDungeonWallCell(gx, gy)) continue;

                if (locIndex == 1)
                {
                    // Loc 1 outer boundary collider (visually framed by dense tree clusters below!)
                    GameObject bCol = new GameObject("ForestBoundary");
                    bCol.transform.SetParent(mapRoot.transform, false);
                    bCol.transform.position = new Vector3(gx, gy, 0f);
                    bCol.AddComponent<BoxCollider2D>();
                }
                else
                {
                    bool southOpen = (gy > -halfH) && !isDungeonWallCell(gx, gy - 1);
                    CreateTileObj("Wall", southOpen ? wallFrontSp : wallTopSp, "Interactables", new Vector3(gx, gy, 0f), mapRoot.transform, true);
                }
            }
        }

        // Dense Tree Line & Decorative Black Souls II Props per Location
        PlaceLocationProps(locIndex, mapRoot.transform);

        // Encounter Zone Triggers
        CreateEncounterZone("EncounterZone_West", new Vector3(-3f, 0f, 0f), new Vector2(6.5f, 7.5f), 11f + locIndex * 1.5f, mapRoot.transform);
        CreateEncounterZone("EncounterZone_East", new Vector3(4.5f, 0f, 0f), new Vector2(6.5f, 7.5f), 12f + locIndex * 1.5f, mapRoot.transform);

        // Bonfire at safe west sanctuary
        var bf = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.bonfire, mapRoot.transform);
        bf.transform.position = new Vector3(-13f, 3.6f, 0f);
        bf.GetComponent<OverworldInteractable>().uniqueId = $"bonfire_loc{locIndex}";

        // Lore Note Pedestal near start giving boss tip
        var note = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.loreNote, mapRoot.transform);
        note.transform.position = new Vector3(-10.5f, -2.3f, 0f);
        note.GetComponent<OverworldInteractable>().loreMessage = GetBossLoreHint(locIndex);

        if (locIndex == 1)
        {
            PlaceChest(prefabs.chest, mapRoot.transform, "loc1_chest_sword", "executioner_blade", 1, new Vector3(-3f, -6.8f, 0f));
            PlaceChest(prefabs.chest, mapRoot.transform, "loc1_chest_flask", "crimson_flask", 2, new Vector3(5f, 6.8f, 0f));
            PlaceBoss(prefabs.bossOverworld, mapRoot.transform, 1, "boss_1", "Assets/ArtAssets/Environment/Boss1_Overworld.png", new Vector3(11.3f, 0f, 0f));
            PlacePortal(prefabs.portal, mapRoot.transform, 1, 2, "Loc2_FleshCatacombs", new Vector3(14.3f, 0f, 0f));
        }
        else if (locIndex == 2)
        {
            PlaceChest(prefabs.chest, mapRoot.transform, "loc2_chest_halberd", "blood_halberd", 1, new Vector3(-3f, 6.8f, 0f));
            PlaceChest(prefabs.chest, mapRoot.transform, "loc2_chest_armor", "crypt_plate", 1, new Vector3(5f, -6.8f, 0f));
            PlaceBoss(prefabs.bossOverworld, mapRoot.transform, 2, "boss_2", "Assets/ArtAssets/Environment/Boss2_Overworld.png", new Vector3(11.3f, 0f, 0f));
            PlacePortal(prefabs.portal, mapRoot.transform, 2, 3, "Loc3_SunkenCathedral", new Vector3(14.3f, 0f, 0f));
        }
        else if (locIndex == 3)
        {
            PlaceChest(prefabs.chest, mapRoot.transform, "loc3_chest_vestment", "cathedral_vestment", 1, new Vector3(-3f, 6.8f, 0f));
            PlaceChest(prefabs.chest, mapRoot.transform, "loc3_chest_urn", "fire_urn", 2, new Vector3(5f, 6.8f, 0f));

            var shrine = (GameObject)PrefabUtility.InstantiatePrefab(prefabs.relicShrine, mapRoot.transform);
            shrine.transform.position = new Vector3(1f, -7.2f, 0f);
            shrine.GetComponent<OverworldInteractable>().uniqueId = "shrine_silver_blade";

            PlaceBoss(prefabs.bossOverworld, mapRoot.transform, 3, "boss_3", "Assets/ArtAssets/Environment/Boss3_Overworld.png", new Vector3(11.3f, 0f, 0f));
            PlacePortal(prefabs.portal, mapRoot.transform, 3, 4, "Loc4_AbyssalThrone", new Vector3(14.3f, 0f, 0f));
        }
        else if (locIndex == 4)
        {
            PlaceChest(prefabs.chest, mapRoot.transform, "loc4_chest_greatsword", "ashen_greatsword", 1, new Vector3(-3f, 6.8f, 0f));
            PlaceChest(prefabs.chest, mapRoot.transform, "loc4_chest_carapace", "abyssal_carapace", 1, new Vector3(5f, -6.8f, 0f));
            PlaceChest(prefabs.chest, mapRoot.transform, "loc4_chest_elixir", "lucidity_elixir", 2, new Vector3(-3f, -6.8f, 0f));
            PlaceBoss(prefabs.bossOverworld, mapRoot.transform, 4, "boss_4", "Assets/ArtAssets/Environment/Boss4_Overworld.png", new Vector3(11.3f, 0f, 0f));
        }
    }

    private static void PlaceLocationProps(int locIndex, Transform parent)
    {
        if (locIndex == 1)
        {
            // Dense dark forest canopy perimeter + woodland dividers
            for (float x = -15.5f; x <= 15.5f; x += 2.2f)
            {
                PlaceProp("Prop_TreeCluster", new Vector3(x, 8.6f, 0f), parent, false);
                PlaceProp("Prop_TreeCluster", new Vector3(x, -8.3f, 0f), parent, false);
            }
            for (float y = -6.5f; y <= 6.5f; y += 2.2f)
            {
                PlaceProp("Prop_TreeCluster", new Vector3(-15.5f, y, 0f), parent, false);
                PlaceProp("Prop_TreeCluster", new Vector3(15.6f, y, 0f), parent, false);
            }
            // Woodland dividers separating sanctuary / clearings / boss glade
            foreach (var p in new[] {
                new Vector3(-7.0f, 5.8f, 0f), new Vector3(-7.0f, 3.6f, 0f),
                new Vector3(-7.0f, -3.6f, 0f), new Vector3(-7.0f, -5.8f, 0f),
                new Vector3(1.0f, 5.8f, 0f), new Vector3(1.0f, 3.6f, 0f),
                new Vector3(1.0f, -3.6f, 0f), new Vector3(1.0f, -5.8f, 0f),
                new Vector3(8.2f, 5.2f, 0f), new Vector3(8.2f, -5.2f, 0f)
            })
            {
                PlaceProp("Prop_TreeCluster", p, parent, true);
            }

            PlaceProp("Prop_DeadTree", new Vector3(-9.5f, 5.2f, 0f), parent, true);
            PlaceProp("Prop_DeadTree", new Vector3(-4.8f, 6.2f, 0f), parent, true);
            PlaceProp("Prop_TallDeadTree", new Vector3(6.8f, -5.8f, 0f), parent, true);
            PlaceProp("Prop_Grave", new Vector3(-10.2f, 4.0f, 0f), parent, true);
            PlaceProp("Prop_Grave", new Vector3(-8.8f, -5.0f, 0f), parent, true);
            PlaceProp("Prop_Grave", new Vector3(3.2f, -6.2f, 0f), parent, true);
            PlaceProp("Prop_Lamp", new Vector3(-11.4f, 3.5f, 0f), parent, true, "Warm");
            PlaceProp("Prop_Lamp", new Vector3(10.0f, 2.5f, 0f), parent, false, "Warm");
            PlaceProp("Prop_Lamp", new Vector3(10.0f, -2.5f, 0f), parent, false, "Warm");
        }
        else if (locIndex == 2)
        {
            PlaceProp("Prop_Cage", new Vector3(-14.2f, 6.6f, 0f), parent, true);
            PlaceProp("Prop_Cage", new Vector3(-10.5f, 6.6f, 0f), parent, true);
            PlaceProp("Prop_Cage", new Vector3(11.2f, 5.8f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(-8.5f, 2.5f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(-8.5f, -2.5f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(6.5f, 2.8f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(6.5f, -2.8f, 0f), parent, true);
            PlaceProp("Prop_RitualTable", new Vector3(11.2f, -5.6f, 0f), parent, true);
            PlaceProp("Prop_Sarcophagus", new Vector3(-14.0f, -6.2f, 0f), parent, true);
            PlaceProp("Prop_SkullPile", new Vector3(-9.8f, -4.6f, 0f), parent, false);
            PlaceProp("Prop_Bones", new Vector3(-4.5f, -5.8f, 0f), parent, false);
            PlaceProp("Prop_Bones", new Vector3(3.2f, 5.2f, 0f), parent, false);
            PlaceProp("Prop_Candelabra", new Vector3(-11.5f, 3.4f, 0f), parent, false, "Warm");
            PlaceProp("Prop_Candelabra", new Vector3(9.8f, 2.4f, 0f), parent, false, "Red");
            PlaceProp("Prop_Candelabra", new Vector3(9.8f, -2.4f, 0f), parent, false, "Red");
        }
        else if (locIndex == 3)
        {
            PlaceProp("Prop_AngelStatue", new Vector3(-10.5f, 6.2f, 0f), parent, true);
            PlaceProp("Prop_AngelStatue", new Vector3(-14.2f, 6.2f, 0f), parent, true);
            PlaceProp("Prop_GargoyleStatue", new Vector3(11.0f, 5.4f, 0f), parent, true);
            PlaceProp("Prop_GargoyleStatue", new Vector3(11.0f, -5.4f, 0f), parent, true);
            PlaceProp("Prop_GargoyleStatue", new Vector3(-1.2f, -6.6f, 0f), parent, true);
            PlaceProp("Prop_MossPillar", new Vector3(-8.5f, 2.5f, 0f), parent, true);
            PlaceProp("Prop_MossPillar", new Vector3(-8.5f, -2.5f, 0f), parent, true);
            PlaceProp("Prop_MossPillar", new Vector3(6.5f, 2.8f, 0f), parent, true);
            PlaceProp("Prop_MossPillar", new Vector3(6.5f, -2.8f, 0f), parent, true);
            PlaceProp("Prop_Lectern", new Vector3(-10.5f, 2.8f, 0f), parent, true, "Blue");
            PlaceProp("Prop_Candelabra", new Vector3(-14.0f, 4.4f, 0f), parent, false, "Blue");
            PlaceProp("Prop_Candelabra", new Vector3(3.0f, -6.4f, 0f), parent, false, "Blue");
            PlaceProp("Prop_Candelabra", new Vector3(9.8f, 2.4f, 0f), parent, false, "Blue");
            PlaceProp("Prop_Candelabra", new Vector3(9.8f, -2.4f, 0f), parent, false, "Blue");
        }
        else
        {
            PlaceProp("Prop_Banner", new Vector3(-13.8f, 7.4f, 0f), parent, false);
            PlaceProp("Prop_Banner", new Vector3(-9.5f, 7.4f, 0f), parent, false);
            PlaceProp("Prop_Banner", new Vector3(10.5f, 7.4f, 0f), parent, false);
            PlaceProp("Prop_Banner", new Vector3(13.8f, 7.4f, 0f), parent, false);
            PlaceProp("Prop_Sarcophagus", new Vector3(-14.0f, -6.2f, 0f), parent, true);
            PlaceProp("Prop_RitualTable", new Vector3(-10.2f, 5.8f, 0f), parent, true);
            PlaceProp("Prop_FallenPillar", new Vector3(-5.0f, -5.8f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(-8.5f, 2.5f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(-8.5f, -2.5f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(6.5f, 2.8f, 0f), parent, true);
            PlaceProp("Prop_Pillar", new Vector3(6.5f, -2.8f, 0f), parent, true);
            PlaceProp("Prop_GargoyleStatue", new Vector3(11.0f, 4.8f, 0f), parent, true);
            PlaceProp("Prop_GargoyleStatue", new Vector3(11.0f, -4.8f, 0f), parent, true);
            PlaceProp("Prop_Candelabra", new Vector3(9.8f, 2.4f, 0f), parent, false, "Red");
            PlaceProp("Prop_Candelabra", new Vector3(9.8f, -2.4f, 0f), parent, false, "Red");
            PlaceProp("Prop_Candelabra", new Vector3(-11.4f, 3.0f, 0f), parent, false, "Warm");
            PlaceProp("Prop_SkullPile", new Vector3(9.6f, -6.2f, 0f), parent, false);
        }
    }

    private static void PlaceProp(string propName, Vector3 pos, Transform parent, bool collider, string glowKind = null)
    {
        Sprite sp = LoadSprite($"Assets/ArtAssets/Environment/Props/{propName}.png");
        if (sp == null) return;
        GameObject go = new GameObject(propName);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = "Interactables";
        var ys = go.AddComponent<YSortRenderer>();
        ys.isStaticProp = true;
        ys.yOffset = -0.25f;

        if (collider)
        {
            var col = go.AddComponent<BoxCollider2D>();
            col.size = new Vector2(0.8f, 0.65f);
        }

        if (!string.IsNullOrEmpty(glowKind))
        {
            string hPath = glowKind == "Red"
                ? "Assets/ArtAssets/UI/LightHalo_Red.png"
                : (glowKind == "Blue" ? "Assets/ArtAssets/UI/LightHalo_Blue.png" : "Assets/ArtAssets/UI/LightHalo_Warm.png");
            Color hc = glowKind == "Red"
                ? new Color(1f, 0.28f, 0.25f, 0.35f)
                : (glowKind == "Blue" ? new Color(0.4f, 0.75f, 1f, 0.34f) : new Color(1f, 0.72f, 0.35f, 0.38f));
            AddLightHalo(go.transform, hPath, 3.2f, hc);
        }
    }

    private static string GetBossLoreHint(int loc)
    {
        switch (loc)
        {
            case 1: return "<i>Записка охотника:</i>\n«Мать Воронов в конце леса укрывается за живыми перьями своих слуг. Пока живы её вороны — твои удары почти бессильны. Сундук с хорошим клинком спрятан в южной роще.»";
            case 2: return "<i>Дневник палача:</i>\n«Палача Безликого не одолеть обычным боем. Целиться нужно по частям тела: отсеки сперва руки с тесаком и цепью, затем ноги и голову!»";
            case 3: return "<i>Молитва собора:</i>\n«Бессмертный Епископ отражает простую сталь. Лишь <b>Освящённый серебряный клинок</b> из южного святилища (его охраняет Золотой Страж) способен пробить его проклятие.»";
            default: return "<i>Последнее пророчество:</i>\n«Король Пепла обладает тремя обличиями. В третьей фазе он заряжает Кару Затмения — используй <b>Защиту</b>, чтобы пережить удар!»";
        }
    }

    private static void CreateTileObj(string name, Sprite sp, string layer, Vector3 pos, Transform parent, bool collider)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = layer;
        if (collider)
        {
            go.AddComponent<BoxCollider2D>();
            var ys = go.AddComponent<YSortRenderer>();
            ys.isStaticProp = true;
            ys.yOffset = -0.30f;
        }
    }

    private static void CreateEncounterZone(string name, Vector3 pos, Vector2 size, float rate, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
        var col = go.AddComponent<BoxCollider2D>();
        col.isTrigger = true;
        col.size = size;
        var ez = go.AddComponent<EncounterZone>();
        ez.dangerRatePerUnit = rate;
    }

    private static void PlaceChest(GameObject prefab, Transform parent, string id, string itemId, int count, Vector3 pos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;
        var inter = go.GetComponent<OverworldInteractable>();
        inter.uniqueId = id;
        inter.rewardItemId = itemId;
        inter.rewardCount = count;
    }

    private static void PlaceBoss(GameObject prefab, Transform parent, int locIdx, string enemyId, string spritePath, Vector3 pos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;
        go.GetComponent<SpriteRenderer>().sprite = LoadSprite(spritePath);
        var inter = go.GetComponent<OverworldInteractable>();
        inter.bossLocationIndex = locIdx;
        inter.bossEnemyId = enemyId;
    }

    private static void PlacePortal(GameObject prefab, Transform parent, int reqBoss, int targetLoc, string targetScene, Vector3 pos)
    {
        var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
        go.transform.position = pos;
        var inter = go.GetComponent<OverworldInteractable>();
        inter.requiredBossDefeated = reqBoss;
        inter.targetLocationIndex = targetLoc;
        inter.targetSceneName = targetScene;
        inter.targetSpawnPos = new Vector3(-13f, 0f, 0f);
    }

    // =========================================================================
    // OVERWORLD + BATTLE UI BUILDER
    // =========================================================================
    private static void BuildOverworldAndBattleUI(string locTitle, PrefabPack prefabs)
    {
        GameObject canvasObj = CreateCanvas("GameCanvas");

        // Atmospheric Overworld Drifting Fog & Dark Vignette (non-blocking)
        AddFogAndVignette(canvasObj.transform, 0.11f, 0.72f);

        // 1. Overworld HUD
        var hud = canvasObj.AddComponent<OverworldHUDController>();
        GameObject hudPanel = CreatePanel("OverworldHUDPanel", canvasObj.transform, new Vector2(-420, 258), new Vector2(410, 184));
        hud.locationTitleText = CreateTMP("LocTitle", hudPanel.transform, locTitle, 18, TextAlignmentOptions.Left, new Vector2(0, 68), new Vector2(380, 26));
        hud.objectiveText = CreateTMP("ObjectiveText", hudPanel.transform, "Цель: Исследовать локацию", 13, TextAlignmentOptions.Left, new Vector2(0, 44), new Vector2(380, 22));
        hud.objectiveText.color = new Color(0.95f, 0.80f, 0.45f, 1f);
        hud.statsSummaryText = CreateTMP("StatsText", hudPanel.transform, "Ур.1 | АТК 20 | ЗАЩ 6 | ЛВК 10", 14, TextAlignmentOptions.Left, new Vector2(0, 20), new Vector2(380, 22));
        hud.hpFill = CreateBar("HpBg", "HpFill", hudPanel.transform, new Vector2(-55, -8), new Vector2(260, 18), new Color(0.75f, 0.12f, 0.16f, 1f));
        hud.hpText = CreateTMP("HpText", hudPanel.transform, "HP: 110/110", 13, TextAlignmentOptions.Center, new Vector2(-55, -8), new Vector2(260, 18));
        hud.mpFill = CreateBar("MpBg", "MpFill", hudPanel.transform, new Vector2(-55, -34), new Vector2(260, 16), new Color(0.22f, 0.38f, 0.85f, 1f));
        hud.mpText = CreateTMP("MpText", hudPanel.transform, "MP: 40/40", 13, TextAlignmentOptions.Center, new Vector2(-55, -34), new Vector2(260, 16));
        hud.dangerFill = CreateBar("DangerBg", "DangerFill", hudPanel.transform, new Vector2(-55, -62), new Vector2(260, 12), new Color(0.65f, 0.25f, 0.78f, 1f));
        CreateTMP("DangerLbl", hudPanel.transform, "Опасность энкаунтера", 12, TextAlignmentOptions.Left, new Vector2(95, -62), new Vector2(160, 16));

        // Top-right Quick Menu Buttons
        var charBtn = CreateStyledButton("CharMenuBtn", canvasObj.transform, "ПЕРСОНАЖ [Tab]", new Vector2(515, 320), new Vector2(210, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(charBtn.GetComponent<Button>().onClick, hud.ToggleCharacterMenu);
        var menuBtn = CreateStyledButton("BackToMenuBtn", canvasObj.transform, "В МЕНЮ", new Vector2(515, 270), new Vector2(210, 38));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(menuBtn.GetComponent<Button>().onClick, hud.OnReturnToMainMenu);

        // Prompt
        hud.promptText = CreateTMP("PromptText", canvasObj.transform, "", 22, TextAlignmentOptions.Center, new Vector2(0, -295), new Vector2(720, 45));

        // Message Panel
        GameObject msgPanel = CreatePanel("MessagePanel", canvasObj.transform, new Vector2(0, -170), new Vector2(780, 210));
        hud.messagePanel = msgPanel;
        hud.messageText = CreateTMP("MessageText", msgPanel.transform, "", 19, TextAlignmentOptions.TopLeft, new Vector2(0, 20), new Vector2(730, 130));
        var msgOk = CreateStyledButton("MsgOkBtn", msgPanel.transform, "ПРОДОЛЖИТЬ [E]", new Vector2(0, -70), new Vector2(230, 40));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(msgOk.GetComponent<Button>().onClick, hud.CloseAllModals);

        // Character / Inventory / Level Up Panel
        GameObject charPanel = CreatePanel("CharacterPanel", canvasObj.transform, new Vector2(0, 0), new Vector2(760, 540));
        hud.characterPanel = charPanel;
        hud.charDetailsText = CreateTMP("CharDetails", charPanel.transform, "", 17, TextAlignmentOptions.TopLeft, new Vector2(-175, 165), new Vector2(370, 175));
        hud.statPointsText = CreateTMP("StatPts", charPanel.transform, "", 16, TextAlignmentOptions.Left, new Vector2(175, 220), new Vector2(360, 40));

        GameObject statGroup = new GameObject("StatButtonsGroup", typeof(RectTransform));
        statGroup.transform.SetParent(charPanel.transform, false);
        hud.statButtonsGroup = statGroup;
        CreateStatButton(statGroup.transform, "+4 Атака", new Vector2(105, 170), hud, "ATK");
        CreateStatButton(statGroup.transform, "+3 Защита", new Vector2(265, 170), hud, "DEF");
        CreateStatButton(statGroup.transform, "+3 Ловкость", new Vector2(105, 122), hud, "AGI");
        CreateStatButton(statGroup.transform, "+25 HP / +8 MP", new Vector2(265, 122), hud, "HP");

        CreateTMP("InvHeader", charPanel.transform, "<b>ИНВЕНТАРЬ И ЭКИПИРОВКА (прокрутка колёсиком):</b>", 18, TextAlignmentOptions.Left, new Vector2(0, 50), new Vector2(700, 28));
        GameObject invScroll = new GameObject("InventoryScrollView", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
        invScroll.transform.SetParent(charPanel.transform, false);
        var invScrollRt = invScroll.GetComponent<RectTransform>();
        invScrollRt.anchoredPosition = new Vector2(0, -90); invScrollRt.sizeDelta = new Vector2(680, 240);
        invScroll.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.02f);
        invScroll.GetComponent<Mask>().showMaskGraphic = false;

        GameObject invCont = new GameObject("InventoryContainer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        invCont.transform.SetParent(invScroll.transform, false);
        var invRt = invCont.GetComponent<RectTransform>();
        invRt.anchorMin = new Vector2(0, 1); invRt.anchorMax = new Vector2(1, 1);
        invRt.pivot = new Vector2(0.5f, 1); invRt.anchoredPosition = Vector2.zero; invRt.sizeDelta = Vector2.zero;
        var invVlg = invCont.GetComponent<VerticalLayoutGroup>();
        invVlg.spacing = 6f; invVlg.childAlignment = TextAnchor.UpperCenter;
        invVlg.childControlHeight = false; invVlg.childForceExpandHeight = false;
        invCont.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var invSr = invScroll.GetComponent<ScrollRect>();
        invSr.content = invRt; invSr.viewport = invScrollRt;
        invSr.horizontal = false; invSr.vertical = true; invSr.scrollSensitivity = 28f;
        invSr.movementType = ScrollRect.MovementType.Clamped;

        hud.inventoryContainer = invCont.transform;
        hud.inventoryButtonPrefab = prefabs.submenuBtn;
        var closeChar = CreateStyledButton("CloseCharBtn", charPanel.transform, "ЗАКРЫТЬ [Tab / Esc]", new Vector2(0, -238), new Vector2(240, 40));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeChar.GetComponent<Button>().onClick, hud.ToggleCharacterMenu);

        // Game Over Panel
        GameObject goPanel = CreatePanel("GameOverPanel", canvasObj.transform, Vector2.zero, new Vector2(640, 380));
        hud.gameOverPanel = goPanel;
        CreateTMP("GOTitle", goPanel.transform, "<color=#cc2233><b>ВЫ ПОГЛОЩЕНЫ ТЬМОЙ</b></color>", 34, TextAlignmentOptions.Center, new Vector2(0, 120), new Vector2(580, 60));
        hud.gameOverStatsText = CreateTMP("GOStats", goPanel.transform, "", 19, TextAlignmentOptions.Center, new Vector2(0, 45), new Vector2(560, 55));
        var bRespawn = CreateStyledButton("RespawnBtn", goPanel.transform, "ВОЗРОДИТЬСЯ У КОСТРА", new Vector2(0, -25), new Vector2(320, 46));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(bRespawn.GetComponent<Button>().onClick, hud.OnRespawnAtBonfire);
        var bRestart = CreateStyledButton("RestartBtn", goPanel.transform, "ЗАНОВО С НАЧАЛА", new Vector2(0, -82), new Vector2(320, 44));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(bRestart.GetComponent<Button>().onClick, hud.OnRestartFullGame);
        var bMenu = CreateStyledButton("GoMenuBtn", goPanel.transform, "ГЛАВНОЕ МЕНЮ", new Vector2(0, -138), new Vector2(320, 42));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(bMenu.GetComponent<Button>().onClick, hud.OnReturnToMainMenu);

        // Victory Panel
        GameObject vicPanel = CreatePanel("VictoryPanel", canvasObj.transform, Vector2.zero, new Vector2(700, 430));
        hud.victoryPanel = vicPanel;
        CreateTMP("VicTitle", vicPanel.transform, "<color=#ffdd66><b>КОРОЛЬ ПЕПЛА ПОВЕРЖЕН!</b></color>", 34, TextAlignmentOptions.Center, new Vector2(0, 145), new Vector2(640, 60));
        hud.victoryStatsText = CreateTMP("VicStats", vicPanel.transform, "", 20, TextAlignmentOptions.Center, new Vector2(0, 25), new Vector2(620, 150));
        var vRestart = CreateStyledButton("VicRestartBtn", vicPanel.transform, "ИГРАТЬ ЗАНОВО", new Vector2(-130, -140), new Vector2(230, 48));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(vRestart.GetComponent<Button>().onClick, hud.OnRestartFullGame);
        var vMenu = CreateStyledButton("VicMenuBtn", vicPanel.transform, "ГЛАВНОЕ МЕНЮ", new Vector2(130, -140), new Vector2(230, 48));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(vMenu.GetComponent<Button>().onClick, hud.OnReturnToMainMenu);

        // 2. ATB Battle Canvas Root
        var battleUI = canvasObj.AddComponent<BattleUIController>();
        GameObject bRoot = new GameObject("BattleRoot", typeof(RectTransform), typeof(Image));
        bRoot.transform.SetParent(canvasObj.transform, false);
        var bRt = bRoot.GetComponent<RectTransform>();
        bRt.anchorMin = Vector2.zero; bRt.anchorMax = Vector2.one; bRt.sizeDelta = Vector2.zero;
        bRoot.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.04f, 1f);
        battleUI.battleRoot = bRoot;

        // Fullscreen Battle Backdrop + Drifting Mist + Vignette
        GameObject bBg = new GameObject("BattleBackground", typeof(RectTransform), typeof(Image));
        bBg.transform.SetParent(bRoot.transform, false);
        var bBgRt = bBg.GetComponent<RectTransform>();
        bBgRt.anchorMin = Vector2.zero; bBgRt.anchorMax = Vector2.one; bBgRt.offsetMin = Vector2.zero; bBgRt.offsetMax = Vector2.zero;
        var bBgImg = bBg.GetComponent<Image>();
        bBgImg.color = new Color(0.86f, 0.82f, 0.88f, 1f);
        battleUI.battleBackgroundImage = bBgImg;

        AddFogAndVignette(bRoot.transform, 0.14f, 0.78f);

        // Enemy Arena
        GameObject arena = new GameObject("EnemyArena", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        arena.transform.SetParent(bRoot.transform, false);
        var aRt = arena.GetComponent<RectTransform>();
        aRt.anchoredPosition = new Vector2(0, 120); aRt.sizeDelta = new Vector2(1140, 285);
        var hlg = arena.GetComponent<HorizontalLayoutGroup>();
        hlg.childAlignment = TextAnchor.MiddleCenter; hlg.spacing = 20f;
        hlg.childControlWidth = false; hlg.childControlHeight = false;
        var arenaAnim = arena.AddComponent<Animator>();
        arenaAnim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/Animations/Battle/EnemyArena.controller");
        battleUI.enemyArenaAnimator = arenaAnim;
        battleUI.enemyCardContainer = arena.transform;
        battleUI.enemyCardPrefab = prefabs.enemyCard;

        // Boss 2 Composite Layered Sprites (Towering 265x265 Dismemberment Colossus + Shadow)
        GameObject b2Comp = new GameObject("Boss2Composite", typeof(RectTransform));
        b2Comp.transform.SetParent(bRoot.transform, false);
        b2Comp.GetComponent<RectTransform>().anchoredPosition = new Vector2(0, 185);
        b2Comp.GetComponent<RectTransform>().sizeDelta = new Vector2(265, 265);
        GameObject b2Shadow = new GameObject("Boss2Shadow", typeof(RectTransform), typeof(Image));
        b2Shadow.transform.SetParent(b2Comp.transform, false);
        var b2ShRt = b2Shadow.GetComponent<RectTransform>();
        b2ShRt.anchoredPosition = new Vector2(0, -108); b2ShRt.sizeDelta = new Vector2(260, 72);
        var b2ShImg = b2Shadow.GetComponent<Image>();
        b2ShImg.sprite = LoadSprite("Assets/ArtAssets/UI/DropShadow.png");
        b2ShImg.color = new Color(0f, 0f, 0f, 0.78f);
        b2ShImg.raycastTarget = false;
        battleUI.boss2CompositeContainer = b2Comp;
        battleUI.boss2LegsImg = CreateCompositeLayer("Legs", b2Comp.transform, "Assets/ArtAssets/Bosses/Boss2_Legs.png");
        battleUI.boss2TorsoImg = CreateCompositeLayer("Torso", b2Comp.transform, "Assets/ArtAssets/Bosses/Boss2_Torso.png");
        battleUI.boss2LeftArmImg = CreateCompositeLayer("LeftArm", b2Comp.transform, "Assets/ArtAssets/Bosses/Boss2_LeftArm.png");
        battleUI.boss2RightArmImg = CreateCompositeLayer("RightArm", b2Comp.transform, "Assets/ArtAssets/Bosses/Boss2_RightArm.png");
        b2Comp.SetActive(false);

        // Damage Flash Overlay & Floating Combat Text / VFX Layer
        GameObject flashGo = new GameObject("DamageFlashOverlay", typeof(RectTransform), typeof(Image));
        flashGo.transform.SetParent(bRoot.transform, false);
        var flashRt = flashGo.GetComponent<RectTransform>();
        flashRt.anchorMin = Vector2.zero; flashRt.anchorMax = Vector2.one; flashRt.offsetMin = Vector2.zero; flashRt.offsetMax = Vector2.zero;
        var flashImg = flashGo.GetComponent<Image>();
        flashImg.color = new Color(0.85f, 0.05f, 0.08f, 0f);
        flashImg.raycastTarget = false;
        battleUI.damageFlashOverlay = flashImg;

        GameObject floatLayer = new GameObject("FloatingTextLayer", typeof(RectTransform));
        floatLayer.transform.SetParent(bRoot.transform, false);
        var flRt = floatLayer.GetComponent<RectTransform>();
        flRt.anchorMin = Vector2.zero; flRt.anchorMax = Vector2.one; flRt.offsetMin = Vector2.zero; flRt.offsetMax = Vector2.zero;
        battleUI.floatingTextLayer = flRt;
        battleUI.uiFont = mainFont;

        // Combat Log Panel (compact dock)
        GameObject logPanel = CreatePanel("BattleLogPanel", bRoot.transform, new Vector2(0, -112), new Vector2(1180, 84));
        battleUI.battleLogText = CreateTMP("BattleLogText", logPanel.transform, "", 16, TextAlignmentOptions.TopLeft, Vector2.zero, new Vector2(1136, 66));

        // Bottom Hero HUD & Action Bar (Black Souls 2 + OMORI style)
        GameObject botPanel = CreatePanel("BattleBottomPanel", bRoot.transform, new Vector2(0, -248), new Vector2(1180, 178));

        // Portrait
        GameObject portObj = new GameObject("HeroPortrait", typeof(RectTransform), typeof(Image));
        portObj.transform.SetParent(botPanel.transform, false);
        var pRt = portObj.GetComponent<RectTransform>();
        pRt.anchoredPosition = new Vector2(-498, 0); pRt.sizeDelta = new Vector2(138, 138);
        battleUI.heroPortraitImage = portObj.GetComponent<Image>();

        // Hero Bars
        battleUI.heroStatusText = CreateTMP("HeroStatus", botPanel.transform, "Состояние: Спокойствие", 14, TextAlignmentOptions.Left, new Vector2(-240, 54), new Vector2(320, 24));
        battleUI.heroHpFill = CreateBar("HeroHpBg", "HeroHpFill", botPanel.transform, new Vector2(-240, 20), new Vector2(310, 20), new Color(0.75f, 0.12f, 0.16f, 1f));
        battleUI.heroHpText = CreateTMP("HeroHpTxt", botPanel.transform, "HP 110/110", 13, TextAlignmentOptions.Center, new Vector2(-240, 20), new Vector2(310, 20));
        battleUI.heroMpFill = CreateBar("HeroMpBg", "HeroMpFill", botPanel.transform, new Vector2(-240, -10), new Vector2(310, 18), new Color(0.22f, 0.38f, 0.85f, 1f));
        battleUI.heroMpText = CreateTMP("HeroMpTxt", botPanel.transform, "MP 40/40", 13, TextAlignmentOptions.Center, new Vector2(-240, -10), new Vector2(310, 18));
        battleUI.heroAtbFill = CreateBar("HeroAtbBg", "HeroAtbFill", botPanel.transform, new Vector2(-240, -42), new Vector2(310, 15), new Color(0.9f, 0.75f, 0.25f, 1f));
        CreateTMP("AtbLabel", botPanel.transform, "ATB ГОТОВНОСТЬ", 11, TextAlignmentOptions.Center, new Vector2(-240, -62), new Vector2(310, 16));

        // 5 Action Buttons with authentic RPG icons
        battleUI.attackBtn = CreateStyledButton("AttackBtn", botPanel.transform, "   [1] АТАКА", new Vector2(95, 36), new Vector2(215, 48)).GetComponent<Button>();
        AttachButtonIcon(battleUI.attackBtn.transform, "Assets/ArtAssets/UI/Icons/Icon_Sword.png");
        UnityEditor.Events.UnityEventTools.AddPersistentListener(battleUI.attackBtn.onClick, battleUI.OnAttackClicked);

        battleUI.skillsBtn = CreateStyledButton("SkillsBtn", botPanel.transform, "   [2] НАВЫКИ", new Vector2(328, 36), new Vector2(215, 48)).GetComponent<Button>();
        AttachButtonIcon(battleUI.skillsBtn.transform, "Assets/ArtAssets/UI/Icons/Icon_Skill.png");
        UnityEditor.Events.UnityEventTools.AddPersistentListener(battleUI.skillsBtn.onClick, battleUI.OnSkillsClicked);

        battleUI.itemsBtn = CreateStyledButton("ItemsBtn", botPanel.transform, "    [3] ПРЕДМЕТЫ", new Vector2(95, -24), new Vector2(215, 48)).GetComponent<Button>();
        AttachButtonIcon(battleUI.itemsBtn.transform, "Assets/ArtAssets/UI/Icons/Icon_Potion.png");
        UnityEditor.Events.UnityEventTools.AddPersistentListener(battleUI.itemsBtn.onClick, battleUI.OnItemsClicked);

        battleUI.guardBtn = CreateStyledButton("GuardBtn", botPanel.transform, "   [4] ЗАЩИТА", new Vector2(328, -24), new Vector2(215, 48)).GetComponent<Button>();
        AttachButtonIcon(battleUI.guardBtn.transform, "Assets/ArtAssets/UI/Icons/Icon_Guard.png");
        UnityEditor.Events.UnityEventTools.AddPersistentListener(battleUI.guardBtn.onClick, battleUI.OnGuardClicked);

        battleUI.fleeBtn = CreateStyledButton("FleeBtn", botPanel.transform, "  [5] ПОБЕГ", new Vector2(505, -24), new Vector2(124, 48)).GetComponent<Button>();
        AttachButtonIcon(battleUI.fleeBtn.transform, "Assets/ArtAssets/UI/Icons/Icon_Flee.png");
        UnityEditor.Events.UnityEventTools.AddPersistentListener(battleUI.fleeBtn.onClick, battleUI.OnFleeClicked);

        var hintTxt = CreateTMP("BattleHotkeysHint", botPanel.transform, "Цель: [A / D]  |  Действие: [1-5]  |  В подменю: [1-9]  |  Назад: [Esc]", 12, TextAlignmentOptions.Center, new Vector2(275, -66), new Vector2(580, 20));
        hintTxt.color = new Color(0.75f, 0.72f, 0.78f, 0.95f);

        // Submenu Overlay with ScrollRect + top-right Esc button
        GameObject subPanel = CreatePanel("SubmenuPanel", bRoot.transform, new Vector2(0, 35), new Vector2(640, 380));
        battleUI.submenuPanel = subPanel;
        CreateTMP("SubmenuHint", subPanel.transform, "<b>Выберите [1–9] или клик:</b>", 15, TextAlignmentOptions.Left, new Vector2(-70, 162), new Vector2(420, 24));
        var closeSubBtn = CreateStyledButton("CloseSubBtn", subPanel.transform, "Назад [Esc]", new Vector2(235, 162), new Vector2(120, 30));
        UnityEditor.Events.UnityEventTools.AddPersistentListener(closeSubBtn.GetComponent<Button>().onClick, battleUI.CloseSubmenu);

        GameObject subScroll = new GameObject("SubmenuScrollView", typeof(RectTransform), typeof(Image), typeof(Mask), typeof(ScrollRect));
        subScroll.transform.SetParent(subPanel.transform, false);
        var subScrollRt = subScroll.GetComponent<RectTransform>();
        subScrollRt.anchoredPosition = new Vector2(0, -16); subScrollRt.sizeDelta = new Vector2(590, 308);
        subScroll.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.02f);
        subScroll.GetComponent<Mask>().showMaskGraphic = false;

        GameObject subCont = new GameObject("SubmenuContainer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
        subCont.transform.SetParent(subScroll.transform, false);
        var subContRt = subCont.GetComponent<RectTransform>();
        subContRt.anchorMin = new Vector2(0, 1); subContRt.anchorMax = new Vector2(1, 1);
        subContRt.pivot = new Vector2(0.5f, 1); subContRt.anchoredPosition = Vector2.zero; subContRt.sizeDelta = Vector2.zero;
        var subVlg = subCont.GetComponent<VerticalLayoutGroup>();
        subVlg.spacing = 6f; subVlg.childAlignment = TextAnchor.UpperCenter;
        subVlg.childControlHeight = false; subVlg.childForceExpandHeight = false;
        subCont.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        var subSr = subScroll.GetComponent<ScrollRect>();
        subSr.content = subContRt; subSr.viewport = subScrollRt;
        subSr.horizontal = false; subSr.vertical = true; subSr.scrollSensitivity = 28f;
        subSr.movementType = ScrollRect.MovementType.Clamped;

        battleUI.submenuContainer = subCont.transform;
        battleUI.submenuButtonPrefab = prefabs.submenuBtn;
        subPanel.SetActive(false);

        // Encounter Swirl Transition & Scene Fade-In Overlays (non-blocking)
        GameObject swirlGo = new GameObject("BattleTransitionSwirl", typeof(RectTransform), typeof(Image));
        swirlGo.transform.SetParent(canvasObj.transform, false);
        var swRt = swirlGo.GetComponent<RectTransform>();
        swRt.anchorMin = Vector2.zero; swRt.anchorMax = Vector2.one; swRt.offsetMin = Vector2.zero; swRt.offsetMax = Vector2.zero;
        var swImg = swirlGo.GetComponent<Image>();
        swImg.sprite = LoadSprite("Assets/ArtAssets/UI/BattleStartSwirl.png");
        swImg.color = new Color(1f, 1f, 1f, 0f);
        swImg.raycastTarget = false;
        swirlGo.SetActive(false);
        hud.battleTransitionOverlay = swImg;

        GameObject fadeGo = new GameObject("SceneFadeOverlay", typeof(RectTransform), typeof(Image));
        fadeGo.transform.SetParent(canvasObj.transform, false);
        var fadeRt = fadeGo.GetComponent<RectTransform>();
        fadeRt.anchorMin = Vector2.zero; fadeRt.anchorMax = Vector2.one; fadeRt.offsetMin = Vector2.zero; fadeRt.offsetMax = Vector2.zero;
        var fadeImg = fadeGo.GetComponent<Image>();
        fadeImg.color = Color.black;
        fadeImg.raycastTarget = false;
        hud.fadeOverlay = fadeImg;

        // Battle Victory Banner
        GameObject vBan = CreatePanel("VictoryBanner", bRoot.transform, new Vector2(0, 40), new Vector2(540, 220));
        battleUI.victoryBanner = vBan;
        battleUI.victoryText = CreateTMP("VictoryText", vBan.transform, "", 22, TextAlignmentOptions.Center, new Vector2(0, 30), new Vector2(480, 110));
        var vicBtn = CreateStyledButton("VictoryContinueBtn", vBan.transform, "ПРОДОЛЖИТЬ", new Vector2(0, -60), new Vector2(230, 46));
        battleUI.victoryContinueBtn = vicBtn.GetComponent<Button>();
        UnityEditor.Events.UnityEventTools.AddPersistentListener(battleUI.victoryContinueBtn.onClick, battleUI.OnVictoryContinueClicked);
        vBan.SetActive(false);

        bRoot.SetActive(false);
    }

    // =========================================================================
    // HELPERS
    // =========================================================================
    private static void CreateStatButton(Transform parent, string label, Vector2 pos, OverworldHUDController hud, string statName)
    {
        var btn = CreateStyledButton("Btn_" + statName, parent, label, pos, new Vector2(150, 38)).GetComponent<Button>();
        UnityEditor.Events.UnityEventTools.AddStringPersistentListener(btn.onClick, hud.OnUpgradeStat, statName);
    }

    private static Image CreateCompositeLayer(string name, Transform parent, string spritePath)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        var img = go.GetComponent<Image>();
        img.sprite = LoadSprite(spritePath);
        img.preserveAspect = true;
        return img;
    }

    private static void PopulateSpriteLibrary(SpriteLibrary lib)
    {
        lib.heroPortraitNormal = LoadSprite("Assets/ArtAssets/Player/HeroPortrait.png");
        lib.heroPortraitHurt = LoadSprite("Assets/ArtAssets/Player/HeroPortraitHurt.png");
        lib.battleBackgrounds = new[]
        {
            LoadSprite("Assets/ArtAssets/BattleBackgrounds/BattleBg_Loc1.png"),
            LoadSprite("Assets/ArtAssets/BattleBackgrounds/BattleBg_Loc2.png"),
            LoadSprite("Assets/ArtAssets/BattleBackgrounds/BattleBg_Loc3.png"),
            LoadSprite("Assets/ArtAssets/BattleBackgrounds/BattleBg_Loc4.png")
        };

        string[] keys =
        {
            "Enemies/PossessedCrow", "Enemies/RotWolf", "Enemies/PaleBrigand",
            "Enemies/BoneCrawler", "Enemies/PlaguePriest", "Enemies/CryptWarden",
            "Enemies/BloodCultist", "Enemies/StoneGargoyle", "Enemies/RelicGuardian",
            "Enemies/WeepingPhantom", "Enemies/AbyssalNightmare",
            "Bosses/Boss1_RavenMother", "Bosses/Boss1_RavenMinion",
            "Bosses/Boss2_Torso", "Bosses/Boss2_LeftArm", "Bosses/Boss2_RightArm", "Bosses/Boss2_Legs",
            "Bosses/Boss3_ImmortalBishop",
            "Bosses/Boss4_Phase1", "Bosses/Boss4_Phase2", "Bosses/Boss4_Phase3"
        };
        foreach (string k in keys)
        {
            lib.sprites.Add(new NamedSprite { key = k, sprite = LoadSprite($"Assets/ArtAssets/{k}.png") });
        }

        lib.vfxSlash = LoadSpriteSequence("Assets/ArtAssets/BattleEffects/VFX_Slash", 6);
        lib.vfxImpact = LoadSpriteSequence("Assets/ArtAssets/BattleEffects/VFX_Impact", 6);
        lib.vfxFire = LoadSpriteSequence("Assets/ArtAssets/BattleEffects/VFX_Fire", 7);
        lib.vfxDark = LoadSpriteSequence("Assets/ArtAssets/BattleEffects/VFX_Dark", 8);
        lib.vfxGun = LoadSpriteSequence("Assets/ArtAssets/BattleEffects/VFX_Gun", 6);
        lib.vfxHeal = LoadSpriteSequence("Assets/ArtAssets/BattleEffects/VFX_Heal", 7);
    }

    private static Sprite[] LoadSpriteSequence(string prefix, int count)
    {
        var arr = new Sprite[count];
        for (int i = 0; i < count; i++) arr[i] = LoadSprite($"{prefix}_{i}.png");
        return arr;
    }

    private static void CreateAudioManagerObject()
    {
        GameObject go = new GameObject("AudioManager");
        var am = go.AddComponent<AudioManager>();
        am.menuMusic = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/MenuTheme_Alice.mp3");

        am.exploreMusicByLoc = new[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc1_Explore.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc2_Explore.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc3_Explore.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc4_Explore.mp3")
        };

        am.battleMusicByLoc = new[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc1_Battle.ogg"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc2_Battle.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc3_Battle.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc4_Battle.ogg")
        };

        am.bossMusicByLoc = new[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc1_Boss.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc2_Boss.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc3_Boss.mp3")
        };

        am.boss4PhaseMusic = new[]
        {
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc4_BossPhase1.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc4_BossPhase2.mp3"),
            AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/BGM/Loc4_BossPhase3.mp3")
        };

        am.sfxAttack = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Attack.ogg");
        am.sfxEnemyHit = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/EnemyHit.ogg");
        am.sfxDismember = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Dismember.ogg");
        am.sfxHeal = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Heal.ogg");
        am.sfxEncounter = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Encounter.ogg");
        am.sfxChest = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/ChestOpen.ogg");
        am.sfxLevelUp = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/LevelUp.ogg");
        am.sfxVictory = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Victory.ogg");
        am.sfxGameOver = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/GameOver.ogg");
        am.sfxMenuCursor = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/MenuCursor.ogg");
        am.sfxMenuConfirm = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/MenuConfirm.ogg");
        am.sfxShot = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Shot.ogg");
        am.sfxGuard = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Guard.ogg");
        am.sfxEquip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Equip.ogg");
        am.sfxFire = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Fire.ogg");
        am.sfxDark = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Dark.ogg");
        am.sfxCrit = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Audio/SFX/Crit.ogg");
    }

    private static void CreateEventSystem()
    {
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();
    }

    private static GameObject CreateCanvas(string name)
    {
        GameObject go = new GameObject(name);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280, 720);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return go;
    }

    private static GameObject CreatePanel(string name, Transform parent, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = uiPanelSprite;
        img.type = Image.Type.Sliced;
        img.color = new Color(1f, 1f, 1f, 0.95f);
        return go;
    }

    private static TextMeshProUGUI CreateTMP(string name, Transform parent, string text, int size, TextAlignmentOptions align, Vector2 pos, Vector2 boxSize)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = boxSize;
        var tmp = go.GetComponent<TextMeshProUGUI>();
        tmp.font = mainFont;
        tmp.text = text;
        tmp.fontSize = size;
        tmp.alignment = align;
        tmp.color = new Color(0.92f, 0.90f, 0.86f, 1f);
        tmp.enableWordWrapping = true;
        return tmp;
    }

    private static GameObject CreateStyledButton(string name, Transform parent, string text, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image), typeof(Button));
        if (parent != null) go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        var img = go.GetComponent<Image>();
        img.sprite = uiButtonSprite != null ? uiButtonSprite : uiPanelSprite;
        img.type = Image.Type.Sliced;
        img.color = Color.white;

        var btn = go.GetComponent<Button>();
        var cols = btn.colors;
        cols.normalColor = new Color(0.92f, 0.90f, 0.94f, 1f);
        cols.highlightedColor = new Color(1.25f, 0.86f, 0.88f, 1f);
        cols.pressedColor = new Color(0.75f, 0.35f, 0.38f, 1f);
        cols.disabledColor = new Color(0.45f, 0.45f, 0.48f, 0.55f);
        btn.colors = cols;

        CreateTMP("Label", go.transform, text, 15, TextAlignmentOptions.Center, Vector2.zero, size - new Vector2(14, 6));
        return go;
    }

    private static void AttachButtonIcon(Transform btnTransform, string iconPath)
    {
        Sprite sp = LoadSprite(iconPath);
        if (sp == null) return;
        GameObject iconGo = new GameObject("Icon", typeof(RectTransform), typeof(Image));
        iconGo.transform.SetParent(btnTransform, false);
        var rt = iconGo.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 0.5f); rt.anchorMax = new Vector2(0f, 0.5f);
        rt.anchoredPosition = new Vector2(18f, 0f);
        rt.sizeDelta = new Vector2(24f, 24f);
        var img = iconGo.GetComponent<Image>();
        img.sprite = sp;
        img.preserveAspect = true;
        img.raycastTarget = false;
    }

    private static void AddDropShadow(Transform parent, Vector3 localOffset, float scale)
    {
        Sprite sp = LoadSprite("Assets/ArtAssets/UI/DropShadow.png");
        if (sp == null) return;
        GameObject go = new GameObject("DropShadow");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localOffset;
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = "Floor";
        sr.sortingOrder = 5;
        sr.color = new Color(0f, 0f, 0f, 0.65f);
    }

    private static void AddLightHalo(Transform parent, string path, float scale, Color color, bool pulse = true)
    {
        Sprite sp = LoadSprite(path);
        if (sp == null) return;
        GameObject go = new GameObject("LightHalo");
        go.transform.SetParent(parent, false);
        go.transform.localScale = Vector3.one * scale;
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sp;
        sr.sortingLayerName = "Effects";
        sr.sortingOrder = -5;
        sr.color = color;
        if (pulse)
        {
            var lp = go.AddComponent<LightPulse2D>();
            lp.minAlpha = color.a * 0.7f;
            lp.maxAlpha = Mathf.Min(0.65f, color.a * 1.25f);
        }
    }

    private static void AddFogAndVignette(Transform parent, float fogAlpha, float vignetteAlpha)
    {
        Texture2D fogTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/ArtAssets/UI/RichFog.png");
        if (fogTex != null && fogAlpha > 0f)
        {
            fogTex.wrapMode = TextureWrapMode.Repeat;
            GameObject fogGo = new GameObject("DriftingFog", typeof(RectTransform), typeof(RawImage), typeof(DriftingFogOverlay));
            fogGo.transform.SetParent(parent, false);
            var frt = fogGo.GetComponent<RectTransform>();
            frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = Vector2.zero; frt.offsetMax = Vector2.zero;
            var raw = fogGo.GetComponent<RawImage>();
            raw.texture = fogTex;
            raw.uvRect = new Rect(0f, 0f, 1.5f, 1.5f);
            raw.color = new Color(0.85f, 0.86f, 0.92f, fogAlpha);
            raw.raycastTarget = false;
        }

        Sprite vigSp = LoadSprite("Assets/ArtAssets/UI/VignetteOverlay.png");
        if (vigSp != null && vignetteAlpha > 0f)
        {
            GameObject vigGo = new GameObject("VignetteOverlay", typeof(RectTransform), typeof(Image));
            vigGo.transform.SetParent(parent, false);
            var vrt = vigGo.GetComponent<RectTransform>();
            vrt.anchorMin = Vector2.zero; vrt.anchorMax = Vector2.one; vrt.offsetMin = Vector2.zero; vrt.offsetMax = Vector2.zero;
            var vimg = vigGo.GetComponent<Image>();
            vimg.sprite = vigSp;
            vimg.color = new Color(1f, 1f, 1f, vignetteAlpha);
            vimg.raycastTarget = false;
        }
    }

    private static Image CreateBar(string bgName, string fillName, Transform parent, Vector2 pos, Vector2 size, Color fillColor)
    {
        GameObject bg = new GameObject(bgName, typeof(RectTransform), typeof(Image));
        bg.transform.SetParent(parent, false);
        var rt = bg.GetComponent<RectTransform>();
        rt.anchoredPosition = pos; rt.sizeDelta = size;
        bg.GetComponent<Image>().color = new Color(0.05f, 0.04f, 0.06f, 1f);

        GameObject fill = new GameObject(fillName, typeof(RectTransform), typeof(Image));
        fill.transform.SetParent(bg.transform, false);
        var frt = fill.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(2, 2); frt.offsetMax = new Vector2(-2, -2);
        var img = fill.GetComponent<Image>();
        // Glossy white bar sprite so HP/MP/ATB/Danger tint colors render vibrantly!
        img.sprite = uiBarFillSprite != null ? uiBarFillSprite : uiPanelSprite;
        img.type = Image.Type.Filled;
        img.fillMethod = Image.FillMethod.Horizontal;
        img.color = fillColor;
        return img;
    }

    private static Sprite LoadSprite(string path)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
