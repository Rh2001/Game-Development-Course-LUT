using UnityEngine;
using UnityEngine.Events;

[RequireComponent(typeof(BoxCollider2D), typeof(InteractionPrompt))]
public class SceneTransition : MonoBehaviour, IInteractable
{
#if UNITY_EDITOR
    [SerializeField] private UnityEditor.SceneAsset targetSceneAsset;
#endif
    [SerializeField, HideInInspector] private string targetScene;
    [SerializeField] private string targetSpawnPoint = "Default";
    [SerializeField] private UnityEvent onTravel;

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
    }

    public void Interact(HeroController hero)
    {
        if (SceneTravel.Travel(hero, targetScene, targetSpawnPoint))
            onTravel?.Invoke();
    }

#if UNITY_EDITOR
    // Scene assets only exist in the editor, so the dragged-in scene is mirrored
    // into a plain name string that the built game can load.
    private void OnValidate()
    {
        if (targetSceneAsset == null && !string.IsNullOrEmpty(targetScene))
            targetSceneAsset = FindSceneAsset(targetScene);

        targetScene = targetSceneAsset != null ? targetSceneAsset.name : string.Empty;
        if (targetSceneAsset != null) EnsureInBuildList(UnityEditor.AssetDatabase.GetAssetPath(targetSceneAsset));
    }

    private static UnityEditor.SceneAsset FindSceneAsset(string sceneName)
    {
        foreach (string guid in UnityEditor.AssetDatabase.FindAssets($"t:Scene {sceneName}"))
        {
            string path = UnityEditor.AssetDatabase.GUIDToAssetPath(guid);
            if (System.IO.Path.GetFileNameWithoutExtension(path) == sceneName)
                return UnityEditor.AssetDatabase.LoadAssetAtPath<UnityEditor.SceneAsset>(path);
        }
        return null;
    }

    private void EnsureInBuildList(string scenePath)
    {
        var scenes = new System.Collections.Generic.List<UnityEditor.EditorBuildSettingsScene>(UnityEditor.EditorBuildSettings.scenes);
        int index = scenes.FindIndex(s => s.path == scenePath);
        if (index >= 0 && scenes[index].enabled) return;

        if (index >= 0) scenes[index].enabled = true;
        else scenes.Add(new UnityEditor.EditorBuildSettingsScene(scenePath, true));

        UnityEditor.EditorBuildSettings.scenes = scenes.ToArray();
        Debug.Log($"{name}: added '{scenePath}' to the build scene list so the wagon can load it.", this);
    }
#endif
}
