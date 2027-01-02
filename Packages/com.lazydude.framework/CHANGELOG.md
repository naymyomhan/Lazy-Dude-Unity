# Changelog

## [0.54.1] - 2027-01-02

- Fixed: a phase, and a move that was ordered with `MovesetInstance.Order`, could come several attacks too late. When an attack
  ended, the next one was chosen in the same moment, before the phase was asked. It comes now as soon as the attack is done, and
  what would have followed that attack is off.

## [0.54.0] - 2027-01-02

- New: a fight can **begin with a move** of its own, for example getting up and drawing the sword. Select **Phase 1** in the Moveset
  window and choose it below **Begins With**. It is done once, as soon as the character is free; what cuts it short is not made up
  for. It is inherited together with the phases. The chip Phase 1 is now always there, also when there is no later phase.
- New: a script can **lock** an `Interactable`, for example a door that somebody guards: `Lock("It does not open")` and `Unlock()`.
  While it is locked it is found, lets nobody use it and says why in `Refusal`.

## [0.53.0] - 2027-01-02

- New: a fight can have **phases**. A `Moveset` has a list of them: when each comes, the move that announces it, and the moveset
  by which the character fights from then on. It comes as soon as the character is free, never in the middle of an attack; what
  announces it is done again when something cut it short before it did what it is there for (`IMoveTask.WasDone`). Several that
  hold at once come one after the other.
- New: `StateTreeInstance.ForgetFight()` lets the next fight begin anew, in the first phase and with every move ready;
  `MovesetInstance.GoOn()` lets the next phase come now, to try it out. `MovesetInstance.InUse` and `Phase` say where it is.
- New: the Moveset window shows the phases of a fight beside each other and goes along with the character that it follows. In the
  Data Catalog each later phase has a card with what is different in it.

## [0.52.0] - 2027-01-02

- New: **places to hide**. `HidingPlaces.Around(feet)` says how much there is to hide in around somebody, from 0 to 1. A grass
  system or anything else that knows where it is joins with `HidingPlaces.Add(IHidingPlace)`; for the rest of the level there is
  the component **Concealment**, a box without a collider. Whether that hides somebody, for example only when he crouches, is up
  to the game: it says so with `PerceptionTarget.Cover`.

## [0.51.0] - 2027-01-02

- New: a clip that was made for another human skeleton, for example by Mixamo, can also be a **Cycle** or a **Turn**. Without a root
  bone a cycle goes evenly from the first place of the hips to the last one, and a turn turns as the hips do; what they sway beside
  that stays in the pose. Footfalls are found as in a clip of your own. Only a Stop still needs a root bone.
- Fixed: writing footfalls into a clip with a parent or child of the tag that was written before left the old events in it, so every
  step was sent twice. The new event takes their place.

## [0.50.0] - 2027-01-02

- New: an AI can become sure of somebody **little by little**. Every target it knows has an awareness from 0 to 1 with the levels
  Unaware, Suspicious, Search and Alert. Sight fills it the faster the closer he is, noises fill it but never to the end, damage
  makes it sure at once; what it no longer notices fades. Switch on **Gradual** in the awareness of its senses; without it
  everything is as before.
- New: **Create > LazyDude > Senses** keeps the senses and the awareness in one asset for many characters. The script of the AI
  hands it over with `ISensesOwner`; without one the senses of the `Perception` itself are used.
- New: `PerceptionTarget.Visibility` says how well somebody is seen; `Cover(by, visibility)` and `Uncover(by)` change it for one
  reason each, such as a crouch or high grass.
- New: a sight can narrow with the distance (**Far Half Angle**).
- New: the cue action **Noise** makes a cue heard by AIs, and by how far depends on how fast the character moves if you like.
- New for state trees: the condition **Awareness**, and the tasks **Look Where Noticed**, **Search Around**, **Stay Aware** and
  **Calm Down**.
- Changed: a closeness sense with **Only Known** keeps track only of targets that the AI is sure of.

## [0.49.0] - 2027-01-01

- Changed: the **Montage Editor** shows all sections that follow each other by themselves on one timeline, and the character plays
  them as one movement. The ruler and the times of the events are the seconds that a player sees, the speed of each section
  included. In the list a section that follows another one is indented.
- New: **−** and **+** zoom the timeline beside the wheel, a bar below it and Shift with the wheel go sideways, and a scroll bar leads
  to the tracks that do not fit. The zoom stays when the content changes.
- New: an event can be grabbed by its name, a short window keeps a middle to move it by, and a bar that is dragged against the
  end of its section says so.
- Fixed: choosing a section and dragging an event took seconds in a project with many prefabs, because the character of the montage
  was searched again each time.
- Fixed: a bar slipped out of the hand when it was dragged for longer than a moment.
- Changed: `ClipPreview.ShowRun` and `PoseRun` take the place of `SetSection`.

## [0.48.0] - 2027-01-01

- New: a small picture for every move and every window of a montage that strikes, in the menus that choose one and in the
  **Parts** window. The one that is marked in a menu, or selected in Parts, moves.
- New: derive from `PartPictures` to draw pictures for your own classes, with the strokes and figures of `PartStage`.

## [0.47.0] - 2027-01-01

- New: every page of the **Data Catalog** begins with a map of the files that the entry is made of: what each is for, which one leads
  to it, and who else uses it. A click opens it. Files that most entries share are only counted until you ask for them.
- New: `[assembly: DataPurpose(typeof(X), "Name", "what it is for")]` says in one line what a kind of asset is for. The kinds of
  this package have one.
