using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

public static class GhostSetup
{
    private const string ArtFolder = "Assets/Art/gothicvania-cemetery-files/Assets/Characters/Enemies/ghost";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Ghost";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string Sounds = "Assets/Sound Effects/";

    // The frames are 37x65 pixels, about 4 units tall at the game's 16 pixels per unit. Shrunk a little, the ghost
    // stands a head taller than the hero. Its pivot sits in the middle of the robe.
    private const float Scale = 0.75f;
    private static readonly Vector2 Pivot = new Vector2(0.5f, 0.5f);

    [MenuItem("Tools/Enemies/Build Ghost Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);
        Sprite[] plain = ImportFrames("Sprites/ghost");
        Sprite[] halo = ImportFrames("SpritesHalo/ghost-halo");

        var states = new List<(string, AnimationClip)>
        {
            ("Float", SpriteSheetTools.BuildClip(AnimationFolder, "GhostFloat", plain, 6f, true)),
            ("Haunt", SpriteSheetTools.BuildClip(AnimationFolder, "GhostHaunt", halo, 8f, true)),
        };
        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/Ghost.controller", states, "Float");

        // Collider sizes are before the shrink: the robe for the body, a little more for what touches the hero.
        GameObject prefab = EnemyAssetTools.BuildPrefab<Ghost>(
            $"{OutputFolder}/Ghost.prefab", plain[0], controller,
            bodySize: new Vector2(1.4f, 3.2f), hitboxSize: new Vector2(1.7f, 3.4f), maxHealth: 10, flying: true,
            configure: ghost =>
            {
                ghost.FindProperty("contactDamage").intValue = 5;
                ghost.FindProperty("experienceReward").intValue = 20;
                ghost.FindProperty("spriteFacesRight").boolValue = true;
                ghost.FindProperty("dropChance").floatValue = 30f;
                // It fades away as it rises instead of bursting.
                ghost.FindProperty("deathEffect").objectReferenceValue = null;
                ghost.FindProperty("corpseTime").floatValue = 0.8f;
                SetClips(ghost, "wakeUpSounds", Sounds + "alesiadavina-creepy-girl-thank-you-laugh-sfx-555970.mp3");
                SetClips(ghost, "deathSounds", Sounds + "alesiadavina-female-horror-pain-sound-vol-003-142634.mp3");
                ghost.FindProperty("soundVolume").floatValue = 0.6f;
            });

        string path = AssetDatabase.GetAssetPath(prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        root.transform.localScale = new Vector3(Scale, Scale, 1f);
        prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Ghost assets built in {OutputFolder}. Place it in the air; it floats after the hero through walls.");
    }

    private static Sprite[] ImportFrames(string prefix)
    {
        return Enumerable.Range(1, 4)
            .Select(frame => SpriteSheetTools.ImportSingleFrame($"{ArtFolder}/{prefix}-{frame}.png", Pivot))
            .ToArray();
    }
}
