using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

public static class EnemyAssetTools
{
    public const string EnemiesFolder = "Assets/Characters/Enemies";
    private const string DeathFolder = "Assets/Art/gothicvania-cemetery-files/Assets/Characters/Enemies/EnemyDeath/Sprites";

    public static PhysicsMaterial2D NoFriction()
    {
        SpriteSheetTools.EnsureFolder(EnemiesFolder);
        return SpriteSheetTools.GetOrCreateNoFriction($"{EnemiesFolder}/EnemyNoFriction.physicsMaterial2D");
    }

    public static GameObject DeathEffect()
    {
        string path = $"{EnemiesFolder}/EnemyDeathEffect.prefab";
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        SpriteSheetTools.EnsureFolder(EnemiesFolder);
        Sprite[] frames = Enumerable.Range(1, 5)
            .Select(i => SpriteSheetTools.LoadFirstSprite($"{DeathFolder}/enemy-death-{i}.png"))
            .Where(s => s != null)
            .ToArray();

        AnimationClip clip = SpriteSheetTools.BuildClip(EnemiesFolder, "EnemyDeath", frames, 12f, false);
        AnimatorController controller = SpriteSheetTools.BuildController(
            $"{EnemiesFolder}/EnemyDeath.controller", new List<(string, AnimationClip)> { ("Play", clip) }, "Play");

        var effect = new GameObject("EnemyDeathEffect");
        var renderer = effect.AddComponent<SpriteRenderer>();
        renderer.sprite = frames.FirstOrDefault();
        renderer.sortingOrder = 20;
        effect.AddComponent<Animator>().runtimeAnimatorController = controller;

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(effect, path);
        Object.DestroyImmediate(effect);
        return prefab;
    }

    // flying: colliders are centred on the sprite's pivot instead of sitting on its feet, and the body is
    // kinematic with no gravity so the enemy moves itself and passes through walls.
    // configure: lets the caller set the enemy's own Inspector values before the prefab is saved.
    public static GameObject BuildPrefab<T>(
        string path, Sprite firstFrame, RuntimeAnimatorController controller,
        Vector2 bodySize, Vector2 hitboxSize, int maxHealth,
        bool flying = false, System.Action<SerializedObject> configure = null) where T : Enemy
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (existing != null) return existing;

        var enemy = new GameObject(System.IO.Path.GetFileNameWithoutExtension(path));

        var renderer = enemy.AddComponent<SpriteRenderer>();
        renderer.sprite = firstFrame;
        renderer.sortingOrder = 5;

        enemy.AddComponent<Animator>().runtimeAnimatorController = controller;

        var body = enemy.AddComponent<Rigidbody2D>();
        body.bodyType = flying ? RigidbodyType2D.Kinematic : RigidbodyType2D.Dynamic;
        body.gravityScale = flying ? 0f : 3f;
        body.freezeRotation = true;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        var solid = enemy.AddComponent<BoxCollider2D>();
        solid.sharedMaterial = NoFriction();
        solid.size = bodySize;
        solid.offset = new Vector2(0f, flying ? 0f : bodySize.y / 2f);

        var hitbox = enemy.AddComponent<BoxCollider2D>();
        hitbox.isTrigger = true;
        hitbox.size = hitboxSize;
        hitbox.offset = new Vector2(0f, flying ? 0f : hitboxSize.y / 2f);

        var health = new SerializedObject(enemy.AddComponent<Health>());
        health.FindProperty("maxHealth").intValue = maxHealth;
        health.FindProperty("invincibilityTime").floatValue = 0.2f;
        health.ApplyModifiedPropertiesWithoutUndo();

        var ai = new SerializedObject(enemy.AddComponent<T>());
        ai.FindProperty("deathEffect").objectReferenceValue = DeathEffect();
        configure?.Invoke(ai);
        ai.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(enemy, path);
        Object.DestroyImmediate(enemy);
        return prefab;
    }
}
