using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using static SerializedArrays;

// Builds the boss (the Lich King, Blood palette, by artistworld) and his projectiles. The prefab keeps its first
// name, GrimReaper, so scenes that use it keep their links.
//
// The Lich's strips are one row of frames each, all 168 px tall; every animation shares the point under him at
// x 96, 164 px down. The sprites here are pivoted on his middle instead (67 px up from the bottom), since the boss
// moves by the middle of his body. Frame times come from the pack's Animation_Guide.txt.
public static class GrimReaperSetup
{
    private const string LichFolder = "Assets/Art/AW_Lich_King_v1.0/AW_Lich_King_v1.0";
    private const string Strips = LichFolder + "/Blood/Strips/";
    private const string FxStrips = LichFolder + "/FX/Blood/Strips/";
    // Four 40x40 scythes in a row: purple, green, red, black. The red one suits the Blood Lich.
    private const string ScytheSheet = "Assets/Art/Scythe.png";
    private const int RedScythe = 2;
    private const string OutputFolder = EnemyAssetTools.EnemiesFolder + "/GrimReaper";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string Sounds = "Assets/Sound Effects/";

    private const int CellHeight = 168;
    private const float PivotX = 96f;
    private const float PivotUp = 67f;

    // The Lich is about 115 px tall (7 units); shrunk, he's about 5 units, half again the hero's height.
    private const float Scale = 0.7f;
    private const float ScytheScale = 1f;
    private const float BoltScale = 0.7f;
    private const float CircleScale = 0.6f;

    private static readonly (string state, string strip, int width, int[] ms, bool loop)[] Animations =
    {
        ("Idle", "Lich_Blood_Idle_192x168_15f.png", 192, Enumerable.Repeat(125, 15).ToArray(), true),
        ("Float", "Lich_Blood_Float_192x168_6f.png", 192, new[] { 120, 120, 120, 60, 130, 120 }, true),
        ("Cast", "Lich_Blood_Cast_272x168_14f.png", 272, new[] { 100, 120, 130, 160, 90, 50, 100, 80, 80, 100, 120, 130, 140, 150 }, false),
        ("StaffSweep", "Lich_Blood_StaffSweep_272x168_15f.png", 272, new[] { 80, 60, 110, 50, 50, 100, 60, 90, 60, 90, 60, 90, 60, 110, 120 }, false),
        ("Summon", "Lich_Blood_Summon_208x168_13f.png", 208, new[] { 100, 60, 110, 120, 130, 50, 80, 100, 120, 60, 120, 120, 140 }, false),
        ("Taunt", "Lich_Blood_Taunt_208x168_13f.png", 208, new[] { 110, 100, 110, 60, 120, 140, 150, 160, 140, 120, 60, 130, 140 }, false),
        ("TeleportOut", "Lich_Blood_TeleportOut_192x168_9f.png", 192, new[] { 80, 60, 70, 70, 80, 110, 80, 80, 120 }, false),
        ("TeleportIn", "Lich_Blood_TeleportIn_192x168_9f.png", 192, new[] { 70, 70, 80, 100, 80, 80, 70, 70, 120 }, false),
        ("Death", "Lich_Blood_Death_256x168_23f.png", 256, new[] { 60, 100, 110, 90, 110, 130, 60, 80, 90, 100, 70, 90, 100, 110, 90, 80, 80, 90, 90, 110, 150, 180, 900 }, false),
    };