- New: override `Measure` of a `DataCatalog<T>` to show a picture of an entry with a few bars, on the scale of all entries, beside
  another one to compare, or all of them on the page of all.
- New: `.Times(prefab)` gives a table of attacks a strip for each: when it winds up, hits and is open, all on one scale.

## [0.46.0] - 2027-01-01

- New: the **Moveset** window shows a map from above. The character stands in the middle, the colours say how often it attacks, or
  does the selected move, at which distance and on which side. Drag the target to see what is chosen there and how often; drag an
  edge to change a distance. **When** asks about a situation, such as one after an event. While the game runs, the target is where
  it is, and the move that is done lights up.
- New: the window plays the selected move with the character that does it, a combo with the attacks that follow most often, above
  a strip that says when it winds up, hits, is open and is free. It comes from the montages, nobody has to write it down.
- New: `MoveFilms` tells the window what the characters of your game hold and what they play for moves that are no attacks, and at
  which events of a montage a combo goes on and a character is free. Without it only attacks and montages are played.
- New: `AttackMove.Before` says which attack a follow-up comes after.
- Fixed: a new attack from clips was shown without the weapon when the preview of the montage named no place for it.

## [0.45.0] - 2027-01-01

- New: ready-made moves for a moveset. `AttackMove` walks up to the target, strikes and goes on with the attacks that may follow,
  taking turns with others; `HopMove` hops around the target; `GuardMove` and the task `HoldGuardTask` hold the guard up;
  `ParryMove`, `CatchBreathMove` and `PowerUpMove` use an ability; `AwaitOpeningMove` waits for a good moment (`Patience`). The
  conditions `GetsTurnCondition` and `BidesItsTimeCondition` go with them.
- They ask the character through interfaces, and only those that it needs: `IAttacker`, `IHopper`, `IGuarder`, `IPatient`,
  `IAbilityUser`. `AbilityMove<T>` is the base of moves that use an ability of your own.
- New: `AttackAsset`, the base of what an attack is: which section of which montage it plays and how it reaches its target.
  `AttackAssetKind<T>` lets the Data Catalog make new ones from clips.
- New: `HitSweeps` find what a blade, a fist or a foot touches on its way, also between two frames, and what one blow has hit
  already. The events **Weapon Trace** and **Body Trace** open them; what a touch does is decided by an `ISweepHandler`.
- Changed: `FindAbility<T>` also finds an ability by an interface. `AttributeCondition` says "below N %" when it has no lower limit.

## [0.44.0] - 2027-01-01

- New look of the **Moveset** window: moves stand below what they are for (Attacks, Footwork, Defence, Other Moves), can be
  searched by name or by what they are made of, and carry the number of their part and of what their attack is made of. The
  details begin with the part, what it does, where it comes from, and links to what the move is made of. Situations show the
  rules that they are made of. Names and descriptions are no longer cut, and the numbers on the left no longer lie over the ruler.
- New: a menu shows moves that a character cannot do dimmed, with what it lacks. It asks those entries of the Data Catalog who
  fight by the moveset or by one that is based on it. `IMoveNeeds.MissingForAny` answers for a move that has no settings yet; by
  default it is `Missing`.
- New: a page of the **Data Catalog** begins with the parts that the entry uses, for the groups of the Part Labels asset with
  **On Pages**. A click leads to the place on the page, or opens it. Columns of a table carry the number of their value.
- New: the **Montage Editor** shows the number of an event on the timeline, in the menu and beside its settings.
- New: `PartLabels.Of(type, field)`, the label of a value; fields with one show it in the windows.
- Changed: the smallest size of the Moveset window is 940 by 340.

## [0.43.0] - 2027-01-01

- New: **Part Labels** (`PartLabels`, **Create > LazyDude > Part Labels**) give the parts that a game is made of a number, a name
  and an explanation: a class such as a move, a condition or a montage window, or a value that says something. The package has no
  numbers of its own; without the asset everything goes by the names of the classes. Data Validation tells of numbers given
  twice, of parts that no longer exist, and of classes without a number.
- New: the **Parts** window (**Tools > LazyDude > Parts**) lists them: what each does, whether it comes from a package or was
  written in the project, and who of the Data Catalog uses it and where, read from the data. A click opens it there.
- New: kinds of things are chosen from a menu that can be searched (`PartPicker`), by name, number or explanation, below
  headings and with a line that says what each does. It is used by `[SubclassPicker]`, lists of cards, **+ Move** in the Moveset
  window and **Add Event** in the Montage Editor.
- Fixed: a class that is chosen inside of an entry of a list, such as what a move does, wrote errors into the Console when it was shown.

## [0.42.0] - 2026-12-31

- New: an effect can end by tags. **Ends When** (`GameplayEffect.endTags`): it is over as soon as the target fulfils it, for
  example when it dies, and cannot be applied while it does. Works Only If still only pauses an effect. Assets that exist work as before.
- New: a lasting Particle Cue can lie along what the character holds (**On**: Held Item), such as fire on a blade. It finds an
  `IHeldLine`, sits in its middle and is as long as it is, for weapons and characters of every size. Without one it is the bone, as before.
- Fixed: an effect of `OneShot` that was used again kept the size of what it had been attached to.

## [0.41.0] - 2026-12-31

- New: **areas**. An Area asset (`AreaAsset`) strikes the ground around: a sector of any angle, a ring or a strip, at once or as
  a wave that grows, once, again and again, or as long as it lasts. It starts at the character, at its weapon or under its
  target, which it can follow until a fixed time before it strikes. Walls shelter. An **Area** window of a montage begins it;
  a projectile can leave one where it ends (**Area**). The character implements `IAreaOwner`, `IAreaHandler` decides what a
  touch does. The inspector shows it from above and says in words what it does.
