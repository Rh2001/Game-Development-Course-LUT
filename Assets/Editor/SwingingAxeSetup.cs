using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using static SerializedArrays;

public static class SwingingAxeSetup
{
    private const string Sheet = "Assets/Art/PixLeroy-PixelTraps-SwingingAxe/Trap_Axe_Ambient.png";
    private const string OutputFolder = "Assets/Traps/SwingingAxe";
    private const string PrefabPath = OutputFolder + "/SwingingAxe.prefab";

    // 128x128 cells in four rows: tucked up (idle), chain rattle then the drop and swing, hanging, hauled back up.
    private const int Cell = 128;
    private static readonly int[] RowLengths = { 10, 22, 5, 13 };
    private const int WarningFrames = 9;   // row 1 starts with the chain rattling before the axe drops

    // The beam's top edge (10 px down) and the middle of the beam and winch (79 px in) are the trap's pivot,
    // so it hangs from a ceiling exactly where it's placed.
    private const float PivotX = 79f;
    private const float PivotFromTop = 10f;

    // Hit area: the grey steel of the blade and its motion trail. The chain is darker, the beam and rope coloured.
    private const int MinSteelBrightness = 80;
    private const int MaxGreySpread = 30;
    private const int MinSteelPixels = 20;

    [MenuItem("Tools/Traps/Build Swinging Axe Trap")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(OutputFolder);

        var cells = new List<(string, Rect, Vector2)>();
        var pivot = new Vector2(PivotX / Cell, (Cell - PivotFromTop) / Cell);
        for (int row = 0; row < RowLengths.Length; row++)
            for (int col = 0; col < RowLengths[row]; col++)
                cells.Add(($"axe_{row}_{col:00}", CellRect(row, col), pivot));
        SpriteSheetTools.SliceRects(Sheet, cells);

        Dictionary<string, Sprite> sprites = AssetDatabase.LoadAllAssetsAtPath(Sheet).OfType<Sprite>().ToDictionary(s => s.name);
        Sprite[] Row(int row, int from = 0, int count = -1) =>
            Enumerable.Range(from, count < 0 ? RowLengths[row] - from : count).Select(c => sprites[$"axe_{row}_{c:00}"]).ToArray();

        var pixels = new Texture2D(2, 2);
        pixels.LoadImage(File.ReadAllBytes(Sheet));
        Rect[] Areas(int row, int from, int count) => Enumerable.Range(from, count).Select(c => SteelArea(pixels, row, c)).ToArray();

        GameObject trap = PrefabUtility.LoadPrefabContents(AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath) != null ? PrefabPath : CreateEmptyPrefab());
        // Unity's missing components aren't true nulls, so ?? can't be used here.
        var renderer = trap.GetComponent<SpriteRenderer>();
        if (renderer == null) renderer = trap.AddComponent<SpriteRenderer>();
        renderer.sprite = sprites["axe_0_00"];
        renderer.sortingOrder = 12;   // in front of the hero (10), so the blade cuts across them
        var component = trap.GetComponent<SwingingAxeTrap>();
        if (component == null) component = trap.AddComponent<SwingingAxeTrap>();

        var so = new SerializedObject(component);
        SetSprites(so, "idleFrames", Row(0));
        SetSprites(so, "warningFrames", Row(1, 0, WarningFrames));
        SetSprites(so, "swingFrames", Row(1, WarningFrames));
        SetSprites(so, "hangFrames", Row(2));
        SetSprites(so, "retractFrames", Row(3));
        SetRects(so, "swingHitAreas", Areas(1, WarningFrames, RowLengths[1] - WarningFrames));
        SetRects(so, "hangHitAreas", Areas(2, 0, RowLengths[2]));
        SetRects(so, "retractHitAreas", Areas(3, 0, RowLengths[3]));
        if (so.FindProperty("warningSounds").arraySize == 0) SetClips(so, "warningSounds", "Assets/Sound Effects/drawbridge_chain_loop.wav");
        if (so.FindProperty("retractSounds").arraySize == 0) SetClips(so, "retractSounds", "Assets/Sound Effects/drawbridge_lever.wav");
        so.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(trap, PrefabPath);
        PrefabUtility.UnloadPrefabContents(trap);
        Object.DestroyImmediate(pixels);

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Swinging axe trap built at {PrefabPath}. Place it with its pivot on the underside of a ceiling about 5-6 units above the floor.");
    }

    private static string CreateEmptyPrefab()
    {
        var go = new GameObject("SwingingAxe");
        PrefabUtility.SaveAsPrefabAsset(go, PrefabPath);
        Object.DestroyImmediate(go);
        return PrefabPath;
    }

    // Unity's texture rows count up from the bottom; the sheet's rows count down from the top.
    private static Rect CellRect(int row, int col)
    {
        int height = RowLengths.Length * Cell;
        return new Rect(col * Cell, height - (row + 1) * Cell, Cell, Cell);
    }

    private static Rect SteelArea(Texture2D pixels, int row, int col)
    {
        Rect cell = CellRect(row, col);
        int minX = int.MaxValue, maxX = int.MinValue, minY = int.MaxValue, maxY = int.MinValue, count = 0;
        for (int y = 0; y < Cell; y++)
        {
            for (int x = 0; x < Cell; x++)
            {
                Color32 c = pixels.GetPixel((int)cell.x + x, (int)cell.y + y);
                if (c.a < 100) continue;
                int max = Mathf.Max(c.r, Mathf.Max(c.g, c.b)), min = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                if (max - min >= MaxGreySpread || (c.r + c.g + c.b) / 3 < MinSteelBrightness) continue;
                count++;
                minX = Mathf.Min(minX, x); maxX = Mathf.Max(maxX, x);
                minY = Mathf.Min(minY, y); maxY = Mathf.Max(maxY, y);
            }
        }
        if (count < MinSteelPixels) return default;

        // Cell pixels (y up from the cell's bottom) to units from the pivot.
        float pivotY = Cell - PivotFromTop;
        float ppu = SpriteSheetTools.PixelsPerUnit;
        return Rect.MinMaxRect((minX - PivotX) / ppu, (minY - pivotY) / ppu, (maxX + 1 - PivotX) / ppu, (maxY + 1 - pivotY) / ppu);
    }

    private static void SetRects(SerializedObject so, string property, Rect[] rects)
    {
        SerializedProperty array = so.FindProperty(property);
        array.arraySize = rects.Length;
        for (int i = 0; i < rects.Length; i++) array.GetArrayElementAtIndex(i).rectValue = rects[i];
    }
}
