# LazyDude

Gameplay systems and editor tools for action games in Unity 6000.7 or newer.

## Install

Copy this folder to `Packages/com.lazydude.framework` of a project, or add it in the Package Manager window with
**Install package from disk** and pick its `package.json`.

Scripts that are not in an assembly definition can use every module at once. A script inside your own assembly
definition needs a reference to the modules it uses, for example `LazyDude.Tags`.

## Modules

| Assembly | What it is for |
|---|---|
| `LazyDude.Core` | Interpolation, angles and poses, shared by the other modules |
| `LazyDude.Tags` | Gameplay tags: names in levels, containers, queries, counted tags and a project-wide list |
