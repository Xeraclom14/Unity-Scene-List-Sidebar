using System;
using UnityEditor;
using UnityEngine;

public class SceneSidebarPrompt : EditorWindow
{
    const string controlName = "SceneSidebarPromptField";

    Action<string> onConfirm;
    string text = "";
    string confirmLabel = "OK";
    bool focused;

    public static void Prompt(string title, string initialValue, string confirmLabel, Action<string> onConfirm)
    {
        var window = CreateInstance<SceneSidebarPrompt>();
        window.titleContent = new GUIContent(title);
        window.text = initialValue ?? "";
        window.confirmLabel = confirmLabel;
        window.onConfirm = onConfirm;

        Vector2 size = new Vector2(300, 84);
        Rect anchor = SceneView.lastActiveSceneView != null
            ? SceneView.lastActiveSceneView.position
            : new Rect(0, 0, Screen.currentResolution.width, Screen.currentResolution.height);

        window.position = new Rect(anchor.center.x - size.x * 0.5f, anchor.center.y - size.y * 0.5f, size.x, size.y);
        window.minSize = size;
        window.maxSize = size;
        window.ShowUtility();
    }

    void OnGUI()
    {
        Event e = Event.current;
        bool confirm = false;

        if (e.type == EventType.KeyDown)
        {
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter)
            {
                confirm = true;
                e.Use();
            }
            else if (e.keyCode == KeyCode.Escape)
            {
                Close();
                GUIUtility.ExitGUI();
            }
        }

        EditorGUILayout.Space();

        GUI.SetNextControlName(controlName);
        text = EditorGUILayout.TextField("Name", text);

        if (!focused)
        {
            EditorGUI.FocusTextInControl(controlName);
            focused = true;
        }

        EditorGUILayout.Space();

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Cancel", GUILayout.Width(70)))
            {
                Close();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button(confirmLabel, GUILayout.Width(70))) confirm = true;
        }

        if (confirm)
        {
            Action<string> callback = onConfirm;
            string result = text.Trim();

            Close();
            if (callback != null) callback(result);
            GUIUtility.ExitGUI();
        }
    }
}
