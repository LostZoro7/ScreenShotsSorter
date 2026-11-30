# ScreenShotsSorter

A small Windows app that gathers screenshots from all your game and app folders into one place, automatically, in the background.

Tools like AMD Software, NVIDIA App/GeForce Experience and others save screenshots into a separate subfolder for every game. ScreenShotsSorter watches those folders and moves every new screenshot into a single folder you choose, so you never have to dig through ten different directories.

<p align="center">
  <img src="https://i.ibb.co.com/BKLyBrny/image.png" alt="ScreenShotsSorter window">
</p>

## Features

- **Pick a root folder, get all subfolders.** Add your capture tool's main screenshot folder once and every game folder inside it is watched, including folders created later. Add as many root folders as you like.
- **Runs quietly in the background.** Designed to stay light on resources: by default it reacts to new files as they appear instead of constantly scanning.
- **Check interval.** Prefer scheduled checks? Choose Instant, 5 sec, 10 sec, 30 sec, 1 min or 5 min.
- **Safe moving.** Waits until the capture tool has finished writing a file before moving it.
- **Duplicate handling.** If a file name already exists, rename it with a timestamp, skip it, or replace it.
- **File types.** Choose which extensions to move (default: png, jpg, jpeg, bmp, webp).
- **Start with Windows**, optionally **start hidden**.
- **Hide it your way.** Show or hide the tray icon, and keep the window out of the taskbar.
- **Choose what closing the window does.** Ask each time, keep running in the background, or quit.
- **Recent activity.** The window lists the latest sorted files, including ones moved while it was closed.
- **Pause** and **Sort now** controls.

## Requirements

- Windows 10 or 11 (64-bit)
- [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0) (x64)

## Download and install

