using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.ShortcutManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public class SceneSidebarWindow : EditorWindow
{
    const string prefsKey = "SceneSidebar.DataGuid";
    const string dragKey = "SceneSidebarEntry";

    enum DropZone { Before, Into, After }

    public SceneSidebarData data;

    Vector2 scroll;
    string search = "";
    bool searching;
    HashSet<SceneSidebarData.Entry> expanded = new HashSet<SceneSidebarData.Entry>();
    bool expandedDirty;

    SceneSidebarData.Entry dragCandidate;
    Vector2 dragStartMousePos;
    bool dragActive;
    SceneSidebarData.Entry dropTarget;
    DropZone dropZone;
    System.Action pending;

    static GUIStyle rowStyle;
    static GUIStyle titleStyle;
    static GUIStyle descStyle;
    static GUIStyle poiButtonStyle;
    static bool stylesReady;

    static Texture2D cameraIcon;
    static bool cameraIconResolved;

    [MenuItem("Window/Scene Sidebar")]
    public static void Open()
    {
        var window = GetWindow<SceneSidebarWindow>();
        window.titleContent = new GUIContent("Scenes");
        window.minSize = new Vector2(200, 200);
        window.Show();
    }

    void OnEnable()
    {
        wantsMouseMove = true;
        ResolveData();
        EditorSceneManager.sceneOpened += OnSceneOpened;
    }

    void OnDisable()
    {
        EditorSceneManager.sceneOpened -= OnSceneOpened;
    }

    void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        Repaint();
    }

    void ResolveData()
    {
        if (!data) data = FindData();

        LoadExpanded();
    }

    static SceneSidebarData FindData()
    {
        string guid = EditorPrefs.GetString(prefsKey, "");

        if (!string.IsNullOrEmpty(guid))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);

            if (!string.IsNullOrEmpty(path))
            {
                var stored = AssetDatabase.LoadAssetAtPath<SceneSidebarData>(path);
                if (stored) return stored;
            }
        }

        string[] found = AssetDatabase.FindAssets("t:SceneSidebarData");
        if (found.Length > 0)
            return AssetDatabase.LoadAssetAtPath<SceneSidebarData>(AssetDatabase.GUIDToAssetPath(found[0]));

        return null;
    }

    void LoadExpanded()
    {
        expanded.Clear();

        if (!data) return;

        string saved = SessionState.GetString(ExpandedKey(), null);

        if (saved == null)
        {
            SeedExpanded(data.entries);
            return;
        }

        foreach (string path in saved.Split(';'))
        {
            if (string.IsNullOrEmpty(path)) continue;

            var entry = EntryAtPath(path);
            if (entry != null) expanded.Add(entry);
        }
    }

    void SaveExpanded()
    {
        if (!data) return;

        var paths = new List<string>();
        CollectExpanded(data.entries, "", paths);

        SessionState.SetString(ExpandedKey(), string.Join(";", paths));
    }

    void CollectExpanded(List<SceneSidebarData.Entry> list, string prefix, List<string> paths)
    {
        if (list == null) return;

        for (int i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (entry == null) continue;

            string path = prefix.Length == 0 ? i.ToString() : $"{prefix}/{i}";

            if (expanded.Contains(entry)) paths.Add(path);

            CollectExpanded(entry.children, path, paths);
        }
    }

    SceneSidebarData.Entry EntryAtPath(string path)
    {
        var list = data.entries;
        SceneSidebarData.Entry entry = null;

        foreach (string part in path.Split('/'))
        {
            if (list == null) return null;
            if (!int.TryParse(part, out int index)) return null;
            if (index < 0 || index >= list.Count) return null;

            entry = list[index];
            if (entry == null) return null;

            list = entry.children;
        }

        return entry;
    }

    string ExpandedKey()
    {
        string path = data ? AssetDatabase.GetAssetPath(data) : "";
        return "SceneSidebar.Expanded." + AssetDatabase.AssetPathToGUID(path);
    }

    void SeedExpanded(List<SceneSidebarData.Entry> list)
    {
        if (list == null) return;

        for (int i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (entry == null) continue;

            if (entry.expandedByDefault) expanded.Add(entry);

            SeedExpanded(entry.children);
        }
    }

    static void BuildStyles()
    {
        if (stylesReady) return;

        rowStyle = new GUIStyle(GUI.skin.button);
        rowStyle.alignment = TextAnchor.MiddleLeft;
        rowStyle.padding = new RectOffset(8, 4, 2, 2);

        titleStyle = new GUIStyle(EditorStyles.label);
        titleStyle.fontStyle = FontStyle.Bold;
        titleStyle.clipping = TextClipping.Clip;

        descStyle = new GUIStyle(EditorStyles.miniLabel);
        descStyle.wordWrap = true;
        descStyle.clipping = TextClipping.Clip;
        descStyle.alignment = TextAnchor.UpperLeft;
        descStyle.normal.textColor = EditorGUIUtility.isProSkin
            ? new Color(0.65f, 0.65f, 0.65f)
            : new Color(0.35f, 0.35f, 0.35f);

        poiButtonStyle = new GUIStyle(GUI.skin.button);
        poiButtonStyle.padding = new RectOffset(4, 4, 4, 4);
        poiButtonStyle.imagePosition = ImagePosition.ImageOnly;
        poiButtonStyle.alignment = TextAnchor.MiddleCenter;

        stylesReady = true;
    }

    static Texture2D GetCameraIcon()
    {
        if (cameraIconResolved) return cameraIcon;
        cameraIconResolved = true;

        string[] candidates = { "SceneViewCamera", "d_SceneViewCamera", "Camera Icon", "d_Camera Icon" };
        foreach (string name in candidates)
        {
            var content = EditorGUIUtility.IconContent(name);
            if (content != null && content.image != null)
            {
                cameraIcon = content.image as Texture2D;
                break;
            }
        }

        return cameraIcon;
    }

    void OnGUI()
    {
        BuildStyles();
        DrawToolbar();

        if (!data)
        {
            DrawNoDataHelp();
            return;
        }

        Event e = Event.current;

        if (e.type == EventType.MouseMove) Repaint();

        if (e.type == EventType.DragExited)
        {
            dropTarget = null;
            dragCandidate = null;
            dragActive = false;
            DragAndDrop.SetGenericData(dragKey, null);
        }

        searching = !string.IsNullOrEmpty(search);

        scroll = EditorGUILayout.BeginScrollView(scroll);
        EditorGUILayout.Space();

        DrawEntries(data.entries, 0, false);

        EditorGUILayout.Space();
        EditorGUILayout.EndScrollView();

        if (e.type == EventType.MouseUp)
        {
            dragCandidate = null;
            dragActive = false;
        }

        if (pending != null)
        {
            var action = pending;
            pending = null;

            action();
            Repaint();
        }

        if (expandedDirty)
        {
            expandedDirty = false;
            SaveExpanded();
        }
    }

    void DrawEntries(List<SceneSidebarData.Entry> list, int depth, bool parentMatched)
    {
        if (list == null) return;

        for (int i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (entry == null) continue;

            bool matched = parentMatched || Matches(entry);
            if (!matched && !HasMatchingDescendant(entry)) continue;

            bool hasChildren = HasVisibleChildren(entry, matched);
            bool isExpanded = searching || expanded.Contains(entry);

            bool newExpanded = DrawRow(entry, list, depth, hasChildren, isExpanded, out bool clicked);

            if (clicked) RequestOpen(entry.scene, entry.pois);

            if (hasChildren && !searching && newExpanded != isExpanded)
            {
                if (newExpanded) expanded.Add(entry);
                else expanded.Remove(entry);

                expandedDirty = true;
            }

            if (isExpanded && hasChildren)
                DrawEntries(entry.children, depth + 1, matched);
        }
    }

    void DrawToolbar()
    {
        EditorGUILayout.BeginHorizontal(EditorStyles.toolbar);

        var newData = (SceneSidebarData)EditorGUILayout.ObjectField(data, typeof(SceneSidebarData), false, GUILayout.Width(140));

        if (newData != data)
        {
            data = newData;
            string path = data ? AssetDatabase.GetAssetPath(data) : "";
            EditorPrefs.SetString(prefsKey, string.IsNullOrEmpty(path) ? "" : AssetDatabase.AssetPathToGUID(path));
            LoadExpanded();
        }

        GUIStyle searchStyle = GUI.skin.FindStyle("ToolbarSearchTextField");
        if (searchStyle == null) searchStyle = EditorStyles.toolbarTextField;

        search = GUILayout.TextField(search, searchStyle, GUILayout.ExpandWidth(true));

        if (GUILayout.Button("x", EditorStyles.toolbarButton, GUILayout.Width(20)))
        {
            search = "";
            GUI.FocusControl(null);
        }

        using (new EditorGUI.DisabledScope(!data))
        {
            if (GUILayout.Button(new GUIContent("+", "Add a root entry"), EditorStyles.toolbarButton, GUILayout.Width(24)))
            {
                SceneSidebarEntryPrompt.Prompt("New Entry", new SceneSidebarData.Entry(), (title, description, icon, scene) =>
                    AddRoot(MakeEntry(title, description, icon, scene)));
            }
        }

        EditorGUILayout.EndHorizontal();
    }

    void DrawNoDataHelp()
    {
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("No Scene Sidebar Data asset assigned. Create one, then fill in its entries.", MessageType.Info);

        if (GUILayout.Button("Create Scene Sidebar Data"))
            CreateData();
    }

    void CreateData()
    {
        string folder = AssetDatabase.IsValidFolder("Assets/Scenes") ? "Assets/Scenes" : "Assets";
        string path = AssetDatabase.GenerateUniqueAssetPath(folder + "/SceneSidebar.asset");

        var asset = CreateInstance<SceneSidebarData>();
        AssetDatabase.CreateAsset(asset, path);
        AssetDatabase.SaveAssets();

        data = asset;
        EditorPrefs.SetString(prefsKey, AssetDatabase.AssetPathToGUID(path));
        LoadExpanded();

        Selection.activeObject = asset;
        EditorGUIUtility.PingObject(asset);
    }

    bool DrawRow(SceneSidebarData.Entry entry, List<SceneSidebarData.Entry> parent, int depth, bool hasChildren, bool isExpanded, out bool clicked)
    {
        Event e = Event.current;
        SceneAsset scene = entry.scene;
        Texture2D icon = entry.icon;
        bool openable = scene != null;

        float height = RowHeight(entry.description);
        float indent = Mathf.Min(depth * 12f, Mathf.Max(0f, position.width - 150f));

        Rect row = GUILayoutUtility.GetRect(0, height, GUILayout.ExpandWidth(true));
        row = new Rect(row.x + 4 + indent, row.y + 1, row.width - 8 - indent, row.height - 2);

        Rect chevron = new Rect(row.x, row.y, 16, row.height);

        bool hasPois = scene != null && entry.pois != null && entry.pois.Count > 0;
        float poiButtonWidth = hasPois ? 24f : 0f;

        Rect poiButtonRect = hasPois
            ? new Rect(row.xMax - poiButtonWidth, row.y + (row.height - 18f) * 0.5f, poiButtonWidth - 4f, 18f)
            : default;

        Rect body = new Rect(chevron.xMax + 2, row.y, row.width - chevron.width - 2 - poiButtonWidth, row.height);

        clicked = HandleRowInput(entry, parent, row, chevron, poiButtonRect, body, hasChildren, hasPois, openable);

        if (hasChildren)
            isExpanded = EditorGUI.Foldout(chevron, isExpanded, GUIContent.none, true);

        if (openable)
        {
            EditorGUIUtility.AddCursorRect(body, MouseCursor.Link);

            if (e.type == EventType.Repaint)
            {
                bool isHover = body.Contains(e.mousePosition);
                rowStyle.Draw(body, GUIContent.none, isHover, false, false, false);
            }

            if (IsCurrentScene(scene))
            {
                Color tint = EditorGUIUtility.isProSkin
                    ? new Color(0.24f, 0.42f, 0.68f, 0.45f)
                    : new Color(0.30f, 0.52f, 0.85f, 0.30f);
                EditorGUI.DrawRect(body, tint);
            }
        }
        else
        {
            EditorGUI.DrawRect(body, EditorGUIUtility.isProSkin
                ? new Color(0f, 0f, 0f, 0.12f)
                : new Color(0f, 0f, 0f, 0.05f));
        }

        if (e.type == EventType.Repaint && dropTarget == null && row.Contains(e.mousePosition))
        {
            EditorGUI.DrawRect(body, EditorGUIUtility.isProSkin
                ? new Color(1f, 1f, 1f, 0.07f)
                : new Color(0f, 0f, 0f, 0.06f));
        }

        DrawRowContent(body, entry.GetTitle(), entry.description, icon);

        if (hasPois)
        {
            Texture2D camIcon = GetCameraIcon();
            string tooltip = entry.pois.Count == 1 ? "1 point of interest" : $"{entry.pois.Count} points of interest";
            var content = camIcon ? new GUIContent(camIcon, tooltip) : new GUIContent("\u25CE", tooltip);

            if (GUI.Button(poiButtonRect, content, poiButtonStyle))
                ShowPoiMenu(poiButtonRect, scene, entry.pois);
        }

        if (e.type == EventType.Repaint && entry == dropTarget)
            DrawDropIndicator(row, dropZone);

        return isExpanded;
    }

    public static float RowHeight(string description)
    {
        return string.IsNullOrEmpty(description) ? 24f : 40f;
    }

    static void DrawRowContent(Rect body, string title, string description, Texture2D icon)
    {
        BuildStyles();

        const float iconSize = 20f;
        float textOffset = icon ? iconSize + 6f : 0f;

        if (icon)
        {
            Rect iconRect = new Rect(body.x + 8, body.y + (body.height - iconSize) * 0.5f, iconSize, iconSize);
            GUI.DrawTexture(iconRect, icon, ScaleMode.ScaleToFit);
        }

        bool hasDescription = !string.IsNullOrEmpty(description);
        Rect titleRect;

        if (hasDescription)
        {
            titleRect = new Rect(body.x + 8 + textOffset, body.y + 3, body.width - 12 - textOffset, 16);
            Rect descRect = new Rect(body.x + 8 + textOffset, body.y + 19, body.width - 12 - textOffset, body.height - 21);
            GUI.Label(descRect, description, descStyle);
        }
        else
        {
            titleRect = new Rect(body.x + 8 + textOffset, body.y, body.width - 12 - textOffset, body.height);
        }

        titleStyle.alignment = hasDescription ? TextAnchor.UpperLeft : TextAnchor.MiddleLeft;
        GUI.Label(titleRect, title, titleStyle);
    }

    public static void DrawRowPreview(Rect body, string title, string description, Texture2D icon, bool openable)
    {
        BuildStyles();

        if (Event.current.type == EventType.Repaint)
        {
            if (openable)
                rowStyle.Draw(body, GUIContent.none, false, false, false, false);
            else
                EditorGUI.DrawRect(body, EditorGUIUtility.isProSkin
                    ? new Color(0f, 0f, 0f, 0.12f)
                    : new Color(0f, 0f, 0f, 0.05f));
        }

        DrawRowContent(body, title, description, icon);
    }

    bool HandleRowInput(SceneSidebarData.Entry entry, List<SceneSidebarData.Entry> parent, Rect row, Rect chevron, Rect poiButtonRect, Rect body, bool hasChildren, bool hasPois, bool openable)
    {
        Event e = Event.current;
        bool clicked = false;

        switch (e.type)
        {
            case EventType.ContextClick:
                if (row.Contains(e.mousePosition))
                {
                    ShowEntryMenu(entry, parent);
                    e.Use();
                }
                break;

            case EventType.MouseDown:
                {
                    bool overChevron = hasChildren && chevron.Contains(e.mousePosition);
                    bool overPoiButton = hasPois && poiButtonRect.Contains(e.mousePosition);

                    if (row.Contains(e.mousePosition) && !overChevron && !overPoiButton)
                    {
                        if (e.button == 0)
                        {
                            dragCandidate = entry;
                            dragStartMousePos = e.mousePosition;
                            e.Use();
                        }
                        else if (e.button == 1)
                        {
                            ShowEntryMenu(entry, parent);
                            e.Use();
                        }
                    }
                    break;
                }

            case EventType.MouseDrag:
                if (dragCandidate == entry
                    && !dragActive
                    && (e.mousePosition - dragStartMousePos).sqrMagnitude > 16f)
                {
                    dragActive = true;

                    DragAndDrop.PrepareStartDrag();
                    DragAndDrop.objectReferences = new UnityEngine.Object[0];
                    DragAndDrop.SetGenericData(dragKey, entry);
                    DragAndDrop.StartDrag(entry.GetTitle());

                    GUIUtility.hotControl = 0;
                    e.Use();
                }
                break;

            case EventType.MouseUp:
                if (dragCandidate == entry)
                {
                    bool wasDragging = dragActive;
                    dragCandidate = null;
                    dragActive = false;

                    // only a "click" if we never crossed the drag threshold
                    if (!wasDragging && openable && body.Contains(e.mousePosition))
                    {
                        clicked = true;
                        e.Use();
                    }
                }
                break;

            case EventType.DragUpdated:
            case EventType.DragPerform:
                {
                    var dragged = DragAndDrop.GetGenericData(dragKey) as SceneSidebarData.Entry;

                    if (dragged != null && row.Contains(e.mousePosition) && dragged != entry && !ContainsEntry(dragged, entry))
                    {
                        DragAndDrop.visualMode = DragAndDropVisualMode.Move;

                        float t = (e.mousePosition.y - row.y) / row.height;
                        DropZone zone = t < 0.25f ? DropZone.Before : (t > 0.75f ? DropZone.After : DropZone.Into);

                        if (e.type == EventType.DragPerform)
                        {
                            DragAndDrop.AcceptDrag();
                            DragAndDrop.SetGenericData(dragKey, null);
                            dropTarget = null;
                            dragCandidate = null;
                            dragActive = false;

                            var target = entry;
                            var targetParent = parent;
                            pending = () => MoveEntry(dragged, target, targetParent, zone);
                        }
                        else if (dropTarget != entry || dropZone != zone)
                        {
                            dropTarget = entry;
                            dropZone = zone;
                            Repaint();
                        }

                        e.Use();
                    }
                    break;
                }
        }

        return clicked;
    }

    static void DrawDropIndicator(Rect row, DropZone zone)
    {
        Color color = new Color(0.30f, 0.60f, 1f, 0.9f);

        if (zone == DropZone.Into)
            EditorGUI.DrawRect(row, new Color(0.30f, 0.60f, 1f, 0.20f));
        else if (zone == DropZone.Before)
            EditorGUI.DrawRect(new Rect(row.x, row.y - 1, row.width, 2), color);
        else
            EditorGUI.DrawRect(new Rect(row.x, row.yMax - 1, row.width, 2), color);
    }

    void MoveEntry(SceneSidebarData.Entry dragged, SceneSidebarData.Entry target, List<SceneSidebarData.Entry> targetParent, DropZone zone)
    {
        Undo.RecordObject(data, "Move Scene Entry");

        RemoveEntry(data.entries, dragged);

        if (zone == DropZone.Into)
        {
            if (target.children == null) target.children = new List<SceneSidebarData.Entry>();

            target.children.Add(dragged);
            expanded.Add(target);
        }
        else
        {
            int index = targetParent.IndexOf(target);

            if (index < 0) targetParent.Add(dragged);
            else targetParent.Insert(zone == DropZone.Before ? index : index + 1, dragged);
        }

        expandedDirty = true;
        EditorUtility.SetDirty(data);
    }

    void ShowEntryMenu(SceneSidebarData.Entry entry, List<SceneSidebarData.Entry> parent)
    {
        var menu = new GenericMenu();

        if (entry.scene && entry.pois != null && entry.pois.Count > 0)
        {
            string[] labels = PoiLabels(entry.pois);

            for (int i = 0; i < entry.pois.Count; i++)
            {
                var poi = entry.pois[i];
                if (poi == null) continue;

                var capturedPoi = poi;
                menu.AddItem(new GUIContent($"Go to/{labels[i]}"), false, () => RequestGoToPoi(entry.scene, capturedPoi));
            }
        }
        else
        {
            menu.AddDisabledItem(new GUIContent("Go to"));
        }

        menu.AddSeparator("");

        menu.AddItem(new GUIContent("Edit Entry"), false, () =>
            SceneSidebarEntryPrompt.Prompt("Edit Entry", entry, (title, description, icon, scene) =>
                ApplyEntryEdit(entry, title, description, icon, scene)));

        menu.AddSeparator("");

        menu.AddItem(new GUIContent("Add Child"), false, () =>
            SceneSidebarEntryPrompt.Prompt("New Entry", new SceneSidebarData.Entry(), (title, description, icon, scene) =>
                AddChild(entry, MakeEntry(title, description, icon, scene))));

        menu.AddItem(new GUIContent("Add Sibling"), false, () =>
            SceneSidebarEntryPrompt.Prompt("New Entry", new SceneSidebarData.Entry(), (title, description, icon, scene) =>
                AddSibling(parent, entry, MakeEntry(title, description, icon, scene))));

        SceneAsset active = ActiveSceneAsset();

        if (active)
        {
            menu.AddItem(new GUIContent("Add Child (Current Scene)"), false, () => AddChild(entry, NewEntry(active)));
            menu.AddItem(new GUIContent("Add Sibling (Current Scene)"), false, () => AddSibling(parent, entry, NewEntry(active)));
        }
        else
        {
            menu.AddDisabledItem(new GUIContent("Add Child (Current Scene)"));
            menu.AddDisabledItem(new GUIContent("Add Sibling (Current Scene)"));
        }

        menu.AddSeparator("");

        if (IsCurrentScene(entry.scene))
            menu.AddItem(new GUIContent("Add POI From Scene View"), false, () => CapturePoi(data, entry));
        else
            menu.AddDisabledItem(new GUIContent("Add POI From Scene View"));

        if (entry.scene)
            menu.AddItem(new GUIContent("Ping Scene Asset"), false, () => EditorGUIUtility.PingObject(entry.scene));
        else
            menu.AddDisabledItem(new GUIContent("Ping Scene Asset"));

        menu.AddSeparator("");
        menu.AddItem(new GUIContent("Remove"), false, () => RemoveWithUndo(entry));

        menu.ShowAsContext();
    }

    void ApplyEntryEdit(SceneSidebarData.Entry entry, string title, string description, Texture2D icon, SceneAsset scene)
    {
        Undo.RecordObject(data, "Edit Scene Entry");

        entry.title = title;
        entry.description = description;
        entry.icon = icon;
        entry.scene = scene;

        EditorUtility.SetDirty(data);
        Repaint();
    }

    static SceneAsset ActiveSceneAsset()
    {
        string path = SceneManager.GetActiveScene().path;
        if (string.IsNullOrEmpty(path)) return null;

        return AssetDatabase.LoadAssetAtPath<SceneAsset>(path);
    }

    static SceneSidebarData.Entry NewEntry(SceneAsset scene)
    {
        return new SceneSidebarData.Entry
        {
            title = scene ? "" : "New Entry", // an empty title falls back to the scene name
            scene = scene
        };
    }

    static SceneSidebarData.Entry MakeEntry(string title, string description, Texture2D icon, SceneAsset scene)
    {
        return new SceneSidebarData.Entry
        {
            title = title,
            description = description,
            icon = icon,
            scene = scene
        };
    }

    void AddRoot(SceneSidebarData.Entry entry)
    {
        Undo.RecordObject(data, "Add Scene Entry");

        if (data.entries == null) data.entries = new List<SceneSidebarData.Entry>();

        data.entries.Add(entry);

        expandedDirty = true;
        EditorUtility.SetDirty(data);
        Repaint();
    }

    void AddChild(SceneSidebarData.Entry entry, SceneSidebarData.Entry child)
    {
        Undo.RecordObject(data, "Add Scene Entry");

        if (entry.children == null) entry.children = new List<SceneSidebarData.Entry>();

        entry.children.Add(child);
        expanded.Add(entry);
        expandedDirty = true;

        EditorUtility.SetDirty(data);
        Repaint();
    }

    void AddSibling(List<SceneSidebarData.Entry> parent, SceneSidebarData.Entry after, SceneSidebarData.Entry sibling)
    {
        Undo.RecordObject(data, "Add Scene Entry");

        int index = parent.IndexOf(after);

        if (index < 0) parent.Add(sibling);
        else parent.Insert(index + 1, sibling);

        expandedDirty = true;
        EditorUtility.SetDirty(data);
        Repaint();
    }

    void RemoveWithUndo(SceneSidebarData.Entry entry)
    {
        Undo.RecordObject(data, "Remove Scene Entry");

        RemoveEntry(data.entries, entry);
        expanded.Remove(entry);
        expandedDirty = true;

        EditorUtility.SetDirty(data);
        Repaint();
    }

    static bool RemoveEntry(List<SceneSidebarData.Entry> list, SceneSidebarData.Entry entry)
    {
        if (list == null) return false;
        if (list.Remove(entry)) return true;

        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] != null && RemoveEntry(list[i].children, entry)) return true;
        }

        return false;
    }

    static bool ContainsEntry(SceneSidebarData.Entry entry, SceneSidebarData.Entry candidate)
    {
        if (entry.children == null) return false;

        for (int i = 0; i < entry.children.Count; i++)
        {
            var child = entry.children[i];
            if (child == null) continue;

            if (child == candidate || ContainsEntry(child, candidate)) return true;
        }

        return false;
    }

    void ShowPoiMenu(Rect anchor, SceneAsset scene, List<SceneSidebarData.Poi> pois)
    {
        var menu = new GenericMenu();
        string[] labels = PoiLabels(pois);

        for (int i = 0; i < pois.Count; i++)
        {
            var poi = pois[i];
            if (poi == null) continue;

            var capturedPoi = poi;
            menu.AddItem(new GUIContent(labels[i]), false, () => RequestGoToPoi(scene, capturedPoi));
        }

        menu.DropDown(anchor);
    }

    static string[] PoiLabels(List<SceneSidebarData.Poi> pois)
    {
        var labels = new string[pois.Count];
        var numbers = new Dictionary<string, int>();
        int next = 1;

        for (int i = 0; i < pois.Count; i++)
        {
            var poi = pois[i];
            if (poi == null) continue;

            string name = string.IsNullOrEmpty(poi.name) ? $"POI {i + 1}" : poi.name;

            int slash = name.IndexOf('/');
            string root = slash < 0 ? name : name.Substring(0, slash);
            string rest = slash < 0 ? "" : name.Substring(slash);

            if (!numbers.TryGetValue(root, out int number))
            {
                number = next++;
                numbers[root] = number;
            }

            labels[i] = $"{number}.    {root}{rest}";
        }

        return labels;
    }

    bool HasVisibleChildren(SceneSidebarData.Entry entry, bool matched)
    {
        if (entry.children == null) return false;

        for (int i = 0; i < entry.children.Count; i++)
        {
            var child = entry.children[i];
            if (child == null) continue;

            if (matched || Matches(child) || HasMatchingDescendant(child)) return true;
        }

        return false;
    }

    bool HasMatchingDescendant(SceneSidebarData.Entry entry)
    {
        if (entry.children == null) return false;

        for (int i = 0; i < entry.children.Count; i++)
        {
            var child = entry.children[i];
            if (child == null) continue;

            if (Matches(child) || HasMatchingDescendant(child)) return true;
        }

        return false;
    }

    bool Matches(SceneSidebarData.Entry entry)
    {
        if (!searching) return true;

        string needle = search.ToLowerInvariant();
        string title = entry.GetTitle();

        if (!string.IsNullOrEmpty(title) && title.ToLowerInvariant().Contains(needle)) return true;
        if (!string.IsNullOrEmpty(entry.description) && entry.description.ToLowerInvariant().Contains(needle)) return true;

        return false;
    }

    bool IsCurrentScene(SceneAsset scene)
    {
        if (!scene) return false;
        return AssetDatabase.GetAssetPath(scene) == SceneManager.GetActiveScene().path;
    }

    void RequestOpen(SceneAsset scene, List<SceneSidebarData.Poi> pois)
    {
        if (!scene) return;

        string path = AssetDatabase.GetAssetPath(scene);
        SceneSidebarData.Poi firstPoi = (pois != null && pois.Count > 0) ? pois[0] : null;

        EditorApplication.delayCall += () =>
        {
            if (!EnsureSceneOpen(path, out bool alreadyOpen)) return;

            if (firstPoi != null)
                PlaceSceneCamera(firstPoi, !alreadyOpen);

            if (this) Repaint();
        };
    }

    void RequestGoToPoi(SceneAsset scene, SceneSidebarData.Poi poi)
    {
        if (!scene || poi == null) return;

        string path = AssetDatabase.GetAssetPath(scene);

        EditorApplication.delayCall += () =>
        {
            if (!EnsureSceneOpen(path, out bool alreadyOpen)) return;

            PlaceSceneCamera(poi, !alreadyOpen);

            if (this) Repaint();
        };
    }

    static bool EnsureSceneOpen(string path, out bool alreadyOpen)
    {
        Scene target = SceneManager.GetSceneByPath(path);

        if (target.IsValid() && target.isLoaded)
        {
            if (SceneManager.GetActiveScene() != target)
                SceneManager.SetActiveScene(target);

            alreadyOpen = true;
            return true;
        }

        alreadyOpen = false;

        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;

        EditorSceneManager.OpenScene(path, OpenSceneMode.Single);
        return true;
    }

    [Shortcut("Scene Sidebar/Add POI From Scene View", KeyCode.P, ShortcutModifiers.Alt | ShortcutModifiers.Shift)]
    static void AddPoiFromSceneView()
    {
        SceneSidebarData asset = FindData();

        if (!asset)
        {
            Debug.LogWarning("Scene Sidebar: no Scene Sidebar Data asset found.");
            return;
        }

        Scene active = SceneManager.GetActiveScene();
        SceneSidebarData.Entry entry = FindEntry(asset.entries, active.path);

        if (entry == null)
        {
            Debug.LogWarning($"Scene Sidebar: \"{active.name}\" is not in {asset.name}.", asset);
            return;
        }

        CapturePoi(asset, entry);
    }

    static void CapturePoi(SceneSidebarData asset, SceneSidebarData.Entry entry)
    {
        SceneView view = SceneView.lastActiveSceneView;

        if (view == null || view.camera == null)
        {
            Debug.LogWarning("Scene Sidebar: no active Scene view to capture from.");
            return;
        }

        var poi = SceneSidebarData.Poi.FromSceneView(view);

        SceneSidebarPrompt.Prompt("New POI", "", "Add", name => AddPoi(asset, entry, poi, name));
    }

    static void AddPoi(SceneSidebarData asset, SceneSidebarData.Entry entry, SceneSidebarData.Poi poi, string name)
    {
        if (!asset || entry == null) return;

        poi.name = string.IsNullOrWhiteSpace(name) ? "Default" : name;

        Undo.RecordObject(asset, "Add POI");

        if (entry.pois == null) entry.pois = new List<SceneSidebarData.Poi>();

        entry.pois.Add(poi);
        EditorUtility.SetDirty(asset);

        foreach (var window in Resources.FindObjectsOfTypeAll<SceneSidebarWindow>())
            window.Repaint();

        Debug.Log($"Scene Sidebar: added \"{poi.name}\" to \"{entry.GetTitle()}\".", asset);
    }

    static SceneSidebarData.Entry FindEntry(List<SceneSidebarData.Entry> list, string scenePath)
    {
        if (list == null || string.IsNullOrEmpty(scenePath)) return null;

        for (int i = 0; i < list.Count; i++)
        {
            var entry = list[i];
            if (entry == null) continue;

            if (entry.scene && AssetDatabase.GetAssetPath(entry.scene) == scenePath) return entry;

            var match = FindEntry(entry.children, scenePath);
            if (match != null) return match;
        }

        return null;
    }

    static void PlaceSceneCamera(SceneSidebarData.Poi poi, bool instant = false)
    {
        SceneView view = SceneView.lastActiveSceneView;
        if (view == null) return;

        bool hasFraming = poi.size > 0f;
        float size = hasFraming ? poi.size : view.size;
        bool orthographic = hasFraming ? poi.orthographic : view.orthographic;

        if (hasFraming) view.in2DMode = poi.in2DMode;

        Quaternion rotation = Quaternion.Euler(poi.eulerAngles);
        Vector3 pivot;

        if (orthographic)
        {
            pivot = poi.position;
        }
        else
        {
            view.LookAt(view.pivot, view.rotation, size, false, true);
            pivot = poi.position + rotation * new Vector3(0f, 0f, view.cameraDistance);
        }

        view.LookAt(pivot, rotation, size, orthographic, instant);
        view.Repaint();
    }
}