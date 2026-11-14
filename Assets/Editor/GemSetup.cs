using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class GemSetup
{
    private const string ArtFolder = "Assets/Art/Pixel Art Gem Pack - Animated";
    private const string SparkSheet = ArtFolder + "/Spark/Spark - Spritesheet.png";
    private const string OutputFolder = "Assets/Items/Gems";
    private const string DataFolder = OutputFolder + "/Data";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string ResourcesFolder = "Assets/Resources";
    private const string PickupSound = "Assets/Sound Effects/gem_pickup.wav";

    private const int GemWidth = 18;
    private const int GemHeight = 30;
    private const int SparkWidth = 20;
    private const int SparkHeight = 19;
    private const int GemSortingOrder = 3;

    // The gems are shrunk to half size; the spark is scaled back up because its 1-pixel lines vanish at half size.
    private const float GemScale = 0.5f;

    private static readonly (string name, string sheetColor, int value, float dropChance)[] Gems =
    {
        ("Blue", "BLUE", 5, 32f),
        ("Dark Blue", "DARK BLUE", 10, 22f),
        ("Turquoise", "TURQUOISE", 20, 12f),
        ("Gold", "GOLD", 25, 10f),
        ("Light Green", "LIGHT GREEN", 35, 9f),
        ("Lilac", "LILAC", 50, 7f),
        ("Purple", "PURPLE", 75, 5f),
        ("Red", "RED", 100, 3f),
    };

    // Safe to run again: existing prefabs, item values and drop chances are kept, only missing pieces are added.
    [MenuItem("Tools/Items/Build Gem Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(DataFolder);
        SpriteSheetTools.EnsureFolder(AnimationFolder);
        SpriteSheetTools.EnsureFolder(ResourcesFolder);

        RuntimeAnimatorController spark = BuildSpark();
        var items = new List<ItemDefinition>();
        var drops = new List<(ItemPickup pickup, float chance)>();

        foreach (var gem in Gems)
        {
            string sheet = $"{ArtFolder}/GEM 1/GEM 1 - {gem.sheetColor} - Spritesheet.png";
            SpriteSheetTools.SliceGrid(sheet, GemWidth, GemHeight, new Vector2(0.5f, 0f));
            Sprite[] frames = SpriteSheetTools.LoadSprites(sheet);

            AnimationClip clip = SpriteSheetTools.BuildClip(AnimationFolder, $"Gem {gem.name}", frames, 10f, true);
            AnimatorController shine = SpriteSheetTools.BuildController(
                $"{AnimationFolder}/Gem {gem.name}.controller", new List<(string, AnimationClip)> { ("Shine", clip) }, "Shine");

            ItemDefinition item = BuildItem(gem.name, gem.value, frames[0]);
            items.Add(item);
            drops.Add((BuildPickup(gem.name, item, frames[0], shine, spark), gem.dropChance));
        }

        BuildDatabase(items);
        LootTable loot = BuildLootTable(drops);

        AssetDatabase.SaveAssets();
        Selection.activeObject = loot;
        EditorGUIUtility.PingObject(loot);
        Debug.Log($"Gem assets built in {OutputFolder}. Drop chances are on {AssetDatabase.GetAssetPath(loot)}.", loot);
    }

    private static RuntimeAnimatorController BuildSpark()
    {
        SpriteSheetTools.SliceGrid(SparkSheet, SparkWidth, SparkHeight, new Vector2(0.5f, 0.5f));
        Sprite[] frames = SpriteSheetTools.LoadSprites(SparkSheet);
        AnimationClip clip = SpriteSheetTools.BuildClip(AnimationFolder, "Spark", frames, 18f, false);
        return SpriteSheetTools.BuildController(
            $"{AnimationFolder}/Spark.controller", new List<(string, AnimationClip)> { ("Spark", clip) }, "Spark");
    }

    private static ItemDefinition BuildItem(string gemName, int value, Sprite icon)
    {
        string path = $"{DataFolder}/Gem {gemName}.asset";
        var item = AssetDatabase.LoadAssetAtPath<ItemDefinition>(path);
        bool isNew = item == null;
        if (isNew)
        {
            item = ScriptableObject.CreateInstance<ItemDefinition>();
            AssetDatabase.CreateAsset(item, path);
        }

        var data = new SerializedObject(item);
        if (isNew)
        {
            data.FindProperty("id").stringValue = "gem_" + gemName.ToLowerInvariant().Replace(' ', '_');
            data.FindProperty("displayName").stringValue = $"{gemName} Gem";
            data.FindProperty("value").intValue = value;
        }
        data.FindProperty("icon").objectReferenceValue = icon;
        data.ApplyModifiedPropertiesWithoutUndo();
        return item;
    }

    private static ItemPickup BuildPickup(string gemName, ItemDefinition item, Sprite firstFrame, RuntimeAnimatorController shine, RuntimeAnimatorController spark)
    {
        string path = $"{OutputFolder}/Gem {gemName}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<ItemPickup>(path);
        if (existing != null) return existing;

        var root = new GameObject($"Gem {gemName}");
        root.transform.localScale = new Vector3(GemScale, GemScale, 1f);
        Vector2 size = new Vector2(GemWidth, GemHeight) / SpriteSheetTools.PixelsPerUnit;

        var body = root.AddComponent<Rigidbody2D>();
        body.bodyType = RigidbodyType2D.Kinematic;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.sleepMode = RigidbodySleepMode2D.NeverSleep;

        var trigger = root.AddComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = size;
        trigger.offset = new Vector2(0f, size.y / 2f);

        var pickup = new SerializedObject(root.AddComponent<ItemPickup>());
        pickup.FindProperty("item").objectReferenceValue = item;
        var sound = AssetDatabase.LoadAssetAtPath<AudioClip>(PickupSound);
        if (sound != null)
        {
            SerializedProperty sounds = pickup.FindProperty("pickupSounds");
            sounds.arraySize = 1;
            sounds.GetArrayElementAtIndex(0).objectReferenceValue = sound;
        }
        pickup.ApplyModifiedPropertiesWithoutUndo();

        var gem = new GameObject("Sprite");
        gem.transform.SetParent(root.transform, false);
        var gemRenderer = gem.AddComponent<SpriteRenderer>();
        gemRenderer.sprite = firstFrame;
        gemRenderer.sortingOrder = GemSortingOrder;
        gem.AddComponent<Animator>().runtimeAnimatorController = shine;

        var sparkle = new GameObject("Spark");
        sparkle.transform.SetParent(root.transform, false);
        sparkle.transform.localPosition = new Vector3(0f, size.y / 2f, 0f);
        sparkle.transform.localScale = new Vector3(1f / GemScale, 1f / GemScale, 1f);
        sparkle.AddComponent<SpriteRenderer>().sortingOrder = GemSortingOrder + 1;
        sparkle.AddComponent<Animator>().runtimeAnimatorController = spark;
        sparkle.AddComponent<PickupSparkle>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<ItemPickup>();
    }

    private static void BuildDatabase(List<ItemDefinition> items)
    {
        string path = $"{ResourcesFolder}/{ItemDatabase.ResourcePath}.asset";
        var database = AssetDatabase.LoadAssetAtPath<ItemDatabase>(path);
        if (database == null)
        {
            database = ScriptableObject.CreateInstance<ItemDatabase>();
            AssetDatabase.CreateAsset(database, path);
        }

        var data = new SerializedObject(database);
        SerializedProperty list = data.FindProperty("items");
        foreach (ItemDefinition item in items)
        {
            bool listed = Enumerable.Range(0, list.arraySize).Any(i => list.GetArrayElementAtIndex(i).objectReferenceValue == item);
            if (listed) continue;

            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = item;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static LootTable BuildLootTable(List<(ItemPickup pickup, float chance)> drops)
    {
        string path = $"{ResourcesFolder}/{LootTable.DefaultResourcePath}.asset";
        var table = AssetDatabase.LoadAssetAtPath<LootTable>(path);
        if (table == null)
        {
            table = ScriptableObject.CreateInstance<LootTable>();
            AssetDatabase.CreateAsset(table, path);
        }

        var data = new SerializedObject(table);
        SerializedProperty list = data.FindProperty("drops");
        foreach ((ItemPickup pickup, float chance) in drops)
        {
            bool listed = Enumerable.Range(0, list.arraySize)
                .Any(i => list.GetArrayElementAtIndex(i).FindPropertyRelative("pickup").objectReferenceValue == pickup);
            if (listed) continue;

            list.arraySize++;
            SerializedProperty entry = list.GetArrayElementAtIndex(list.arraySize - 1);
            entry.FindPropertyRelative("pickup").objectReferenceValue = pickup;
            entry.FindPropertyRelative("chance").floatValue = chance;
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        return table;
    }
}
