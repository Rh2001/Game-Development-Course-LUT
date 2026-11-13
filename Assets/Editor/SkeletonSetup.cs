using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class SkeletonSetup
{
    private const string ArtFolder = "Assets/Art/gothicvania-cemetery-files/Assets/Characters/Enemies/skeleton";
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/Skeleton";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const float FrameWidth = 44f;
    private const float BodyCenterX = 22f;

    private static readonly (string name, string riseFormat, string walkFormat)[] Variants =
    {
        ("Skeleton", "skeleton-rise/skeleton-rise-{0}.png", "Sprites/Walk/skeleton-{0}.png"),
        ("SkeletonClothed", "skeleton-rise-clothed/skeleton-rise-clothed-{0}.png", "Sprites/walk-clothed/skeleton-clothed-{0}.png"),
    };

    // The clothed walk art draws these frames further left than the plain skeleton's,
    // so their pivots are shifted by the same number of pixels to keep the walk steady.
    private static readonly Dictionary<int, float> ClothedWalkShift = new Dictionary<int, float>
    {
        { 2, 7f }, { 3, 8f }, { 6, 7f }, { 7, 7f },
    };

    [MenuItem("Tools/Enemies/Build Skeleton Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);
        Object lastPrefab = null;

        foreach (var variant in Variants)
        {
            bool clothed = variant.name == "SkeletonClothed";

            Sprite[] rise = ImportFrames(variant.riseFormat, 6, _ => 0f);
            Sprite[] walk = ImportFrames(variant.walkFormat, 8,
                frame => clothed && ClothedWalkShift.TryGetValue(frame, out float shift) ? shift : 0f);

            var states = new List<(string, AnimationClip)>
            {
                ("Rise", SpriteSheetTools.BuildClip(AnimationFolder, $"{variant.name}Rise", rise, 8f, false)),
                ("Walk", SpriteSheetTools.BuildClip(AnimationFolder, $"{variant.name}Walk", walk, 10f, true)),
            };
            AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/{variant.name}.controller", states, "Rise");

            lastPrefab = EnemyAssetTools.BuildPrefab<Skeleton>(
                $"{OutputFolder}/{variant.name}.prefab", rise[0], controller,
                bodySize: new Vector2(1f, 2.5f), hitboxSize: new Vector2(1.4f, 2.6f), maxHealth: 10);
        }

        AssetDatabase.SaveAssets();
        Selection.activeObject = lastPrefab;
        EditorGUIUtility.PingObject(lastPrefab);
        Debug.Log($"Skeleton assets built in {OutputFolder}.");
    }

    private static Sprite[] ImportFrames(string format, int count, System.Func<int, float> shiftForFrame)
    {
        var frames = new Sprite[count];
        for (int i = 0; i < count; i++)
        {
            int frame = i + 1;
            var pivot = new Vector2((BodyCenterX - shiftForFrame(frame)) / FrameWidth, 0f);
            frames[i] = SpriteSheetTools.ImportSingleFrame($"{ArtFolder}/{string.Format(format, frame)}", pivot);
        }
        return frames;
    }
}
