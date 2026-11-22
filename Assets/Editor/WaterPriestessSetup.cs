using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;

// Builds the water priestess as a prefab variant of the hero, so she has everything the hero has (stats, popups,
// sounds, interaction) and only her art, animations, hitboxes and afterimage colour differ. Also lists both
// characters in Resources/Characters so saves and scene changes can put the right one in place.
public static class WaterPriestessSetup
{
    private const string FrameFolder = "Assets/Art/Elementals_water_priestess_FREE_v1.1/Elementals_water_priestess_FREE_v1.1/png";
    private const string HeroPrefabPath = "Assets/Characters/Hero/New Prefab/Hero.prefab";
    private const string OutputFolder = "Assets/Characters/WaterPriestess";
    private const string AnimationFolder = OutputFolder + "/Animations";
    private const string PrefabPath = OutputFolder + "/Water Priestess.prefab";
    private const string RosterPath = "Assets/Resources/" + CharacterRoster.ResourcePath + ".asset";

    // The surf frames split in two: her body, and the swell of water under her, which leans with slopes.
    // Same 288x128 canvas and pivot as the original frames, so the two halves line up exactly.
    private const string SurfFolder = OutputFolder + "/Surf";
    private const string SurfWaterChild = "SurfWater";
    private const int SurfFrames = 8;
    private const float SurfFps = 12f;

    // Hit 2 spins before it thrusts; its sound waits for the thrust (2_atk frame 15, the 11th frame of its clip).
    private const float SecondHitStrikeTime = 10f / 18f;

    public const string HeroId = "hero";
    public const string PriestessId = "water_priestess";

    // Every frame is 288x128 with her feet on the bottom row (y 126) and her body centred at x 144.
    private static readonly Vector2 FeetPivot = new Vector2(0.5f, 1f / 128f);

    // Seconds she walks after setting off before she starts surfing.
    private const float WalkBeforeSurf = 0.4f;

    // The combo is built into the art: 2_atk repeats 1_atk's strike before adding a second, and 3_atk repeats
    // both before the finisher. Each combo clip starts where its sheet goes beyond the previous one.
    // Running starts with the walk, which the Animator turns into the surf on its own (see AddWalkToSurf);
    // the surf itself is built separately (BuildSurfClip). Tumble isn't used. Defend stands in for crouching,
    // and heal for drinking potions.
    private static readonly (string state, string folder, string prefix, int first, int last, float fps, bool loop)[] Animations =
    {
        ("Idle", "01_idle", "idle", 1, 8, 8f, true),
        ("Run", "02_walk", "walk", 1, 10, 12f, true),
        ("JumpRise", "04_j_up", "j_up", 1, 3, 10f, true),
        ("JumpFall", "05_j_down", "j_down", 1, 3, 10f, true),
        ("Crouch", "12_defend", "defend", 1, 1, 1f, true),
        ("Attack", "07_1_atk", "1_atk", 1, 7, 16f, false),
        ("Attack2", "08_2_atk", "2_atk", 5, 21, 18f, false),
        ("Attack3", "09_3_atk", "3_atk", 19, 27, 14f, false),
        ("AirAttack", "air_atk", "air_atk", 1, 8, 14f, false),
        ("CrouchAttack", "12_defend", "defend", 1, 12, 18f, false),
        ("ChargeAttack", "08_2_atk", "2_atk", 15, 18, 12f, true),
        ("SpecialAttack", "10_sp_atk", "sp_atk", 1, 32, 16f, false),
        ("Drink", "11_heal", "heal", 1, 12, 12f, false),
        ("Hurt", "13_take_hit", "take_hit", 2, 6, 12f, false),
        ("Death", "14_death", "death", 1, 16, 10f, false),
    };

