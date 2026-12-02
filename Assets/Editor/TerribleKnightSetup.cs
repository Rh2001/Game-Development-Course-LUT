using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

public static class TerribleKnightSetup
{
    private const string ArtFolder = "Assets/Art/Terrible Knight";
    private const string SheetFolder = ArtFolder + "/Spritesheets";
    private const string DaggerArt = ArtFolder + "/Projectiles/dagger.png";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/TerribleKnight";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string PrefabPath = OutputFolder + "/TerribleKnight.prefab";
    private const string DaggerPath = OutputFolder + "/KnightDagger.prefab";

    // Every sheet is one row of 128x96 cells with the feet on the bottom row and the body centred at x 64.
    // The art is drawn at the hero's size, and the knight is the hero's size too.
    private const int CellWidth = 128;
    private const int CellHeight = 96;
    private const float Scale = 1f;

    private const string Sounds = "Assets/Sound Effects/";
    private const string HeroSounds = "Assets/Art/gothicvania-cemetery-files/Assets/Phaser Demo/assets/sounds/";

    private static readonly (string key, string sheet)[] Sheets =
    {
        ("idle", "player-Idle"), ("run", "player-Run"), ("crouch", "player-Crouch"), ("jump", "player-Jump"),
        ("slash", "player-Sword Slash"), ("crouchSlash", "player-CrouchSwordSlash"), ("up", "player-Attack Up"),
        ("side", "player-AttackSide"), ("crouchAttack", "player-Attack Crouch"), ("airSlash", "player-AirSwordSlash"),
        ("jumpAttack", "player-JumpAttack"), ("hurt", "player-Hurt"),
    };

    // Frames are listed one by one, so a windup can hold a frame by repeating it.
    private static readonly (string state, string sheet, int[] frames, float fps, bool loop)[] Animations =
    {
        ("Idle", "idle", new[] { 0, 1, 2, 3 }, 8f, true),
        ("Run", "run", Enumerable.Range(0, 12).ToArray(), 16f, true),
        ("Crouch", "crouch", new[] { 0, 1 }, 12f, false),
        ("JumpRise", "jump", new[] { 1 }, 1f, true),
        ("JumpApex", "jump", new[] { 2 }, 1f, true),
        ("JumpFall", "jump", new[] { 3 }, 1f, true),
        ("Slash", "slash", new[] { 0, 1, 1, 1, 2, 3, 4, 5 }, 12f, false),
        ("Uppercut", "up", new[] { 0, 1, 1, 2, 2, 2 }, 12f, false),
        ("ThrowHigh", "side", new[] { 0, 0, 1, 1, 1, 1 }, 12f, false),
        ("ThrowLow", "crouchAttack", new[] { 0, 1, 1, 2, 2, 2 }, 12f, false),
        ("AirSlash", "airSlash", new[] { 2, 3, 4, 5 }, 12f, false),
        ("JumpStrike", "jumpAttack", new[] { 0, 1, 2 }, 12f, false),
        ("Hurt", "hurt", new[] { 0, 1, 2 }, 8f, false),
        ("Death", "hurt", new[] { 0, 1 }, 6f, false),
    };

    [MenuItem("Tools/Enemies/Build Terrible Knight Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        var sprites = new Dictionary<string, Sprite[]>();
        foreach ((string key, string sheet) in Sheets)
        {
            string path = $"{SheetFolder}/{sheet}.png";
            SpriteSheetTools.SliceRects(path, Cells(path, key));
            sprites[key] = SpriteSheetTools.LoadSprites(path);
        }

        var states = new List<(string, AnimationClip)>();
        foreach (var anim in Animations)
        {
            Sprite[] sheet = sprites[anim.sheet];
            Sprite[] frames = anim.frames.Select(i => sheet[i]).ToArray();
            states.Add((anim.state, SpriteSheetTools.BuildClip(AnimationFolder, $"TerribleKnight{anim.state}", frames, anim.fps, anim.loop)));
        }

        // The low dagger throw is drawn from a crouch, the same frames as the sweep's windup; both share one clip
        // with the sweep's own frames after it.
        Sprite[] crouch = sprites["crouch"];
        Sprite[] sweep = sprites["crouchSlash"];
        states.Add(("LowSweep", SpriteSheetTools.BuildClip(AnimationFolder, "TerribleKnightLowSweep",
            new[] { crouch[0], crouch[1], sweep[0], sweep[0], sweep[1], sweep[2], sweep[3] }, 10f, false)));

        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/TerribleKnight.controller", states, "Idle");
        Fireball dagger = BuildDagger();
        GameObject prefab = BuildPrefab(sprites["idle"][0], controller, dagger);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Terrible Knight assets built in {OutputFolder}. Place the prefab on the arena floor; a DialogueTrigger's On Finished should call TerribleKnight.BeginFight.");
    }

    private static List<(string, Rect, Vector2)> Cells(string path, string key)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.GetSourceTextureWidthAndHeight(out int width, out _);
        var pivot = new Vector2(0.5f, 0f);
        return Enumerable.Range(0, width / CellWidth)
            .Select(i => ($"knight_{key}_{i}", new Rect(i * CellWidth, 0, CellWidth, CellHeight), pivot))
            .ToList();
    }

