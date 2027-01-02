# LazyDude

Gameplay systems and editor tools for action games in Unity 6000.7 or newer.

## Install

In the Package Manager window press **+**, choose **Install package from git URL** and enter:

```
https://github.com/naymyomhan/Lazy-Dude-Unity.git?path=/Packages/com.lazydude.framework#v0.54.1
```

The end of the address is the version; write a newer one there to update.

Scripts that are not in an assembly definition can use every module at once. A script inside your own assembly
definition needs a reference to the modules it uses, for example `LazyDude.Tags`.

## Modules

| Assembly | What it is for |
|---|---|
| `LazyDude.Core` | Interpolation, angles and poses; wire capsules; `ActorClock` and `WorldClock` for hit stops and slow motion; `OneShot` for pooled sounds and effects |
| `LazyDude.Tags` | Gameplay tags: names in levels, containers, queries, counted tags and a project-wide list |
| `LazyDude.Animation` | Montages with notifies, root motion with motion warping, foot-synced locomotion, distance-matched stops and turns, pose inertialization, orientation warping, foot placement; hands and feet that reach an exact place, ladders; paired animations, look at, hit reactions, ragdolls |
| `LazyDude.Gameplay` | Messages by tag, chooser tables (pick an asset by conditions), surface types of colliders and terrain, projectiles, camera shake, gamepad rumble |
| `LazyDude.Abilities` | Attributes, gameplay effects, abilities, cues: what a character is, what happens to it and what it can do; things in the world that it can use |
| `LazyDude.AI` | State trees with an editor, perception (sight, hearing, damage, closeness, and how sure it is), environment queries, smart objects, path following, turns and places for several who fight one target |
| `LazyDude.Debugging` | Gameplay Debugger: what every character is doing, over the game (F1) or in a window. Rewind: go back through the last seconds. Cheats: F4 |
| `LazyDude.Saving` | Save games: slots, objects that remember their state, upgrades of old saves, files that survive a crash |

## Abilities in five steps

1. Derive a class from `AttributeSet`, mark it `[Serializable]` and give it `AttributeValue` fields such as health.
2. Add an `AbilitySystemComponent` to the character and add your set to it.
3. Create effects (**Create > LazyDude > Gameplay Effect**), for example "for 5 s, every 1 s: health - 2".
   Apply one with `target.ApplyToSelf(source.MakeSpec(effect))`.
4. Derive a class from `GameplayAbility`, override `OnActivate`, and call `End` when it is over. Tags, cost and
   cooldown are settings of its asset. Start it with `TryActivate` or give it a button and call `PressInput`.
5. Create a cue library (**Create > LazyDude > Gameplay Cue Library**) for the sounds and visuals of the effects.

## Something in the world to use

A door, a lever, a place to rest: the thing only sends an event, and an ability of whoever uses it does the rest.

1. Add `Interactable` to it: what the player reads, the event it sends, from how near it can be used, who may use it (by
   tags) and what the player reads when he may not.
2. Give the character an ability with that event among its **Triggers**. The thing is `TriggerEvent.data`.
3. `Interactable.FindFor(abilities)` is the nearest one that could be used now, for the words on the screen;
   `thing.Use(abilities)` uses it, and says no when it is not allowed (`thing.Refusal`).

`thing.Lock("It does not open")` closes it for everybody until `thing.Unlock()`, for example a door that somebody guards.

## An AI in five steps

1. Add `Perception` to the AI, and `PerceptionTarget` to everybody it should notice. For a game in which one can sneak past it,
   switch on **Gradual**: then it becomes sure little by little, and the tasks Look Where Noticed and Search Around show it.
   Where one can hide, `HidingPlaces.Around(feet)` says, from `Concealment` boxes and whatever else joins it, such as grass.
2. Implement `IAgent` in the script of the AI: whom it is after, its `PathFollower` and the point it looks at.
   Implement `IPathMover` in the script that moves the character, and `ILinkCrosser` beside it when it can go over
   NavMesh links: the follower stops at a link and hands it over, for example to an ability that jumps down.
3. Create a state tree (**Create > LazyDude > State Tree**) and double-click it. A state has conditions (when it is
   entered), tasks (what it does) and transitions (how it goes on). Write your own by deriving from `StateCondition`
   and `StateTask`.
4. Add a `StateTreeRunner` with the tree. In Play Mode the window lights up the active states of the selected AI.
5. For "which place is best" create an environment query (**Create > LazyDude > Environment Query**); for benches and
   fires add a `SmartObject`. Both have a ready task: Move and Use Smart Object.