- New: an **Area Look** (`AreaLook`) says how areas are seen: a mark that fills up, a wave, dust, stone spikes that come up as
  the wave reaches them, cracks that stay, light, sound, shake. It holds no sizes: what is seen is what strikes. Everything is
  pooled. Two shaders come with it, `LazyDude/Area Mark` (lies on stairs and slopes; needs **Depth Texture** in the URP asset)
  and `LazyDude/Glow`.
- New: **weapon trails**. `WeaponTrail` draws the way of a blade while it strikes, a **Weapon Trail** asset (`TrailLook`) says how.

## [0.40.0] - 2026-12-31

- New: **hovering projectiles**. A Hovering Projectiles asset (`HoverAsset`) says how many appear around a character, in which
  shape (arc, bowl, circle, line or places of your own), how long they hover, in which order they go and how one warns before
  it does. A **Hover** window of a montage calls them. They go on by themselves (`Hovering`): the character can walk and strike
  meanwhile. Its script implements `IHoverOwner` and keeps the group, to break it. The inspector shows places and order.
- New: a projectile can stop following a fixed time before it arrives (**Commits Before**), so that it can be dodged at the
  same moment from near and far, and it can aim ahead of a target that moves (**Aims Ahead**). Its inspector shows the flight
  as a bar on which that moment is dragged. `ProjectileLaunch.targetVelocity` tells how the target moves at the start.
  Assets that exist fly as before.

## [0.39.0] - 2026-12-31

- New: a walk around the target can be told its side (**Side** of Walk Around and Circle Target, `SideChoice`): Either, which is
  luck as before, Left, Right, Same As Before or Other Than Before. `MovesetInstance.LastSide` keeps the side that the character
  went to last in this fight, also when a wall made it turn; tasks of your own that go aside, such as a hop, tell it with
  `WentTo`. So several moves in a row can go on around the target.
- New: a warp target can say how far it may be carried (`MotionWarping.SetTarget(..., maxDistance)`), in place of the Max
  Distance of the window. One montage then serves for dodges and hops of any length.

## [0.38.0] - 2026-12-30

- New: a `PairedAnimation` can say where its characters touch (**Where They Touch**, `PairedContact`): what a hand holds goes
  through a place on a bone of the other. The scene works out from the clips, the sizes of both and the line of what is really
  held (`IHeldLine`) where they stand, and `LimbIK` moves the hand by what is left, never farther than **Max Shift** and
  **Max Turn**. How deep it goes stays with the clip. A **Limb IK** window whose target has the name of the contact says when.
- New: the Inspector shows the place and the line in the picture, for every size of the one who stays, and says how far the hand
  has to move. **Suggest** reads from the clips which bone and which moments could be meant. A clip that does not go there is
  reported, in the Inspector and by the data validation.
- Changed, breaking: `PairedAnimation.PlaceOf(role, anchor)` is now `PlaceOf(role, actors)`: the place depends on who takes part.

## [0.37.0] - 2026-12-30

- New: `TrunkBalance`, next to the `AnimatorGraph`. While only the upper body plays something (a montage with a mask, such as
  drinking or a raised shield) and the legs walk on, the trunk no longer swings along with the hips like a board: it is held as
  its own clip has it, seen from the character, and the chest keeps the small movement of the walk. Add it to every Humanoid
  that plays such montages.

## [0.36.0] - 2026-12-30

- New: `CameraShake`, next to a camera. It only turns the picture and turns it back before the next frame, so whatever moves or
  aims the camera notices nothing. Several shakes do not add up, and `Limit` is never passed.
- New: `Rumble`, on a player's character: `Tremble(low, high, seconds)`. It stops at once when the game is paused, loses the
  focus or ends, which the Input System leaves to the game.
- New: the cues **Shake** and **Rumble** for the cue library, with a choice of who feels them (who is hit, who strikes, both, or
  everybody near) and curves over the new `EffectContext.strength`.
- New: `HitReaction.Strength`, `Frequency`, `Damping` and `MaxAngle` can be set by code.
- Changed: `HitReaction` lets the trunk lean the way it is pushed, by the same angle wherever the blow meets the body. Until now
  it turned around the point of contact like a loose stick: the same blow bent it by 1 or by 40 degrees, and one below the
  waist tipped it over towards the one who struck.
- Changed: `HitReaction` now runs before `LimbIK`, not after it: a second hand stays on the grip while a blow shakes the arms.

## [0.35.0] - 2026-12-30

- New: `MontagePlayer.JumpToSection` can begin in the middle of a section, for one that takes the place of another while it plays,
  such as a dodge that changes its way: the windows that are open there begin at once and end when they would have ended.

## [0.34.0] - 2026-12-30

- New: **Forgets After** of a situation with **More Each Time**: when the last event that it let pass is longer ago, its chance
  begins anew. So a character answers to blows that come one after the other, not to one now and one much later.
- New: **Breaks Free** of a situation that waits for an event: it does not wait until the character is free, but cuts short what
  keeps it busy, such as reeling from a blow, if its move can be done then. For an ability its tags say so.
- New: the move kind **Defend**, for a guard or the like: neither a target that comes close nor **Longest Rest** cuts it short.
- Changed: when a situation is about to answer an event, another event only takes its place with a situation that stands above it
  or with the same one. Until now the last event won.
- New: a move can **Announce an Attack**, for example a step back with the guard up before a rush. **Longest Rest** takes it for
  an attack: it can be chosen when only attacks can, is not cut short, and the attack that follows it comes first.
