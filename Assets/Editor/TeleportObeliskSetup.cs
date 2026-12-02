using UnityEditor;
using UnityEngine;

public static class TeleportObeliskSetup
{
    private const string SaveObeliskPath = "Assets/Interactables/Save Obelisk.prefab";
    private const string PrefabPath = "Assets/Interactables/Teleport Obelisk.prefab";
    private const string NetworkPath = "Assets/Resources/" + TeleporterNetwork.ResourcePath + ".asset";

    // The save obelisk's art and bob, glowing red instead of blue-white.
    private static readonly Color RestingColor = new Color(0.55f, 0.22f, 0.25f);
    private static readonly Color FloatingColor = new Color(1f, 0.38f, 0.38f);

    // Safe to run again: an existing prefab and network are kept as they are.
    [MenuItem("Tools/Interactables/Build Teleport Obelisk")]
    public static void Build()
    {
        BuildNetwork();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        if (prefab == null) prefab = BuildPrefab();

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Teleport obelisk at {PrefabPath}; destinations in {NetworkPath}. Give each placed obelisk an Id from the network and put that entry's SpawnPoint beside it.");
    }

    private static GameObject BuildPrefab()
    {
        AssetDatabase.CopyAsset(SaveObeliskPath, PrefabPath);
        GameObject root = PrefabUtility.LoadPrefabContents(PrefabPath);
        root.name = "Teleport Obelisk";

        var save = root.GetComponent<SavePoint>();
        AudioClip[] sounds = null;
        if (save != null)
        {
            var saveData = new SerializedObject(save).FindProperty("saveSounds");
            sounds = new AudioClip[saveData.arraySize];
            for (int i = 0; i < sounds.Length; i++) sounds[i] = saveData.GetArrayElementAtIndex(i).objectReferenceValue as AudioClip;
            Object.DestroyImmediate(save);
        }

        var teleporter = new SerializedObject(root.AddComponent<Teleporter>());
        if (sounds != null)
        {
            SerializedProperty list = teleporter.FindProperty("teleportSounds");
            list.arraySize = sounds.Length;
            for (int i = 0; i < sounds.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sounds[i];
        }
        teleporter.ApplyModifiedPropertiesWithoutUndo();

        var look = new SerializedObject(root.GetComponent<SaveObelisk>());
        look.FindProperty("restingColor").colorValue = RestingColor;
        look.FindProperty("floatingColor").colorValue = FloatingColor;
        look.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        PrefabUtility.UnloadPrefabContents(root);
        return AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
    }

    private static void BuildNetwork()
    {
        if (AssetDatabase.LoadAssetAtPath<TeleporterNetwork>(NetworkPath) != null) return;

        var network = ScriptableObject.CreateInstance<TeleporterNetwork>();
        AssetDatabase.CreateAsset(network, NetworkPath);

        var data = new SerializedObject(network);
        SerializedProperty list = data.FindProperty("destinations");
        list.arraySize = 2;
        Set(list.GetArrayElementAtIndex(0), "hub_cathedral", "Saint Alexandru Cathedral", "Hub", "Hub_Cathedral", true);
        Set(list.GetArrayElementAtIndex(1), "level02_chapel", "Drăgul’s Castle", "Level 02", "Level02_Teleporter", false);
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Set(SerializedProperty entry, string id, string displayName, string scene, string spawnId, bool known)
    {
        entry.FindPropertyRelative("id").stringValue = id;
        entry.FindPropertyRelative("displayName").stringValue = displayName;
        entry.FindPropertyRelative("scene").stringValue = scene;
        entry.FindPropertyRelative("spawnId").stringValue = spawnId;
        entry.FindPropertyRelative("knownFromStart").boolValue = known;
    }
}
