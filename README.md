<p align="center"><img src="src/Icon.png" width="76" alt=""></p>
<h1 align="center">KeyFlip</h1>
<p align="center">Fix text typed with the wrong Arabic or English keyboard layout.</p>
<p align="center"><b>Windows x64</b> &nbsp; · &nbsp; C# / WPF &nbsp; · &nbsp; English &amp; العربية &nbsp; · &nbsp; Offline</p>

[Download for Windows](https://github.com/abdu123111/KeyFlip/releases/latest) · [الدليل بالعربي](README.ar.md)

Type `hgsghl ugd;l` with the US layout, select it, and press <kbd>Ctrl</kbd> + <kbd>Space</kbd>. In a supported editable field, KeyFlip replaces just that selection with **السلام عليكم**.

![KeyFlip showing an English keyboard sequence and the resulting Arabic greeting](docs/english.png)

## Start using KeyFlip

1. Run `KeyFlip.exe` directly, or open `KeyFlip-Setup.exe` for a per-user installation with a Start menu shortcut. You only need one.
2. In the converter, click **Try an example**. Edit the input on the left and use **Copy** when ready.
3. Select text in a supported editor, press the shortcut, and release the keys. Keep the editor focused until the change completes.
4. If your editor already uses Ctrl + Space, click the shortcut in the bottom bar. Press a new combination and save it.

Use the two language menus above the editors to set the direction. The middle arrows move the result back into the input and reverse the direction. Click the pin to keep KeyFlip above your editor. Use the zoom controls, Ctrl + mouse wheel or Ctrl + plus/minus to change text size. Ctrl + 0 resets it.

KeyFlip 1.1 starts with your Windows app theme. Use **Settings → Dark mode** to choose a different one. [See the light theme](docs/light.png).

Closing the window keeps the shortcut active by default. Left-click the tray icon to return. Right-click it to pause the shortcut or exit. Open settings with <kbd>Ctrl</kbd> + <kbd>,</kbd>. Sign-in launch is optional and starts the app hidden.

## How conversion works

| Mode | Behavior |
| --- | --- |
| Auto | Counts Latin and Arabic letters. A tie leaves the text unchanged. |
| EN → AR | Replays the US keys on the Arabic 101 layout. |
| AR → EN | Maps Arabic characters back to their US key positions. |

The direction choice also applies to the global shortcut. Auto uses one direction for the entire selection. For mixed text, select just the part you want to repair. This is physical key mapping, so it preserves typos and does not translate meaning.

By default, capitals behave like lowercase keys. Enable **Map Shift combinations** for shifted symbols and diacritics. Some mappings have more than one possible original sequence. For example, `لا` can come from `b` or `gh`. Reverse conversion prefers `b`.

## Compatibility and privacy

- Target environment is 64-bit Windows with .NET Framework 4.8 or later. The app runs at normal user privileges.
- A registered Windows shortcut triggers selection checks on demand. The global feature leaves the clipboard alone. The manual converter accesses it when you copy or paste.
- KeyFlip requires one verifiable editable selection of at most 4,096 UTF-16 code units. It skips password and read-only controls it can identify. Some browsers, custom editors, games and elevated apps may reject automation. Use the in-app converter for those cases.
- Standard Windows edit controls support multi-line replacement. Other supported controls accept single-line text without tabs. An editor can still reject simulated input or impose its own length limit.
- Settings live in `%LOCALAPPDATA%\KeyFlip\settings.ini`. Text stays in memory while the converter is open. There is no saved conversion history, account, or network service.
- Exit from the tray before updating. Uninstall through Windows Settings. Preferences are kept. If you run the standalone file with sign-in launch enabled, switch that option off before moving or deleting the file.

## Build and test

Double-click `build.cmd` to run the core tests and build both executables in `dist`. This option works without PowerShell scripts.

In PowerShell on x64 Windows, from the repository root, run

```powershell
.\test.ps1
.\build.ps1
.\dist\KeyFlip.exe
```

The scripts use the .NET Framework compiler and Windows desktop assemblies. They download no dependencies. For optional tests with disposable Windows controls, run `.\obj\EngineTests.exe --controls` after `test.ps1` in an interactive session.

The [Windows workflow](.github/workflows/build.yml) runs the core tests and uploads both executables as a build artifact. Release files are unsigned. The [layout converter](src/Core/LayoutConverter.cs), [shortcut handling](src/Core/SelectionHotkey.cs) and [selection checks](src/Core/SelectionEngine.cs) can be reviewed independently of the UI.