- New: **More Each Time** also counts for a situation that follows a move, for example a blow that comes sooner after every hop.
- Fixed: a clip of one of the **Other Skeletons** whose bones have the same names as those of the project's character was read
  as one of the project's, and its import failed. Now the length of the limbs decides here too.

## [0.33.0] - 2026-12-30

- New: **Longest Rest** of a `Moveset`: the seconds in total that a character goes without an attack while its target is near.
  Then only the attacks of the situation that decides count, and a walk is over as soon as one of them can be done. Where that
  situation has none, for example because it is not its turn, it goes on as usual. 0, as in every moveset until now: no limit.
- New: `MovesetInstance.Rested` says how long it has gone without one, and `MoveEnd.RestIsOver` that this ended a move.

## [0.32.0] - 2026-12-29

- New: `SavedAssets`, the list of assets that save games can name, such as the weapon that a character carries into the next
  scene. A save game holds only the identity of the asset, which stays when it is renamed or moved; the list gives the asset
  back, or makes a new one of the prefab. Mark what belongs into it with `ISavedAsset`: the editor fills the list by itself.
- New: `SavedObject.Prefab` says of which prefab an object is one, in a scene and when `SavedAssets.Make` made it.
- New: the Save Games window shows the names of such assets instead of their identities.
- Changed: a `SavedObject` that is made while playing no longer logs an error for having no identity. Whoever makes it remembers
  it. One that came with the scene still does, now before the first Start.

## [0.31.0] - 2026-12-29

- New: `SavedObject.MarkGone` remembers that the game is done with an object although it stays until its scene closes, such as
  the body of a boss that was beaten. With **Stays Gone** it is not there when the scene opens again, otherwise it is as new.

## [0.30.0] - 2026-12-29

- New: `Interactable`, something in the world that a character uses from nearby with one button, such as a door or a place to
  rest. It sends an event, and the ability that the event starts does the rest, so a new thing needs no class of its own. Tags
  say who may use it now, and it has the words for the button and for a refusal.
- New: `AbilitySystemComponent.CanTrigger` says whether an event would start one of its abilities now.

## [0.29.0] - 2026-12-29

- New: **Also From** of an ability: other states from which it may start, although **Starts Only If** says no. So a dodge can cut
  off an attack that is still held back: the montage of the attack gives a tag for that time, and nothing else may start then.
- New: `AnimatorGraph.AddLayer(…, lowest: true)` puts a layer right on top of the controller, under every montage, whichever began
  first. For what belongs to the locomotion, such as arms that carry a weapon.

## [0.28.0] - 2026-12-29

- New: `LimbIK.SecondHand` makes a target for the second hand on what the first one holds, such as the grip of a sword: it lies on
  it as the first hand does, mirrored, and turned and placed as in the clip as far as the arm reaches. It holds on while the clip
  has the hand near, and goes with the clip otherwise, so one target does for all clips.
- New: `LimbIK.Keep` keeps a limb at a named target for as long as nothing else holds it.
- Changed: a limb that holds something on the own body no longer pulls at the hips, which could never bring it nearer. What the
  arm does not reach is let go.
- Fixed: a hand that held something which is dropped or destroyed leaves from its place on the body, not from the thing.

## [0.27.0] - 2026-12-29

- New: **Clips…** in the row of an attack in the Data Catalog: other clips and times for one that exists, in the window in which
  a new one is made. When something else plays its sections too, those stay and the attack gets its own. Its moves can be begun
  from as much farther away or nearer as it reaches now. One step of Undo.
- New: **Delete…** in the row of an attack: moves it to the trash, with the moves that do nothing else and the sections that only
  it plays. When a combo, another entry or anything else still needs it, the window says which, and deletes nothing. Clips stay.
- New: `CatalogTable<T>.New(kind, holder, list)`: the same buttons for attacks that a list puts in order, such as the combo of a
  weapon. A new one comes behind the one that it is made like.
- Changed: a move that is removed from a moveset is also taken out of the situations that follow several moves.
- Changed: the name that is proposed for a new attack counts on: after "Sword 1" to "Sword 3" comes "Sword 4".

## [0.26.0] - 2026-12-29

- New: **New Attack…** in the Data Catalog, below a table of attacks: makes one from clips, like one that is there. The clip is
  exchanged, dropped from the Project window, cut, played faster or slower, or followed by others; the blow is proposed where
  the blade, the fist or the foot is fastest, and everything else keeps its distance to it. The character plays it while it is
  made. It gets its asset, its own sections in a montage and a copy of the move, which is chosen where the other one is chosen.
  Clips that were not imported yet are, and the way of a hand or a foot that strikes is recorded. All of it is one step of Undo.
- New: **Do It Now** in the row of an attack while the game runs: the nearest one of this kind does it as soon as it can, and
  the table says what it waits for. In code: `Moves.Order(move)` of a running State Tree.
- New: `AttackKind<T>`: says how an attack asset of your game plays its montage. A table gets both buttons with
  `CatalogTable<T>.New(kind, moveset)`.
- Changed: **Make Its Own…** on an attack also copies the sections that it plays, so that dragging its blow does not change the
  attack of the others. `AttackKind.Sharing` tells in an Inspector who plays the same sections.

## [0.25.0] - 2026-12-29

- New: **Make Its Own…** in the Data Catalog, on a card and in the row of a table: the entry gets its own copy of an asset
  that it shares with others, and refers to it everywhere. What is shared on the way there is copied along; the window says so
  before. A reference that a prefab variant has from its base becomes an override, a move or a situation that a moveset has
  inherited becomes its own; variants of the entry keep what they have. One step of Undo takes all of it back, and then the
  page offers to remove the files that are left over.
