# Arena

A small ruined court with two guards. It shows how the modules of LazyDude work together, with about 900 lines of game code.

**You need:** the Universal Render Pipeline (the materials use its Lit shader). Input works with the Input System package and with the old Input Manager; gamepads need the Input System.

**Start:** open `Arena.unity` and press Play.

| Button | Gamepad | What |
|---|---|---|
| W A S D, mouse | Sticks | Move, look |
| Shift | Half a stick | Walk without a sound |
| Left mouse | RB | Attack, three blows in a row; from behind, a stab |
| Space | B | Dodge |
| R | X | Drink from the flask |
| E | A | Rest at the fire: heals, brings the guards back and saves |
| F1, F4 | | Gameplay Debugger, cheats |

## Where to look

| Module | File |
|---|---|
| Tags | `Scripts/ArenaTags.cs`: tags as constants that every picker shows |
| Attributes | `Scripts/FighterStats.cs` |
| Abilities, effects, cues | `Data/Ability_*`, `Data/Effect_*`, `Data/Cues`; most of them without code, through `Scripts/MontageAbility.cs` |
| Montages, motion warping | Double-click `Data/Montage_Attack`. The purple windows bring the fighter to its enemy; `Scripts/SwordSwing.cs` is a montage event of the sample's own |
| Paired animation | `Data/Backstab`, `Scripts/BackstabAbility.cs` |
| Hit reaction, ragdoll, look at | On the child `Body` of the prefabs; `Scripts/Fighter.cs` tells them when |
| Chooser | `Data/Chooser_GetUp`: gets up from the back or from the stomach |
| State tree, environment query | Double-click `Data/Tree_Guard`, best while the game runs; `Data/Query_Circle` |
| Perception, smart objects | `Prefabs/Guard`; the objects `Bench` and `Post` in the scene |
| Messages | `Scripts/ArenaHud.cs` listens, `Scripts/ArenaGame.cs` sends |
| Save games | `Scripts/ArenaGame.cs`; the player and the pots carry a `SavedObject` |
| Cheats | The last lines of `Scripts/ArenaGame.cs` |
| Rewind | **Tools > LazyDude > Rewind**: switch Record on, play, then pause and drag through time |

Everything in `Art` was computed for this sample: the model, the clips, the sounds and the textures. Use it under the licence of the package.
