using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

public static class SpriteTileMerger
{
    private const string OutputRoot = "Assets/Art/Merged";
    private const string UndoName = "Merge Sprite Tiles";
    private const int MaxTextureSize = 8192;

    private static readonly HashSet<string> IdentityProperties = new HashSet<string>
    {
        "m_ObjectHideFlags", "m_CorrespondingSourceObject", "m_PrefabInstance", "m_PrefabAsset", "m_GameObject",
    };

    [MenuItem("Tools/Sprite Tiles/Merge Selected")]
    private static void MergeSelected() => Merge(false);

    [MenuItem("Tools/Sprite Tiles/Merge Selected (Keep Originals Disabled)")]
    private static void MergeSelectedKeepOriginals() => Merge(true);

    // Hierarchy context menus run once per selected object, so only the active one does the work.
    [MenuItem("GameObject/Merge Sprite Tiles", false, 20)]
    private static void MergeFromHierarchy(MenuCommand command)
    {
        if (command.context != null && command.context != Selection.activeGameObject) return;
        Merge(false);
    }

    [MenuItem("Tools/Sprite Tiles/Merge Selected", true)]
    [MenuItem("Tools/Sprite Tiles/Merge Selected (Keep Originals Disabled)", true)]
    [MenuItem("GameObject/Merge Sprite Tiles", true)]
    private static bool CanMerge()
    {
        return !EditorApplication.isPlayingOrWillChangePlaymode && Selection.gameObjects.Any(g => g.scene.IsValid());
    }

    private static void Merge(bool keepOriginals)
    {
        var createdAssets = new List<string>();
        Undo.IncrementCurrentGroup();
        Undo.SetCurrentGroupName(UndoName);
        int undoGroup = Undo.GetCurrentGroup();

        try
        {
            MergeInternal(keepOriginals, createdAssets);
            Undo.CollapseUndoOperations(undoGroup);
        }
        catch (Exception e)
        {
            Undo.RevertAllDownToGroup(undoGroup);
            foreach (string path in createdAssets) AssetDatabase.DeleteAsset(path);
            Debug.LogException(e);
            EditorUtility.DisplayDialog(UndoName, $"Merging failed, so nothing was changed.\n\n{e.Message}", "OK");
        }
    }