- New: **+ Move** in a situation on a page also offers the moves of the other entries, with what they do at the same time.
- New: `IMoveNeeds`: a task says what a character has to have for it. Moves that it cannot do are greyed out in the menus with
  the reason, and Data Validation tells of an entry that may choose one, also of one in a scene with data of its own.
- New: `CatalogInheritance<T>`: for a kind of asset of your own that is based on another one, as movesets are.
- New: `CatalogCard.Check`: a card of your own says what is wrong with an entry. `CatalogPage.Name` and `CatalogPage.Others`.
- Changed: **New…** knows what a moveset takes over from the one that it is based on. An attack that belongs to an inherited
  move can be copied without copying the whole base; only that move becomes the new one's own. And who shares an attack is now
  told by who can really use it: one that has replaced the inherited move is no longer named.

## [0.24.0] - 2026-12-29

- New: the **Data Catalog** makes and deletes entries. **New…** makes one like another: what only that one uses is copied, the
  copies refer to each other, and what others use as well stays shared; the list is shown before, with names to change. An asset
  can also begin empty. **Delete…** moves an entry to the trash of the system with the files that only it uses, and refuses
  while a variant, a scene or another file still uses it.
- New: `DataCatalog.Grows`: false for a list of something that there is only one of, such as the player.

## [0.23.0] - 2026-12-29

- New: **projectiles**. A Projectile asset says how something looks and flies: straight on, falling, or turning after its
  target until it has passed it; round, or flat and wide such as a blade of air. A **Launch** window in a montage lets one or
  several go. It checks the whole way it went, so nothing is jumped over, and it flies the same at every frame rate.
- New: an attacker with an `AttackTurn` can say when the first and when the last blow of an attack lands (`CanStrike`, `Strike`),
  for two cuts in a row or a volley of shots. The time between the blows of two attackers then holds for all of them.
- Fixed: the import took a clip of another character for one of the project's when only the root bones had the same name, and
  then failed with "has no bone".

## [0.22.0] - 2026-12-29

- New: a **Motion Warping** window can end above its target (`Above`, in metres). One window that rises, one that hangs in the
  air and one that comes down make an attack from the air; the picture of the way shows it.
- New: `MotionWarping.TryGetGoal` tells where the window that is open carries the character, and in how many seconds.

## [0.21.0] - 2026-12-29

- New: a situation of a `Moveset` can follow every kind of move, not only an attack: name the moves in **After Moves**, for
  example a hop back, and say by distance what comes then and how often. It does not matter why the character made the move.
  Nothing follows a move that was cut short. Without a name it follows every attack, as before.
- New: Data Validation finds moves that always follow each other without an attack among them.
- Fixed: a move that nothing can cut short, such as a hop, counted as not done when it led out of its stretch of distance, when
  the target came close meanwhile, or when its situation was over. It is done now, and what follows it follows.
- Changed: `SituationTrigger.AfterAttack` is now called `AfterMove`. Assets stay as they are; in scripts change the name.

## [0.20.0] - 2026-12-29

- New: the moveset card of the **Data Catalog** unfolds a situation, to change on the page how often it is answered, at which
  distance, and with which move how often. An inherited one can be given a version of its own there.
- New: `MovesetCard.With` shows a field of another asset beside the situation that it belongs to.
- New: **Compare** in the Data Catalog shows all entries of a list beside each other, or those that the search leaves. Say in
  `DataCatalog.DescribeAll` what is compared. `CatalogPage.Answers` is a table for it: what each entry answers to what happens,
  how often and with what, to change right there.
- Changed: a card of your own that shows only some fields of an asset says so with `CatalogCard.Parts`.

## [0.19.0] - 2026-12-29

- New: **Data Catalog** (**Tools > LazyDude > Data Catalog**): enemies, weapons or whatever a game is made of as lists, and for
  each of them one page with everything that belongs to it, however many assets hold it. Derive from `DataCatalog<T>` in an
  editor script and say what is on the page: cards with fields, tables of assets that are edited side by side, with columns
  that are worked out, and buttons. The page changes the assets themselves, with Undo and as overrides in a prefab variant,
  also in Play Mode. What you do not name is in a last card, so nothing is hidden. It says who else uses an asset, and marks
  the entries in which Data Validation finds something.
- New: a situation of a `Moveset` can be switched off, its own or an inherited one, with the check mark beside it in the Moveset
  window. It keeps what it says and its place, but the next one is asked instead. `Moveset.off`, `IsOff`, `KnownSituations`.
- New: `CatalogPage.Moveset` shows on a page what a character does when, to switch on and off. `MovesetEdit.Uses<T>` finds the
  assets that the moves of a moveset name, such as its attacks, with the moves that use them.
- Changed: `Moveset.AllSituations` has only those that are asked. `KnownSituations` has all of them.
- Changed: when nothing is left to do at some distance, Data Validation also says which switched-off situation would fill it.
- Fixed: the Moveset window follows changes that are made in another window.

## [0.18.0] - 2026-12-29

- New: `HandPose`, how the fingers of a hand are bent, for every Humanoid and both hands. Its Inspector shows the hand with what
  it holds, and takes a pose from a clip that has a good one.
- New: `HandPoses` puts them on a character, over everything that plays: say what each hand holds with `Left` and `Right`. Only
  the fingers change, smoothly. Without a pose a hand keeps the fingers of the clip.
- New: the montage window **Hand Pose** gives a hand another pose for a while, or the fingers of the clip.
- New: Data Validation finds an avatar that takes the bones in the palm for the first joints of the fingers. Unity maps some
  skeletons like that; the tips of the fingers then never bend.
