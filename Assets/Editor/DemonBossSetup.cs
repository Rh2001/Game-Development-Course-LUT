using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class DemonBossSetup
{
    private const string FrameFolder = "Assets/Art/Gothicvania_Legacy/demon-Files/Sprites";
    private const string FlameSheet = "Assets/Art/Gothicvania_Legacy/demon-Files/Spritesheets/breath.png";
    private const int FlameWidth = 160;
    private const int FlameHeight = 96;
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/DemonBoss";
    private const string AnimationFolder = OutputFolder + "/Animations";

    // The idle canvas (256x176) is the attack canvas (312x220) with 56 px cut off the left and 44 px off the top,
    // so the same body point sits at x 110 on idle frames and x 166 on attack frames, 72 px up from the bottom.
    private static readonly Vector2 IdlePivot = new Vector2(110f / 256f, 72f / 176f);
    private static readonly Vector2 AttackPivot = new Vector2(166f / 312f, 72f / 220f);

    private static readonly (string state, string folder, string prefix, int count, float fps, bool loop, Vector2 pivot)[] Animations =
    {
        ("Idle", "Idle", "idle", 6, 10f, true, IdlePivot),
        ("Claw", "DemonAttack", "frame", 8, 12f, false, AttackPivot),
        ("Breath", "DemonAttackBreath", "frame", 18, 10f, false, AttackPivot),
    };

    [MenuItem("Tools/Enemies/Build Demon Boss Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        var states = new List<(string, AnimationClip)>();
        Sprite firstIdle = null;
        foreach (var anim in Animations)
        {
            Sprite[] frames = Enumerable.Range(1, anim.count)
                .Select(i => SpriteSheetTools.ImportSingleFrame($"{FrameFolder}/{anim.folder}/{anim.prefix}{i}.png", anim.pivot))
                .ToArray();
            if (anim.state == "Idle") firstIdle = frames[0];
            states.Add((anim.state, SpriteSheetTools.BuildClip(AnimationFolder, $"Demon{anim.state}", frames, anim.fps, anim.loop)));
        }

        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/DemonBoss.controller", states, "Idle");
        GameObject prefab = EnemyAssetTools.BuildPrefab<DemonBoss>(
            $"{OutputFolder}/DemonBoss.prefab", firstIdle, controller,
            bodySize: new Vector2(3.5f, 4.5f), hitboxSize: new Vector2(4f, 5f), maxHealth: 120, flying: true,
            configure: ai =>
            {
                ai.FindProperty("spriteFacesRight").boolValue = false;
                ai.FindProperty("contactDamage").intValue = 8;
                ai.FindProperty("experienceReward").intValue = 200;
                ai.FindProperty("dropChance").floatValue = 100f;
            });

        AssignDeathFlames(prefab);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Demon boss assets built in {OutputFolder}. Place it inside the boss room so it stays within the room's bounds.");
    }

    // The cyan burst sheet (5 frames of 160x96) is used for the flames that engulf the demon when it dies.
    // Fills them in on the prefab even if it was built before, unless frames are already set there.
    private static void AssignDeathFlames(GameObject prefab)
    {
        SpriteSheetTools.SliceGrid(FlameSheet, FlameWidth, FlameHeight, new Vector2(0.5f, 0.35f));
        Sprite[] flames = SpriteSheetTools.LoadSprites(FlameSheet);

        string path = AssetDatabase.GetAssetPath(prefab);
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var demon = new SerializedObject(contents.GetComponent<DemonBoss>());
            SerializedProperty frames = demon.FindProperty("deathFlameFrames");
            if (frames.arraySize > 0) return;

            frames.arraySize = flames.Length;
            for (int i = 0; i < flames.Length; i++)
                frames.GetArrayElementAtIndex(i).objectReferenceValue = flames[i];
            demon.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(contents, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }
}