    private static void MergeInternal(bool keepOriginals, List<string> createdAssets)
    {
        var skipped = new Dictionary<string, int>();
        void Skip(string reason) => skipped[reason] = skipped.TryGetValue(reason, out int count) ? count + 1 : 1;

        var candidates = new List<SpriteRenderer>();
        var seen = new HashSet<SpriteRenderer>();
        foreach (GameObject selected in Selection.gameObjects.Where(g => g.scene.IsValid()))
        {
            foreach (SpriteRenderer renderer in selected.GetComponentsInChildren<SpriteRenderer>(true))
            {
                if (!seen.Add(renderer)) continue;
                string reason = OwnProblem(renderer);
                if (reason == null) candidates.Add(renderer);
                else Skip(reason);
            }
        }

        Transform parent = CommonParent(candidates);
        candidates = candidates.Where(r =>
        {
            string reason = ParentProblem(r.transform, parent);
            if (reason != null) Skip(reason);
            return reason == null;
        }).ToList();
        parent = CommonParent(candidates);

        if (candidates.Count < 2)
        {
            EditorUtility.DisplayDialog(UndoName, "Select at least two static sprite tiles (or objects that contain them)." + SkippedText(skipped), "OK");
            return;
        }

        Scene scene = candidates[0].gameObject.scene;
        if (candidates.Any(r => r.gameObject.scene != scene))
        {
            EditorUtility.DisplayDialog(UndoName, "The selected tiles are in different scenes. Merge each scene separately.", "OK");
            return;
        }

        float ppu = candidates.Max(r => r.sprite.pixelsPerUnit);
        Bounds bounds = candidates[0].bounds;
        foreach (SpriteRenderer renderer in candidates) bounds.Encapsulate(renderer.bounds);
        int minX = Mathf.FloorToInt(bounds.min.x * ppu + 0.001f);
        int minY = Mathf.FloorToInt(bounds.min.y * ppu + 0.001f);
        int width = Mathf.CeilToInt(bounds.max.x * ppu - 0.001f) - minX;
        int height = Mathf.CeilToInt(bounds.max.y * ppu - 0.001f) - minY;
        if (width > MaxTextureSize || height > MaxTextureSize)
        {
            EditorUtility.DisplayDialog(UndoName, $"The merged image would be {width}x{height} pixels, over the {MaxTextureSize} limit. Merge smaller groups.", "OK");
            return;
        }

        List<SpriteRenderer> backToFront = candidates
            .OrderBy(r => SortingLayer.GetLayerValueFromID(r.sortingLayerID))
            .ThenBy(r => r.sortingOrder)
            .ThenByDescending(r => r.transform.position.z)
            .ToList();
        SpriteRenderer back = backToFront[0];
        bool mixedSorting = candidates.Select(r => (r.sortingLayerID, r.sortingOrder)).Distinct().Count() > 1;
        string backSorting = $"{SortingLayer.IDToName(back.sortingLayerID)}, order {back.sortingOrder}";

        var pixels = new Color[width * height];
        var textureCache = new Dictionary<Texture2D, Color32[]>();
        foreach (SpriteRenderer renderer in backToFront)
            Draw(renderer, pixels, width, height, minX, minY, ppu, textureCache);

        string objectName = GameObjectUtility.GetUniqueNameForSibling(parent, parent != null ? $"{parent.name} Tiles" : "Merged Tiles");
        string folder = EnsureFolder($"{OutputRoot}/{SafeName(string.IsNullOrEmpty(scene.name) ? "Untitled" : scene.name)}");
        string assetPath = AssetDatabase.GenerateUniqueAssetPath($"{folder}/{SafeName(objectName)}.png");
        createdAssets.Add(assetPath);
        Sprite mergedSprite = SaveSprite(assetPath, pixels, width, height, ppu);

        GameObject merged = CreateMergedObject(objectName, mergedSprite, back, parent, scene, candidates, new Vector3(minX / ppu, minY / ppu, back.transform.position.z));

        int movedColliders = 0;
        var keptInPlace = new List<string>();
        foreach (SpriteRenderer renderer in candidates)
        {
            GameObject tile = renderer.gameObject;
            if (CanFoldIntoMerged(tile, merged))
            {
                foreach (Collider2D collider in tile.GetComponents<Collider2D>())
                {
                    CopyCollider(collider, merged.transform);
                    movedColliders++;
                }
                if (keepOriginals)
                {
                    Undo.RecordObject(tile, UndoName);
                    tile.SetActive(false);
                }
                else
                {
                    Undo.DestroyObjectImmediate(tile);
                }
            }
            else
            {
                keptInPlace.Add(tile.name);
                if (keepOriginals)
                {
                    Undo.RecordObject(renderer, UndoName);
                    renderer.enabled = false;
                }
                else
                {
                    Undo.DestroyObjectImmediate(renderer);
                }
            }
        }

        EditorSceneManager.MarkSceneDirty(scene);
        Selection.activeGameObject = merged;

        if (mixedSorting)
            Debug.LogWarning($"{UndoName}: the tiles used different sorting layers or orders. They were flattened into one image drawn at the backmost one ({backSorting}).", merged);

        string collidersText = movedColliders > 0 ? $" Moved {movedColliders} collider{(movedColliders == 1 ? "" : "s")} onto it." : "";
        string keptText = keptInPlace.Count == 0 ? "" :
            $" Kept {keptInPlace.Count} tile object{(keptInPlace.Count == 1 ? "" : "s")} in place (sprite removed) because of children, other components or a different layer/tag: " +
            string.Join(", ", keptInPlace.Take(5)) + (keptInPlace.Count > 5 ? ", ..." : "") + ".";
        Debug.Log($"{UndoName}: merged {candidates.Count} sprites into '{merged.name}' ({width}x{height} px, {assetPath}).{collidersText}{keptText}{SkippedText(skipped)}", merged);
    }