1. Download `ScreenShotsSorter.exe` from the [Releases](https://github.com/LostZoro7/ScreenShotsSorter/releases) page.
2. Put it anywhere you like and run it.

No installer is needed. If you enable **Start with Windows**, don't move the exe afterwards, or turn the switch off and on again.

**Windows may show "Windows protected your PC" the first time.** The app isn't code-signed. Click **More info**, then **Run anyway**.

## Getting started

1. Click **Add** and choose the main screenshot folder of your capture tool (for example the folder that contains all the per-game subfolders). Subfolders are included automatically.
2. Under **Move screenshots to**, click **Browse** and pick your destination folder.
3. That's it. New screenshots are moved as they appear.

> Screenshots are **moved**, not copied. They are removed from the source folders.

## Settings

| Setting | What it does |
| --- | --- |
| Folders to watch | Root folders to monitor, subfolders included |
| Move screenshots to | Destination folder |
| Check for new screenshots | Instant, or every 5 sec to 5 min |
| Start with Windows | Launches at sign-in |
| Start hidden | Skips opening the window when launched at sign-in |
| Show tray icon | Turn off to hide the app completely |
| Hide from taskbar | Keeps the window out of the taskbar |
| When I close the window | Ask me, keep running, or quit |
| If a file name already exists | Rename, skip or replace |
| File types | Extensions to move |

Settings are saved automatically.

### Running fully hidden

If you turn the tray icon off, nothing is visible while the app runs. To get the window back, just launch `ScreenShotsSorter.exe` again. It opens the window of the copy that is already running.

## Privacy and what it touches

- It only moves image files between folders you choose.
- It doesn't use the internet and doesn't collect or send any data.
- Settings are stored locally in `%AppData%\ScreenShotsSorter\settings.json`. Deleting that folder resets the app to its defaults.
- If you turn on **Start with Windows**, it adds one entry named `ScreenShotsSorter` under `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Run`. Turning the switch off removes it.

## How it works

By default the app uses Windows file-system notifications, so it does nothing until a new image file actually appears. In interval mode it stops watching, sleeps, and scans your folders once every N seconds instead. Either way, each file is checked to make sure it is no longer being written before it is moved. Files that were saved while the app wasn't running are picked up by a scan when it starts.

If the destination folder is inside a watched folder, files already in the destination are ignored.

## Build from source

ScreenShotsSorter is a WPF app (C#, .NET 8), so it can only be built on Windows.

### What you need

- Windows 10 or 11 (64-bit)
- The [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). The runtime alone is not enough to build. To check, run `dotnet --version` in a terminal; it should print `8.x.x`.
- [Git](https://git-scm.com/downloads) (only to clone the repository)
- Optional: Visual Studio 2022 (version 17.8 or newer) or any editor you like

### Quick build

```
git clone https://github.com/LostZoro7/ScreenShotsSorter.git
cd ScreenShotsSorter
build.bat
```

The finished app is `publish\ScreenShotsSorter.exe`. It is a single small file; the machine running it needs the [.NET 8 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/8.0).

### Build with the command line

`build.bat` runs this command, which you can also run yourself:

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```

Other useful commands, all run from the project folder:

| Command | What it does |
| --- | --- |
| `dotnet run` | Builds and starts the app straight from source (debug build) |
| `dotnet build` | Debug build only, output in `bin\Debug\net8.0-windows\` |
| `dotnet publish ...` | Release build as shown above |

### Build with Visual Studio

1. Open `ScreenShotsSorter.csproj` (or open the folder).
2. Choose **Debug** or **Release** and press **F5** to run, or use **Build > Publish** for a release build.

### A version that needs no runtime

To make an exe that runs on PCs without the .NET runtime installed, change `--self-contained false` to `--self-contained true` in the publish command. The file will be much larger (over 100 MB).

### Before you rebuild

The app allows only one running copy, and it keeps running in the background when you close its window. A running exe also can't be overwritten. Before rebuilding, quit it completely: right-click its tray icon and choose **Quit**, or end `ScreenShotsSorter.exe` in Task Manager. Otherwise you will either get a "file in use" error or keep seeing the old version.

### Optional settings

- **Icon:** put an `app.ico` file next to `ScreenShotsSorter.csproj` and rebuild. It is used for the exe, taskbar, window and tray. Include 16, 24, 32, 48 and 256 px sizes.
- **Version:** change `<Version>` in `ScreenShotsSorter.csproj`. It is shown at the bottom of the window.
- **No debug file:** add `<DebugType>none</DebugType>` to the `PropertyGroup` in `ScreenShotsSorter.csproj` if you don't want the `.pdb` file next to the exe.

### Troubleshooting

| Problem | Fix |
| --- | --- |
| `dotnet` is not recognized | Install the .NET 8 SDK, then open a new terminal |
| "SDK not found" or a wrong version | Run `dotnet --list-sdks` and check that an 8.x SDK is listed |
| Build fails with a "file is in use" error | The app is still running. Quit it (see above) and build again |
| The exe won't start on another PC | Install the .NET 8 Desktop Runtime there, or make a self-contained build |
| The app looks unchanged after a rebuild | The old copy is still running in the background. Quit it and start the new exe |

### Project layout

| File | Purpose |
| --- | --- |
| `App.xaml`, `App.xaml.cs` | Startup, single-instance handling, tray icon and menu, shared styles |
| `MainWindow.xaml`, `.cs` | The main window and its settings |
| `CloseDialog.xaml`, `.cs` | The "Close ScreenShotsSorter?" prompt |
| `Sorter.cs` | The engine: watches or scans folders and moves files |
| `Settings.cs` | Saved settings and the Start with Windows entry |
| `ScrollConverters.cs` | Helper for the custom scrollbar |
| `ScreenShotsSorter.csproj` | Project file (target framework, version, icon) |
| `build.bat` | One-click release build |

## FAQ

**Does it work with AMD, NVIDIA, Steam and other tools?**
It works with any tool that saves screenshots as image files in a folder. Point it at that tool's screenshot folder.

**Does it run before I sign in to Windows?**
No. It runs in your user session, from sign-in onward.

**How do I fully stop it?**
Choose Quit in the close prompt, set "When I close the window" to Quit, or right-click the tray icon and choose Quit. You can also end `ScreenShotsSorter.exe` in Task Manager.

## Contributing

Bug reports, ideas and pull requests are welcome. For a larger change, please open an issue first so we can talk it through. Build the project as described above and check that it runs before sending a pull request.

## Disclaimer

Provided as is, without warranty. Screenshots are moved out of your source folders, so choose your folders carefully.

## License

This project is licensed under the [MIT License](LICENSE).
