# LazyDude

The home of the Unity package `com.lazydude.framework`: gameplay systems and editor tools for the user's own games and friends. Licence: Apache 2.0.

- Always reply to the user in **Burmese**, short and complete: the point first. They know C# well.
- Code, comments and commit messages are in English. Every public member of the package has a doc comment.
- **No hot fixes.** Find the root cause and build the proper solution; do not offer the shortcut.
- Never guess: check names, menus and behaviour in the docs, the source or the project first.
- The package never names a game, a game's folders or "Unreal". Unreal source may be read to learn an idea, never copied or translated.
- Commit after each finished task. A tested fix or feature is released as a new version and pushed without asking (the user agreed on 2026-12-25); how: `README.md`. A fault that a game finds in the package is fixed here, never worked around in the game.

## Facts

- Plan and specs: `Docs/Plan.md`, tasks `UE_xx`. A change of a system also updates its spec, the README and the CHANGELOG of the package.
- `bash Tools/compile.sh`, `bash Tools/test.sh` (package tests). The editor has to be open.
- There is no demo game: the user does not want one in this project. The game below is where the systems are played.
- Public repo: `https://github.com/naymyomhan/Lazy-Dude-Unity`. Everything pushed can be read by anyone: no private names, paths or keys.
- Games use the package by a version tag of that repo, so a change here reaches a game only when a new version is released and the game asks for it. How to release: `README.md`. Never move a tag that was pushed.
- When behaviour changed, run the playtests of a game against this folder before releasing.
