using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

public static class DeathSetup
{
    private const string ArtFolder = "Assets/Art/Merged/death/Sprites";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Death";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string Sounds = "Assets/Sound Effects/";

    // Every frame is its own 32x48 image with the feet on the bottom row.
    private const float FrameWidth = 32f;

    // The walk is drawn side on, facing right: the hood and lantern hand sit about 18-19 px in while the robe
    // trails out behind, so the pivot goes on the body to keep it steady when it turns around.
    private const float WalkBodyX = 18.5f;

    // The climb out of the ground faces the viewer, centred about 16 px in.
    private const float RiseBodyX = 16f;

    [MenuItem("Tools/Enemies/Build Death Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        Sprite[] walk = ImportFrames("walk/death-lamp-walk{0}.png", 6, WalkBodyX);
        Sprite[] rise = ImportFrames("rise/death-lamp{0}.png", 11, RiseBodyX);

        var states = new List<(string, AnimationClip)>
        {
            ("Walk", SpriteSheetTools.BuildClip(AnimationFolder, "DeathWalk", walk, 8f, true)),
            ("Chase", SpriteSheetTools.BuildClip(AnimationFolder, "DeathChase", walk, 14f, true)),
            ("Rise", SpriteSheetTools.BuildClip(AnimationFolder, "DeathRise", rise, 10f, false)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Death.controller", states, "Walk");

        // A little sturdier than a skeleton, but its touch only does 4, like a bat's.
        GameObject prefab = EnemyAssetTools.BuildPrefab<Death>(
            $"{OutputFolder}/Death.prefab", walk[0], controller,
            bodySize: new Vector2(0.9f, 1.8f), hitboxSize: new Vector2(1.2f, 1.9f), maxHealth: 12,
            configure: death =>
            {
                death.FindProperty("contactDamage").intValue = 4;
                death.FindProperty("experienceReward").intValue = 25;
                death.FindProperty("spriteFacesRight").boolValue = true;
                SetClips(death, "wakeUpSounds", Sounds + "alesiadavina-creepy-girl-whisper-come-on-give-me-your-hand-sfx-555978.mp3");
                SetClips(death, "deathSounds", Sounds + "freeeverythingxx-bone-break-sound-269658.mp3");
            });

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Death assets built in {OutputFolder}. Place the prefab on the ground; it wanders around where it's placed.");
    }

    private static Sprite[] ImportFrames(string format, int count, float bodyX)
    {
        var pivot = new Vector2(bodyX / FrameWidth, 0f);
        return Enumerable.Range(1, count)
            .Select(frame => SpriteSheetTools.ImportSingleFrame($"{ArtFolder}/{string.Format(format, frame)}", pivot))
            .ToArray();
    }
}
