using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// Fills array fields on a SerializedObject, for the asset setup tools. Use with "using static SerializedArrays;".
public static class SerializedArrays
{
    public static void SetSprites(SerializedObject target, string property, IEnumerable<Sprite> sprites)
    {
        SetSprites(target.FindProperty(property), sprites);
    }

    public static void SetSprites(SerializedProperty array, IEnumerable<Sprite> sprites)
    {
        Sprite[] list = sprites.ToArray();
        array.arraySize = list.Length;
        for (int i = 0; i < list.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = list[i];
    }

    // Audio clips, by asset path.
    public static void SetClips(SerializedObject target, string property, params string[] paths)
    {
        SetClips(target.FindProperty(property), paths);
    }

    public static void SetClips(SerializedProperty array, params string[] paths)
    {
        array.arraySize = paths.Length;
        for (int i = 0; i < paths.Length; i++)
            array.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(paths[i]);
    }

    public static void SetFloats(SerializedProperty array, params float[] values)
    {
        array.arraySize = values.Length;
        for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).floatValue = values[i];
    }
}
