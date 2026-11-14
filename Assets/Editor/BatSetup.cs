using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class BatSetup
{
    private const string ArtFolder = "Assets/Art/SimpleEnemies Bat/Bat";
    private const string IdleSheet = ArtFolder + "/Idle/SimpleEnemies Bat_Idle Spritesheet.png";
    private const string FlySheet = ArtFolder + "/Attack/SimpleEnemies Bat_Attack Spritesheet.png";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Bat";
    private const string AnimationFolder = OutputFolder + "/Animations";

    private const int Cell = 32;

    // The art has a top-down style shadow drawn in the bottom rows of every frame (rows 23-28 from the top),
    // which would float under the bat in a side view, so those rows are cut off.
    private const int ShadowRows = 10;
    private static readonly Vector2 BodyPivot = new Vector2(0.47f, 0.4f);

    [MenuItem("Tools/Enemies/Build Bat Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        SpriteSheetTools.SliceGrid(IdleSheet, Cell, Cell, BodyPivot, ShadowRows);
        SpriteSheetTools.SliceGrid(FlySheet, Cell, Cell, BodyPivot, ShadowRows);
        Sprite[] idle = SpriteSheetTools.LoadSprites(IdleSheet);
        Sprite[] fly = SpriteSheetTools.LoadSprites(FlySheet);

        var states = new List<(string, AnimationClip)>
        {
            ("Idle", SpriteSheetTools.BuildClip(AnimationFolder, "BatIdle", idle, 10f, true)),
            ("Fly", SpriteSheetTools.BuildClip(AnimationFolder, "BatFly", fly, 12f, true)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Bat.controller", states, "Idle");

        GameObject prefab = EnemyAssetTools.BuildPrefab<Bat>(
            $"{OutputFolder}/Bat.prefab", idle[0], controller,
            bodySize: new Vector2(0.9f, 0.7f), hitboxSize: new Vector2(1.2f, 1f), maxHealth: 1,
            flying: true,
            configure: bat =>
            {
                bat.FindProperty("contactDamage").intValue = 4;
                bat.FindProperty("experienceReward").intValue = 8;
                bat.FindProperty("spriteFacesRight").boolValue = true;
            });

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Bat assets built in {OutputFolder}.");
    }
}
