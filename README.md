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
| `LazyDude.Abilities` | Attributes, gameplay effects, abilities, cues: what a character is, what happens to it and what it can do |
| `LazyDude.Debugging` | Gameplay Debugger: what every character is doing, over the game (F1) or in a window |

## Abilities in five steps

1. Derive a class from `AttributeSet`, mark it `[Serializable]` and give it `AttributeValue` fields such as health.
2. Add an `AbilitySystemComponent` to the character and add your set to it.
3. Create effects (**Create > LazyDude > Gameplay Effect**), for example "for 5 s, every 1 s: health - 2".
   Apply one with `target.ApplyToSelf(source.MakeSpec(effect))`.
4. Derive a class from `GameplayAbility`, override `OnActivate`, and call `End` when it is over. Tags, cost and
   cooldown are settings of its asset. Start it with `TryActivate` or give it a button and call `PressInput`.
5. Create a cue library (**Create > LazyDude > Gameplay Cue Library**) for the sounds and visuals of the effects.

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
