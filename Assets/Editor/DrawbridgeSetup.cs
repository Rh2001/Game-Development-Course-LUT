using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

public static class DrawbridgeSetup
{
    private const string ArtFolder = "Assets/Art/Drawbridge";
    private const string DeckPath = ArtFolder + "/drawbridge_deck.png";
    private const string PostPath = ArtFolder + "/drawbridge_post.png";
    private const string ChainPath = ArtFolder + "/drawbridge_chain.png";
    private const string PulleyPath = ArtFolder + "/drawbridge_pulley.png";
    private const string LeverPath = ArtFolder + "/drawbridge_lever.png";
    private const string OutputFolder = "Assets/Interactables";
    private const string BridgePrefabPath = OutputFolder + "/Drawbridge.prefab";
    private const string LeverPrefabPath = OutputFolder + "/Drawbridge Lever.prefab";
    private const string ChainLoopPath = "Assets/Sound Effects/drawbridge_chain_loop.wav";
    private const string SlamPath = "Assets/Sound Effects/drawbridge_slam.wav";
    private const string LeverSoundPath = "Assets/Sound Effects/drawbridge_lever.wav";

    // Pixel measurements of the art. The bridge prefab's origin is the top corner of the ledge it hinges on.
    private const float Ppu = SpriteSheetTools.PixelsPerUnit;
    private static readonly Vector2 DeckSize = new Vector2(96f, 12f);
    private static readonly Vector2 DeckHinge = new Vector2(4.5f, 5.5f);
    private static readonly Vector2 DeckPosition = new Vector2(-0.5f, -6.5f);
    private static readonly Vector2 ChainEyeFromHinge = new Vector2(87f, 2f);
    private static readonly Vector2 PostSize = new Vector2(36f, 122f);
    private const float PostPivotX = 25f;
    private static readonly Vector2 PulleyPosition = new Vector2(1.5f, 94.5f);
    private const int PulleyCell = 13;
    private static readonly Vector2Int LeverCell = new Vector2Int(20, 16);
    private static readonly Vector2 LeverTriggerSize = new Vector2(1.5f, 2f);

    private const int PostOrder = 1;
    private const int DeckOrder = 2;
    private const int PulleyOrder = 4;
    private const int LeverOrder = 5;

    // Safe to run again: the art is re-imported with the same sprite IDs and existing prefabs are kept as they are.
    [MenuItem("Tools/Interaction/Build Drawbridge")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(OutputFolder);

        Sprite deck = SpriteSheetTools.ImportSingleFrame(DeckPath, Divide(DeckHinge, DeckSize));
        Sprite post = SpriteSheetTools.ImportSingleFrame(PostPath, new Vector2(PostPivotX / PostSize.x, 0f));
        Sprite chain = SpriteSheetTools.ImportSingleFrame(ChainPath, new Vector2(0.5f, 0.5f));
        SpriteSheetTools.SliceGrid(PulleyPath, PulleyCell, PulleyCell, new Vector2(0.5f, 0.5f));
        SpriteSheetTools.SliceGrid(LeverPath, LeverCell.x, LeverCell.y, new Vector2(0.5f, 0f));
        Sprite[] pulleyFrames = SpriteSheetTools.LoadSprites(PulleyPath);
        Sprite[] leverFrames = SpriteSheetTools.LoadSprites(LeverPath);

        var report = new List<string>();

        GameObject bridge = AssetDatabase.LoadAssetAtPath<GameObject>(BridgePrefabPath);
        if (bridge == null)
        {
            bridge = BuildBridge(deck, post, chain, pulleyFrames);
            report.Add($"Built {BridgePrefabPath}. Put its origin on the top corner of the ledge the bridge hinges from; lowered, it reaches about 5.7 units out.");
        }
        else if (RemoveBuiltInLevers())
        {
            report.Add($"Took the lever out of {BridgePrefabPath}; it's its own prefab now.");
        }

        GameObject lever = AssetDatabase.LoadAssetAtPath<GameObject>(LeverPrefabPath);
        if (lever == null)
        {
            lever = BuildLever(leverFrames);
            report.Add($"Built {LeverPrefabPath}. Drag a drawbridge into its Bridge field, or leave it empty to use the nearest one.");
        }

        if (report.Count == 0)
            report.Add("Re-imported the drawbridge art. The prefabs already existed and were left as they are; delete one and run this again to rebuild it.");

        AssetDatabase.SaveAssets();
        Selection.activeObject = bridge;
        EditorGUIUtility.PingObject(bridge);
        Debug.Log(string.Join("\n", report), bridge);
    }

