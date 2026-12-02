using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

public static class HellGatoSetup
{
    private const string ArtFolder = "Assets/Art/gothicvania-cemetery-files/Assets/Characters/Enemies/hell-gato/Sprites";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/HellGato";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string Sounds = "Assets/Sound Effects/";

    // 96x53 frames with the cat (about 56x35 pixels) standing on the bottom row, its body centred at x 48.
    private static readonly Vector2 Pivot = new Vector2(0.5f, 0f);

    // At full size the cat is as long as two heroes; shrunk, it's about half the hero's height.
    private const float Scale = 0.6f;

    [MenuItem("Tools/Enemies/Build Hell Gato Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);
        Sprite[] run = Enumerable.Range(1, 4)
            .Select(frame => SpriteSheetTools.ImportSingleFrame($"{ArtFolder}/hell-gato-{frame}.png", Pivot))
            .ToArray();

        // Only a run cycle is drawn; its first frame, low and coiled, doubles as the crouch it waits in.
        var states = new List<(string, AnimationClip)>
        {
            ("Idle", SpriteSheetTools.BuildClip(AnimationFolder, "HellGatoIdle", new[] { run[0] }, 1f, true)),
            ("Run", SpriteSheetTools.BuildClip(AnimationFolder, "HellGatoRun", run, 14f, true)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/HellGato.controller", states, "Idle");

        GameObject prefab = EnemyAssetTools.BuildPrefab<HellGato>(
            $"{OutputFolder}/HellGato.prefab", run[0], controller,
            bodySize: new Vector2(2.8f, 1.6f), hitboxSize: new Vector2(3.2f, 2f), maxHealth: 8,
            configure: gato =>
            {
                gato.FindProperty("contactDamage").intValue = 5;
                gato.FindProperty("experienceReward").intValue = 15;
                gato.FindProperty("spriteFacesRight").boolValue = false;
                gato.FindProperty("dropChance").floatValue = 25f;
                SetClips(gato, "wakeUpSounds", Sounds + "freesound_community-angry-grunt-103204.mp3");
                SetClips(gato, "deathSounds", Sounds + "77_flesh_02.wav");
                gato.FindProperty("soundVolume").floatValue = 0.7f;
            });

        // Collider sizes above are before the shrink.
        string path = AssetDatabase.GetAssetPath(prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        root.transform.localScale = new Vector3(Scale, Scale, 1f);
        prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Hell Gato assets built in {OutputFolder}. Place it on the ground; once set off it vanishes when far from the camera.");
    }
}