## A way to fight in four steps

A `Moveset` is a table of what a character does in a fight: at which distance it chooses which move, and how often.

1. Implement `IFighter` in the script of the AI, instead of `IAgent`: also how much room is between it and its target, whether
   something keeps it busy, how fast it walks, and its `Moveset`.
2. Put a `MovesetTask` into the state of the tree in which it fights. One tree serves every kind of character.
3. Create a moveset (**Create > LazyDude > Moveset**) and double-click it. **Moves** are what it knows: tasks of a state tree,
   such as Approach Target, Walk Around, Back Off or Activate Ability. A walk around can be told its **Side**,
   also to go on to where the character went before. **Situations** are asked from top to bottom, and the
   first one that fits draws a move by its weights. A situation is a ruler: drag its edges, and drag between two moves to
   shift the per cent. It can also wait for an event, such as a target that drinks, or follow a move, such as an attack or a
   hop back. With **Even While Busy** it also hears what happens while the character is busy, such as a hit that makes it
   reel, and answers afterwards; with **Breaks Free** it does not even wait until that is over. **More Each Time** lets it
   answer sooner to what happens again and again, and **Forgets After** says for how long it remembers.
   Take away the check mark of a situation to switch it off: it keeps what it says, but the next one is asked instead.
4. For the next kind of character create another one and set **Based On**: it only holds what is different. In Play Mode the
   window shows for the selected AI what it chose, from what, and what spoke against the rest.

A fight can have **phases**. **+ Phase** on the left makes the next one: **When** it comes, for example once health is below
60 %, the move that it **Begins With**, such as a roar, and a moveset that holds what is different from then on. It waits until
the character is free, never comes in the middle of an attack, and there is no way back in the same fight. When the fight is
over for good, for example because the character went home, call `StateTreeInstance.ForgetFight()`.
The chip **Phase 1** holds the move with which every fight begins, if it has one.

The map at the top of the window shows the moveset from above: drag the target to see what is chosen there. Beside it a move is
played with the character that does it. What your characters hold and play for moves that are no attacks, tell it once with a
class that derives from `MoveFilms`, in an editor assembly.

The moves of a fight are ready too. Each asks the script of the AI through one interface, so implement only what your
characters do:

| Move | Asks |
|---|---|
| **Attack**, with the combo that may follow; the condition **Gets Turn** | `IAttacker` |
| **Hop** around the target | `IHopper` |
| **Guard**, and the task **Hold Guard** beside another move | `IGuarder` |
| **Await Opening**; the condition **Bides Its Time** | `IPatient`, with a `Patience` |
| **Parry**, **Catch Breath**, **Power Up** | an ability with `IParryAbility`, `ICatchBreathAbility` or `IPowerUpAbility` |

Attacks derive from `AttackAsset`, which knows the montage, the section and how it reaches its target; add the damage and what
else your game needs. For what a blade, a fist or a foot touches, implement `IHitOwner` on the character, call `HitSweeps.Tick`
once per frame after the animation, and put **Weapon Trace** or **Body Trace** windows into the montage. What a touch does is
decided by your `ISweepHandler`.

An attack of another kind implements `IMoveTask`: whether anything speaks against it now, and from when on nothing cuts it short.
Give it a `RunUp` and a `WalkPace` for the way up to the target: the first says how often it runs there, from how far away and
how fast, the second how it walks when it does not. Let only what strikes run, and the player can read it from the speed. With
**Loses Patience** a walk becomes a run when the target keeps away, so that nobody is safe by just backing off.

## Several against one

When several fight one target, put `AttackTokens` and `CrowdRing` on that target, both with one Crowd Settings asset
(**Create > LazyDude > Crowd Settings**). `AttackTokens.Join` gives an attacker its `AttackTurn`: `Ask` every frame, `Strike`
when an attack begins, `Release` when it is over. After `CrowdRing.Join` its circling tasks keep to their own place, and
`PathFollower.Detour` with `CrowdRing.WayPast` lets it walk past the others.

Outside of a fight, on patrol or on the way home, `PathFollower.Bystanders` does the same with anybody: add a `Bystander` for
everyone who may stand in the way. When there is no way past, the walk fails and `HeldUpBy` says who it was.

## All data of one thing on one page

An enemy is a prefab, some assets and a dozen attacks. The **Data Catalog** shows them on one page. Say in an editor script
what belongs to it; the class is found by itself:

```csharp
class EnemyCatalog : DataCatalog<Enemy>          // a component on the root of a prefab, or a kind of asset
{
    protected override void Describe(CatalogPage page, Enemy enemy)
    {
        page.Card("Body", enemy.stats, "health", "speed");               // some fields of an asset
        page.Card("Guard", enemy.guard);                                 // all of an asset
        var attacks = MovesetEdit.Uses<Attack>(enemy.moveset);           // each attack, with the moves that use it
        page.Table("Attacks", attacks.Keys).Fields("power", "stagger")   // edited side by side
            .Text("Damage", a => $"{enemy.strength * a.power:0}")        // worked out, only read
            .Button("Montage", "", a => MontageWindow.Open(a.montage))
            .New(new Attacks(), enemy.moveset);                      // makes new ones from clips, see below
        page.Moveset("Behaviour", enemy.moveset)                         // what it does when, to switch on and off and to change
            .With("Its guard held", enemy.guard, "chance");              // a field that belongs to one of its answers
    }

    protected override void DescribeAll(CatalogPage page, IReadOnlyList<Enemy> enemies)
    {
        page.Answers("What They Answer", enemies, e => e.moveset);       // each enemy against everything that can happen
        page.Table("Bodies", enemies.Select(e => e.stats)).Fields("health", "speed");
    }
}
```

At the top of the page is a map of all files that the enemy is made of: what each is for, which leads to it, and who else uses it.
Say it for your own classes in an editor assembly, with `[assembly: DataPurpose(typeof(EnemyStats), "Stats", "Health and speed")]`.
Two more things make an enemy easy to grasp: `Measure` puts a picture with a few bars beside another enemy, and `.Times` after a
table of attacks shows which one is quick and which is slow.

```csharp
protected override void Measure(CatalogMeasures measures, Enemy enemy)
{
    measures.Bar("Health", enemy.stats.health);          // a full bar is the most that any enemy has
    measures.Bar("Speed", enemy.stats.speed, " m/s");
}
```

**New…** makes an enemy like one that you have, under another name: the assets that only that one uses are copied and refer to
each other, all others stay shared. You see the list before, and may choose otherwise. The new prefab is a variant when the old
one is. **Delete…** moves an enemy to the trash of your system, with the files that nobody uses without it. While a scene, a
variant or another asset still uses it, the window says which, and deletes nothing. Neither needs a line of code; a list of
something that there is only one of says `public override bool Grows => false;`.

**Make Its Own…** beside something that others use as well copies it for this enemy alone: every place that referred to it
refers to the copy, also one that is only inherited from a base prefab or a base moveset, and nobody else notices. One step of
Undo takes it back. In a situation on its page, **+ Move** also offers the moves of the other enemies.

**New Attack…** below a table of attacks makes one from a clip. It begins as a finished attack that the enemy has; then you
exchange the clip, and the blow goes by itself to the moment at which the blade, the fist or the foot is fastest. Sounds,
armor and everything else keep their distance to the blow. Cut the clip to give a part another speed, add clips behind it, and
drag what does not fit. **Create** makes the asset, the sections in a montage and a move, and chooses it where the other one is
chosen, in one step of Undo. While the game runs, **Do It Now** in the row of an attack lets the nearest enemy do it at once.
**Clips…** in the row opens the same window for an attack that is there; when another attack plays the same sections, this one
gets its own and the other stays as it is. **Delete…** moves it to the trash with its move and its sections, or says who still
needs it; clips always stay.
Attacks that derive from `AttackAsset` need only `class Attacks : AttackAssetKind<Attack> { }`. For any other, say which
montage it plays:

```csharp
class Attacks : AttackKind<Attack>
{
    protected override MontageAsset MontageOf(Attack attack) => attack.montage;
    protected override string SectionOf(Attack attack) => attack.section;
    protected override void Play(Attack attack, MontageAsset montage, string section) => (attack.montage, attack.section) = (montage, section);

    // Not needed: begins a move from farther away when the new attack reaches farther than the one that it was made like.
    protected override void Fit(Attack attack, StateTask move, float farther) { if (move is Slash slash) slash.range += farther; }
}
```

In `Describe` a table of attacks gets these buttons with `.New(new Attacks(), moveset)`. For attacks that are done one after
another, such as the combo of a weapon, name the list instead: `.New(new Attacks(), weapon, "attacks")`. A new one then comes
behind the one that it is made like.

With that, **Make Its Own…** also gives an attack its own sections, so that dragging its blow changes nobody else, and
`AttackKind.Sharing(attack)` in the Inspector of an attack says who plays the same ones.