    private static Fireball BuildDagger()
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(DaggerPath);
        if (existing != null) return existing.GetComponent<Fireball>();

        Sprite sprite = SpriteSheetTools.ImportSingleFrame(DaggerArt, new Vector2(0.5f, 15.5f / 32f));
        var dagger = new GameObject("KnightDagger");
        var renderer = dagger.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = 12;

        var so = new SerializedObject(dagger.AddComponent<Fireball>());
        SerializedProperty frames = so.FindProperty("frames");
        frames.arraySize = 1;
        frames.GetArrayElementAtIndex(0).objectReferenceValue = sprite;
        so.FindProperty("damage").intValue = 9;
        so.FindProperty("hitRadius").floatValue = 0.3f;
        so.FindProperty("lifetime").floatValue = 3f;
        so.FindProperty("burstTime").floatValue = 0.12f;
        so.FindProperty("burstGrowth").floatValue = 1.3f;
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(dagger, DaggerPath);
        Object.DestroyImmediate(dagger);
        return prefab.GetComponent<Fireball>();
    }

    // Like EnemyAssetTools.BuildPrefab, but the sprite is drawn by a child, so it can be scaled without
    // scaling the colliders or speech bubble. An existing prefab keeps its tuning; only its animations and
    // dagger are refreshed.
    private static GameObject BuildPrefab(Sprite firstFrame, RuntimeAnimatorController controller, Fireball dagger)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (existing != null)
        {
            if (existing.GetComponent<AfterimageTrail>() == null)
            {
                GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
                AddTrail(contents);
                PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
                PrefabUtility.UnloadPrefabContents(contents);
                existing = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
            }
            existing.GetComponentInChildren<Animator>().runtimeAnimatorController = controller;
            var knight = new SerializedObject(existing.GetComponent<TerribleKnight>());
            knight.FindProperty("daggerPrefab").objectReferenceValue = dagger;
            knight.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(existing);
            return existing;
        }

        var root = new GameObject("TerribleKnight");

        var art = new GameObject("Sprite");
        art.transform.SetParent(root.transform, false);
        art.transform.localScale = new Vector3(Scale, Scale, 1f);
        var renderer = art.AddComponent<SpriteRenderer>();
        renderer.sprite = firstFrame;
        renderer.sortingOrder = 5;
        art.AddComponent<Animator>().runtimeAnimatorController = controller;

        var body = root.AddComponent<Rigidbody2D>();
        body.gravityScale = 3f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var bodySize = new Vector2(1.2f, 2.6f);
        var solid = root.AddComponent<BoxCollider2D>();
        solid.sharedMaterial = EnemyAssetTools.NoFriction();
        solid.size = bodySize;
        solid.offset = new Vector2(0f, bodySize.y / 2f);

        var hitboxSize = new Vector2(1.6f, 2.8f);
        var hitbox = root.AddComponent<BoxCollider2D>();
        hitbox.isTrigger = true;
        hitbox.size = hitboxSize;
        hitbox.offset = new Vector2(0f, hitboxSize.y / 2f);

        var health = new SerializedObject(root.AddComponent<Health>());
        health.FindProperty("maxHealth").intValue = 180;
        health.FindProperty("invincibilityTime").floatValue = 0.2f;
        health.ApplyModifiedPropertiesWithoutUndo();

        var ai = new SerializedObject(root.AddComponent<TerribleKnight>());
        ai.FindProperty("deathEffect").objectReferenceValue = EnemyAssetTools.DeathEffect();
        ai.FindProperty("spriteFacesRight").boolValue = true;
        ai.FindProperty("contactDamage").intValue = 8;
        ai.FindProperty("experienceReward").intValue = 400;
        ai.FindProperty("dropChance").floatValue = 100f;
        ai.FindProperty("daggerPrefab").objectReferenceValue = dagger;
        SetClips(ai, "wakeUpSounds", Sounds + "freesound_community-angry-grunt-103204.mp3");
        SetClips(ai, "deathSounds", Sounds + "freesound_community-grunting-in-gas-mask-38699.mp3");
        SetClips(ai, "rageSounds", Sounds + "freesound_community-angry-grunt-103204.mp3");
        SetClips(ai, "reelSounds", Sounds + "15_Impact_flesh_02.wav");
        SetClips(ai, "swingSounds", HeroSounds + "attack.ogg");
        SetClips(ai, "throwSounds", HeroSounds + "attack.ogg");
        SetClips(ai, "leapSounds", HeroSounds + "jump.ogg");
        ai.FindProperty("shatterSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + "crumble_break.wav");
        ai.ApplyModifiedPropertiesWithoutUndo();
        AddTrail(root);

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    // The same afterimages as the hero's, in red, also showing on his leaps and dodges.
    private static void AddTrail(GameObject knight)
    {
        var trail = new SerializedObject(knight.AddComponent<AfterimageTrail>());
        trail.FindProperty("tint").colorValue = new Color(1f, 0.12f, 0.12f, 1f);
        trail.FindProperty("triggerOnJump").boolValue = true;
        trail.ApplyModifiedPropertiesWithoutUndo();
    }
}
