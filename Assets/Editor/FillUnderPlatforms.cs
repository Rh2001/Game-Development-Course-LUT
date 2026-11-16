using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

// Stacks a filler tile under every platform tile in the selection, down to a bottom line, so platforms
// sit on solid ground instead of floating. Cells already covered by a filler tile are skipped.
public class FillUnderPlatforms : EditorWindow
{
    private const string UndoName = "Fill Under Platforms";
    private const string FillerPrefKey = "FillUnderPlatforms.Filler";

    [SerializeField] private Sprite filler;
    [SerializeField] private bool bottomFromFillers = true;
    [SerializeField] private float bottomY;

    [MenuItem("Tools/Sprite Tiles/Fill Under Platforms")]
    private static void Open()
    {
        var window = GetWindow<FillUnderPlatforms>(true, UndoName);
        window.minSize = new Vector2(320f, 170f);
    }

    private void OnEnable()
    {
        string path = EditorPrefs.GetString(FillerPrefKey, "");
        string[] parts = path.Split('|');
        if (filler == null && parts.Length == 2)
            filler = AssetDatabase.LoadAllAssetsAtPath(parts[0]).OfType<Sprite>().FirstOrDefault(s => s.name == parts[1]);
    }

    private void OnGUI()
    {
        EditorGUILayout.HelpBox("Select the platform tiles, or the object they're under, then press Fill.", MessageType.None);

        filler = (Sprite)EditorGUILayout.ObjectField(
            new GUIContent("Filler Tile", "The tile stacked under the platforms."), filler, typeof(Sprite), false);
        bottomFromFillers = EditorGUILayout.Toggle(
            new GUIContent("Bottom From Fillers", "Fill down to the lowest filler tile already in the selection, e.g. a wall column."), bottomFromFillers);
        using (new EditorGUI.DisabledScope(bottomFromFillers))
            bottomY = EditorGUILayout.FloatField(new GUIContent("Bottom Y", "World height the fill reaches down to."), bottomY);

        GUILayout.Space(6f);
        using (new EditorGUI.DisabledScope(filler == null || Selection.gameObjects.Length == 0 || EditorApplication.isPlaying))
        {
            if (GUILayout.Button("Fill Under Selected Platforms", GUILayout.Height(28f)))
            {
                EditorPrefs.SetString(FillerPrefKey, $"{AssetDatabase.GetAssetPath(filler)}|{filler.name}");
                Fill();
            }
        }
    }

    private void OnSelectionChange() => Repaint();

    private void Fill()
    {
        List<SpriteRenderer> renderers = Selection.gameObjects
            .Where(g => g.scene.IsValid())
            .SelectMany(g => g.GetComponentsInChildren<SpriteRenderer>())
            .Where(r => r.sprite != null)
            .Distinct()
            .ToList();

        List<SpriteRenderer> platforms = renderers.Where(r => r.sprite != filler).ToList();
        List<SpriteRenderer> fillers = renderers.Where(r => r.sprite == filler).ToList();
        if (platforms.Count == 0)
        {
            EditorUtility.DisplayDialog(UndoName, "The selection has no platform tiles (tiles other than the filler).", "OK");
            return;
        }

        float bottom = bottomY;
        if (bottomFromFillers)
        {
            if (fillers.Count == 0)
            {
                EditorUtility.DisplayDialog(UndoName, "There are no filler tiles in the selection to take the bottom from. Turn off Bottom From Fillers and set Bottom Y.", "OK");
                return;
            }
            bottom = fillers.Min(f => VisibleBounds(f).yMin);
        }

        Rect fillerLocal = LocalVisibleRect(filler);
        Vector2 cell = fillerLocal.size;
        var covered = fillers.Select(VisibleBounds).ToList();

        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);
        int group = Undo.GetCurrentGroup();
        int placed = 0;

        foreach (SpriteRenderer platform in platforms.OrderBy(p => p.transform.position.x))
        {
            Rect area = VisibleBounds(platform);
            int columns = Mathf.Max(1, Mathf.RoundToInt(area.width / cell.x));
            for (int column = 0; column < columns; column++)
            {
                float x = area.xMin + cell.x * (column + 0.5f);
                for (float y = area.yMin - cell.y * 0.5f; y + cell.y * 0.5f > bottom + 0.01f; y -= cell.y)
                {
                    var target = new Rect(x - cell.x * 0.5f, y - cell.y * 0.5f, cell.x, cell.y);
                    if (covered.Any(c => OverlapFraction(c, target) > 0.25f)) continue;

                    CreateFiller(platform, target.center - fillerLocal.center);
                    covered.Add(target);
                    placed++;
                }
            }
        }

        Undo.CollapseUndoOperations(group);
        if (placed > 0) EditorSceneManager.MarkSceneDirty(platforms[0].gameObject.scene);
        Debug.Log($"{UndoName}: placed {placed} '{filler.name}' tiles under {platforms.Count} platform tiles, down to y {bottom:0.###}. " +
                  "Select them with their room and use GameObject > Merge Sprite Tiles to turn them into one sprite.");
    }

    private void CreateFiller(SpriteRenderer platform, Vector2 position)
    {
        var tile = new GameObject(filler.name);
        Undo.RegisterCreatedObjectUndo(tile, UndoName);
        tile.transform.SetParent(platform.transform.parent, false);
        tile.transform.position = new Vector3(position.x, position.y, platform.transform.position.z);
        tile.layer = platform.gameObject.layer;

        var renderer = tile.AddComponent<SpriteRenderer>();
        renderer.sprite = filler;
        renderer.sortingLayerID = platform.sortingLayerID;
        renderer.sortingOrder = platform.sortingOrder;
        renderer.sharedMaterial = platform.sharedMaterial;
    }

    // The sprite's drawn pixels in world space. Tight sprite meshes hug the opaque pixels (plus the importer's
    // Extrude Edges margin, taken off again here), so this skips the padding automatic slicing leaves around tiles.
    private static Rect VisibleBounds(SpriteRenderer renderer)
    {
        Rect local = LocalVisibleRect(renderer.sprite);
        Vector3 a = renderer.transform.TransformPoint(local.min);
        Vector3 b = renderer.transform.TransformPoint(local.max);
        return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
    }

    private static Rect LocalVisibleRect(Sprite sprite)
    {
        Vector2[] vertices = sprite.vertices;
        if (vertices.Length == 0) return new Rect(sprite.bounds.min, sprite.bounds.size);

        Vector2 min = vertices[0], max = vertices[0];
        foreach (Vector2 v in vertices)
        {
            min = Vector2.Min(min, v);
            max = Vector2.Max(max, v);
        }

        float extrude = ExtrudePixels(sprite) / sprite.pixelsPerUnit;
        var margin = new Vector2(extrude, extrude);
        Vector2 size = Vector2.Max(max - min - margin * 2f, Vector2.one / sprite.pixelsPerUnit);
        return new Rect(min + margin, size);
    }

    private static float ExtrudePixels(Sprite sprite)
    {
        if (AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(sprite)) is not TextureImporter importer) return 0f;
        if (importer.spriteImportMode == SpriteImportMode.Multiple || importer.spriteImportMode == SpriteImportMode.Single)
        {
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            return settings.spriteMeshType == SpriteMeshType.Tight ? settings.spriteExtrude : 0f;
        }
        return 0f;
    }

    private static float OverlapFraction(Rect a, Rect b)
    {
        float width = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
        float height = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
        if (width <= 0f || height <= 0f) return 0f;
        return width * height / (b.width * b.height);
    }
}
