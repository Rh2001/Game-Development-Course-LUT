using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class WizardSetup
{
    private const string ArtFolder = "Assets/Art/gothicvania church files/Assets/SPRITES";
    private const string IdleSheet = ArtFolder + "/wizard/Idle/spritesheet.png";
    private const string FireSheet = ArtFolder + "/wizard/Fire/spritesheet.png";
    private const string FireballSheet = ArtFolder + "/fx/fireball/fireball-spritesheet/fireball.png";
    private const string DeathSheet = ArtFolder + "/fx/enemy-death/enemy-death-spritesheet/enemy-death.png";
    private const float DeathFps = 10f;
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Wizard";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string FireballPath = OutputFolder + "/Fireball.prefab";
    private const string CastSoundPath = OutputFolder + "/biww-big-fire-blast-whoosh-sound-effect-561961.mp3";

    // Wizard frames are 81x66 cells with the feet on the bottom row and the body centred at x 38.5.
    private const int CellWidth = 81;
    private const int CellHeight = 66;
    private static readonly Vector2 FeetPivot = new Vector2(38.5f / CellWidth, 0f);
    private const int FireballCell = 26;

    // Safe to run again: the sheets are re-cut with the same sprite IDs and existing prefabs are kept as they are.
    [MenuItem("Tools/Enemies/Build Wizard Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        SpriteSheetTools.SliceGrid(IdleSheet, CellWidth, CellHeight, FeetPivot);
        SpriteSheetTools.SliceGrid(FireSheet, CellWidth, CellHeight, FeetPivot);
        SpriteSheetTools.SliceGrid(FireballSheet, FireballCell, FireballCell, new Vector2(0.5f, 0.5f));
        SpriteSheetTools.SliceGrid(DeathSheet, CellWidth, CellHeight, FeetPivot);
        Sprite[] idle = SpriteSheetTools.LoadSprites(IdleSheet);
        Sprite[] fire = SpriteSheetTools.LoadSprites(FireSheet);
        Sprite[] fireballFrames = SpriteSheetTools.LoadSprites(FireballSheet);
        Sprite[] death = SpriteSheetTools.LoadSprites(DeathSheet);

        // The pack's death sheet is drawn in the wizard's own cells: its pose, a flash, then flames that burn away.
        var states = new List<(string, AnimationClip)>
        {
            ("Idle", SpriteSheetTools.BuildClip(AnimationFolder, "WizardIdle", idle, 8f, true)),
            ("Fire", SpriteSheetTools.BuildClip(AnimationFolder, "WizardFire", fire, 10f, false)),
            ("Death", SpriteSheetTools.BuildClip(AnimationFolder, "WizardDeath", death, DeathFps, false)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Wizard.controller", states, "Idle");

        Fireball fireball = BuildFireball(fireballFrames);

        GameObject prefab = EnemyAssetTools.BuildPrefab<Wizard>(
            $"{OutputFolder}/Wizard.prefab", idle[0], controller,
            bodySize: new Vector2(1.3f, 2.5f), hitboxSize: new Vector2(1.5f, 2.6f), maxHealth: 10,
            configure: wizard =>
            {
                wizard.FindProperty("contactDamage").intValue = 4;
                wizard.FindProperty("experienceReward").intValue = 25;
                wizard.FindProperty("spriteFacesRight").boolValue = false;
                wizard.FindProperty("dropChance").floatValue = 35f;
                wizard.FindProperty("fireballPrefab").objectReferenceValue = fireball;
                wizard.FindProperty("castSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(CastSoundPath);
                wizard.FindProperty("deathEffect").objectReferenceValue = null;
                wizard.FindProperty("corpseTime").floatValue = death.Length / DeathFps;
            });

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Wizard assets built in {OutputFolder}. Place the prefab with its feet on the floor.");
    }

    private static Fireball BuildFireball(Sprite[] frames)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Fireball>(FireballPath);
        if (existing != null) return existing;

        var root = new GameObject("Fireball");
        var renderer = root.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.sortingOrder = 15;

        var fireball = new SerializedObject(root.AddComponent<Fireball>());
        SerializedProperty list = fireball.FindProperty("frames");
        list.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
        fireball.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, FireballPath);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<Fireball>();
    }
}
