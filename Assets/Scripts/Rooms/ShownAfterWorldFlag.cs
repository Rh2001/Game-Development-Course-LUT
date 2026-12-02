using UnityEngine;

// Keeps everything under this object hidden until something has happened in the world, e.g. townsfolk who
// only come out once a boss is beaten. The flag is the name it's saved under: an enemy's Save Id, or a key like
// a chest's. Checked when the scene loads; loading a save restores the flags before that.
public class ShownAfterWorldFlag : MonoBehaviour
{
    [Tooltip("The world flag to wait for.")]
    [SerializeField] private string flag = "";

    private void Awake()
    {
        bool shown = !string.IsNullOrEmpty(flag) && WorldState.IsSet(flag);
        foreach (Transform child in transform) child.gameObject.SetActive(shown);
    }
}
