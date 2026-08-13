using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

// editor only data asset for the scene list tool
[CreateAssetMenu(menuName = "Scenes/Scene Sidebar Data", fileName = "SceneSidebar")]
public class SceneSidebarData : ScriptableObject
{
    [System.Serializable]
    public class Poi
    {
        public string name = "POI";
        public Vector3 position;
        public Vector3 eulerAngles;
        public float size;
        public bool orthographic;
        public bool in2DMode;

        public static Poi FromSceneView(SceneView view)
        {
            return new Poi
            {
                position = view.orthographic ? view.pivot : view.camera.transform.position,
                eulerAngles = view.rotation.eulerAngles,
                size = view.size,
                orthographic = view.orthographic,
                in2DMode = view.in2DMode
            };
        }
    }

    [System.Serializable]
    public class Entry
    {
        public string title;
        [TextArea(1, 3)] public string description;
        public SceneAsset scene;

        [Tooltip("Optional. Shown next to the title, the same way you can assign a custom icon to a script asset.")]
        public Texture2D icon;

        [Tooltip("Optional. Selecting a POI opens this scene (if it isn't already open) and moves the Scene view camera there.")]
        public List<Poi> pois = new List<Poi>();

        public bool expandedByDefault;

        // Unity caps nesting of a self referencing serializable class at depth 7.
        public List<Entry> children = new List<Entry>();

        public string GetTitle()
        {
            if (!string.IsNullOrEmpty(title)) return title;
            return scene ? scene.name : "(untitled)";
        }
    }

    public List<Entry> entries = new List<Entry>();
}
