using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Townsfolk who stand in place and play their idle animation. No movement and no collision; any talking is
// added on top (a Shop, a CompanionNpc).
public static class NpcSetup
{
    private const string TownSprites = "Assets/Art/GothicVania-town-files/PNG/sprites";
    private const string PriestessPrefab = "Assets/Characters/WaterPriestess/Water Priestess.prefab";
    private const string HeroPrefab = "Assets/Characters/Hero/New Prefab/Hero.prefab";
    private const string OutputFolder = "Assets/Characters/NPCs";
    private const string AnimationFolder = OutputFolder + "/Animations";

    // Drawn just behind the hero (10).
    private const int SortingOrder = 9;

    // Each town frame is its own image with the feet on the bottom row; bodyX is the middle of the body in pixels.
    private static readonly (string name, string folder, int frames, float width, float bodyX, float fps)[] Townsfolk =
    {
        ("Beatrice", "woman-idle", 7, 37f, 17f, 8f),
        ("Jacob", "hat-man-idle", 4, 39f, 19.5f, 6f),
    };

    // Safe to run again: existing prefabs keep their settings, only their animations are refreshed.
    [MenuItem("Tools/NPCs/Build Town NPCs")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        foreach (var npc in Townsfolk)
        {
            var pivot = new Vector2(npc.bodyX / npc.width, 0f);
            Sprite[] frames = Enumerable.Range(1, npc.frames)
                .Select(i => SpriteSheetTools.ImportSingleFrame($"{TownSprites}/{npc.folder}/{npc.folder}-{i}.png", pivot))
                .ToArray();
            AnimationClip idle = SpriteSheetTools.BuildClip(AnimationFolder, $"{npc.name} Idle", frames, npc.fps, true);
            AnimatorController controller = SpriteSheetTools.BuildController(
                $"{AnimationFolder}/{npc.name}.controller", new List<(string, AnimationClip)> { ("Idle", idle) }, "Idle");
            BuildPrefab(npc.name, frames[0], controller);
        }

        // The water priestess as townsfolk: her own art and animator, which rests on her idle with nothing driving it.
        var priestess = AssetDatabase.LoadAssetAtPath<GameObject>(PriestessPrefab);
        if (priestess != null)
            BuildPrefab("Water Priestess NPC", priestess.GetComponent<SpriteRenderer>().sprite, priestess.GetComponent<Animator>().runtimeAnimatorController);

        // Adrian the same way, waiting in the hub while the player is someone else.
        var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefab);
        if (hero != null)
            BuildPrefab("Adrian NPC", hero.GetComponent<SpriteRenderer>().sprite, hero.GetComponent<Animator>().runtimeAnimatorController);

        AssetDatabase.SaveAssets();
        Debug.Log($"Town NPCs built in {OutputFolder}. Stand them on the ground; flip their Sprite Renderer to face left.");
    }

    private static void BuildPrefab(string npcName, Sprite firstFrame, RuntimeAnimatorController controller)
    {
        string path = $"{OutputFolder}/{npcName}.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null)
        {
            existing.GetComponent<Animator>().runtimeAnimatorController = controller;
            EditorUtility.SetDirty(existing);
            return;
        }

        var npc = new GameObject(npcName);
        var renderer = npc.AddComponent<SpriteRenderer>();
        renderer.sprite = firstFrame;
        renderer.sortingOrder = SortingOrder;
        npc.AddComponent<Animator>().runtimeAnimatorController = controller;

        PrefabUtility.SaveAsPrefabAsset(npc, path);
        Object.DestroyImmediate(npc);
    }
}
