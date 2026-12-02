using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class DoubleJumpGemSetup
{
    private const string Sheet = "Assets/Art/Pixel Art Gem Pack - Animated/GEM 7/GEM 7 - LILAC - Spritesheet.png";
    private const string SparkController = "Assets/Items/Gems/Animations/Spark.controller";
    private const string OutputFolder = "Assets/Items/Abilities";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string PrefabPath = OutputFolder + "/Double Jump Gem.prefab";

    // One row of sixteen 21x25 frames: the gem turning and catching the light.
    private const int FrameWidth = 21;
    private const int FrameHeight = 25;
    private const int SortingOrder = 3;

    // Safe to run again: an existing prefab keeps its settings, only its animation is refreshed.
    [MenuItem("Tools/Items/Build Double Jump Gem")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        SpriteSheetTools.SliceGrid(Sheet, FrameWidth, FrameHeight, new Vector2(0.5f, 0f));
        Sprite[] frames = SpriteSheetTools.LoadSprites(Sheet);
        AnimationClip clip = SpriteSheetTools.BuildClip(AnimationFolder, "Double Jump Gem", frames, 10f, true);
        AnimatorController shine = SpriteSheetTools.BuildController(
            $"{AnimationFolder}/Double Jump Gem.controller", new List<(string, AnimationClip)> { ("Shine", clip) }, "Shine");

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = BuildPrefab(frames[0], shine);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Double jump gem built at {PrefabPath}. Place it where the hero should find it; touching it unlocks the double jump.");
    }

    private static GameObject BuildPrefab(Sprite firstFrame, RuntimeAnimatorController shine)
    {
        var root = new GameObject("Double Jump Gem");
        Vector2 size = new Vector2(FrameWidth, FrameHeight) / SpriteSheetTools.PixelsPerUnit;

        var trigger = root.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = size + new Vector2(0.4f, 0.4f);
        trigger.offset = new Vector2(0f, size.y / 2f);

        var gem = new GameObject("Sprite");
        gem.transform.SetParent(root.transform, false);
        var gemRenderer = gem.AddComponent<SpriteRenderer>();
        gemRenderer.sprite = firstFrame;
        gemRenderer.sortingOrder = SortingOrder;
        gem.AddComponent<Animator>().runtimeAnimatorController = shine;

        var spark = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(SparkController);
        if (spark != null)
        {
            var sparkle = new GameObject("Spark");
            sparkle.transform.SetParent(gem.transform, false);
            sparkle.transform.localPosition = new Vector3(0f, size.y / 2f, 0f);
            sparkle.AddComponent<SpriteRenderer>().sortingOrder = SortingOrder + 1;
            sparkle.AddComponent<Animator>().runtimeAnimatorController = spark;
            sparkle.AddComponent<PickupSparkle>();
        }

        var unlock = new SerializedObject(root.AddComponent<AbilityUnlock>());
        unlock.FindProperty("ability").enumValueIndex = (int)HeroAbility.DoubleJump;
        unlock.FindProperty("message").stringValue = "Double jump unlocked";
        unlock.FindProperty("levelUpPopup").boolValue = true;
        unlock.FindProperty("hover").objectReferenceValue = gem.transform;
        unlock.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }
}
