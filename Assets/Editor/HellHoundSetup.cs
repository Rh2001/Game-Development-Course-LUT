using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class HellHoundSetup
{
    private const string SheetFolder = "Assets/Art/Hell-Hound-Files/PNG";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/HellHound";
    private const string AnimationFolder = OutputFolder + "/Animations";

    private static readonly (string sheet, int width, int height, float bodyCenterX)[] Sheets =
    {
        ("hell-hound-idle", 64, 32, 30.5f),
        ("hell-hound-walk", 64, 32, 32f),
        ("hell-hound-run", 67, 32, 35f),
        ("hell-hound-jump", 65, 48, 33f),
    };

    private static readonly (string state, string sheet, int first, int count, float fps, bool loop)[] Animations =
    {
        ("Idle", "hell-hound-idle", 0, 6, 8f, true),
        ("Walk", "hell-hound-walk", 0, 12, 12f, true),
        ("Run", "hell-hound-run", 0, 5, 12f, true),
        ("Windup", "hell-hound-jump", 0, 1, 1f, true),
        ("Leap", "hell-hound-jump", 1, 4, 10f, false),
        ("Land", "hell-hound-jump", 5, 1, 1f, true),
    };

    [MenuItem("Tools/Enemies/Build Hell Hound Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        var sprites = new Dictionary<string, Sprite[]>();
        foreach (var sheet in Sheets)
        {
            string path = $"{SheetFolder}/{sheet.sheet}.png";
            SpriteSheetTools.SliceGrid(path, sheet.width, sheet.height, new Vector2(sheet.bodyCenterX / sheet.width, 0f));
            sprites[sheet.sheet] = SpriteSheetTools.LoadSprites(path);
        }

        var states = new List<(string, AnimationClip)>();
        foreach (var anim in Animations)
        {
            Sprite[] frames = sprites[anim.sheet].Skip(anim.first).Take(anim.count).ToArray();
            states.Add((anim.state, SpriteSheetTools.BuildClip(AnimationFolder, $"HellHound{anim.state}", frames, anim.fps, anim.loop)));
        }

        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/HellHound.controller", states, "Idle");
        GameObject prefab = EnemyAssetTools.BuildPrefab<HellHound>(
            $"{OutputFolder}/HellHound.prefab", sprites["hell-hound-idle"][0], controller,
            bodySize: new Vector2(2f, 1.2f), hitboxSize: new Vector2(2.4f, 1.8f), maxHealth: 15);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Hell Hound assets built in {OutputFolder}.");
    }
}
