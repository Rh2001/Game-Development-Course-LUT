using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

public static class SkullSetup
{
    private const string ArtFolder = "Assets/Art/Fire-Skull-Files/Sprites";
    private const string FireOutput = EnemyAssetTools.EnemiesFolder + "/FireSkull";
    private const string GiantOutput = EnemyAssetTools.EnemiesFolder + "/GiantSkull";
    private const string Sounds = "Assets/Sound Effects/";

    // The wizard's burning death (the church pack's enemy-death sheet), which the wizard, the burning ghoul and the
    // werewolf already use. It's only read here, never cut again. The first frame still shows the wizard, so it's skipped.
    private const string BurnSheet = "Assets/Art/gothicvania church files/Assets/SPRITES/fx/enemy-death/enemy-death-spritesheet/enemy-death.png";

    // The burning skull is drawn big (96x112 frames, flames included), so it's shrunk to a small skull about a
    // third of the hero's height. Its pivot sits on the skull, not the middle of the flames.
    private const float FireScale = 0.25f;
    private static readonly Vector2 FirePivot = new Vector2(0.47f, 0.45f);

    // The bare skull (54x70 frames) is doubled into a giant one about twice the hero's height.
    private const float GiantScale = 2f;
    private static readonly Vector2 GiantPivot = new Vector2(0.5f, 0.43f);

    [MenuItem("Tools/Enemies/Build Skull Assets")]
    public static void Build()
    {
        Sprite[] burn = SpriteSheetTools.LoadSprites(BurnSheet);
        if (burn.Length < 2)
        {
            Debug.LogError("The burning explosion frames aren't cut yet. Run Tools/Enemies/Build Wizard Assets first, then this again.");
            return;
        }

        GameObject fire = BuildFireSkull(burn.Skip(1).ToArray());
        BuildGiantSkull();

        AssetDatabase.SaveAssets();
        Selection.activeObject = fire;
        EditorGUIUtility.PingObject(fire);
        Debug.Log($"Skull assets built in {FireOutput} and {GiantOutput}. Place them in the air where they should float.");
    }

    private static GameObject BuildFireSkull(Sprite[] explosion)
    {
        SpriteSheetTools.EnsureFolder(FireOutput + "/Animations");
        Sprite[] frames = ImportFrames("Fire", 8, FirePivot);
        var states = new List<(string, AnimationClip)> { ("Fly", SpriteSheetTools.BuildClip(FireOutput + "/Animations", "FireSkullFly", frames, 12f, true)) };
        AnimatorController controller = SpriteSheetTools.BuildController($"{FireOutput}/FireSkull.controller", states, "Fly");

        // Collider sizes are before the shrink: about 0.9 units across for the body, 1.2 for what touches the hero.
        GameObject prefab = EnemyAssetTools.BuildPrefab<FireSkull>(
            $"{FireOutput}/FireSkull.prefab", frames[0], controller,
            bodySize: Vector2.one * (0.9f / FireScale), hitboxSize: Vector2.one * (1.2f / FireScale), maxHealth: 2, flying: true,
            configure: skull =>
            {
                skull.FindProperty("contactDamage").intValue = 0;
                skull.FindProperty("experienceReward").intValue = 12;
                skull.FindProperty("spriteFacesRight").boolValue = false;
                skull.FindProperty("dropChance").floatValue = 10f;
                skull.FindProperty("deathEffect").objectReferenceValue = null;
                SetSprites(skull, "explosionFrames", explosion);
                SetClips(skull, "noticeSounds", Sounds + "demon_fire_breath.wav");
                SetClips(skull, "deathSounds", Sounds + "freesound_community-medium-explosion-40472.mp3");
                SetClips(skull, "explosionSounds", Sounds + "freesound_community-medium-explosion-40472.mp3");
            });
        return SetScale(prefab, FireScale);
    }

    private static GameObject BuildGiantSkull()
    {
        SpriteSheetTools.EnsureFolder(GiantOutput + "/Animations");
        Sprite[] frames = ImportFrames("NoFire", 4, GiantPivot);
        var states = new List<(string, AnimationClip)> { ("Float", SpriteSheetTools.BuildClip(GiantOutput + "/Animations", "GiantSkullFloat", frames, 6f, true)) };
        AnimatorController controller = SpriteSheetTools.BuildController($"{GiantOutput}/GiantSkull.controller", states, "Float");

        // Before the doubling: about 3.6 x 5.6 units for the body and 4.4 x 6.4 for what touches the hero.
        GameObject prefab = EnemyAssetTools.BuildPrefab<GiantSkull>(
            $"{GiantOutput}/GiantSkull.prefab", frames[0], controller,
            bodySize: new Vector2(3.6f, 5.6f) / GiantScale, hitboxSize: new Vector2(4.4f, 6.4f) / GiantScale, maxHealth: 30, flying: true,
            configure: skull =>
            {
                skull.FindProperty("contactDamage").intValue = 7;
                skull.FindProperty("experienceReward").intValue = 60;
                skull.FindProperty("spriteFacesRight").boolValue = false;
                skull.FindProperty("dropChance").floatValue = 50f;
                SetClips(skull, "deathSounds", Sounds + "freeeverythingxx-bone-break-sound-269658.mp3");
            });
        return SetScale(prefab, GiantScale);
    }

    private static GameObject SetScale(GameObject prefab, float scale)
    {
        string path = AssetDatabase.GetAssetPath(prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        root.transform.localScale = new Vector3(scale, scale, 1f);
        GameObject saved = PrefabUtility.SaveAsPrefabAsset(root, path);
        PrefabUtility.UnloadPrefabContents(root);
        return saved;
    }

    private static Sprite[] ImportFrames(string folder, int count, Vector2 pivot)
    {
        return Enumerable.Range(1, count)
            .Select(frame => SpriteSheetTools.ImportSingleFrame($"{ArtFolder}/{folder}/frame{frame}.png", pivot))
            .ToArray();
    }
}