    [MenuItem("Tools/Enemies/Build Grim Reaper (Lich King) Assets")]
    public static void Build()
    {
        SpriteSheetTools.EnsureFolder(AnimationFolder);

        var frames = new Dictionary<string, Sprite[]>();
        var states = new List<(string, AnimationClip)>();
        foreach (var anim in Animations)
        {
            string path = Strips + anim.strip;
            SpriteSheetTools.SliceGrid(path, anim.width, CellHeight, new Vector2(PivotX / anim.width, PivotUp / CellHeight));
            frames[anim.state] = SpriteSheetTools.LoadSprites(path);
            states.Add((anim.state, TimedClip($"Lich{anim.state}", frames[anim.state], anim.ms, anim.loop)));
        }
        // Held mid-sweep, the staff swung through, as he slashes across the screen.
        states.Add(("Lunge", TimedClip("LichLunge", new[] { frames["StaffSweep"][5] }, new[] { 100 }, true)));

        string controllerPath = $"{OutputFolder}/GrimReaper.controller";
        RemoveOtherStates(controllerPath, states.Select(s => s.Item1));
        AnimatorController controller = SpriteSheetTools.BuildController(controllerPath, states, "Idle");

        GameObject scythe = Scythe();
        GameObject bolt = Bolt();
        GameObject circle = Circle();

        GameObject prefab = EnemyAssetTools.BuildPrefab<GrimReaper>(
            $"{OutputFolder}/GrimReaper.prefab", frames["Idle"][0], controller,
            bodySize: new Vector2(4f, 6f), hitboxSize: new Vector2(4.4f, 6.4f), maxHealth: 140, flying: true);

        // Filled in on every run, so re-running picks up any change here (and turns an older build into the Lich).
        string prefabPath = AssetDatabase.GetAssetPath(prefab);
        GameObject root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            root.transform.localScale = new Vector3(Scale, Scale, 1f);
            root.GetComponent<SpriteRenderer>().sprite = frames["Idle"][0];
            root.GetComponent<Animator>().runtimeAnimatorController = controller;
            foreach (BoxCollider2D box in root.GetComponents<BoxCollider2D>())
            {
                box.size = box.isTrigger ? new Vector2(4.4f, 6.4f) : new Vector2(4f, 6f);
                box.offset = Vector2.zero;
            }

            var boss = new SerializedObject(root.GetComponent<GrimReaper>());
            boss.FindProperty("spriteFacesRight").boolValue = true;
            boss.FindProperty("contactDamage").intValue = 7;
            boss.FindProperty("experienceReward").intValue = 400;
            // He drops only what he carries (the Water Gem in his arena), not the usual loot.
            boss.FindProperty("dropChance").floatValue = 0f;
            boss.FindProperty("saveId").stringValue = "boss:grim_reaper";
            boss.FindProperty("scythePrefab").objectReferenceValue = scythe.GetComponent<GrimScythe>();
            boss.FindProperty("boltPrefab").objectReferenceValue = bolt.GetComponent<LichBolt>();
            boss.FindProperty("circlePrefab").objectReferenceValue = circle.GetComponent<BloodCircle>();
            SetClips(boss.FindProperty("laughSounds"),
                Sounds + "alesiadavina-siren-evil-laugh-sound-effect-kills-the-player-553054.mp3",
                Sounds + "sergequadrado-scary-laugh-123862.mp3",
                Sounds + "sergequadrado-scary-laugh-2-123863.mp3",
                Sounds + "sergequadrado-scary-laugh-3-123865.mp3");
            boss.FindProperty("swingSound").objectReferenceValue = Clip("u_xg7ssi08yr-sword-air-swing-2-437695 (mp3cut.net).mp3");
            boss.FindProperty("conjureSound").objectReferenceValue = Clip("yodguard-earth-magic-5-378598_mix.mp3");
            boss.FindProperty("boltSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Characters/Enemies/Wizard/biww-big-fire-blast-whoosh-sound-effect-561961.mp3");
            boss.FindProperty("dashCueSound").objectReferenceValue = Clip("dragon-studio-terrifying-scream-353210.mp3");
            boss.FindProperty("sweepOffset").vector2Value = new Vector2(2.7f, 0.2f);
            // Sweep, scythes, bolt, dash, blink, circles.
            SetFloats(boss.FindProperty("phaseOneOdds"), 0.45f, 0.3f, 0.25f, 0f, 0f, 0f);
            SetFloats(boss.FindProperty("phaseTwoOdds"), 0.24f, 0.2f, 0.18f, 0.2f, 0.06f, 0.12f);
            SetFloats(boss.FindProperty("phaseThreeOdds"), 0.15f, 0.22f, 0.13f, 0.28f, 0.08f, 0.14f);
            boss.ApplyModifiedPropertiesWithoutUndo();
            prefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }

        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log($"Lich King boss built in {OutputFolder}. Place him in the air inside his boss room.");
    }

    // A clip whose frames each last their own time, in milliseconds.
    private static AnimationClip TimedClip(string name, Sprite[] frames, int[] ms, bool loop)
    {
        string path = $"{AnimationFolder}/{name}.anim";
        var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(path);
        bool isNew = clip == null;
        if (isNew) clip = new AnimationClip();
        clip.frameRate = 60f;

        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        float time = 0f;
        for (int i = 0; i < frames.Length; i++)
        {
            keys[i] = new ObjectReferenceKeyframe { time = time, value = frames[i] };
            time += ms[Mathf.Min(i, ms.Length - 1)] / 1000f;
        }
        keys[frames.Length] = new ObjectReferenceKeyframe { time = time, value = frames[frames.Length - 1] };
        AnimationUtility.SetObjectReferenceCurve(clip, EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite"), keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);

        if (isNew) AssetDatabase.CreateAsset(clip, path);
        else EditorUtility.SetDirty(clip);
        return clip;
    }

    // Drops states left over from an earlier build, e.g. the first (Grim) version's.
    private static void RemoveOtherStates(string path, IEnumerable<string> keep)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(path);
        if (controller == null) return;
        var keepSet = new HashSet<string>(keep);
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        foreach (ChildAnimatorState child in machine.states.ToArray())
            if (!keepSet.Contains(child.state.name)) machine.RemoveState(child.state);
    }

    // The spinning scythes he conjures: the red scythe, turned by the scythe's own spin.
    private static GameObject Scythe()
    {
        SpriteSheetTools.SliceGrid(ScytheSheet, 40, 40, new Vector2(0.5f, 0.5f));
        Sprite red = SpriteSheetTools.LoadSprites(ScytheSheet)[RedScythe];
        GameObject go = Projectile<GrimScythe>("GrimScythe", new[] { red }, ScytheScale);
        return Save(go, $"{OutputFolder}/GrimScythe.prefab");
    }

    private static GameObject Bolt()
    {
        string boltPath = FxStrips + "Lich_Blood_SoulBolt_51x33_6f.png";
        string impactPath = FxStrips + "Lich_Blood_SoulBolt_Impact_58x58_5f.png";
        // The bolt's pivot is the front of the skull; the burst's is its middle.
        SpriteSheetTools.SliceGrid(boltPath, 51, 33, new Vector2(46f / 51f, 17f / 33f));
        SpriteSheetTools.SliceGrid(impactPath, 58, 58, new Vector2(0.5f, 0.5f));
        GameObject go = Projectile<LichBolt>("LichBolt", SpriteSheetTools.LoadSprites(boltPath), BoltScale);
        var so = new SerializedObject(go.GetComponent<LichBolt>());
        SetSprites(so.FindProperty("impactFrames"), SpriteSheetTools.LoadSprites(impactPath));
        so.ApplyModifiedPropertiesWithoutUndo();
        return Save(go, $"{OutputFolder}/LichBolt.prefab");
    }

    private static GameObject Circle()
    {
        string path = FxStrips + "Lich_Blood_SummonCircle_128x80_12f.png";
        // Pivoted on the middle of the ring where it lies on the ground (12 px up from the bottom).
        SpriteSheetTools.SliceGrid(path, 128, 80, new Vector2(0.5f, 12f / 80f));
        GameObject go = Projectile<BloodCircle>("BloodCircle", SpriteSheetTools.LoadSprites(path), CircleScale);
        go.GetComponent<SpriteRenderer>().sortingOrder = 4;
        return Save(go, $"{OutputFolder}/BloodCircle.prefab");
    }

    private static GameObject Projectile<T>(string name, Sprite[] frames, float scale) where T : MonoBehaviour
    {
        var go = new GameObject(name);
        var renderer = go.AddComponent<SpriteRenderer>();
        renderer.sprite = frames[0];
        renderer.sortingOrder = 7;
        go.transform.localScale = new Vector3(scale, scale, 1f);
        var so = new SerializedObject(go.AddComponent<T>());
        SetSprites(so.FindProperty("frames"), frames);
        so.ApplyModifiedPropertiesWithoutUndo();
        return go;
    }

    private static GameObject Save(GameObject go, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        Object.DestroyImmediate(go);
        return prefab;
    }

    private static AudioClip Clip(string file) => AssetDatabase.LoadAssetAtPath<AudioClip>(Sounds + file);
}
