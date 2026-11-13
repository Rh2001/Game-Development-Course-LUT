using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class HeroSetup
{
    private const string SheetFolder = "Assets/Art/gothicvania-cemetery-files/Assets/Characters/Hero/Spritesheets";
    private const string AddonSheetFolder = "Assets/Art/Gothicvania Cemetery Addon/Assets/Hero add-on 1 files/Spritesheets";

    private static readonly HashSet<string> AddonSheets = new HashSet<string>
    {
        "air-attack", "crouch-attack", "charge-attack", "special-attack", "drink",
    };
    private const string OutputFolder = "Assets/Characters/Hero";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const int CellWidth = 160;
    private const int CellHeight = 90;
    private static readonly Vector2 FeetPivot = new Vector2(74f / CellWidth, 0f);

    private static readonly (string state, string sheet, int first, int count, float fps, bool loop)[] Animations =
    {
        ("Idle", "hero-idle", 0, 4, 6f, true),
        ("Run", "hero-run", 0, 6, 12f, true),
        ("JumpRise", "hero-jump", 0, 2, 10f, false),
        ("JumpFall", "hero-jump", 2, 2, 10f, false),
        ("Crouch", "hero-crouch", 0, 1, 1f, true),
        ("Attack", "hero-attack", 0, 5, 12f, false),
        ("Hurt", "hero-hurt", 0, 1, 1f, true),
        ("Death", "death", 0, 7, 10f, false),
        ("AirAttack", "air-attack", 0, 6, 14f, false),
        ("CrouchAttack", "crouch-attack", 0, 4, 12f, false),
        ("ChargeAttack", "charge-attack", 0, 4, 12f, true),
        ("SpecialAttack", "special-attack", 0, 15, 12f, false),
        ("Drink", "drink", 0, 9, 10f, false),
    };

    [MenuItem("Tools/Hero/Build Hero Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        var sprites = new Dictionary<string, Sprite[]>();
        foreach (string sheet in Animations.Select(a => a.sheet).Distinct())
        {
            string path = $"{(AddonSheets.Contains(sheet) ? AddonSheetFolder : SheetFolder)}/{sheet}.png";
            SpriteSheetTools.SliceGrid(path, CellWidth, CellHeight, FeetPivot);
            sprites[sheet] = SpriteSheetTools.LoadSprites(path);
        }

        var states = new List<(string, AnimationClip)>();
        foreach (var anim in Animations)
        {
            Sprite[] frames = sprites[anim.sheet].Skip(anim.first).Take(anim.count).ToArray();
            states.Add((anim.state, SpriteSheetTools.BuildClip(AnimationFolder, $"Hero{anim.state}", frames, anim.fps, anim.loop)));
        }

        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Hero.controller", states, "Idle");
        PhysicsMaterial2D material = SpriteSheetTools.GetOrCreateNoFriction($"{OutputFolder}/HeroNoFriction.physicsMaterial2D");
        GameObject prefab = BuildPrefab(controller, material, sprites["hero-idle"][0]);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Hero assets built in {OutputFolder}.");
    }

    private static GameObject BuildPrefab(AnimatorController controller, PhysicsMaterial2D material, Sprite firstFrame)
    {
        string path = $"{OutputFolder}/Hero.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        var hero = new GameObject("Hero");

        var renderer = hero.AddComponent<SpriteRenderer>();
        renderer.sprite = firstFrame;
        renderer.sortingOrder = 10;

        hero.AddComponent<Animator>().runtimeAnimatorController = controller;

        var body = hero.AddComponent<Rigidbody2D>();
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var box = hero.AddComponent<BoxCollider2D>();
        box.sharedMaterial = material;
        box.size = new Vector2(1.2f, 2.6f);
        box.offset = new Vector2(0f, 1.3f);

        hero.AddComponent<Health>();
        hero.AddComponent<HeroStats>();
        hero.AddComponent<HeroController>();
        hero.AddComponent<AfterimageTrail>();
        hero.AddComponent<LevelUpPopup>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(hero, path);
        Object.DestroyImmediate(hero);
        return prefab;
    }
}
