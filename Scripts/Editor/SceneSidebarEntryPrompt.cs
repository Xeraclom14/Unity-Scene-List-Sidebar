using System;
using UnityEditor;
using UnityEngine;

public class SceneSidebarEntryPrompt : EditorWindow
{
    Action<string, string, Texture2D, SceneAsset> onConfirm;

    string entryTitle = "";
    string description = "";
    Texture2D icon;
    SceneAsset scene;

    public static void Prompt(string windowTitle, SceneSidebarData.Entry entry, Action<string, string, Texture2D, SceneAsset> onConfirm)
    {
        var window = CreateInstance<SceneSidebarEntryPrompt>();
        window.titleContent = new GUIContent(windowTitle);
        window.entryTitle = entry.title ?? "";
        window.description = entry.description ?? "";
        window.icon = entry.icon;
        window.scene = entry.scene;
        window.onConfirm = onConfirm;

        Vector2 size = new Vector2(360, 235);
        Rect anchor = SceneView.lastActiveSceneView != null
            ? SceneView.lastActiveSceneView.position
            : new Rect(0, 0, Screen.currentResolution.width, Screen.currentResolution.height);

        window.position = new Rect(anchor.center.x - size.x * 0.5f, anchor.center.y - size.y * 0.5f, size.x, size.y);
        window.minSize = size;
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

        entryTitle = EditorGUILayout.TextField("Title", entryTitle);
        description = EditorGUILayout.TextField("Description", description);
        scene = (SceneAsset)EditorGUILayout.ObjectField("Scene", scene, typeof(SceneAsset), false);
        icon = (Texture2D)EditorGUILayout.ObjectField("Icon", icon, typeof(Texture2D), false);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("Preview", EditorStyles.boldLabel);

        DrawPreview();

        GUILayout.FlexibleSpace();

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();

            if (GUILayout.Button("Cancel", GUILayout.Width(70)))
            {
                Close();
                GUIUtility.ExitGUI();
            }

            if (GUILayout.Button("Save", GUILayout.Width(70))) confirm = true;
        }

        EditorGUILayout.Space();

        if (confirm)
        {
            Action<string, string, Texture2D, SceneAsset> callback = onConfirm;
            string title = entryTitle.Trim();
            string desc = description.Trim();
            Texture2D resultIcon = icon;
            SceneAsset resultScene = scene;

            Close();
            if (callback != null) callback(title, desc, resultIcon, resultScene);
            GUIUtility.ExitGUI();
        }
    }

    void DrawPreview()
    {
        string trimmed = entryTitle.Trim();
        string title = string.IsNullOrEmpty(trimmed) ? (scene ? scene.name : "(untitled)") : trimmed;
        string desc = description.Trim();

        float height = SceneSidebarWindow.RowHeight(desc);
        Rect area = GUILayoutUtility.GetRect(0, height + 12, GUILayout.ExpandWidth(true));

        EditorGUI.DrawRect(area, EditorGUIUtility.isProSkin
            ? new Color(0.17f, 0.17f, 0.17f)
            : new Color(0.76f, 0.76f, 0.76f));

        Rect row = new Rect(area.x + 6, area.y + 6, area.width - 12, height);
        SceneSidebarWindow.DrawRowPreview(row, title, desc, icon, scene != null);
    }
}