Not everybody can do every move. A task that says what it needs is only offered to those who have it, and Data Validation
tells of an enemy that may choose what it cannot do:

```csharp
[Serializable] public class RaiseShield : StateTask, IMoveNeeds
{
    public string Missing(UnityEngine.Object entry) => ((Enemy)entry).shield ? null : "needs a shield";
}
```

The page keeps nothing itself: it changes the assets, with Undo, and as overrides in a prefab variant. Fields that you do not
name are in a last card, **Everything Else**, so nothing is hidden. The page says when another entry uses the same asset, and
an entry in which Data Validation finds something has a mark in the list. **Compare** shows all entries beside each other, or
those that the search leaves, when the catalog has a `DescribeAll`. For a card of your own derive from `CatalogCard`.

## Save games in five steps

1. Add `SavedObject` to everything in a scene that has to be remembered. It knows whether the object is there and active.
   What the game destroys stays gone; `MarkGone` does the same for what is still there until the scene closes, such as the
   body of a boss that was beaten.
2. Add `SavedTransform` or `SavedAttributes`, or implement `ISaved<TState>` in your own component: `Save` returns a small
   `[Serializable]` class, `Load` takes it back.
3. Call `await SaveGame.Save("1", "Old Tower")` and `SaveGame.Load("1", out string problem)`. Values of the whole game go
   through `SaveGame.Set` and `SaveGame.Get`. `SaveGame.New` begins a new game. Scenes have to be in the build list.
4. A save game cannot hold an asset, only its name. Put `ISavedAsset` on the class of what it has to name, for example the
   component on the root of your weapons, and create one **LazyDude > Saved Assets**: the editor fills it. `IdOf` gives the
   identity for the save game, `Find` and `Make` give the asset or a new one of the prefab back.
5. When the data changes its form, raise `SaveGame.Version` and add a step with `SaveGame.AddUpgrade`.

**Tools > LazyDude > Save Games** shows what is in each save game.

## Tools for every day

- **Play From Here**: the button in the Scene view, or Alt+Shift+P. The object with the `Player` tag starts where you
  look; implement `ITeleportable` in it to bring its camera along.
- **Cheats**: put `[Cheat("No Death")]` on a static property or method. F4 lists the cheats in the game, and so does
  **Tools > LazyDude > Cheats**. A `CheatSpawner` in the scene adds a spawn cheat for each of its prefabs.
- **Rewind** (**Tools > LazyDude > Rewind**): keep it open while you play. When something looks wrong, press Look Back:
  the characters and the camera go back to any frame of the last seconds, with everything they said about themselves.
  Your own component takes part when it implements `IDebugInfo`.
- **Data Validation** (**Tools > LazyDude > Data Validation**) finds missing references, empty `[Required]` fields and
  broken data. Add checks with `IValidated` or a `ValidationRule`. For a build server:
  `-executeMethod LazyDude.EditorTools.DataValidation.RunFromCommandLine`, which exits with 1 when something is wrong.
- **Data Catalog** (**Tools > LazyDude > Data Catalog**): your enemies, weapons or items as lists, and for each of them one
  page with everything that belongs to it, however many assets that is. Make new ones there, delete old ones, let one have its own of
  what it shares, and make, change and delete attacks from clips. See below.
- **Parts** (**Tools > LazyDude > Parts**): when a game has many moves, conditions and windows, a **Part Labels** asset
  (**Create > LazyDude > Part Labels**) gives them numbers and names. The menus and windows show them, and Parts says what each
  does, whether it comes from a package or from your project, and who uses it where. Switch **On Pages** on for a group to see
  its parts at the top of every page of the Data Catalog. Small moving pictures show what a move does, there and in the menus;
  a class derived from `PartPictures` draws them for your own.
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
   **Tools > LazyDude > Animation Import**. For clips made for another human skeleton, such as those of Mixamo, add one
   character with that skeleton (T-pose, Humanoid rig) to **Other Skeletons** in the window's **Settings**. Their clips
   need neither a skin nor a root bone, and can be anything but a Stop. Add every character that clips were made for,
   even when their bones have the same names: a clip read with a body of another size floats above the ground.
3. Create a montage (**Create > LazyDude > Montage**) and double-click it to add sections and events.
4. Call `montages.Play(montage, "Section")` and `montages.Tick(Time.deltaTime)` once per frame.
5. For your own events derive from `AnimNotify` or `AnimNotifyState`; they show up in the Montage Editor.

