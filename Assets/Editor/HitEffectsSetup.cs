using UnityEditor;
using UnityEngine;

public static class HitEffectsSetup
{
    private const string ArtFolder = "Assets/Art/free-pixel-hits";
    private const string AssetPath = "Assets/Resources/" + HitEffects.ResourcePath + ".asset";
    private const string EnemyHitSound = "Assets/Sound Effects/hit_enemy.wav";
    private const string HeroHitSound = "Assets/Sound Effects/hit_hero.wav";

    // Each sheet is one row of square frames with the point of impact in the middle of the frame.
    [MenuItem("Tools/Effects/Build Hit Effects")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder("Assets/Resources");

        var settings = AssetDatabase.LoadAssetAtPath<HitEffects>(AssetPath);
        bool isNew = settings == null;
        if (isNew)
        {
            settings = ScriptableObject.CreateInstance<HitEffects>();
            AssetDatabase.CreateAsset(settings, AssetPath);
        }

        var data = new SerializedObject(settings);
        SetFrames(data.FindProperty("enemyHit"), Slice("spark/spark-white-32.png", 32));
        SetFrames(data.FindProperty("enemyHeavyHit"), Slice("spark/spark-white-48.png", 48));
        SetFrames(data.FindProperty("heroHit"), Slice("punch/punch-gold-32.png", 32));
        SetFrames(data.FindProperty("heroHeavyHit"), Slice("punch/punch-gold-48.png", 48));
        FillIfEmpty(data.FindProperty("enemyHitSounds"), EnemyHitSound);
        FillIfEmpty(data.FindProperty("heroHitSounds"), HeroHitSound);
        data.ApplyModifiedPropertiesWithoutUndo();

        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssets();
        Selection.activeObject = settings;
        EditorGUIUtility.PingObject(settings);
        Debug.Log($"Hit effects {(isNew ? "built" : "updated")} in {AssetPath}.");
    }

    private static Sprite[] Slice(string sheet, int size)
    {
        string path = $"{ArtFolder}/{sheet}";
        SpriteSheetTools.SliceGrid(path, size, size, new Vector2(0.5f, 0.5f));
        return SpriteSheetTools.LoadSprites(path);
    }

    // Only a starting sound: clips added by hand are never replaced.
    private static void FillIfEmpty(SerializedProperty list, string clipPath)
    {
        if (list.arraySize > 0) return;
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(clipPath);
        if (clip == null) return;
        list.arraySize = 1;
        list.GetArrayElementAtIndex(0).objectReferenceValue = clip;
    }

    private static void SetFrames(SerializedProperty list, Sprite[] frames)
    {
        list.arraySize = frames.Length;
        for (int i = 0; i < frames.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
    }
}
