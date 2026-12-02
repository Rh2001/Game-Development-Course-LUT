using UnityEditor;
using UnityEngine;

// Builds the sub weapons: the thing that's thrown (a prefab with a ThrownWeapon) and its SubWeapon data in
// Resources/SubWeapons, where save files find it. Safe to run again: existing data keeps its numbers.
public static class SubWeaponSetup
{
    private const string PrefabFolder = "Assets/Items/SubWeapons";
    private const string DataFolder = "Assets/Resources/" + SubWeapon.ResourceFolder;
    private const string DaggerArt = "Assets/Art/Terrible Knight/Projectiles/dagger.png";
    private const string DaggerIcon = "Assets/Items/UI/Shop Icons/Dagger.png";
    private const string KnightPrefab = "Assets/Characters/Enemies/TerribleKnight/TerribleKnight.prefab";

    // Drawn just in front of the hero (10).
    private const int SortingOrder = 11;

    [MenuItem("Tools/Items/Build Sub Weapons")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(PrefabFolder);
        SpriteSheetTools.EnsureFolder(DataFolder);

        ThrownWeapon dagger = BuildProjectile("Thrown Dagger", SpriteSheetTools.LoadFirstSprite(DaggerArt));
        SubWeapon data = BuildData("Dagger", "dagger", AssetDatabase.LoadAssetAtPath<Sprite>(DaggerIcon), dagger, 3.5f, 2, KnightThrowSounds());

        AssetDatabase.SaveAssets();
        Debug.Log($"Sub weapons built: {AssetDatabase.GetAssetPath(data)}.", data);
    }

    private static ThrownWeapon BuildProjectile(string projectileName, Sprite sprite)
    {
        string path = $"{PrefabFolder}/{projectileName}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<ThrownWeapon>(path);
        if (existing != null) return existing;

        var root = new GameObject(projectileName);
        var renderer = root.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = SortingOrder;
        root.AddComponent<ThrownWeapon>();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<ThrownWeapon>();
    }

    private static SubWeapon BuildData(string displayName, string id, Sprite icon, ThrownWeapon projectile, float damage, int heartCost, AudioClip[] sounds)
    {
        string path = $"{DataFolder}/{displayName}.asset";
        var weapon = AssetDatabase.LoadAssetAtPath<SubWeapon>(path);
        bool isNew = weapon == null;
        if (isNew)
        {
            weapon = ScriptableObject.CreateInstance<SubWeapon>();
            AssetDatabase.CreateAsset(weapon, path);
        }

        var data = new SerializedObject(weapon);
        data.FindProperty("id").stringValue = id;
        data.FindProperty("displayName").stringValue = displayName;
        data.FindProperty("icon").objectReferenceValue = icon;
        data.FindProperty("projectile").objectReferenceValue = projectile;
        if (isNew)
        {
            data.FindProperty("damage").floatValue = damage;
            data.FindProperty("heartCost").intValue = heartCost;
            SerializedProperty list = data.FindProperty("throwSounds");
            list.arraySize = sounds.Length;
            for (int i = 0; i < sounds.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sounds[i];
        }
        data.ApplyModifiedPropertiesWithoutUndo();
        return weapon;
    }

    // The same throw sound the Terrible Knight uses for his daggers.
    private static AudioClip[] KnightThrowSounds()
    {
        var knight = AssetDatabase.LoadAssetAtPath<GameObject>(KnightPrefab);
        if (knight == null || !knight.TryGetComponent(out TerribleKnight script)) return new AudioClip[0];

        SerializedProperty sounds = new SerializedObject(script).FindProperty("throwSounds");
        var clips = new AudioClip[sounds != null ? sounds.arraySize : 0];
        for (int i = 0; i < clips.Length; i++) clips[i] = sounds.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
        return clips;
    }
}