A **Motion Warping** window can also carry a clip that stays in place: `Progress` and `Climb` say when it goes forward and up,
`Arc` bends the way into a jump, and `Above` ends it over the target: a window that rises, one that hangs there and one that
comes down make an attack from the air. A **Track Target** window keeps aiming it at a target that moves, as fast as its `Follow Speed`
allows; where it closes, the place stays. For that the script of the character implements `IWarpAimer`. To see and drag all this
in the inspector of an attack, put a `MontagePicture` there and call `Show(montage, section, metresAhead)`.

A **Launch** window lets projectiles go: the first one where it opens, the others evenly until it closes. What flies is a
**Projectile** (**Create > LazyDude > Projectile**): its look, its speed, whether it falls, whether it turns after its target,
how thick and how wide it is. The character implements `ILauncher` and says whom at; an `IProjectileHandler` decides what a
touch does. `Projectile.Launch` lets one go without a montage. **Commits Before** ends the following a fixed time before it
arrives: that is the moment to dodge. **Aims Ahead** aims at where a target that runs will be.

A **Hover** window calls projectiles that hover around the character first and then go one after the other, whatever it does
meanwhile. How many, in which shape and in which order is in a **Hovering Projectiles** asset. The character implements
`IHoverOwner`; it can `Break` the group, for example when its stance breaks.

An **Area** window strikes the ground: a half circle of wind, a ring, a quake, a row of spikes. Shape, place and time are in an
**Area** asset, how it is seen in an **Area Look**. The character implements `IAreaOwner`, an `IAreaHandler` decides what a touch
does. The marks on the ground read the depth: switch **Depth Texture** on in the URP asset.

`WeaponTrail.Of(weapon, guard, tip).Open(look)` draws the way of a blade until `Close()`; a **Weapon Trail** asset says how.

For more, next to the Animator of a Humanoid:

- `TrunkBalance`: keeps the trunk upright while only the upper body plays something and the legs walk.
- `LookAt`: set `Target` and the character looks at it.
- `HitReaction`: `AddHit(point, impulse)` lets the body give way to a blow, on top of any animation. The trunk leans the way it is
  pushed, by the same angle wherever the blow meets it; 25 N·s, a light sword blow, is about 14 degrees.
- `CameraShake` on the camera and `Rumble` on the player's character: add **Shake** and **Rumble** to a cue in the cue library and
  choose who feels it. Their curves read `EffectContext.strength`, so one cue serves light and heavy blows. The camera only turns
  and is back before the next frame, and the gamepad falls silent when the game is paused. `Scale` 0 turns each off.
- `LimbIK`: `Hold(Limb.LeftHand, new LimbTarget(place, rotation))` keeps the palm or the ball of a foot exactly there, for ledges,
  handles and rungs; `Release()` gives it back to the animation. In a montage, add a **Limb IK** window and call `SetTarget`.
  For a weapon in two hands: `Keep(Limb.LeftHand, "Grip")` once, and `SetTarget("Grip", ik.SecondHand(Limb.RightHand, sword, from,
  to, within))`. The second hand takes hold whenever a clip has it near the grip and the arm reaches, so clips need no windows.
- `HandPoses`: bends the fingers around what a hand holds, over any animation. Make a **Hand Pose** for every kind of grip
  (**Create > LazyDude > Hand Pose**; sliders and a picture, or taken from a clip), then set `hands.Right = sword.Grip`.
  Without a pose a hand keeps the fingers of the clip. In a montage, a **Hand Pose** window gives a hand another pose for a
  while, for example a fist.
- `FootClearance`: lifts a foot that a pose or a blend puts below the ground, and bends the knee. Set `Ground` to its layers.
- `LimbStepper`: moves hands and feet from rung to rung of a ladder by the height that was climbed.
- `Ragdoll`: press **Build** in its Inspector, then call `Fall` and `GetUp`. Switch off what moves the character meanwhile.
- **Create > LazyDude > Paired Animation**: a backstab or a grab. Set the places of both characters in its Inspector,
  then `if (scene.CanPlay(a, b)) scene.Play(a, b);`
  To bring a blade into a body whatever the sizes and the weapon, add a **Contact** under **Where They Touch**: it says which bone
  is meant, and a **Limb IK** window of the same name in the montage says when; **Suggest** reads both from the clips. The scene
  then works out where they stand, and the hand makes up the rest. What is held implements `IHeldLine` to say where its line
  runs, and the character has a `LimbIK`.

While the game runs, `AnimatorGraph` takes the Animator Controller over: play states and set parameters through
`AnimatorGraph.Controller` instead of the Animator.
