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

    [Tooltip("Only works once this door is open and its boss is beaten. Until then the transition can't be used and shows no prompt. Leave empty to always work.")]
    [SerializeField] private BossDoor requiredDoor;

    [Header("Interlude")]
    [Tooltip("Show the interlude scene on the way, e.g. when entering a new area. The hero carries on to the target scene once it has finished.")]
    [SerializeField] private bool playInterlude;

    [Tooltip("Name of the interlude scene. It's added to the build scene list automatically.")]
    [SerializeField] private string interludeScene = "Interlude";

    [Tooltip("Which chapter of text the interlude shows: must match a Chapter Id on the interlude scene's Intro Sequence. Leave empty for its default paragraphs.")]
    [SerializeField] private string interludeChapter = "";

    [Tooltip("Only show the interlude the first time this transition is used in a playthrough; afterwards it goes straight to the target scene. Remembered in the save file.")]
    [SerializeField] private bool interludeOnce = true;

    [Tooltip("Name the interlude having been seen is saved under. Must be unique across the game. Left empty, the transition's scene and place in the hierarchy are used.")]
    [SerializeField] private string interludeSaveId = "";

    private Collider2D area;

    private bool Unlocked => requiredDoor == null || (requiredDoor.IsOpen && requiredDoor.BossDefeated);
    private string InterludeKey => !string.IsNullOrEmpty(interludeSaveId) ? interludeSaveId : WorldState.SceneKey("interlude", this);
    private bool InterludeDue => playInterlude && !(interludeOnce && WorldState.IsSet(InterludeKey));

    private void Reset()
    {
        GetComponent<BoxCollider2D>().isTrigger = true;
    }

    private void Awake()
    {
        if (!TryGetComponent(out InteractionPrompt _)) gameObject.AddComponent<InteractionPrompt>();
        area = GetComponent<Collider2D>();
        if (requiredDoor != null) area.enabled = false;
    }

    // Switching the trigger off while locked also hides the prompt and keeps the hero from interacting.
    private void Update()
    {
        if (requiredDoor != null && area.enabled != Unlocked) area.enabled = Unlocked;
    }

    public void Interact(HeroController hero)
    {
        if (!Unlocked) return;

        bool interlude = InterludeDue;
        bool leaving = interlude
            ? SceneTravel.TravelThroughInterlude(hero, interludeScene, interludeChapter, targetScene, targetSpawnPoint)
            : SceneTravel.Travel(hero, targetScene, targetSpawnPoint);
        if (!leaving) return;

        if (interlude && interludeOnce) WorldState.Set(InterludeKey);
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

        if (!playInterlude || string.IsNullOrEmpty(interludeScene)) return;
        UnityEditor.SceneAsset interlude = FindSceneAsset(interludeScene);
        if (interlude != null) EnsureInBuildList(UnityEditor.AssetDatabase.GetAssetPath(interlude));
        else Debug.LogWarning($"{name}: no scene called '{interludeScene}' for the interlude.", this);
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
