using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.U2D.Sprites;
using UnityEngine;

public static class SpriteSheetTools
{
    public const int PixelsPerUnit = 16;

    // cropBottom skips that many pixel rows at the bottom of every cell, e.g. to cut off a baked-in shadow.
    // The pivot is relative to the cropped rectangle.
    public static void SliceGrid(string path, int cellWidth, int cellHeight, Vector2 pivot, int cropBottom = 0)
    {
        TextureImporter importer = PixelArtImporter(path, SpriteImportMode.Multiple);
        importer.GetSourceTextureWidthAndHeight(out int width, out _);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        SpriteRect[] existing = provider.GetSpriteRects().OrderBy(r => r.rect.x).ToArray();
        var nameProvider = provider.GetDataProvider<ISpriteNameFileIdDataProvider>();
        var namePairs = nameProvider.GetNameFileIdPairs().ToList();

        string sheetName = Path.GetFileNameWithoutExtension(path);
        int cells = width / cellWidth;
        var rects = new SpriteRect[cells];
        for (int i = 0; i < cells; i++)
        {
            SpriteRect rect = i < existing.Length ? existing[i] : new SpriteRect { spriteID = GUID.Generate() };
            rect.name = $"{sheetName}_{i}";
            rect.rect = new Rect(i * cellWidth, cropBottom, cellWidth, cellHeight - cropBottom);
            rect.alignment = SpriteAlignment.Custom;
            rect.pivot = pivot;
            rects[i] = rect;

            if (i >= existing.Length)
                namePairs.Add(new SpriteNameFileIdPair(rect.name, rect.spriteID));
        }

        provider.SetSpriteRects(rects);
        nameProvider.SetNameFileIdPairs(namePairs);
        provider.Apply();
        importer.SaveAndReimport();
    }

    // Replaces the sheet's sprites with exactly these. A sprite that keeps its name keeps its ID, so references to it survive.
    public static void SliceRects(string path, IList<(string name, Rect rect, Vector2 pivot)> sprites)
    {
        TextureImporter importer = PixelArtImporter(path, SpriteImportMode.Multiple);

        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        Dictionary<string, SpriteRect> existing = provider.GetSpriteRects()
            .GroupBy(r => r.name)
            .ToDictionary(g => g.Key, g => g.First());

        var rects = new SpriteRect[sprites.Count];
        var namePairs = new List<SpriteNameFileIdPair>();
        for (int i = 0; i < sprites.Count; i++)
        {
            (string name, Rect area, Vector2 pivot) = sprites[i];
            SpriteRect rect = existing.TryGetValue(name, out SpriteRect found) ? found : new SpriteRect { spriteID = GUID.Generate() };
            rect.name = name;
            rect.rect = area;
            rect.alignment = SpriteAlignment.Custom;
            rect.pivot = pivot;
            rects[i] = rect;
            namePairs.Add(new SpriteNameFileIdPair(name, rect.spriteID));
        }

        provider.SetSpriteRects(rects);
        provider.GetDataProvider<ISpriteNameFileIdDataProvider>().SetNameFileIdPairs(namePairs);
        provider.Apply();
        importer.SaveAndReimport();
    }

    public static Sprite ImportSingleFrame(string path, Vector2 pivot)
    {
        TextureImporter importer = PixelArtImporter(path, SpriteImportMode.Single);

        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteAlignment = (int)SpriteAlignment.Custom;
        settings.spritePivot = pivot;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }

    private static TextureImporter PixelArtImporter(string path, SpriteImportMode mode)
    {
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = mode;
        importer.spritePixelsPerUnit = PixelsPerUnit;
        importer.filterMode = FilterMode.Point;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        importer.mipmapEnabled = false;

        importer.GetSourceTextureWidthAndHeight(out int width, out int height);
        importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, Mathf.NextPowerOfTwo(Mathf.Max(width, height)));
        return importer;
    }

    public static Sprite[] LoadSprites(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path)
            .OfType<Sprite>()
            .OrderBy(s => int.Parse(s.name.Substring(s.name.LastIndexOf('_') + 1)))
            .ToArray();
    }

    public static Sprite LoadFirstSprite(string path)
    {
        return AssetDatabase.LoadAllAssetsAtPath(path).OfType<Sprite>().FirstOrDefault();
    }

    public static AnimationClip BuildClip(string folder, string clipName, Sprite[] frames, float fps, bool loop)
    {
        string path = $"{folder}/{clipName}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew) clip = new AnimationClip();

        clip.frameRate = fps;

        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++)
            keys[i] = new ObjectReferenceKeyframe { time = i / fps, value = frames[i] };
        keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / fps, value = frames[frames.Length - 1] };

        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew) AssetDatabase.CreateAsset(clip, path);
        else EditorUtility.SetDirty(clip);
        return clip;
    }

    public static AnimatorController BuildController(string path, IList<(string state, AnimationClip clip)> states, string defaultState)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path)
            ?? AnimatorController.CreateAnimatorControllerAtPath(path);

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        for (int row = 0; row < states.Count; row++)
        {
            (string stateName, AnimationClip clip) = states[row];
            AnimatorState state = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == stateName)
                ?? machine.AddState(stateName, new Vector3(300f, row * 60f));
            state.motion = clip;
            if (stateName == defaultState) machine.defaultState = state;
        }

        EditorUtility.SetDirty(controller);
        return controller;
    }

    public static PhysicsMaterial2D GetOrCreateNoFriction(string path)
    {
        var material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial2D>(path);
        if (material != null) return material;

        material = new PhysicsMaterial2D(Path.GetFileNameWithoutExtension(path)) { friction = 0f, bounciness = 0f };
        AssetDatabase.CreateAsset(material, path);
        return material;
    }

    public static void EnsureFolder(string folder)
    {
        if (AssetDatabase.IsValidFolder(folder)) return;

        string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
    }
}
