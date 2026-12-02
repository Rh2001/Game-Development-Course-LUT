using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

public static class WerewolfSetup
{
    private const string ArtFolder = "Assets/Art/Hell-Hound-Files/WereWolf/Sprites";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Werewolf";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string Sounds = "Assets/Sound Effects/";

    // The wizard's burning death (the church pack's enemy-death sheet). The wizard's tool cuts it, and the wizard
    // and the burning ghoul use those very sprites, so this only reads them: cutting it again could break them.
    // Its first frame still shows the wizard, so it's skipped, as the ghoul does.
    private const string BurnSheet = "Assets/Art/gothicvania church files/Assets/SPRITES/fx/enemy-death/enemy-death-spritesheet/enemy-death.png";
    private const float BurnFps = 10f;

    // Every frame is its own 96x76 image, facing right, with the feet on the bottom row. The wolf's chest sits about
    // 52 px in on every pose while the tail swings out behind, so the pivot goes there to keep it steady when it turns.
    private const float FrameWidth = 96f;
    private const float BodyX = 52f;

    [MenuItem("Tools/Enemies/Build Werewolf Assets")]
    public static void Build()
    {
        Sprite[] burn = SpriteSheetTools.LoadSprites(BurnSheet);
        if (burn.Length < 2)
        {
            Debug.LogError("The burning death frames aren't cut yet. Run Tools/Enemies/Build Wizard Assets first, then this again.");
            return;
        }

        SpriteSheetTools.EnsureFolder(AnimationFolder);
        Sprite[] idle = ImportFrames("Idle/werewolf-idle{0}.png", 5);
        Sprite[] run = ImportFrames("run/werewolf-run{0}.png", 6);
        Sprite[] jump = ImportFrames("jump/werewolf-jump{0}.png", 2);
        Sprite[] fall = ImportFrames("fall/werewolf-fall{0}.png", 2);
        Sprite[] death = burn.Skip(1).ToArray();

        var states = new List<(string, AnimationClip)>
        {
            ("Idle", SpriteSheetTools.BuildClip(AnimationFolder, "WerewolfIdle", idle, 8f, true)),
            ("Run", SpriteSheetTools.BuildClip(AnimationFolder, "WerewolfRun", run, 14f, true)),
            ("Jump", SpriteSheetTools.BuildClip(AnimationFolder, "WerewolfJump", jump, 8f, true)),
            ("Fall", SpriteSheetTools.BuildClip(AnimationFolder, "WerewolfFall", fall, 8f, true)),
            ("Death", SpriteSheetTools.BuildClip(AnimationFolder, "WerewolfDeath", death, BurnFps, false)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Werewolf.controller", states, "Idle");

        // Tougher than a hell hound and hits as hard as a knight's touch.
        GameObject prefab = EnemyAssetTools.BuildPrefab<Werewolf>(
            $"{OutputFolder}/Werewolf.prefab", idle[0], controller,
            bodySize: new Vector2(1.6f, 2f), hitboxSize: new Vector2(2.6f, 2.2f), maxHealth: 20,
            configure: wolf =>
            {
                wolf.FindProperty("contactDamage").intValue = 6;
                wolf.FindProperty("experienceReward").intValue = 40;
                wolf.FindProperty("spriteFacesRight").boolValue = true;
                wolf.FindProperty("dropChance").floatValue = 35f;
                // It burns away in its own death animation instead of the usual puff.
                wolf.FindProperty("deathEffect").objectReferenceValue = null;
                wolf.FindProperty("corpseTime").floatValue = death.Length / BurnFps;
                SetClips(wolf, "wakeUpSounds", Sounds + "dragon-studio-wolf-howl-474056.mp3");
                SetClips(wolf, "deathSounds", Sounds + "demon_fire_breath.wav");
            });

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Werewolf assets built in {OutputFolder}. Place the prefab on the ground inside a room.");
    }

    private static Sprite[] ImportFrames(string format, int count)
    {
        var pivot = new Vector2(BodyX / FrameWidth, 0f);
        return Enumerable.Range(1, count)
            .Select(frame => SpriteSheetTools.ImportSingleFrame($"{ArtFolder}/{string.Format(format, frame)}", pivot))
            .ToArray();
    }
}
