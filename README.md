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
| `LazyDude.Core` | Interpolation, angles and poses; `ActorClock` and `WorldClock` for hit stops and slow motion; `OneShot` for pooled sounds and effects |
| `LazyDude.Tags` | Gameplay tags: names in levels, containers, queries, counted tags and a project-wide list |
| `LazyDude.Animation` | Montages with notifies, root motion with motion warping, foot-synced locomotion, distance-matched stops and turns, pose inertialization, orientation warping, foot placement |
| `LazyDude.Gameplay` | Messages by tag, chooser tables (pick an asset by conditions), surface types of colliders and terrain |
| `LazyDude.Abilities` | Attributes, gameplay effects, abilities, cues: what a character is, what happens to it and what it can do |
| `LazyDude.AI` | State trees with an editor, perception (sight, hearing, damage, closeness), environment queries, smart objects, path following |
| `LazyDude.Debugging` | Gameplay Debugger: what every character is doing, over the game (F1) or in a window. Cheats: F4 |

## Abilities in five steps

1. Derive a class from `AttributeSet`, mark it `[Serializable]` and give it `AttributeValue` fields such as health.
2. Add an `AbilitySystemComponent` to the character and add your set to it.
3. Create effects (**Create > LazyDude > Gameplay Effect**), for example "for 5 s, every 1 s: health - 2".
   Apply one with `target.ApplyToSelf(source.MakeSpec(effect))`.
4. Derive a class from `GameplayAbility`, override `OnActivate`, and call `End` when it is over. Tags, cost and
   cooldown are settings of its asset. Start it with `TryActivate` or give it a button and call `PressInput`.
5. Create a cue library (**Create > LazyDude > Gameplay Cue Library**) for the sounds and visuals of the effects.

## An AI in five steps

1. Add `Perception` to the AI, and `PerceptionTarget` to everybody it should notice.
2. Implement `IAgent` in the script of the AI: whom it is after, its `PathFollower` and the point it looks at.
   Implement `IPathMover` in the script that moves the character.
3. Create a state tree (**Create > LazyDude > State Tree**) and double-click it. A state has conditions (when it is
   entered), tasks (what it does) and transitions (how it goes on). Write your own by deriving from `StateCondition`
   and `StateTask`.
4. Add a `StateTreeRunner` with the tree. In Play Mode the window lights up the active states of the selected AI.
5. For "which place is best" create an environment query (**Create > LazyDude > Environment Query**); for benches and
   fires add a `SmartObject`. Both have a ready task: Move and Use Smart Object.

## Tools for every day

- **Play From Here**: the button in the Scene view, or Alt+Shift+P. The object with the `Player` tag starts where you
  look; implement `ITeleportable` in it to bring its camera along.
- **Cheats**: put `[Cheat("No Death")]` on a static property or method. F4 lists the cheats in the game, and so does
  **Tools > LazyDude > Cheats**. A `CheatSpawner` in the scene adds a spawn cheat for each of its prefabs.
- **Data Validation** (**Tools > LazyDude > Data Validation**) finds missing references, empty `[Required]` fields and
  broken data. Add checks with `IValidated` or a `ValidationRule`. For a build server:
  `-executeMethod LazyDude.EditorTools.DataValidation.RunFromCommandLine`, which exits with 1 when something is wrong.
- **Compare in a Table**: right-click an asset to edit all assets of its kind side by side.
- **Chooser** (**Create > LazyDude > Chooser**): the first row whose conditions fit gives the result. Try values in its
  Inspector; while the game runs, the row it chose lights up.
- **Surface Library** (**Create > LazyDude > Surface Library**): says which physics materials and terrain layers are
  earth, stone or wood. A cue library with a surface library can hold one sound per surface.
- **Messages**: `GameplayMessages.Send(tag, message)` reaches everyone who called `GameplayMessages.Listen`.

## Animation in five steps

1. Add `AnimatorGraph` and `MotionWarping` next to the Animator, and `MontagePlayer` to the character. Implement
   `IRootMotionReceiver` in the script that moves the character.
2. Create an Animation Database (**Create > LazyDude > Animation Database**) and bring in clips with
   **Tools > LazyDude > Animation Import**.
3. Create a montage (**Create > LazyDude > Montage**) and double-click it to add sections and events.
4. Call `montages.Play(montage, "Section")` and `montages.Tick(Time.deltaTime)` once per frame.
5. For your own events derive from `AnimNotify` or `AnimNotifyState`; they show up in the Montage Editor.

While the game runs, `AnimatorGraph` takes the Animator Controller over: play states and set parameters through
`AnimatorGraph.Controller` instead of the Animator.
