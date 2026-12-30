# Hanamori: The Cracked Mirror

An anime action RPG for Android, made in Unity 6.3 LTS (6000.3.31f1) with the Universal Render Pipeline.
Six VRoid heroes or your own `.vrm`, an open valley, swords and wands, armor, leveling, quests, a shop and a boss.

## Build it with Unity Build Automation

1. In the Unity dashboard, open Build Automation and connect this repository.
2. Add an Android build with Unity 6000.3.31f1, the bundle ID `app.hanamori.unity` and an auto-generated debug keystore.
3. Start the build, then open the share link on your phone.

On a computer, open this folder in Unity 6000.3.31f1 and press Play in `Assets/Scenes/Main.unity`.
Move with WASD, attack with J, skill with K, dodge with L, jump with Space, swap weapons with Q, potion with H, talk or open with E, bag with Tab.

## Where things are

The scene is empty on purpose. `Game.cs` builds everything when the game starts.

| File in `Assets/Scripts` | What it holds |
|---|---|
| `Data.cs` | Every number and text: heroes, weapons, armor, enemies, camps, quests |
| `G.cs` | The player's progress, bag, stats and saving |
| `Game.cs` | Title, quests, shopkeeper, chests, cameras, graphics settings |
| `Hero.cs`, `Foe.cs`, `Bolt.cs` | Fighting |
| `Gear.cs` | Weapon and armor models |
| `World.cs`, `WorldBuild.cs` | The valley |
| `Vroid.cs`, `VrmFile.cs`, `Clips.cs` | Characters, loading a `.vrm`, animations |
| `Hud.cs`, `HudPanels.cs`, `Paint.cs` | Touch controls, menus, drawing on the screen |

`Tools~/make_assets.py` made the files in `Assets/Resources` from the first version of the game. Unity ignores that folder.

Licenses are in [CREDITS.txt](CREDITS.txt).
