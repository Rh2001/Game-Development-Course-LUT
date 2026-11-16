using TMPro;
using UnityEditor;
using UnityEngine;

public static class UiThemeSetup
{
    private const string ResourcesFolder = "Assets/Resources";
    private const string ThemePath = ResourcesFolder + "/" + UiTheme.ResourcePath + ".asset";
    private const string FramePath = "Assets/Items/UI/Item Name Frame.png";
    private const string FontPath = "Assets/Font/FetteUNZFraktur SDF.asset";

    // The item names, save prompt and speech bubbles all read this asset, so it is made as soon as the scripts compile.
    [InitializeOnLoadMethod]
    private static void EnsureOnLoad()
    {
        EditorApplication.delayCall += () => Ensure();
    }

    public static UiTheme Ensure()
    {
        var theme = AssetDatabase.LoadAssetAtPath<UiTheme>(ThemePath);
        if (theme != null) return theme;

        SpriteSheetTools.EnsureFolder(ResourcesFolder);
        theme = ScriptableObject.CreateInstance<UiTheme>();
        AssetDatabase.CreateAsset(theme, ThemePath);

        var data = new SerializedObject(theme);
        data.FindProperty("frame").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Sprite>(FramePath);
        data.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
        data.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();

        Debug.Log($"Created {ThemePath} with the item name frame and font. Edit it to restyle HUD labels and interaction bubbles.", theme);
        return theme;
    }
}