- New: `AnimatorGraph.AddJob` runs an animation job of your own after all layers, also those that are added later.
- Changed: the package needs `com.unity.burst`, which comes with the editor.

## [0.17.0] - 2026-12-28

- Fixed: a clip of another skeleton could be read with the avatar of a character whose bones have the same names but another
  size. The body then hung above the ground or sank into it. The import now takes the one of the **Other Skeletons** whose arms
  and legs are as long as those in the clip, and refuses a clip that fits none of them, with the reason.
- Changed: montages, the previews and the recorded paths of bones put the feet where the clip had them (Foot IK of the clip).
  A clip that was made for legs of other proportions lifted the feet by some centimetres. Clips of the character's own
  skeleton look as before. **Import the clips of other skeletons again**, so that their recorded paths follow.
- Fixed: `PoseInertializer` also carries over how far a clip stretches the legs (Leg Stretch of the avatar, used by Foot IK).
  Only the angles waited before: the legs changed their length in one frame, and also while the character's time stood still.
- New: `ClipPose.Create`, a playable of a clip that is posed like that, for tools of your own.

## [0.16.0] - 2026-12-28

- New: **Even While Busy** of a row of a `Moveset` that answers an event: it hears the event also while the character is busy,
  with an attack of its own or because it reels, and answers as soon as it is free, if that is within Tries For. An event that
  makes the character reel, such as a hit, could not be answered before.
- New: **Loses Patience** of a `RunUp`: somebody who walks up to a target and does not get nearer for so many seconds, because it
  backs off or goes around, starts to run. 0, as before: it walks on.

## [0.15.0] - 2026-12-28

- New: `CrowdRing` gives everybody who fights an object a **role**: `Front` presses it, `Around` surrounds it and holds back,
  `Watch` stays farther away. After a while somebody who holds back takes the place of one in front, and at once when the target
  goes to him or one falls. How many, and for how long: `In Front`, `Around` and `Front For` of the `CrowdSettings`.
- New: the condition **Crowd Role**. With it a row of a `Moveset` says what somebody does in that role.
- New: **Walks End With It** of a row in a `Moveset`: a walk that was chosen there is over as soon as the row does not hold any
  more, for example because it is somebody's turn now. `MoveEnd.SituationOver` tells.
- New: `AttackTurn.Ask(takesOver: true)`: when no token is left it takes the one of somebody who is farther away and does not
  strike yet, for one whom the target walks up to.
- New: `ComboBranch`, one way in which a combo goes on: how often, while the target is how far away and on which side, and
  with conditions of your own. `Draw` chooses from those that are open, or stops.
- New: three settings of a `Moveset`. **After Moves** of a row that comes after an attack: only after these. **More Each Time**
  of a row that answers an event: the chance grows until it answers. A personal space **up to** a second number changes between
  the two while the character fights.
- New: `AnimationDatabase.more`: other databases whose clips montages can use too, for example one in the folder of a pack.
- New: a clip of another skeleton whose hips hang under a bone that carries the movement keeps its way and its turns. Until now
  both were worked out from the body, as a clip of Mixamo needs it.
- Changed: a move that is chosen because the target came close counts as an answer (`MovesetInstance.Reacts`).
- Changed: `CircleWalk` goes to and fro between its two distances where neither side is free. It stood still there before.
- Changed: `CrowdRing.Spacing` is a method, because those who watch have a circle of their own: `ring.Spacing(user)`.

## [0.14.0] - 2026-12-28

- New: `FootClearance`, next to the Animator of a Humanoid. A foot that a clip or a blend puts below the ground is lifted onto it
  after everything else has changed the pose, and the knee bends. It knows the shape of the shoe, so it is right for a foot that
  is turned any way, as in a roll. A foot on or above the ground is left alone.
- New: `PathFollower.Bystanders` lets a character walk around others anywhere, also when they do not fight the same target. When
  somebody leaves no way past, the walk fails after 1.5 seconds and `PathFollower.HeldUpBy` tells who. Somebody who stands on
  the goal counts as the goal.
- New: `Bystander`, the way past others, taken out of `CrowdRing`; and `CircleWalk`, the steps around a target, taken out of
  `CircleTask`, for moves of your own that wait for their moment.
- New: the task **Look Around**: stands and looks to one side and the other, as often, as far and as long as you say.
- Changed: `PoseInertializer` also lets the height of the feet of a Humanoid go from the old pose to the new one. Between a step to
  the front and one to the back a foot no longer swings through the ground, and a knee does not bend to the back.
- Changed: `FootPlacement` turns the soles with the ground, by 35 degrees at most.
- Fixed: `FootPlacement` came too late on slopes. Somebody who ran down 25 degrees had the standing foot 13 cm in the ground.

## [0.13.2] - 2026-12-28

- Fixed: the import of a clip whose root bone stands turned from the first to the last frame, as in side steps that are made with
  the root looking along the way and the body turned back. The heading was taken out as if it were a movement, and the character
  walked 90 degrees beside its way. A root that never turns now leaves the pose as it is. Import such clips again.
- Fixed: the footfalls of a cycle that walks on the spot. They were found where a foot leaves the ground, or not at all; now the
  way that the feet on the ground go back is measured first, and a footfall is where a foot begins to go with it. Clips whose
  root moves, and footfalls that were set by hand, stay as they are.

## [0.13.1] - 2026-12-28

