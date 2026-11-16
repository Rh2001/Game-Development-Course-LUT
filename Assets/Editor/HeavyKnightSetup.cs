using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class HeavyKnightSetup
{
    private const string SheetFolder = "Assets/Art/heavy_knight_free/spritesheets_free";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/HeavyKnight";
    private const string AnimationFolder = OutputFolder + "/Animations";

    // Every sheet is a grid of 208x112 cells with the feet on the bottom row and the body centred at x 96.
    private const int CellWidth = 208;
    private const int CellHeight = 112;
    private const float BodyCenterX = 96f;

    private static readonly string[] Sheets = { "idle", "walk", "hurt", "death", "jump", "light_attack" };

    // The light attack sheet is a three-swing combo; the first swing is frames 0-7.
    private static readonly (string state, string sheet, int first, int count, float fps, bool loop)[] Animations =
    {
        ("Idle", "idle", 0, 12, 10f, true),
        ("Walk", "walk", 0, 8, 10f, true),
        ("Attack", "light_attack", 0, 8, 12f, false),
        ("Hurt", "hurt", 0, 5, 12f, false),
        ("Death", "death", 0, 6, 10f, false),
        ("JumpCrouch", "jump", 0, 2, 12f, false),
        ("JumpRise", "jump", 2, 1, 1f, true),
        ("JumpApex", "jump", 3, 1, 1f, true),
        ("JumpFall", "jump", 4, 1, 1f, true),
        ("JumpLand", "jump", 5, 2, 12f, false),
    };

    [MenuItem("Tools/Enemies/Build Heavy Knight Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        var sprites = new Dictionary<string, Sprite[]>();
        foreach (string sheet in Sheets)
        {
            string path = $"{SheetFolder}/{sheet}.png";
            SpriteSheetTools.SliceRects(path, GridCells(path, sheet));
            sprites[sheet] = SpriteSheetTools.LoadSprites(path);
        }

        var states = new List<(string, AnimationClip)>();
        foreach (var anim in Animations)
        {
            Sprite[] frames = sprites[anim.sheet].Skip(anim.first).Take(anim.count).ToArray();
            states.Add((anim.state, SpriteSheetTools.BuildClip(AnimationFolder, $"HeavyKnight{anim.state}", frames, anim.fps, anim.loop)));
        }

        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/HeavyKnight.controller", states, "Idle");
        GameObject prefab = EnemyAssetTools.BuildPrefab<HeavyKnight>(
            $"{OutputFolder}/HeavyKnight.prefab", sprites["idle"][0], controller,
            bodySize: new Vector2(1.4f, 3.4f), hitboxSize: new Vector2(1.8f, 3.6f), maxHealth: 30,
            configure: ai =>
            {
                ai.FindProperty("spriteFacesRight").boolValue = true;
                ai.FindProperty("contactDamage").intValue = 6;
                ai.FindProperty("experienceReward").intValue = 40;
                ai.FindProperty("hurtKnockback").vector2Value = new Vector2(1f, 1.5f);
                ai.FindProperty("hurtStunTime").floatValue = 0.4f;
                ai.FindProperty("corpseTime").floatValue = 1.2f;
                ai.FindProperty("dropChance").floatValue = 40f;
            });

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Heavy Knight assets built in {OutputFolder}.");
    }

    // Cells in reading order (top row first), named sheet_0, sheet_1, ... Unity counts rect rows from the bottom.
    private static List<(string, Rect, Vector2)> GridCells(string path, string sheet)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        int columns = width / CellWidth;
        int rows = height / CellHeight;
        var pivot = new Vector2(BodyCenterX / CellWidth, 0f);

        var cells = new List<(string, Rect, Vector2)>();
        for (int row = 0; row < rows; row++)
        {
            for (int column = 0; column < columns; column++)
            {
                var rect = new Rect(column * CellWidth, (rows - 1 - row) * CellHeight, CellWidth, CellHeight);
                cells.Add(($"{sheet}_{cells.Count}", rect, pivot));
            }
        }
        return cells;
    }
}
