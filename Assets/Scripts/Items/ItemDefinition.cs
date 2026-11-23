using UnityEngine;

[CreateAssetMenu(menuName = "Items/Item", fileName = "New Item")]
public class ItemDefinition : ScriptableObject
{
    [Tooltip("Unique name the save file uses to remember this item. Don't change it once there are saves, or they lose the item.")]
    [SerializeField] private string id;

    [Tooltip("Name shown to the player.")]
    [SerializeField] private string displayName;

    [Tooltip("Picture used for the item in menus.")]
    [SerializeField] private Sprite icon;

    [Tooltip("What one of this item is worth, in euros.")]
    [SerializeField, Min(0)] private int value;

    public string Id => id;
    public string DisplayName => string.IsNullOrEmpty(displayName) ? name : displayName;
    public Sprite Icon => icon;
    public int Value => value;
}