    [MenuItem("Tools/Hero/Build Water Priestess Assets")]
    public static void Build()
    {
        var hero = AssetDatabase.LoadAssetAtPath<GameObject>(HeroPrefabPath);
        if (hero == null)
        {
            Debug.LogError($"The water priestess is built as a variant of the hero, but there is no hero prefab at {HeroPrefabPath}.");
            return;
        }

        SpriteSheetTools.EnsureFolder(AnimationFolder);

        var imported = new Dictionary<string, Sprite>();
        var states = new List<(string, AnimationClip)>();
        foreach (var anim in Animations)
        {
            Sprite[] frames = Enumerable.Range(anim.first, anim.last - anim.first + 1)
                .Select(i => Frame($"{FrameFolder}/{anim.folder}/{anim.prefix}_{i}.png", imported))
                .ToArray();
            states.Add((anim.state, SpriteSheetTools.BuildClip(AnimationFolder, $"WaterPriestess{anim.state}", frames, anim.fps, anim.loop)));
        }
        states.Add(("Surf", BuildSurfClip(imported)));

        AnimatorController controller = SpriteSheetTools.BuildController($"{OutputFolder}/WaterPriestess.controller", states, "Idle");
        AddWalkToSurf(controller, states.First(s => s.Item1 == "Run").Item2);
        Sprite firstIdle = imported[$"{FrameFolder}/01_idle/idle_1.png"];

        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        bool isNew = prefab == null;
        if (isNew) prefab = BuildVariant(hero, controller, firstIdle);
        else AddSurfWaterToExisting();

        UpdateRoster(hero, prefab);
        AssetDatabase.SaveAssets();
        Selection.activeObject = prefab;
        EditorGUIUtility.PingObject(prefab);
        Debug.Log(isNew
            ? $"Built {PrefabPath}, a variant of the hero. Drag it into a scene in place of the hero."
            : $"Rebuilt the water priestess animations and made sure she has her surf water. {PrefabPath} already existed, so her other settings were left as they are; delete it and run this again to rebuild it.", prefab);
    }

