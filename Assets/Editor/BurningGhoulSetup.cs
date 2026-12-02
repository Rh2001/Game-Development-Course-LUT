using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

public static class BurningGhoulSetup
{
    private const string ArtFolder = "Assets/Art/gothicvania church files/Assets/SPRITES/burning-ghoul";
    private const string ExplosionSheet = "Assets/Art/gothicvania church files/Assets/SPRITES/fx/enemy-death/enemy-death-spritesheet/enemy-death.png";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/BurningGhoul";
    private const string AnimationFolder = OutputFolder + "/Animations";

    // Every run frame is its own 57x60 image with the feet on the bottom row and the body about 25 px in.
    private const float FrameWidth = 57f;
    private const float BodyCenterX = 25f;
    private const int FrameCount = 8;

    // The church pack's fiery explosion: nine 81x66 cells on one row, growing up from the ground. The first cell
    // still shows the wizard it was drawn for, so the ghoul skips it. It's the wizard's death animation too, so
    // the ghoul uses the frames the wizard's tool cuts (enemy-death_0 to _8) instead of cutting its own, which
    // would replace them and break the wizard's animation.
    private const int ExplosionCellWidth = 81;
    private const int ExplosionCellHeight = 66;
    private static readonly Vector2 ExplosionPivot = new Vector2(38.5f / ExplosionCellWidth, 0f);

    private const string Sounds = "Assets/Sound Effects/";

    [MenuItem("Tools/Enemies/Build Burning Ghoul Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        Sprite[] run = ImportFrames("run 2");      // arms down: the chase
        Sprite[] charge = ImportFrames("run 1");   // arms reaching out: the final charge
        Sprite[] explosion = ImportExplosion();

        var states = new List<(string, AnimationClip)>
        {
            ("Run", SpriteSheetTools.BuildClip(AnimationFolder, "BurningGhoulRun", run, 12f, true)),
            ("Charge", SpriteSheetTools.BuildClip(AnimationFolder, "BurningGhoulCharge", charge, 15f, true)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/BurningGhoul.controller", states, "Run");

        // Fragile but deadly: one or two hits kill it, while its explosion takes about half a new hero's health.
        GameObject prefab = EnemyAssetTools.BuildPrefab<BurningGhoul>(
            $"{OutputFolder}/BurningGhoul.prefab", run[0], controller,
            bodySize: new Vector2(1f, 2.5f), hitboxSize: new Vector2(1.4f, 2.7f), maxHealth: 5,
            configure: ghoul =>
            {
                ghoul.FindProperty("contactDamage").intValue = 0;
                ghoul.FindProperty("experienceReward").intValue = 20;
                ghoul.FindProperty("spriteFacesRight").boolValue = false;
                ghoul.FindProperty("dropChance").floatValue = 15f;
                ghoul.FindProperty("explosionDamage").intValue = 18;

                SetSprites(ghoul, "explosionFrames", explosion.Skip(1));
                SetSprites(ghoul, "appearFrames", new[] { explosion[2], explosion[6], explosion[7], explosion[8] });
                SetSprites(ghoul, "burnOutFrames", explosion.Skip(5));

                SetClips(ghoul, "wakeUpSounds", Sounds + "dragon-studio-terrifying-scream-353210.mp3");
                SetClips(ghoul, "deathSounds", Sounds + "demon_fire_breath.wav");
                SetClips(ghoul, "explosionSounds", Sounds + "drawbridge_slam.wav");
            });

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Burning Ghoul assets built in {OutputFolder}. Place the prefab on the ground where it should lie in wait.");
    }

    private static Sprite[] ImportFrames(string run)
    {
        var pivot = new Vector2(BodyCenterX / FrameWidth, 0f);
        return Enumerable.Range(1, FrameCount)
            .Select(frame => SpriteSheetTools.ImportSingleFrame($"{ArtFolder}/{run}/sprites/f-{frame:00}.png", pivot))
            .ToArray();
    }

    // Cut the same way as the wizard's tool does (same cells, pivot and sprite IDs), and only if it isn't yet.
    private static Sprite[] ImportExplosion()
    {
        Sprite[] frames = SpriteSheetTools.LoadSprites(ExplosionSheet);
        if (frames.Length > 1) return frames;

        SpriteSheetTools.SliceGrid(ExplosionSheet, ExplosionCellWidth, ExplosionCellHeight, ExplosionPivot);
        return SpriteSheetTools.LoadSprites(ExplosionSheet);
    }
}
