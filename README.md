# LazyDude

The project in which the LazyDude package is made. Games only use the package; none of them is needed here.

| Folder | What it is |
|---|---|
| `Packages/com.lazydude.framework` | **The package**: the only folder a game needs |
| `Docs` | The plan and one spec with test results per system, in Burmese |
| `Tools` | Scripts: compile, tests |

Open it with Unity 6000.7.

## Use the package in a game

In the game open the Package Manager, press **+**, choose **Install package from git URL** and enter:

```
https://github.com/naymyomhan/Lazy-Dude-Unity.git?path=/Packages/com.lazydude.framework#v0.29.0
```

Or write it into `Packages/manifest.json`:

```json
"com.lazydude.framework": "https://github.com/naymyomhan/Lazy-Dude-Unity.git?path=/Packages/com.lazydude.framework#v0.29.0"
```

The end of the address is the version. To update, write a newer one there; the
[changelog](Packages/com.lazydude.framework/CHANGELOG.md) says what changed. Git has to be installed.

## Release a version

1. Run the package tests: `bash Tools/test.sh`.
2. When behaviour changed, play a game that uses the package against this folder: in a copy of the game, let its manifest
   point here with `file:<this folder>/Packages/com.lazydude.framework`.
3. Raise `version` in `package.json`, give the changelog a section with that number, and write it into the addresses above
   and in the README of the package.
4. Commit, tag the commit `v<version>`, push the branch and the tag. A tag that was pushed never moves.
