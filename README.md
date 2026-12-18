# Beetle Garage Theme

A cosy orange pixel-art desktop theme for Windows 11, with a live desktop companion called **Claude Buddy**.

![Beetle Garage wallpaper](Beetle%20Garage%20Wallpaper/01%20-%20light%20100%25.png)

| Part | What you get | Needed? |
|---|---|---|
| **Wallpaper** | A pixel-art garage with a Beetle car, in two versions (with and without Buddy on the roof) | Core |
| **Claude Buddy** | A small orange pixel character who sits on the car roof, greets you by name, types while you type and naps when you're away | Core |
| **Taskbar theme** | A rust-coloured taskbar and pixel-art icons for common pinned apps | Optional |
| **Rainmeter clock** | Recolours the "Mond" Rainmeter clock skin to match | Optional |

---

## Contents

- [Quick install](#quick-install)
- [Requirements](#requirements)
- [Claude Buddy](#claude-buddy)
- [Taskbar theme](#taskbar-theme)
- [Rainmeter clock](#rainmeter-clock)
- [Undo / uninstall](#undo--uninstall)
- [Building from source](#building-from-source)
- [Folder layout](#folder-layout)
- [Troubleshooting](#troubleshooting)

---

## Quick install

1. **Download** this repo: click **Code → Download ZIP**, then unzip it.
2. **Move the folder** somewhere it can stay, for example `Documents\Beetle Garage Theme`. Claude Buddy and the taskbar icons run from this folder, so don't delete it after installing.
3. Right-click **`Install.ps1`** → **Run with PowerShell**.
4. Answer the questions:

   | Question | What it does |
   |---|---|
   | Your name | Buddy greets you with "Hey <name>!!!". Leave it empty for "Hey there!!!". |
   | Claude Code? | Adds hooks so Buddy says "All done!" and "I need your answer!" (only if you use [Claude Code](https://claude.com/claude-code)). |
   | Theme the taskbar? | Runs `Taskbar Theme\apply.ps1` (rust colour and pixel-art icons). |
   | Rainmeter clock? | Runs `Rainmeter\patch-mond-clock.ps1`. |

The installer always:
- sets the garage wallpaper (Fill)
- adds Claude Buddy to Startup, so he starts when you sign in
- starts Claude Buddy

> **Windows blocked the script?** Open PowerShell in the folder and run
> `powershell -ExecutionPolicy Bypass -File .\Install.ps1`
> Windows may also mark downloaded files as blocked. Right-click the zip → Properties → **Unblock** before unzipping.

---

## Requirements

- **Windows 11.** Windows 10 mostly works too.
- **Nothing to install** for the wallpaper and Claude Buddy. He's a single small `.exe` that uses the .NET Framework 4.8 built into Windows.
- Optional: **[Windhawk](https://windhawk.net)** with the **Windows 11 Taskbar Styler** mod. If you have it, the installer paints the taskbar rust through Windhawk, which works with any Windhawk theme. Without it, the taskbar uses Windows' own accent colour.
- Optional: **[Rainmeter](https://www.rainmeter.net)** with the **Mond** skin, for the clock colours.

---

## Claude Buddy

A 16-pixel-wide orange character drawn on the same 7-pixel grid as the wallpaper, so he looks painted into it.

### What he does

| When | Buddy |
|---|---|
| He starts (at sign-in, or when you open `ClaudeBuddy.exe`) | Appears on the taskbar, **jumps onto the car roof**, then **waves** and says **"Hey <name>!!!"** |
| Every 30 minutes | Waves and greets you again. If he's asleep, he wakes up for it. |
| You use the keyboard | Sits at a little **desk with a monitor** showing scrolling code and **types** |
| No keyboard for 1 minute | Closes his eyes and **naps** (floating z's) |
| A window covers the car | Hops down to the taskbar; jumps back up when the car is visible again |
| Claude Code finished (optional hooks) | Celebrates with sparkles and says **"All done!"** |
| Claude Code needs permission (optional hooks) | Bounces and says **"I need your answer!"** |
| Memory is nearly full / battery under 20% | Warns you (can be turned off) |
| A full-screen app or game is in front | Hides until it's gone |

While Buddy is out, he switches the wallpaper to the **empty-roof** picture so there's only one of him. When he closes, he switches back to the picture with him **painted on the roof**. He only swaps between these two garage pictures and never touches any other wallpaper.

### Using him

- **Right-click** for the menu: *Open VS Code*, *Memory and battery warnings*, *Hide for 1 hour*, *Close*.
- **Left-click** clears an "All done!" or question bubble and brings VS Code to the front.
- **Drag** him sideways along the taskbar to move him. The spot is remembered.

### Settings: `Claude Buddy\settings.txt`

```ini
taskbarOffset=154   ; where he sits on the taskbar (distance from the right edge)
warnings=1          ; 1 = memory and battery warnings on, 0 = off
name=Sam            ; shown in the greeting; empty = "Hey there!!!"
```

After editing, restart him: right-click → Close, then open `ClaudeBuddy.exe`.

### Privacy

- For typing he only checks *whether* a key is down, never *which* key. Nothing is recorded, saved or sent anywhere.
- He makes no network connections and doesn't touch the registry.
- The Claude Code hooks pass him only the session id, the project folder and the log file path. Prompts and tool contents are cut off before they reach him.

### Performance

Measured on a 12-core laptop: about **0.03% CPU** (around 0.3% of one core while typing) and **about 47 MB RAM**. He only redraws when something changes.

### Claude Code hooks (optional)

The installer can add these hooks to `%USERPROFILE%\.claude\settings.json`, after saving a backup copy as `settings.json.before-buddy`:

| Claude Code event | Sends |
|---|---|
| `UserPromptSubmit`, `PreToolUse` | `work` |
| `Notification` (matcher `permission_prompt`) | `ask` |
| `Stop` | `done` |
| `SessionEnd` | `end` |

Each hook runs `"<folder>/Claude Buddy/ClaudeBuddy.exe" hook <event>` asynchronously, so Claude Code never waits for him. They take effect in new Claude Code sessions.

---

## Taskbar theme

![Taskbar icons](Taskbar%20Theme/preview.png)

`Taskbar Theme\apply.ps1`:

1. **Backs up** your pinned shortcuts and colour settings to `Taskbar Theme\backup\`. This happens only the first time, so your originals are never overwritten.
2. **Gives pinned apps pixel-art icons**, matched by what each shortcut opens rather than its name:

   | Icon | App |
   |---|---|
   | `</>` | Visual Studio Code |
   | ∞ | Visual Studio |
   | IJ | IntelliJ IDEA |
   | branch | GitHub Desktop |
   | globe | Microsoft Edge |
   | folder | File Explorer |
   | monitor | This PC |
   | trash can | Recycle Bin |
   | bars | Power BI Desktop |
   | database | SQL Server Management Studio |
   | mouse | gaming-mouse tools (shortcut name contains "mouse") |

   Other pinned apps keep their normal icons.
3. **Sets the rust colour:**
   - **With Windhawk's Taskbar Styler:** adds one style (`Fill=#7A3A22` on the taskbar background) on top of your current Windhawk theme. This asks for admin, because Windhawk keeps its settings in HKLM. The Windows accent stays off Start and the taskbar, so search and the notification center stay dark.
   - **Without Windhawk:** sets a rust accent palette and turns on *Show accent colour on Start and taskbar*.
4. **Restarts Explorer** to refresh the icons. The taskbar disappears for a few seconds and open File Explorer windows close.

Colours used: rust `#7A3A22`, Buddy orange `#D97756`, bright orange `#FF7A2D`, cream `#FFE1C8`, dark tile `#2B1A14`.

**Custom icons:** edit the drawings in `Taskbar Theme\make-icons.ps1`. Each icon is a 16×16 grid, drawn with simple `Rc` (rectangle), `H` and `V` (line) and `P` (pixel) calls. Run it to regenerate `icons\*.ico` (sizes 16 to 256 px) and `preview.png`. To add an app, also add a line to `Get-IconName` in `apply.ps1`.

> While an app is running, Windows sometimes shows the app's own window icon instead of the pinned shortcut's icon. That's Windows behaviour.

---

## Rainmeter clock

`Rainmeter\patch-mond-clock.ps1` recolours the **Mond** clock skin by *Connect-R* that you already have installed:

- day name in cream, date and time in orange
- a soft rust shadow behind the text so it reads well on the wallpaper
- a row of seven pixel blocks between the day and the date

It finds your skins folder from `Rainmeter.ini`, saves the original as `Clock.ini.before-garage`, and refreshes the skin. The Mond skin itself isn't included here; it belongs to its author.

---

## Undo / uninstall

| Part | How to undo |
|---|---|
| Claude Buddy | Right-click **`Claude Buddy\Uninstall.ps1`** → Run with PowerShell. Closes him (painted wallpaper back), removes him from Startup and removes his Claude Code hooks (backup: `settings.json.before-buddy-uninstall`). Then delete the folder if you like. |
| Taskbar theme | Run **`Taskbar Theme\restore.ps1`**. Restores your original pinned shortcuts, accent colours and Windhawk settings (asks for admin if Windhawk was changed), then restarts Explorer. |
| Rainmeter clock | Copy `Clock.ini.before-garage` back over `Clock.ini` in the Mond skin's `Clock` folder, then refresh the skin. |
| Wallpaper | Settings → Personalization → Background. |

---

## Building from source

Claude Buddy is one C# file: `Claude Buddy\source\ClaudeBuddy.cs` (C# 5, .NET Framework 4.8, WinForms, layered window).

1. Close Buddy: right-click → Close, or run `ClaudeBuddy.exe quit`.
2. Run `Claude Buddy\source\build.ps1`. It uses the `csc.exe` that ships with Windows (`%WINDIR%\Microsoft.NET\Framework64\v4.0.30319`) and writes `ClaudeBuddy.exe` next to `settings.txt`.

Command line:

```text
ClaudeBuddy.exe              start him, or wake and greet if he's already running
ClaudeBuddy.exe quit         close him and put the painted wallpaper back
ClaudeBuddy.exe hook <what>  used by Claude Code hooks: work | ask | done | end
```

He finds the wallpapers in `..\Beetle Garage Wallpaper\` relative to his own folder, so keep the folder layout below.

---

## Folder layout

```text
Beetle Garage Theme/
├─ Install.ps1                     one-step installer
├─ README.md
├─ Beetle Garage Wallpaper/
│  ├─ 01 - light 100%.png          garage with Buddy painted on the roof
│  └─ 02 - empty roof.png          used while Buddy is out
├─ Claude Buddy/
│  ├─ ClaudeBuddy.exe
│  ├─ settings.txt
│  ├─ Uninstall.ps1
│  └─ source/  ClaudeBuddy.cs, build.ps1
├─ Taskbar Theme/
│  ├─ apply.ps1  restore.ps1  restore-windhawk.ps1  windhawk-rust.ps1
│  ├─ make-icons.ps1  preview.png
│  └─ icons/  *.ico
└─ Rainmeter/
   └─ patch-mond-clock.ps1
```

---

## Troubleshooting

| Problem | Fix |
|---|---|
| Buddy stays on the taskbar | A window covers the car. Minimize it, or check that the wallpaper is one of the two garage pictures. Right-clicking the desktop and choosing a different wallpaper turns the car off. |
| Buddy is in the wrong place on the car | The wallpaper must be set to **Fill**: Settings → Personalization → Background → Choose a fit → Fill. |
| No greeting with my name | Check `name=` in `Claude Buddy\settings.txt` and restart him. |
| Taskbar still black with Windhawk | Your Windhawk theme may target a different element. Open the Taskbar Styler mod in Windhawk and check that the custom style `Fill=#7A3A22` is listed. |
| Icons didn't change | Restart Explorer, or sign out and back in. Windows caches icons. |
| "All done!" never shows | The hooks only work in **new** Claude Code sessions, and only if you said yes to them during install. |
| Script won't run | See the note under [Quick install](#quick-install) about `-ExecutionPolicy Bypass` and unblocking the zip. |

---

## License

[MIT](LICENSE) © 2026 Sashika Dilmina. The Mond Rainmeter skin, Windhawk and Rainmeter belong to their own authors and aren't part of this repo.
