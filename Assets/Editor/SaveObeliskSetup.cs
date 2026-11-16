using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class SaveObeliskSetup
{
    private const string Sheet = "Assets/Art/FlyingObelisk_Simple/FlyingObelisk_no_lightnings_no_letter.png";
    private const string OutputFolder = "Assets/Interactables";
    private const string PrefabPath = OutputFolder + "/Save Obelisk.prefab";
    private const string SaveSound = "Assets/Sound Effects/ribhavagrawal-level-completed-230568.mp3";

    // The sheet is 13 cells of 200x400 pixels. The last cell repeats the first, so the loop uses 12.
    // Each cell is cut in two: the shadow on the ground, and the obelisk above it.
    private const int CellWidth = 200;
    private const int CellHeight = 400;
    private const int FrameCount = 12;
    private const int CropX = 50;
    private const int CropWidth = 100;
    private const int ShadowBottom = 14;
    private const int ShadowTop = 24;

    // The art is drawn at about four times the detail of the game's 16 pixels-per-unit art.
    private const float ArtScale = 0.25f;
    private static readonly Vector2 TriggerSize = new Vector2(2.5f, 5.5f);
    private const int SortingOrder = 5;

    // Safe to run again: the sheet is re-cut with the same sprite IDs and an existing prefab is kept as it is.
    [MenuItem("Tools/Interaction/Build Save Obelisk")]
    public static void Build()
    {
        UiThemeSetup.Ensure();
        SpriteSheetTools.EnsureFolder(OutputFolder);

        (Sprite[] bodyFrames, Sprite[] shadowFrames) = SliceSheet();
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        bool isNew = prefab == null;
        if (isNew) prefab = BuildPrefab(bodyFrames, shadowFrames);

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log(isNew
            ? $"Built {PrefabPath}. Drag it into the save room with its pivot on the floor."
            : $"Re-cut the obelisk sheet. {PrefabPath} already existed and was left as it is; delete it and run this again to rebuild it.", prefab);
    }

    private static (Sprite[] body, Sprite[] shadow) SliceSheet()
    {
        var rects = new List<(string, Rect, Vector2)>();
        var bottomCentre = new Vector2(0.5f, 0f);
        for (int i = 0; i < FrameCount; i++)
        {
            float x = i * CellWidth + CropX;
            rects.Add((BodyName(i), new Rect(x, ShadowTop, CropWidth, CellHeight - ShadowTop), bottomCentre));
            rects.Add((ShadowName(i), new Rect(x, ShadowBottom, CropWidth, ShadowTop - ShadowBottom), bottomCentre));
        }
        SpriteSheetTools.SliceRects(Sheet, rects);

        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
        return (
            Enumerable.Range(0, FrameCount).Select(i => sprites[BodyName(i)]).ToArray(),
            Enumerable.Range(0, FrameCount).Select(i => sprites[ShadowName(i)]).ToArray());
    }

    private static string BodyName(int frame) => $"Obelisk_{frame}";
    private static string ShadowName(int frame) => $"Obelisk Shadow_{frame}";

    private static GameObject BuildPrefab(Sprite[] bodyFrames, Sprite[] shadowFrames)
    {
        var root = new GameObject("Save Obelisk");
        var savePoint = new SerializedObject(root.AddComponent<SavePoint>());
        var sound = AssetDatabase.LoadAssetAtPath<AudioClip>(SaveSound);
        if (sound != null)
        {
            SerializedProperty sounds = savePoint.FindProperty("saveSounds");
            sounds.arraySize = 1;
            sounds.GetArrayElementAtIndex(0).objectReferenceValue = sound;
            savePoint.ApplyModifiedPropertiesWithoutUndo();
        }

        var trigger = root.GetComponent<BoxCollider2D>();
        trigger.isTrigger = true;
        trigger.size = TriggerSize;
        trigger.offset = new Vector2(0f, TriggerSize.y / 2f);

        SpriteRenderer shadow = CreatePart(root.transform, "Shadow", shadowFrames[0], SortingOrder - 1);
        SpriteRenderer body = CreatePart(root.transform, "Body", bodyFrames[0], SortingOrder);

        var obelisk = new SerializedObject(root.AddComponent<SaveObelisk>());
        obelisk.FindProperty("body").objectReferenceValue = body;
        obelisk.FindProperty("shadow").objectReferenceValue = shadow;
        SetSprites(obelisk.FindProperty("bodyFrames"), bodyFrames);
        SetSprites(obelisk.FindProperty("shadowFrames"), shadowFrames);
        obelisk.ApplyModifiedPropertiesWithoutUndo();
        body.color = obelisk.FindProperty("restingColor").colorValue;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static SpriteRenderer CreatePart(Transform parent, string name, Sprite sprite, int sortingOrder)
    {
        var part = new GameObject(name);
        part.transform.SetParent(parent, false);
        part.transform.localScale = new Vector3(ArtScale, ArtScale, 1f);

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
