# Unity-Scene-List-Sidebar

A dockable editor window that turns your scenes into a navigable sidebar like a documentation site's table of contents, but for your project. Entries are grouped into a tree, each with a title, a short description and an optional icon, and clicking one opens that scene. Each entry can also store **points of interest**, saved Scene view camera positions you can jump straight to.

Everything is driven by a ScriptableObject you author yourself, so the list is curated and ordered the way your project actually works and not an alphabetical dump of every `.unity` file (that wouldn't be very useful, would it).

---

## Features

**Navigation**

- Tree of entries with expandable children, nested to any practical depth.
- Click a row to open its scene. Prompts to save modified scenes first; if the scene is already open it just becomes the active one instead of reloading.
- The row for the currently active scene is highlighted.
- Search box filters by title and description, matching parent or child, and auto-expands results.

**Points of interest**

- Store named camera viewpoints per entry (position, rotation, zoom, and orthographic / 2D state).
- Jump to one from the camera button on the row, or from the `Go to` submenu in the right-click menu. Opening the scene first if needed.
- Capture the current Scene view as a POI with **Alt+Shift+P**, or from the entry's right-click menu, or with the _Capture From Scene View_ button in the inspector.
- Name POIs with `/` to nest them into submenus like `Area 1/Subarea 1` and `Area 1/Subarea 2`, so those end up grouping under one `Area 1` folder.

**Authoring, without leaving the window**

- `+` in the toolbar adds a root entry.
- Right-click any row: add a child or sibling, edit it, add a POI, ping the scene asset, or remove it.
- _Add Child / Sibling (Current Scene)_ creates an entry pointing at whatever scene is open.
- The add/edit dialog sets title, description, scene and/or icon, with a live preview of the row as it will appear in the list!
- Drag rows to reorder or reparent. Drop on the upper or lower quarter of a row to place it before or after, or on the middle to make it a child.
- Every change is undoable (trust me most addons don't even try to do this).
- Alternatively, you can do all of this from the SceneSidebarAsset Scriptable Object, but becomes cumbersome with a few nesting layers.

---

## Requirements

- Unity **2020.3** or newer (should work on older versions, but not tested. If it does, let me know so I can update this).

## Installation

Copy the contents of `Scripts/Editor` into your project at the same path:

```
Assets/Scripts/Editor/
```

Any folder named `Editor` works, that placement is what keeps the code out of builds.

---

## Usage

### 1. Create the data asset

Either use **Assets > Create > Scenes > Scene Sidebar Data**, or open the window and press **Create Scene Sidebar Data**.

### 2. Open the window

**Window > Scene Sidebar**. It finds the data asset automatically and remembers which one you picked. Dock it to the left or right edge. It's designed to read well from a tab in your Hierarchy window.

### 3. Build your list

Press `+` in the toolbar to add your first entry, then right-click rows to grow the tree. A useful shape is one entry per world or area, with its sub-areas as children:

```
▾ Main Hub          Description 1
    Start Area      Description 2
    Bonus Area      Description 3
▸ World 1           Night city
  Title Screen      Main menu
```

An entry with **no scene assigned** becomes a plain folder header which is useful for grouping. An entry with a scene is clickable.

Leaving the **title** blank makes the row display the scene's name, so it follows along if you rename the scene later.

### 4. Add points of interest

Frame something in the Scene view, then press **Alt+Shift+P** and give it a name. The POI is added to whichever entry points at the currently active scene.

A camera button appears on any row that has POIs, so click it to see the list, or use `Go to` in the right-click menu. Selecting one opens the scene if needed and restores the exact viewpoint, including zoom level and projection.

The keyboard shortcut is rebindable under **Edit > Shortcuts > Scene Sidebar**.

---

## Notes and limitations

- **Single-scene flow.** Opening an entry whose scene isn't loaded uses `OpenSceneMode.Single`, replacing everything currently open. Scenes that are already loaded are made active rather than reopened, so existing multi-scene setups aren't disturbed by navigating within them, but there's no way to open a scene additively from the sidebar.
- **Nesting depth.** Unity's serializer caps self-referencing classes at 7 levels. Far beyond anything a sidebar needs, but that's the ceiling.
- **Missing scenes.** If a scene asset is deleted, its row silently becomes a folder header rather than reporting the broken reference.
- The data asset is editor-only by design. Don't reference it from runtime code.

---

## Changelog

### 1.1

- Expanded entries now save their state in order to not reset on script recompiles (using `SessionState`, resets on editor close).

### 1.0

- Initial release.

---

## License

See [LICENSE](LICENSE).
