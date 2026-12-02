using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

// Builds Dragul, the final boss, from his three sets of art: the Cultist Priest (single 200x200 frames), the
// Necromancer (a sheet of 160x128 cells) and the Nightborne (a sheet of 80x80 cells). Every form's frames are pivoted
// on its feet, so the forms swap in place. The art sits on a child object, so each form can have its own scale.
public static class DragulSetup
{
    private const string ArtFolder = "Assets/Art/Dragul";
    private const string PriestFolder = ArtFolder + "/cultist_priest_sprite_pack";
    private const string NecroSheet = ArtFolder + "/Necromancer_creativekind-Sheet.png";
    private const string NightSheet = ArtFolder + "/NightBorne/NightBorne.png";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Dragul";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string Sounds = "Assets/Sound Effects/";

    // Frames in each row of the sheets, top row first.
    private static readonly int[] NecroRows = { 8, 8, 13, 13, 17, 5, 9 };   // idle, float, attack, attack 2, summon, hurt, death
    private static readonly int[] NightRows = { 9, 6, 12, 5, 23 };          // idle, run, attack, hurt, death (ending in a burst)

    [MenuItem("Tools/Enemies/Build Dragul Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        Sprite[] Priest(string move, int count) => Enumerable.Range(1, count)
            .Select(i => SpriteSheetTools.ImportSingleFrame($"{PriestFolder}/cultist_priest_{move}_{i}.png", new Vector2(0.5f, 18f / 200f)))
            .ToArray();

        Dictionary<string, Sprite> necro = Slice(NecroSheet, "Necro", 160, 128, NecroRows, new Vector2(82f / 160f, 13f / 128f), null);
        // The Nightborne's orb (a black ball) and its burst are drawn in the death row; those are pivoted on their middle.
        Dictionary<string, Sprite> night = Slice(NightSheet, "Night", 80, 80, NightRows, new Vector2(36f / 80f, 16f / 80f),
            (row, col) => row == 4 && col >= 10 ? new Vector2(0.5f, 0.5f) : (Vector2?)null);
        Sprite[] Row(Dictionary<string, Sprite> sheet, string prefix, int[] rows, int row, int from = 0, int to = -1) =>
            Enumerable.Range(from, (to < 0 ? rows[row] : to + 1) - from).Select(c => sheet[$"{prefix}_{row}_{c}"]).ToArray();

        Sprite[] priestIdle = Priest("idle", 5);
        var states = new List<(string, AnimationClip)>
        {
            ("PriestIdle", Clip("PriestIdle", priestIdle, 8f, true)),
            ("PriestWalk", Clip("PriestWalk", Priest("walk", 6), 10f, true)),
            ("PriestAttack", Clip("PriestAttack", Priest("attack", 5), 8.5f, false)),
            ("PriestHurt", Clip("PriestHurt", Priest("takehit", 4), 12f, false)),
            ("PriestDie", Clip("PriestDie", Priest("die", 6), 10f, false)),
            ("NecroIdle", Clip("NecroIdle", Row(necro, "Necro", NecroRows, 0), 10f, true)),
            ("NecroFloat", Clip("NecroFloat", Row(necro, "Necro", NecroRows, 1), 10f, true)),
            ("NecroSummon", Clip("NecroSummon", Row(necro, "Necro", NecroRows, 4), 12f, false)),
            ("NecroCast", Clip("NecroCast", Row(necro, "Necro", NecroRows, 2), 14f, false)),
            ("NecroHurt", Clip("NecroHurt", Row(necro, "Necro", NecroRows, 5), 12f, false)),
            ("NecroDie", Clip("NecroDie", Row(necro, "Necro", NecroRows, 6), 9f, false)),
            ("NightIdle", Clip("NightIdle", Row(night, "Night", NightRows, 0), 10f, true)),
            ("NightRun", Clip("NightRun", Row(night, "Night", NightRows, 1), 12f, true)),
            ("NightAttack", Clip("NightAttack", Row(night, "Night", NightRows, 2), 14f, false)),
            ("NightHurt", Clip("NightHurt", Row(night, "Night", NightRows, 3), 12f, false)),
            ("NightDie", Clip("NightDie", Row(night, "Night", NightRows, 4), 12f, false)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Dragul.controller", states, "PriestIdle");

        GameObject orb = Orb(Row(night, "Night", NightRows, 4, 10, 10), Row(night, "Night", NightRows, 4, 12, 22));
        GameObject prefab = Boss(priestIdle[0], controller, orb);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Dragul built in {OutputFolder}. Place him on the floor of his arena; Begin Fight starts him.");
    }

    // Slices a sheet into named cells (prefix_row_col), leaving out empty ones. pivotFor can give a cell its own pivot.
    private static Dictionary<string, Sprite> Slice(string path, string prefix, int w, int h, int[] rows, Vector2 pivot, System.Func<int, int, Vector2?> pivotFor)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.GetSourceTextureWidthAndHeight(out _, out int height);
        var rects = new List<(string, Rect, Vector2)>();
        for (int r = 0; r < rows.Length; r++)
            for (int c = 0; c < rows[r]; c++)
                rects.Add(($"{prefix}_{r}_{c}", new Rect(c * w, height - (r + 1) * h, w, h), pivotFor?.Invoke(r, c) ?? pivot));
        SpriteSheetTools.SliceRects(path, rects);
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().ToDictionary(s => s.name);
    }

    private static AnimationClip Clip(string name, Sprite[] frames, float fps, bool loop) =>
        SpriteSheetTools.BuildClip(AnimationFolder, "Dragul" + name, frames, fps, loop);

    private static GameObject Orb(Sprite[] frames, Sprite[] burst)
    {
        var go = new GameObject("DragulOrb");
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.sortingOrder = 7;
        go.transform.localScale = new Vector3(0.5f, 0.5f, 1f);
        var so = new SerializedObject(go.AddComponent<LichBolt>());
        SetSprites(so.FindProperty("frames"), frames);
        SetSprites(so.FindProperty("impactFrames"), burst);
        so.FindProperty("impactFramesPerSecond").floatValue = 16f;
        so.FindProperty("damage").intValue = 8;
        so.ApplyModifiedPropertiesWithoutUndo();
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, $"{OutputFolder}/DragulOrb.prefab");
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static GameObject Boss(Sprite firstFrame, RuntimeAnimatorController controller, GameObject orb)
    {
        var root = new GameObject("Dragul");
        var art = new GameObject("Body");
        art.transform.SetParent(root.transform, false);
        var renderer = art.AddComponent<SpriteRenderer>();
        renderer.sprite = firstFrame;
        renderer.sortingOrder = 5;
        art.AddComponent<Animator>().runtimeAnimatorController = controller;
        // The priest's size, so he looks right in the editor too (each form sets its own size in play).
        art.transform.localScale = new Vector3(0.29f, 0.29f, 1f);

        var body = root.AddComponent<Rigidbody2D>();
        body.gravityScale = 3f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        var solid = root.AddComponent<BoxCollider2D>();
        solid.sharedMaterial = EnemyAssetTools.NoFriction();
        solid.size = new Vector2(1.2f, 2.7f);
        solid.offset = new Vector2(0f, 1.35f);
        var hitbox = root.AddComponent<BoxCollider2D>();
        hitbox.isTrigger = true;
        hitbox.size = new Vector2(1.5f, 2.9f);
        hitbox.offset = new Vector2(0f, 1.45f);

        var health = new SerializedObject(root.AddComponent<Health>());
        health.FindProperty("maxHealth").intValue = 650;
        health.FindProperty("invincibilityTime").floatValue = 0.2f;
        health.ApplyModifiedPropertiesWithoutUndo();

        var boss = new SerializedObject(root.AddComponent<Dragul>());
        boss.FindProperty("deathEffect").objectReferenceValue = EnemyAssetTools.DeathEffect();
        boss.FindProperty("contactDamage").intValue = 6;
        boss.FindProperty("experienceReward").intValue = 1000;
        boss.FindProperty("dropChance").floatValue = 0f;
        boss.FindProperty("saveId").stringValue = "boss:dragul";
        boss.FindProperty("spriteFacesRight").boolValue = true;
        boss.FindProperty("orbPrefab").objectReferenceValue = orb.GetComponent<LichBolt>();
        // Ordinary enemies only, never a boss.
        string[] summons = { "Skeleton/Skeleton", "Ghost/Ghost", "Bat/Bat", "FireSkull/FireSkull", "Wizard/Wizard", "HellHound/HellHound", "BurningGhoul/BurningGhoul", "Angel/Angel" };
        SerializedProperty list = boss.FindProperty("summonable");
        list.arraySize = summons.Length;
        for (int i = 0; i < summons.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>($"{EnemyAssetTools.EnemiesFolder}/{summons[i]}.prefab")?.GetComponent<Enemy>();
        SetClips(boss, "swingSounds", Sounds + "u_xg7ssi08yr-sword-air-swing-2-437695 (mp3cut.net).mp3");
        SetClips(boss, "summonSounds", Sounds + "yodguard-earth-magic-5-378598_mix.mp3");
        SetClips(boss, "shiftSounds", "Assets/Characters/Hero/New Prefab/freesound_community-dramatic-synth-echo-43970.mp3");
        SetClips(boss, "roarSounds", Sounds + "dragon-studio-epic-dragon-roar-364481.mp3");
        boss.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, $"{OutputFolder}/Dragul.prefab");
        Object.DestroyImmediate(root);
        return prefab;
    }
}
