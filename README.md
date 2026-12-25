# LazyDude

The project in which the LazyDude package is made. Games only use the package; none of them is needed here.

| Folder | What it is |
|---|---|
| `Packages/com.lazydude.framework` | **The package**: the only folder a game needs |
| `Assets/Arena` | The demo game. Open `Arena.unity` and press Play |
| `Docs` | The plan and one spec with test results per system, in Burmese |
| `Tools` | Scripts: compile, tests, playtests and the makers of the Arena's assets |

Open it with Unity 6000.7.

## Use the package in a game

- **On this computer:** in the game open the Package Manager, press **+**, choose **Install package from disk** and pick
  `Packages/com.lazydude.framework/package.json` of this project. A change made here is in the game at once.
- **For a friend:** give them the folder `Packages/com.lazydude.framework`; they put it into the `Packages` folder of
  their project.

## Change the Arena

Work in `Assets/Arena`, then choose **LazyDude Project > Save Arena Into the Package**. It puts the finished state into the
package, where the Package Manager offers it as a sample.
