using UnityEditor;
using UnityEngine;

[CustomPropertyDrawer(typeof(SceneSidebarData.Poi))]
public class SceneSidebarPoiDrawer : PropertyDrawer
{
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        float line = EditorGUIUtility.singleLineHeight;
        float spacing = EditorGUIUtility.standardVerticalSpacing;

        float position = EditorGUI.GetPropertyHeight(property.FindPropertyRelative("position"));
        float rotation = EditorGUI.GetPropertyHeight(property.FindPropertyRelative("eulerAngles"));

        return line * 4 + position + rotation + spacing * 5 + 4;
    }

    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        EditorGUI.BeginProperty(position, label, property);

        var nameProp = property.FindPropertyRelative("name");
        var posProp = property.FindPropertyRelative("position");
        var rotProp = property.FindPropertyRelative("eulerAngles");
        var sizeProp = property.FindPropertyRelative("size");
        var orthoProp = property.FindPropertyRelative("orthographic");
        var twoDProp = property.FindPropertyRelative("in2DMode");

        float line = EditorGUIUtility.singleLineHeight;
        float spacing = EditorGUIUtility.standardVerticalSpacing;
        float y = position.y + 2;

        EditorGUI.PropertyField(new Rect(position.x, y, position.width, line), nameProp, new GUIContent("Name"));
        y += line + spacing;

        float posHeight = EditorGUI.GetPropertyHeight(posProp);
        EditorGUI.PropertyField(new Rect(position.x, y, position.width, posHeight), posProp, new GUIContent("Position"));
        y += posHeight + spacing;

        float rotHeight = EditorGUI.GetPropertyHeight(rotProp);
        EditorGUI.PropertyField(new Rect(position.x, y, position.width, rotHeight), rotProp, new GUIContent("Rotation"));
        y += rotHeight + spacing;

        EditorGUI.PropertyField(new Rect(position.x, y, position.width, line), sizeProp,
            new GUIContent("Size", "Scene view zoom. Zero keeps whatever zoom is currently set."));
        y += line + spacing;

        float labelWidth = EditorGUIUtility.labelWidth;
        EditorGUIUtility.labelWidth = 90f;

        float half = position.width * 0.5f - 2f;
        EditorGUI.PropertyField(new Rect(position.x, y, half, line), orthoProp, new GUIContent("Orthographic"));
        EditorGUI.PropertyField(new Rect(position.x + half + 4f, y, half, line), twoDProp, new GUIContent("2D Mode"));

        EditorGUIUtility.labelWidth = labelWidth;
        y += line + spacing;

        SceneView view = SceneView.lastActiveSceneView;
        using (new EditorGUI.DisabledScope(view == null || view.camera == null))
        {
            if (GUI.Button(new Rect(position.x, y, position.width, line), "Capture From Scene View"))
            {
                var captured = SceneSidebarData.Poi.FromSceneView(view);

                posProp.vector3Value = captured.position;
                rotProp.vector3Value = captured.eulerAngles;
                sizeProp.floatValue = captured.size;
                orthoProp.boolValue = captured.orthographic;
                twoDProp.boolValue = captured.in2DMode;
            }
        }

        EditorGUI.EndProperty();
    }
}
