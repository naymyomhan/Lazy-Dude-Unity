# LazyDude

The home of the Unity package `com.lazydude.framework`: gameplay systems and editor tools for the user's own games and friends. It is not a public release; do not raise licences or trademarks unless the user says they will publish it.

- Always reply to the user in **Burmese**, short and complete: the point first. They know C# well.
- Code, comments and commit messages are in English. Every public member of the package has a doc comment.
- **No hot fixes.** Find the root cause and build the proper solution; do not offer the shortcut.
- Never guess: check names, menus and behaviour in the docs, the source or the project first.
- The package never names a game, a game's folders or "Unreal". Unreal source may be read to learn an idea, never copied or translated.
- Commit after each finished task. Push only when asked.

## Facts

- Plan and specs: `Docs/Plan.md`, tasks `UE_xx`. A change of a system also updates its spec, the README and the CHANGELOG of the package.
- `bash Tools/compile.sh`, `bash Tools/test.sh` (package tests; also says when `Assets/Arena` was not saved into the package). The editor has to be open.
- Playtests of the demo, with the Arena scene open: `bash Tools/arena/tests.sh Fight Guard Stab Rest Load`. They mute the sound.
- `Tools/arena/make.sh` runs the makers of the Arena's model, clips, data and scene.
- `_Output/` is scratch and not in git.
- The game `S:/Unity/Do_Not_Give_Up_Unity` uses the package from here by a relative path in its `Packages/manifest.json`: a change here is in the game at once, so run the playtests of the game after changing behaviour. Do not rename or move this folder without changing that line.