    private static string OwnProblem(SpriteRenderer renderer)
    {
        if (!renderer.enabled || !renderer.gameObject.activeInHierarchy) return "hidden";
        if (renderer.sprite == null) return "without a sprite";
        if (renderer.drawMode != SpriteDrawMode.Simple) return "using Sliced or Tiled draw mode";
        if (PrefabUtility.IsPartOfPrefabInstance(renderer)) return "inside prefab instances";
        if (renderer.GetComponentInParent<SortingGroup>(true) != null) return "inside a Sorting Group";
        if (MovesOrAnimates(renderer.gameObject)) return "with a script, Rigidbody2D or Animator";
        return null;
    }

    private static string ParentProblem(Transform tile, Transform stopAt)
    {
        for (Transform t = tile.parent; t != null && t != stopAt; t = t.parent)
        {
            if (MovesOrAnimates(t.gameObject)) return "under a parent with a script, Rigidbody2D or Animator";
        }
        return null;
    }

    private static bool MovesOrAnimates(GameObject go)
    {
        return go.GetComponent<MonoBehaviour>() != null
            || go.GetComponent<Rigidbody2D>() != null
            || go.GetComponent<Animator>() != null
            || go.GetComponent<Animation>() != null;
    }

    // A tile can disappear entirely only if everything on it besides the sprite is a collider we can rebuild on the merged object.
    private static bool CanFoldIntoMerged(GameObject tile, GameObject merged)
    {
        if (tile.transform.childCount > 0 || tile.layer != merged.layer || !tile.CompareTag(merged.tag)) return false;
        foreach (Component component in tile.GetComponents<Component>())
        {
            if (component is Transform || component is SpriteRenderer) continue;
            if (component is not Collider2D collider || collider.usedByEffector || collider.compositeOperation != Collider2D.CompositeOperation.None) return false;
            if (collider is PolygonCollider2D || collider is EdgeCollider2D) continue;
            if (collider is BoxCollider2D && IsAxisAligned(tile.transform, merged.transform)) continue;
            return false;
        }
        return true;
    }

    private static bool IsAxisAligned(Transform tile, Transform merged)
    {
        Vector3 axis = merged.InverseTransformDirection(tile.TransformDirection(Vector3.right));
        return Mathf.Abs(axis.x) < 0.0001f || Mathf.Abs(axis.y) < 0.0001f;
    }

    private static void CopyCollider(Collider2D source, Transform target)
    {
        var copy = (Collider2D)Undo.AddComponent(target.gameObject, source.GetType());
        var from = new SerializedObject(source);
        var to = new SerializedObject(copy);
        SerializedProperty property = from.GetIterator();
        bool enterChildren = true;
        while (property.Next(enterChildren))
        {
            enterChildren = false;
            if (!IdentityProperties.Contains(property.propertyPath)) to.CopyFromSerializedProperty(property);
        }
        to.ApplyModifiedPropertiesWithoutUndo();

        Transform sourceTransform = source.transform;
        Vector2 ToTarget(Vector2 local) => target.InverseTransformPoint(sourceTransform.TransformPoint(local + source.offset));

        switch (source)
        {
            case PolygonCollider2D polygon:
                var polygonCopy = (PolygonCollider2D)copy;
                polygonCopy.autoTiling = false;
                polygonCopy.offset = Vector2.zero;
                polygonCopy.pathCount = polygon.pathCount;
                for (int i = 0; i < polygon.pathCount; i++)
                    polygonCopy.SetPath(i, polygon.GetPath(i).Select(ToTarget).ToArray());
                break;

            case EdgeCollider2D edge:
                var edgeCopy = (EdgeCollider2D)copy;
                edgeCopy.offset = Vector2.zero;
                edgeCopy.points = edge.points.Select(ToTarget).ToArray();
                edgeCopy.adjacentStartPoint = ToTarget(edge.adjacentStartPoint);
                edgeCopy.adjacentEndPoint = ToTarget(edge.adjacentEndPoint);
                break;

            case BoxCollider2D box:
                var boxCopy = (BoxCollider2D)copy;
                boxCopy.autoTiling = false;
                Vector2 half = box.size * 0.5f;
                Vector2 a = target.InverseTransformPoint(sourceTransform.TransformPoint(box.offset - half));
                Vector2 b = target.InverseTransformPoint(sourceTransform.TransformPoint(box.offset + half));
                boxCopy.offset = (a + b) * 0.5f;
                boxCopy.size = new Vector2(Mathf.Abs(b.x - a.x), Mathf.Abs(b.y - a.y));
                break;
        }
    }