    // The body frames go on her own sprite and the water frames on the SurfWater child, in step. Other states
    // don't touch the water, so the Animator puts it back to its default (no sprite) as soon as she stops surfing.
    private static AnimationClip BuildSurfClip(Dictionary<string, Sprite> imported)
    {
        Sprite[] body = Enumerable.Range(1, SurfFrames).Select(i => Frame($"{SurfFolder}/surf_body_{i}.png", imported)).ToArray();
        Sprite[] water = Enumerable.Range(1, SurfFrames).Select(i => Frame($"{SurfFolder}/surf_water_{i}.png", imported)).ToArray();

        AnimationClip clip = SpriteSheetTools.BuildClip(AnimationFolder, "WaterPriestessSurf", body, SurfFps, true);

        var keys = new ObjectReferenceKeyframe[water.Length + 1];
        for (int i = 0; i < water.Length; i++)
            keys[i] = new ObjectReferenceKeyframe { time = i / SurfFps, value = water[i] };
        keys[water.Length] = new ObjectReferenceKeyframe { time = water.Length / SurfFps, value = water[water.Length - 1] };

        var binding = EditorCurveBinding.PPtrCurve(SurfWaterChild, typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static void AddSurfWaterToExisting()
    {
        GameObject contents = PrefabUtility.LoadPrefabContents(PrefabPath);
        try
        {
            bool changed = EnsureSurfWater(contents);
            changed |= EnsureSurfTrail(contents);
            changed |= EnsureSecondHitSoundTiming(contents);
            changed |= EnsureCrouchAttackBlocks(contents);
            changed |= EnsureBlockFlash(contents);
            if (changed) PrefabUtility.SaveAsPrefabAsset(contents, PrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // Her crouch attack is the ice wall from her defend animation, so it also blocks hits from the front.
    // Returns true if it had to be switched on.
    private static bool EnsureCrouchAttackBlocks(GameObject priestess)
    {
        var controller = new SerializedObject(priestess.GetComponent<HeroController>());
        SerializedProperty blocks = controller.FindProperty("crouchAttackBlocks");
        if (blocks.boolValue) return false;

        blocks.boolValue = true;
        controller.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    // She flashes white, then gold, whenever the ice wall stops a hit. Returns true if it had to be added.
    private static bool EnsureBlockFlash(GameObject priestess)
    {
        if (priestess.TryGetComponent(out BlockFlash _)) return false;

        priestess.AddComponent<BlockFlash>();
        return true;
    }

    // Leaves a delay you've set yourself alone. Returns true if it had to be set.
    private static bool EnsureSecondHitSoundTiming(GameObject priestess)
    {
        var controller = new SerializedObject(priestess.GetComponent<HeroController>());
        SerializedProperty combo = controller.FindProperty("comboFollowUps");
        if (combo.arraySize == 0) return false;

        SerializedProperty delay = combo.GetArrayElementAtIndex(0).FindPropertyRelative("soundDelay");
        if (delay.floatValue > 0f) return false;

        delay.floatValue = SecondHitStrikeTime;
        controller.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    // Her afterimage stays on while she surfs at full speed. Only she has this; the hero's trail is unchanged.
    // Returns true if it had to be turned on.
    private static bool EnsureSurfTrail(GameObject priestess)
    {
        var trail = new SerializedObject(priestess.GetComponent<AfterimageTrail>());
        SerializedProperty topSpeed = trail.FindProperty("triggerOnTopSpeed");
        if (topSpeed.boolValue) return false;

        topSpeed.boolValue = true;
        SerializedProperty states = trail.FindProperty("topSpeedStates");
        states.arraySize = 1;
        states.GetArrayElementAtIndex(0).stringValue = "Surf";
        trail.ApplyModifiedPropertiesWithoutUndo();
        return true;
    }

    // A child at her feet that draws the surf water just in front of her and leans it with the slope (GroundTilt).
    // Returns true if it had to be added.
    private static bool EnsureSurfWater(GameObject priestess)
    {
        if (priestess.transform.Find(SurfWaterChild) != null) return false;

        var water = new GameObject(SurfWaterChild);
        water.transform.SetParent(priestess.transform, false);

        var body = priestess.GetComponent<SpriteRenderer>();
        var renderer = water.AddComponent<SpriteRenderer>();
        renderer.sprite = null;
        renderer.sharedMaterial = body.sharedMaterial;
        renderer.sortingLayerID = body.sortingLayerID;
        renderer.sortingOrder = body.sortingOrder + 1;

        water.AddComponent<GroundTilt>();
        return true;
    }

    // The hero code only ever asks for "Run"; the Animator moves from the walk on to the surf by itself, and
    // every fresh start of running begins with the walk again.
    private static void AddWalkToSurf(AnimatorController controller, AnimationClip walk)
    {
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState run = machine.states.First(s => s.state.name == "Run").state;
        AnimatorState surf = machine.states.First(s => s.state.name == "Surf").state;

        AnimatorStateTransition toSurf = run.transitions.FirstOrDefault(t => t.destinationState == surf) ?? run.AddTransition(surf);
        toSurf.hasExitTime = true;
        toSurf.exitTime = WalkBeforeSurf / walk.length;
        toSurf.hasFixedDuration = true;
        toSurf.duration = 0f;
        toSurf.offset = 0f;
        EditorUtility.SetDirty(controller);
    }

    private static Sprite Frame(string path, Dictionary<string, Sprite> imported)
    {
        if (!imported.TryGetValue(path, out Sprite sprite))
            imported[path] = sprite = SpriteSheetTools.ImportSingleFrame(path, FeetPivot);
        return sprite;
    }

    private static GameObject BuildVariant(GameObject hero, AnimatorController controller, Sprite firstFrame)
    {
        var scene = EditorSceneManager.NewPreviewScene();
        try
        {
            var priestess = (GameObject)PrefabUtility.InstantiatePrefab(hero, scene);
            priestess.name = "Water Priestess";

            priestess.GetComponent<SpriteRenderer>().sprite = firstFrame;
            priestess.GetComponent<Animator>().runtimeAnimatorController = controller;

            var box = priestess.GetComponent<BoxCollider2D>();
            box.size = new Vector2(1f, 2.2f);
            box.offset = new Vector2(0f, 1.1f);

            var trail = new SerializedObject(priestess.GetComponent<AfterimageTrail>());
            trail.FindProperty("tint").colorValue = new Color(0.3f, 0.65f, 1f, 1f);
            trail.ApplyModifiedPropertiesWithoutUndo();

            ConfigureController(new SerializedObject(priestess.GetComponent<HeroController>()));
            EnsureSurfWater(priestess);
            EnsureSurfTrail(priestess);
            EnsureSecondHitSoundTiming(priestess);
            EnsureCrouchAttackBlocks(priestess);
            EnsureBlockFlash(priestess);

            return PrefabUtility.SaveAsPrefabAsset(priestess, PrefabPath);
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(scene);
        }
    }

    // Timings come from the clips' frame rates; hitboxes from where the spear and water reach in the art (16 px per unit).
    private static void ConfigureController(SerializedObject controller)
    {
        controller.FindProperty("characterId").stringValue = PriestessId;
        controller.FindProperty("standingSize").vector2Value = new Vector2(1f, 2.2f);
        controller.FindProperty("crouchingSize").vector2Value = new Vector2(1f, 1.6f);

        // Hit 1: the spear thrust, frames 3-4 of 1_atk; the combo can carry on after frame 4.
        controller.FindProperty("attackDuration").floatValue = 7f / 16f;
        controller.FindProperty("hitStart").floatValue = 2f / 16f;
        controller.FindProperty("hitEnd").floatValue = 4.4f / 16f;
        controller.FindProperty("hitboxOffset").vector2Value = new Vector2(2f, 1.4f);
        controller.FindProperty("hitboxSize").vector2Value = new Vector2(3.2f, 1.6f);
        controller.FindProperty("attackChainTime").floatValue = 4f / 16f;

        SerializedProperty combo = controller.FindProperty("comboFollowUps");
        combo.arraySize = 2;
        // Hit 2: a spin, then a long thrust with a water spray (2_atk frames 15-18).
        SetComboStep(combo.GetArrayElementAtIndex(0), "Attack2", 17f / 18f, 10f / 18f, 14f / 18f,
            new Vector2(3f, 1.5f), new Vector2(5.2f, 2.2f), 1.3f, 14f / 18f);
        // Hit 3: the finisher, a wave crashing forward (3_atk frames 21-26).
        SetComboStep(combo.GetArrayElementAtIndex(1), "Attack3", 9f / 14f, 2f / 14f, 8f / 14f,
            new Vector2(3.7f, 1.7f), new Vector2(5.4f, 3.4f), 2f, 9f / 14f);

        // Her air attack thrusts forward with rings of water rather than stabbing down, so it uses a box.
        SetAttack(controller.FindProperty("airAttack"), 8f / 14f, 3f / 14f, 7f / 14f, new Vector2(3.2f, 1.7f), new Vector2(4.4f, 2.2f), 1f);
        controller.FindProperty("airAttackUsesArc").boolValue = false;

        // Crouching uses her defend stance; the crouch attack is the ice crystals bursting up in front of her.
        SetAttack(controller.FindProperty("crouchAttack"), 12f / 18f, 1f / 18f, 6f / 18f, new Vector2(1.6f, 1.6f), new Vector2(2.6f, 3.2f), 1.2f);
        SetAttack(controller.FindProperty("chargeAttack"), 0.35f, 0f, 0.35f, new Vector2(2.6f, 1.5f), new Vector2(4f, 1.4f), 2f);

        // The special: a water orb overhead, then waves and spikes along the ground (frames 14-30). Locked until unlocked.
        controller.FindProperty("specialAbility").intValue = (int)HeroAbility.WaterSpecial;
        SetAttack(controller.FindProperty("specialAttack"), 2f, 13f / 16f, 30f / 16f, new Vector2(3.4f, 1.8f), new Vector2(6.6f, 3.6f), 3f);

        controller.FindProperty("drinkDuration").floatValue = 1f;
        controller.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetComboStep(SerializedProperty step, string animation, float duration, float hitStart, float hitEnd,
        Vector2 offset, Vector2 size, float damage, float chainTime)
    {
        step.FindPropertyRelative("animation").stringValue = animation;
        step.FindPropertyRelative("chainTime").floatValue = chainTime;
        SetAttack(step.FindPropertyRelative("attack"), duration, hitStart, hitEnd, offset, size, damage);
    }

    private static void SetAttack(SerializedProperty attack, float duration, float hitStart, float hitEnd, Vector2 offset, Vector2 size, float damage)
    {
        attack.FindPropertyRelative("duration").floatValue = duration;
        attack.FindPropertyRelative("hitStart").floatValue = hitStart;
        attack.FindPropertyRelative("hitEnd").floatValue = hitEnd;
        attack.FindPropertyRelative("hitboxOffset").vector2Value = offset;
        attack.FindPropertyRelative("hitboxSize").vector2Value = size;
        attack.FindPropertyRelative("damageMultiplier").floatValue = damage;
    }

    private static void UpdateRoster(GameObject hero, GameObject priestess)
    {
        var roster = AssetDatabase.LoadAssetAtPath<CharacterRoster>(RosterPath);
        if (roster == null)
        {
            SpriteSheetTools.EnsureFolder("Assets/Resources");
            roster = ScriptableObject.CreateInstance<CharacterRoster>();
            AssetDatabase.CreateAsset(roster, RosterPath);
        }

        var data = new SerializedObject(roster);
        SerializedProperty list = data.FindProperty("characters");
        AddCharacter(list, HeroId, hero.GetComponent<HeroController>());
        AddCharacter(list, PriestessId, priestess.GetComponent<HeroController>());
        data.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddCharacter(SerializedProperty list, string id, HeroController prefab)
    {
        for (int i = 0; i < list.arraySize; i++)
        {
            if (list.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == id) return;
        }

        list.arraySize++;
        SerializedProperty entry = list.GetArrayElementAtIndex(list.arraySize - 1);
        entry.FindPropertyRelative("id").stringValue = id;
        entry.FindPropertyRelative("prefab").objectReferenceValue = prefab;
    }
}