- Fixed: a whole-body montage that was stopped after the `Tick` of a frame, as an ability does when something cuts it short, kept
  its pose for that frame. The `PoseInertializer` took it for the new pose, and the character snapped into the next one a frame
  later instead of easing into it. The pose below is now there at once.
- Fixed: `JumpToSection` showed the first frame of the clip for one frame when the section begins later in it.

## [0.13.0] - 2026-12-28

- New: the event window **Track Target**. While it is open a character keeps aiming its Motion Warping windows at its target;
  where it closes the character has committed, also in the middle of a leap. `Follow Speed` limits how fast the aim may move, so
  somebody who is faster gets away. The script of the character implements `IWarpAimer`.
- New: `MontagePicture`, for the inspector of an attack or a skill. It shows a whole run of a montage in the seconds that a player
  sees: how far and how high the character goes, until when it follows, where it commits and when the blow comes. The windows
  below can be dragged there and their values changed, and the game can add stretches of time of its own.
- New: `MontageAsset.PlayedFrom`, the sections that a run goes through, with the seconds at which they are shown.
- `TimelineItem` can have limits while it is dragged, or be there only to look at.
- `NotifyContext.Seconds`: how long a window was open since its last `OnTick`. All ticks together make the whole window, so what
  happens per second in it is the same at any frame rate.
- Fixed: a bar of a timeline that was dragged when something else took the mouse was left half moved. The drag now ends there.

## [0.12.0] - 2026-12-28

- New: `RunUp`, whether somebody who goes up to its target walks there or runs: a chance, the distances between which it counts,
  and a speed. It is decided once per way, so nobody changes back and forth; a move that answers to something always runs.
  `ApproachTargetTask` has one, and an attack of the game can use it in the same way. How fast somebody comes then tells the
  player what he wants.
- The Moveset window says in the tooltip of a choice what the move does, and names the two speeds of a move: Walks At, Runs At.
- Fixed: a `FloatRange` showed the name of its field even where the inspector around it gave it another label.

## [0.11.0] - 2026-12-28

- New: `Moveset`, the way a character fights as one table: the moves it knows, and in which situation, at which distance and how
  often it chooses which of them. `MovesetTask` runs it inside a State Tree, which goes on deciding when there is a fight. The AI
  implements `IFighter`, an attack of the game `IMoveTask`. Moves have a cooldown that can leave a share of their weight, end
  when the target steps into the personal space or gets away, and cannot be cut short once they are committed. Situations can
  wait for an event, with a chance, a delay and a cooldown, or follow an attack of the character itself.
- New: movesets are based on each other. A child only holds what is different, so hundreds of kinds can share what they have in
  common, and a change of the parent reaches all of them.
- New: the Moveset window. Every situation is a ruler of distance whose edges and shares are dragged with the mouse. Inherited
  parts are dimmed and become its own when they are changed. In Play Mode it shows what the selected AI chose, from what, and what
  spoke against the rest.
- New tasks: `ApproachTargetTask`, `WalkAroundTask` and `BackOffTask`, with a `WalkPace` that changes now and then. They measure
  the room between the two bodies, so the size of a character does not matter.
- `StateTask.OnEvent`: a running task hears an event that no transition took.
- `PlayMontageTask` and `ActivateAbilityTask` can be moves of a moveset; their Kind says what they do.
- `CrowdRing.PlaceAround`: where to go to be so far from a target, with or without a ring around it.
- New: `FloatRange`, two numbers with one line in the inspector.
- Fixed: the clock of a State Tree began at 0 again when the tree was started again, for example because its component had been
  switched off for a moment, but the cooldowns of its states still counted by the old one. After a minute of play a cooldown of
  2 s then took a minute longer. The clock now goes on.

## [0.10.2] - 2026-12-27

- Fixed: `Perception` never let go of somebody who was in sight when he stopped mattering to it, for example because he died
  and its `Whom` leaves the dead out. Whoever does not fit `Whom` any more is forgotten at once, with the event `Forgotten`.

## [0.10.1] - 2026-12-27

- Fixed: with `FootPlacement`, both legs flew backwards as soon as a foot came over a slope, a step or the edge of something. The
  import of a clip took its movement out of the IK goals of hands and feet as well, although Unity stores them relative to the
  body; the further a clip had moved, the further behind the body its goals were. Clips are imported again by themselves.

## [0.10.0] - 2026-12-27

- New: Animation Import takes clips that were made for another human skeleton, for example by Mixamo. Add one character with that
  skeleton, in T-pose and with the Humanoid rig, to **Other Skeletons** in the settings of the window. Such a clip has no bone
  that carries the character, so its way is worked out from the body: it stays between the feet while both stand, goes with
  the hips otherwise, and keeps the height of the ground, also from one level to another. It can be a Pose or an Action.
- A file that cannot be imported is explained in a dialog instead of an error in the console.

## [0.9.0] - 2026-12-27

- New: an AI can go over NavMesh links in its own way, such as jumping down a ledge. Implement `ILinkCrosser` beside
  `IPathMover`: the `PathFollower` stops at the start of a link, asks the body to cross it, and finds its way anew from where
  it arrives. A body without it walks straight over a link, as before.
- `PathFollower.IsLink` tells whether the way between two corners of a path goes over a link, which `NavMeshPath` does not.
- `Perception.Concerns` is public now: whether somebody matters to this AI at all.

## [0.8.0] - 2026-12-27

- The Montage Editor draws the path of every sweep window with that window's own edge, so a blade and a fist in one montage are
  both right, and shows how thick the area is while the window is open.