    private static Transform CommonParent(List<SpriteRenderer> renderers)
    {
        if (renderers.Count == 0) return null;
        List<Transform> shared = Ancestors(renderers[0].transform.parent);
        foreach (SpriteRenderer renderer in renderers.Skip(1))
        {
            var ancestors = new HashSet<Transform>(Ancestors(renderer.transform.parent));
            shared = shared.Where(ancestors.Contains).ToList();
        }
        return shared.FirstOrDefault();
    }

    private static List<Transform> Ancestors(Transform t)
    {
        var list = new List<Transform>();
        for (; t != null; t = t.parent) list.Add(t);
        return list;
    }

    // Samples every output pixel centre through the tile's transform, so rotation, flips and scale come out as rendered.
    private static void Draw(SpriteRenderer renderer, Color[] pixels, int width, int height, int minX, int minY, float ppu, Dictionary<Texture2D, Color32[]> cache)
    {
        Sprite sprite = renderer.sprite;
        Texture2D texture = SourceTexture(sprite);
        if (!cache.TryGetValue(texture, out Color32[] source)) cache[texture] = source = ReadPixels(texture);

        Rect rect = sprite.rect;
        Vector2 pivot = sprite.pivot;
        float spritePpu = sprite.pixelsPerUnit;
        Matrix4x4 toLocal = renderer.transform.worldToLocalMatrix;
        float z = renderer.transform.position.z;
        Color tint = renderer.color;
        Bounds b = renderer.bounds;

        int x0 = Mathf.Max(0, Mathf.FloorToInt(b.min.x * ppu) - minX);
        int x1 = Mathf.Min(width, Mathf.CeilToInt(b.max.x * ppu) - minX);
        int y0 = Mathf.Max(0, Mathf.FloorToInt(b.min.y * ppu) - minY);
        int y1 = Mathf.Min(height, Mathf.CeilToInt(b.max.y * ppu) - minY);

        for (int y = y0; y < y1; y++)
        {
            for (int x = x0; x < x1; x++)
            {
                Vector3 local = toLocal.MultiplyPoint3x4(new Vector3((minX + x + 0.5f) / ppu, (minY + y + 0.5f) / ppu, z));
                if (renderer.flipX) local.x = -local.x;
                if (renderer.flipY) local.y = -local.y;

                float u = local.x * spritePpu + pivot.x;
                float v = local.y * spritePpu + pivot.y;
                if (u < 0f || v < 0f || u >= rect.width || v >= rect.height) continue;

                Color32 texel = source[(int)(rect.y + v) * texture.width + (int)(rect.x + u)];
                if (texel.a == 0) continue;
                Blend(ref pixels[y * width + x], (Color)texel * tint);
            }
        }
    }

    private static void Blend(ref Color destination, Color source)
    {
        float alpha = source.a + destination.a * (1f - source.a);
        if (alpha <= 0f) return;
        Color result = (source * source.a + destination * destination.a * (1f - source.a)) / alpha;
        result.a = alpha;
        destination = result;
    }

