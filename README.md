# Amazing Ninja 🥷

An endless-runner game made with C# and Windows Forms. Run across colored platforms, jump over the gaps, slash the red swordsmen and dodge the running ninjas. See how far you can go.

## How to play

| Key | Action |
| --- | --- |
| `Space` / `↑` / `W` | Jump. Press again in the air for a **double jump** |
| `Enter` / `J` / `F` | Sword attack |
| `P` / `Esc` | Pause |
| `F11` | Toggle full screen |

* **Red swordsmen.** Attack them before you reach them. Each one you defeat is worth **1 point**. If you get too close, or land right behind one, they strike first.
* **Running ninjas.** You can't cut these. Jump over them.
* **Gaps and walls.** Falling into a gap or running into the side of a taller platform ends the run.
* The game gets faster the longer you survive. Your best score is saved between sessions.

## Running the game

### Option 1: download a build
Get `AmazingNinja.zip` from the releases or the pull request. Unzip it and run `Amazing Ninja.exe`. Keep the `Assets` folder next to the `.exe`. You need Windows with .NET Framework 4.7.2 or newer, which comes with Windows 10 and 11.

### Option 2: build it yourself
1. Open `Amazing Ninja.sln` in Visual Studio 2019 or newer, with the ".NET desktop development" workload.
2. Press **F5**.

From the command line you can use `msbuild "Amazing Ninja.sln" /p:Configuration=Release`. The game then ends up in `Amazing Ninja/bin/Release/`.

On Linux or macOS it also runs with Mono: `xbuild "Amazing Ninja.sln" /p:Configuration=Release && mono "Amazing Ninja/bin/Release/Amazing Ninja.exe"`.

Start the game with `--autoplay` to let the computer play. That's how the demo was recorded.

## Project layout

```
Amazing Ninja/
  Program.cs        entry point, loads the images
  GameForm.cs       window, ~60 FPS game loop, keyboard/mouse, scaling to the window
  Game.cs           game rules: platforms, physics, enemies, scoring, drawing
  Sprites.cs        animation + sprite loader (every image is loaded once)
  Assets/Sprites/   game-ready animation frames (transparent PNG, shared size & anchor)
  Assets/UI/        title, play button, tutorial and game-over images
art-source/         the original artwork the sprites are made from
tools/process_sprites.py   rebuilds Assets/ from art-source/ (needs Python, Pillow, numpy)
```

### About the sprites
Every character frame is a 200×160 PNG with real transparency. The character's feet sit at the same anchor point (80, 150) in every frame. That's why running, attacking, jumping, landing and dying flow into each other without the ninja jumping around on screen. If you change or add artwork in `art-source/`, run `python3 tools/process_sprites.py` to rebuild the frames.
