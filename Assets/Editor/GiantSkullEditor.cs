using UnityEditor;
using UnityEngine;

// Lets a giant skull's path be laid out in the Scene view: each point gets a handle to drag, numbered in the order
// the skull visits them, and the Inspector gets buttons to add a point after the last one or remove the last one.
[CustomEditor(typeof(GiantSkull))]
public class GiantSkullEditor : Editor
{
    private const float HandleSize = 0.35f;

    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();

        serializedObject.Update();
        SerializedProperty path = serializedObject.FindProperty("path");

        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Drag the numbered points in the Scene view to shape the path. Point 0 is where the skull is placed.", MessageType.None);
        using (new EditorGUILayout.HorizontalScope())
        {
            if (GUILayout.Button("Add Point"))
            {
                Vector2 last = path.arraySize > 0 ? path.GetArrayElementAtIndex(path.arraySize - 1).vector2Value : Vector2.zero;
                path.arraySize++;
                path.GetArrayElementAtIndex(path.arraySize - 1).vector2Value = last + new Vector2(4f, 0f);
            }
            using (new EditorGUI.DisabledScope(path.arraySize == 0))
            {
                if (GUILayout.Button("Remove Last Point")) path.arraySize--;
            }
        }
        serializedObject.ApplyModifiedProperties();
    }

    private void OnSceneGUI()
    {
        var skull = (GiantSkull)target;
        serializedObject.Update();
        SerializedProperty path = serializedObject.FindProperty("path");
        Vector2 origin = skull.PathOrigin;

        Handles.color = new Color(0.4f, 0.9f, 1f);
        Handles.Label(origin + Vector2.up * 0.6f, "0");

        for (int i = 0; i < path.arraySize; i++)
        {
            SerializedProperty point = path.GetArrayElementAtIndex(i);
            Vector3 world = origin + point.vector2Value;
            float size = HandleUtility.GetHandleSize(world) * HandleSize;

            EditorGUI.BeginChangeCheck();
            Vector3 moved = Handles.FreeMoveHandle(world, size, Vector3.zero, Handles.SphereHandleCap);
            if (EditorGUI.EndChangeCheck()) point.vector2Value = (Vector2)moved - origin;

            Handles.Label(world + Vector3.up * (size + 0.3f), (i + 1).ToString());
        }

        serializedObject.ApplyModifiedProperties();
    }
}