    private static Vector2 Divide(Vector2 a, Vector2 b) => new Vector2(a.x / b.x, a.y / b.y);

    private static GameObject BuildBridge(Sprite deckSprite, Sprite postSprite, Sprite chainSprite, Sprite[] pulleyFrames)
    {
        var root = new GameObject("Drawbridge");
        var body = new GameObject("Body").transform;
        body.SetParent(root.transform, false);

        CreatePart(body, "Post", postSprite, PostOrder, Vector2.zero);

        SpriteRenderer deck = CreatePart(body, "Deck", deckSprite, DeckOrder, DeckPosition / Ppu);
        deck.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        var deckCollider = deck.gameObject.AddComponent<BoxCollider2D>();
        deckCollider.size = DeckSize / Ppu;
        deckCollider.offset = (DeckSize / 2f - DeckHinge) / Ppu;

        var chainEnd = new GameObject("Chain End").transform;
        chainEnd.SetParent(deck.transform, false);
        chainEnd.localPosition = ChainEyeFromHinge / Ppu;

        SpriteRenderer pulley = CreatePart(body, "Pulley", pulleyFrames[0], PulleyOrder, PulleyPosition / Ppu);

        var bridge = new SerializedObject(root.AddComponent<Drawbridge>());
        bridge.FindProperty("body").objectReferenceValue = body;
        bridge.FindProperty("deck").objectReferenceValue = deck.transform;
        bridge.FindProperty("deckCollider").objectReferenceValue = deckCollider;
        bridge.FindProperty("chainEnd").objectReferenceValue = chainEnd;
        bridge.FindProperty("pulley").objectReferenceValue = pulley;
        bridge.FindProperty("chainLink").objectReferenceValue = chainSprite;
        SetSprites(bridge.FindProperty("pulleyFrames"), pulleyFrames);
        bridge.FindProperty("output").objectReferenceValue = VolumeSettings.SfxGroup;
        bridge.FindProperty("chainLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(ChainLoopPath);
        bridge.FindProperty("slamSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SlamPath);
        bridge.FindProperty("raisedSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(LeverSoundPath);
        bridge.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefab(root, BridgePrefabPath);
    }

    // Earlier versions of the bridge prefab carried a lever inside it.
    private static bool RemoveBuiltInLevers()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(BridgePrefabPath);
        try
        {
            DrawbridgeLever[] levers = contents.GetComponentsInChildren<DrawbridgeLever>(true);
            if (levers.Length == 0) return false;

            foreach (DrawbridgeLever lever in levers)
                Object.DestroyImmediate(lever.gameObject);
            PrefabUtility.SaveAsPrefabAsset(contents, BridgePrefabPath);
            return true;
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static GameObject BuildLever(Sprite[] frames)
    {
        var root = new GameObject("Drawbridge Lever");
        var handle = root.AddComponent<SpriteRenderer>();
        handle.sprite = frames[0];
        handle.sortingOrder = LeverOrder;

        var lever = root.AddComponent<DrawbridgeLever>();
        var trigger = root.GetComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = LeverTriggerSize;
        trigger.offset = new Vector2(0f, LeverTriggerSize.y / 2f);

        var settings = new SerializedObject(lever);
        settings.FindProperty("bridge").objectReferenceValue = null;
        settings.FindProperty("handle").objectReferenceValue = handle;
        settings.FindProperty("raisedSprite").objectReferenceValue = frames[0];
        settings.FindProperty("pullingSprite").objectReferenceValue = frames[1];
        settings.FindProperty("loweredSprite").objectReferenceValue = frames[2];
        settings.FindProperty("output").objectReferenceValue = VolumeSettings.SfxGroup;
        settings.FindProperty("pullSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(LeverSoundPath);
        settings.ApplyModifiedPropertiesWithoutUndo();

        return SavePrefab(root, LeverPrefabPath);
    }

    private static GameObject SavePrefab(GameObject root, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static SpriteRenderer CreatePart(Transform parent, string name, Sprite sprite, int sortingOrder, Vector2 position)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localPosition = position;

        var renderer = part.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sortingOrder = sortingOrder;
        return renderer;
    }

    private static void SetSprites(SerializedProperty list, Sprite[] sprites)
    {
        list.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++)
            list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }
}
