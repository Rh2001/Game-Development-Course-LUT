using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class AngelSetup
{
    private const string ArtFolder = "Assets/Art/gothicvania church files/Assets/SPRITES/angel";
    private const string IdleSheet = ArtFolder + "/idle/spritesheet.png";
    private const string AttackSheet = ArtFolder + "/attack/spritesheet.png";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Angel";
    private const string AnimationFolder = OutputFolder + "/Animations";

    // Every frame is a 122x117 cell with the angel's body in the middle; the wings spread far out around it.
    private const int CellWidth = 122;
    private const int CellHeight = 117;
    private static readonly Vector2 BodyPivot = new Vector2(0.5f, 0.5f);

    [MenuItem("Tools/Enemies/Build Angel Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        SpriteSheetTools.SliceGrid(IdleSheet, CellWidth, CellHeight, BodyPivot);
        SpriteSheetTools.SliceGrid(AttackSheet, CellWidth, CellHeight, BodyPivot);
        Sprite[] idle = SpriteSheetTools.LoadSprites(IdleSheet);
        Sprite[] attack = SpriteSheetTools.LoadSprites(AttackSheet);

        var states = new List<(string, AnimationClip)>
        {
            ("Idle", SpriteSheetTools.BuildClip(AnimationFolder, "AngelIdle", idle, 10f, true)),
            ("Attack", SpriteSheetTools.BuildClip(AnimationFolder, "AngelAttack", attack, 12f, true)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Angel.controller", states, "Idle");

        // The colliders cover the body and robe only, not the wings, so the dive has to actually reach the hero.
        GameObject prefab = EnemyAssetTools.BuildPrefab<Angel>(
            $"{OutputFolder}/Angel.prefab", idle[0], controller,
            bodySize: new Vector2(1.2f, 3f), hitboxSize: new Vector2(1.6f, 3.4f), maxHealth: 14,
            flying: true,
            configure: angel =>
            {
                angel.FindProperty("contactDamage").intValue = 7;
                angel.FindProperty("experienceReward").intValue = 30;
                angel.FindProperty("spriteFacesRight").boolValue = true;
                angel.FindProperty("dropChance").floatValue = 35f;
            });

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Angel assets built in {OutputFolder}. Place the prefab in the air where it should hover.");
    }
}