    private static Texture2D SourceTexture(Sprite sprite)
    {
        string path = AssetDatabase.GetAssetPath(sprite);
        Texture2D texture = string.IsNullOrEmpty(path) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        return texture != null ? texture : sprite.texture;
    }

    // Imported textures usually aren't CPU-readable, so copy them through the GPU instead of changing their import settings.
    private static Color32[] ReadPixels(Texture2D texture)
    {
        if (texture.isReadable) return texture.GetPixels32();

        RenderTexture target = RenderTexture.GetTemporary(texture.width, texture.height, 0, RenderTextureFormat.ARGB32,
            texture.isDataSRGB ? RenderTextureReadWrite.sRGB : RenderTextureReadWrite.Linear);
        RenderTexture previous = RenderTexture.active;
        try
        {
            Graphics.Blit(texture, target);
            RenderTexture.active = target;
            var copy = new Texture2D(texture.width, texture.height, TextureFormat.RGBA32, false, !texture.isDataSRGB);
            copy.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
            copy.Apply();
            Color32[] result = copy.GetPixels32();
            Object.DestroyImmediate(copy);
            return result;
        }
        finally
        {
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(target);
        }
    }

    private static Sprite SaveSprite(string path, Color[] pixels, int width, int height, float ppu)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.SetPixels(pixels);
        texture.Apply();
        File.WriteAllBytes(path, texture.EncodeToPNG());
        Object.DestroyImmediate(texture);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = ppu;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        importer.npotScale = TextureImporterNPOTScale.None;
        importer.maxTextureSize = Mathf.Max(32, Mathf.NextPowerOfTwo(Mathf.Max(width, height)));

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.BottomLeft;
        settings.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        Sprite sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        if (sprite == null) throw new InvalidOperationException($"Couldn't import the merged sprite at {path}.");
        return sprite;
    }

    private static GameObject CreateMergedObject(string name, Sprite sprite, SpriteRenderer back, Transform parent, Scene scene, List<SpriteRenderer> tiles, Vector3 position)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, UndoName);
        if (parent != null)
        {
            go.transform.SetParent(parent, false);
            int index = tiles.Where(t => t.transform.parent == parent).Select(t => t.transform.GetSiblingIndex()).DefaultIfEmpty(-1).Min();
            if (index >= 0) go.transform.SetSiblingIndex(index);
            Vector3 parentScale = parent.lossyScale;
            go.transform.localScale = new Vector3(1f / parentScale.x, 1f / parentScale.y, 1f);
        }
        else if (go.scene != scene)
        {
            SceneManager.MoveGameObjectToScene(go, scene);
        }
        go.transform.SetPositionAndRotation(position, Quaternion.identity);
        go.layer = back.gameObject.layer;
        go.tag = back.gameObject.tag;
        GameObjectUtility.SetStaticEditorFlags(go, GameObjectUtility.GetStaticEditorFlags(back.gameObject));

        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = sprite;
        renderer.sharedMaterial = back.sharedMaterial;
        renderer.sortingLayerID = back.sortingLayerID;
        renderer.sortingOrder = back.sortingOrder;
        renderer.maskInteraction = back.maskInteraction;
        renderer.renderingLayerMask = back.renderingLayerMask;
        return go;
    }

    private static string EnsureFolder(string path)
    {
        string current = "Assets";
        foreach (string part in path.Split('/').Skip(1))
        {
            string next = $"{current}/{part}";
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, part);
            current = next;
        }
        return current;
    }

    private static string SafeName(string name)
    {
        char[] invalid = Path.GetInvalidFileNameChars();
        return new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
    }

    private static string SkippedText(Dictionary<string, int> skipped)
    {
        if (skipped.Count == 0) return "";
        return " Skipped " + string.Join(", ", skipped.Select(p => $"{p.Value} {(p.Value == 1 ? "sprite" : "sprites")} {p.Key}")) + ".";
    }
}