- `ISweepNotify.RadiusWith` tells that thickness. It is optional: without it only the path is drawn, as before.
- The ends of `ISweepNotify.Edge` can be names of `HumanBodyBones`, such as "LeftHand", whatever the bones of the model are called.
- New: `CapsuleLines` gives the lines of a wire capsule, to draw one in the game or in the editor.

## [0.7.0] - 2026-12-26

- New: `GaitPace` lets a character walk slower than its slowest walking clip without dragging its feet. The clip plays as slowly
  as the character walks, instead of being mixed with standing; from the speed of the clip upwards nothing changes.
- `SyncGroupPlayer.Tick` takes how fast the clips play as a second, optional parameter; `SyncGroupPlayer.SlowestWalk` tells the
  speed of the slowest walking clip of a tree.
- **After the update choose Tools > LazyDude > Sync Blend Trees once.** It adds the parameter `GaitRate` to your Animator
  Controllers. Without it a warning says so, and the clips always play at full speed.

## [0.6.0] - 2026-12-26

- New: characters of other sizes. Scale the object of a character, and the way of its clips grows with it: root motion with and
  without Motion Warping, paired animations, stops by distance, the recorded path of the hand, and how far a foot is placed up
  or down. At size 1 nothing changes.
- `DistanceMatching.MatchDistance` and `MotionWarping.Step` take the size as a last, optional parameter.
- Distances you set stay metres: Max Distance of a warp window, warp targets, and the places of the roles in a paired animation.

## [0.5.0] - 2026-12-26

- New: **Attack Tokens** on a target let those who fight it take turns. There are only so many tokens; who waits longest comes
  first, rather somebody near and in view, and blows of two attackers keep a time between them.
- New: **Crowd Ring** on a target shares out the directions around it, so that several enemies do not stand in one spot.
  `CircleTask` keeps to its place by itself. The values of both are in one **Crowd Settings** asset.
- New: `PathFollower.Detour` changes the steps on a path; with `CrowdRing.WayPast` those who walk go past each other.

## [0.4.0] - 2026-12-26

- New: the state tree task **Circle Target** goes around the target at a distance and keeps looking at it. It stays on one side,
  follows an edge that leaves its circle, turns back at a wall, and stands when there is no room. Derive from `CircleTask` when the distances come from your own data.
- New: `PathFollower.Steer` walks in a direction without a path, and `PathFollower.IsFree` tells whether the NavMesh goes on that way.

## [0.3.0] - 2026-12-26

- New: a montage section can begin anywhere in its clip (`MontageSection.start`), so the good part of one clip can follow the good
  part of another. All times of a section, its notifies and `MontagePlayback.Time` are seconds of the clip.
- New: a section can bring its own blend (`ownBlend`, `blendIn`) instead of the one of the montage.
- The Montage Editor shows the part of the clip that is played and warns about sections outside their clip and events before
  the section.
- Changed: `MontageSection.length` is now `end`; `Length` tells how much is played. Assets keep their values; code that made
  sections or read `length` has to use the new names.
- Changed: a section that goes on somewhere else in the same clip is blended too; before, the pose jumped.

## [0.2.2] - 2026-12-26

- Fixed: while the clocks of a paired animation stood still, for example in a hit stop, the way of the last frame was counted again
  every frame, so both characters jumped when time went on.

## [0.2.1] - 2026-12-26

- Fixed: while the clock of a character stood still, `PoseInertializer` let the pose of the clip through, so a pose change that
  was fading jumped. It now holds the pose it drew last.
- Fixed: `PoseInertializer` compared rotations with `==`, which takes a tenth of a degree for nothing, so slow bones followed their
  clip in small steps.

## [0.2.0] - 2026-12-26

- New: `LimbIK` keeps hands and feet exactly at a place, on any Humanoid: from code with `Hold`, or in a montage with a
  **Limb IK** window. The hips give way when a limb is too short.
- New: `LimbStepper` lets a character climb a ladder rung by rung.
- `MotionWarpWindow` has `Progress` and `Climb`, curves for when the way and the height are covered, and `Arc` for jumps.
  Montages that do not use them play as before.

## [0.1.1] - 2026-12-26

- Fixed: a copy of a character that already runs (`Instantiate` on an object of the scene) stood without animation. `AnimatorGraph`
  now hands its Animator Controller on to the copy.

## [0.1.0] - 2026-12-25

- First modules, still changing without notice.
- Core: interpolation, angle and pose helpers.
- Tags: gameplay tags with containers, queries, counters, pickers and the Gameplay Tags window.
- Core: a clock per character and one for the world, pooled one-shot sounds and effects.
- Animation: montages and notifies with an editor, motion warping, animation import, locomotion parts.
- Abilities: attributes, gameplay effects, abilities with tasks, gameplay cues.
- Debugging: Gameplay Debugger over the game and as a window.
- Gameplay: messages by tag, chooser tables, surface types; cues can differ by surface.
- AI: state trees with an editor window, perception, environment queries, smart objects.
- Tools: Play From Here, cheats, data validation, asset tables.
- Animation: paired animations, look at, hit reactions, ragdolls with a builder.
- Debugging: Rewind, which records the last seconds and shows them again on the characters.
- Saving: save games with slots, saved objects, upgrades and a window.
- Fixed: legs flew up when the animation changed in several frames in a row (`PoseInertializer`). What is left of an older
  change now goes on fading instead of being carried on at full speed.
- Fixed: a character with `ActorClock.KeepNormalSpeed` got one frame that was too long when a slow motion began, and frames that
  were too short while it ended. The clock now makes up for the speed that the frame was made with, not for the next one.
- Works with **Enter Play Mode Options** that skip the domain reload, the default of new projects: nothing of the last run
  is left in the next one.
