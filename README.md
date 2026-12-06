# Zen Garden Backup — Plants vs. Zombies save backup for Xiaomi phones

Back up your **Plants vs. Zombies (PvZ 1)** progress from a Xiaomi, Redmi or POCO phone (MIUI / HyperOS) to your Windows PC, and restore it later — after reinstalling the game, resetting the phone, or moving to a new Xiaomi device. **No root needed.**

Your Zen Garden plants, coins, unlocked plants, Adventure level, minigames and Survival progress all live in the game's app data, which normal Google Play / cloud backups often don't keep. Zen Garden Backup uses the phone's built-in MIUI Backup feature to save that data, copies the archive to your PC, and verifies it.

- **Default game:** *Plants vs. Zombies FREE* from Google Play (`com.ea.game.pvzfree_row`).
- **Other apps:** use **Pick...** to back up any installed third-party app or game the same way.
- **Tested:** backup and restore of PvZ onto a fresh install, on a Redmi Note 13 with HyperOS 2.0 ([see the example runs](#example-run)).

![Zen Garden Backup main window](docs/screenshots/zen-garden-backup-window.png)

*Zen Garden Backup is an unofficial fan-made tool. It is not affiliated with or endorsed by Electronic Arts, PopCap Games or Xiaomi. Plants vs. Zombies is a trademark of Electronic Arts Inc.*

## Download

Get **`ZenGardenBackup.exe`** from the [latest release](https://github.com/vinhtruong204/zen-garden-backup/releases/latest). It's a single file for 64-bit Windows 10/11: no installer, and no .NET install needed. Just run it.

The exe isn't code-signed, so Windows SmartScreen may show "Windows protected your PC" the first time. Click **More info → Run anyway**. Each release lists a SHA-256 checksum if you want to verify the download.

## FAQ

**Can I transfer my Plants vs. Zombies save to a new phone?**
Yes, if both phones are Xiaomi / Redmi / POCO devices with MIUI Backup. Back up on the old phone, install PvZ on the new one, then restore.

**Do I need root?**
No. The tool only uses ADB and the phone's own MIUI Backup app.

**Will reinstalling PvZ delete my progress?**
Yes, uninstalling deletes the game's data. Back up first, then restore after reinstalling. See the example run below, where a Zen Garden came back after a fresh install.

**PvZ force-closes a few seconds after I tap Continue. Can it fix that?**
Usually, yes. That crash is a bug in the game, and [REPAIR SAVE](#repair-a-save-that-crashes-pvz) fixes the saved game.

**Does it work on Samsung, Pixel or other phones?**
No. It relies on the MIUI / HyperOS local backup feature.

## Requirements

- Windows 10 or later
- [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), only if you build or run from source (the release exe doesn't need it)
- [Android SDK Platform Tools](https://developer.android.com/tools/releases/platform-tools), including `adb.exe`
- A MIUI or HyperOS Android phone that provides the local backup app
- USB debugging enabled on the phone

## Set up the phone

1. On the phone, enable **Developer options**: tap **MIUI version** or **OS version** seven times in *Settings → About phone*.
2. In *Settings → Additional settings → Developer options*, enable **USB debugging**.
3. Connect the phone by USB, unlock it, and accept the **Allow USB debugging** prompt.

## Get ADB (Android Platform Tools)

1. Download the Windows Platform Tools ZIP from the [official Android download page](https://developer.android.com/tools/releases/platform-tools).
2. Extract it somewhere convenient, for example `C:\Android\platform-tools`.
3. In this tool, use **Browse...** beside `adb.exe` and choose the extracted `adb.exe` file.

## Run it

Run the downloaded `ZenGardenBackup.exe`. To run from source instead, double-click `Run.bat`, which builds a Release executable on its first run, or run:

```powershell
dotnet run --project .\src\ZenGardenBackup
```

In the application:

1. Use **Browse...** beside `adb.exe` to select `adb.exe` from Android Platform Tools.
2. Enter an Android package name or use **Pick...** to choose an installed third-party package.
3. Choose the PC folder where backups should be saved.
4. Check that the Device row shows your phone as `device`.

The app remembers these three settings under your local application-data folder.

## Back up

1. Click **BACK UP**.
2. The tool opens the MIUI local-backup screen on the phone.
3. On the phone, unlock it if necessary, accept any prompt, deselect all apps, select only the app you want, and tap **Back up**.
4. Wait for the tool to detect that the resulting archive is finished writing. It copies the archive to the chosen PC folder, verifies the file size, and validates the archive.
5. Where possible, it also extracts readable app data to `SAVE-DATA-ONLY` beside the archive. The original `.zip` is the restoreable backup—keep it.

The result is one folder per backup, named after the MIUI archive:

```text
<Save to>\20261206_123909\
├── 20261206_123909.zip   ← restoreable MIUI backup
└── SAVE-DATA-ONLY\       ← extracted app data (databases, files, shared_prefs)
```

### Example run

Backing up Plants vs. Zombies FREE on a Redmi Note 13 (`23129RAA4G`, HyperOS 2.0); the whole run took about 1½ minutes.

After **BACK UP**, the tool opens MIUI Backup on the phone and waits for a new archive:

![Tool waiting for the phone-side backup](docs/screenshots/backup-tool-waiting.png)

On the phone: only Plants vs. Zombies FREE is selected, the backup runs, and it finishes:

![Phone: select the app, backing up, done](docs/screenshots/backup-phone.png)

The tool detects the new archive, waits until it stops growing, copies it to the PC with a byte-for-byte size check, confirms the package is in the archive, and extracts the save data:

![Tool after a completed backup](docs/screenshots/backup-tool-done.png)

## Restore

> **Warning:** restoring with MIUI replaces the selected app's current data. Back up any newer progress first.

1. Click **RESTORE** and select a previously created MIUI backup `.zip`.
2. Review the confirmation dialog and select **Yes**.
3. The tool copies the archive to `/sdcard/MIUI/backup/AllBackup` on the phone and opens MIUI Backup.
4. On the phone, open the indicated dated backup, select the app, and tap **Restore**. Leave the phone alone until it finishes.

### Example run

Restoring the backup above (`20261206_123909`) on the same phone. The app must be installed before you restore.

The tool copies the selected archive to the phone, checks that the copy matches byte-for-byte, and opens MIUI Backup:

![Tool after pushing the archive to the phone](docs/screenshots/restore-tool-pushed.png)

On the phone: open the **Restore** tab, choose the dated backup, confirm Plants vs. Zombies FREE is selected, and tap **Restore**:

![Phone: choose the backup, select the app, restore done](docs/screenshots/restore-phone.png)

**Tested on a fresh install:** in an earlier run, PvZ was uninstalled and reinstalled, then a backup was restored the same way. The progress came back: the game opened with the saved Zen Garden, and the plants and item stock (fertilizer ×18, bug spray ×19, chocolate ×10) were all there:

![Zen Garden after restoring onto a fresh install](docs/screenshots/restore-3-zen-garden.jpg)

> **Tip:** Plants vs. Zombies blocks screen capture over USB (`adb screencap` and screen mirroring show a black screen). To capture the game, use the phone's own screenshot shortcut.

## Repair a save that crashes PvZ

**Symptom:** you open a saved game (for example Survival: Endless), tap **Continue**, and the game force-closes a few seconds later, every time.

**Cause:** a bug in Plants vs. Zombies FREE. When you leave a level with coins still lying on the lawn, the game saves each coin together with a memory address. It doesn't fix that address when it loads the save. After you tap Continue, collecting one of those coins makes the game read invalid memory, so it crashes (`SIGSEGV` in `Coin::ScoreCoin`).

**Fix:**

1. Click **BACK UP** to take a fresh backup, so no progress is lost.
2. Click **REPAIR SAVE** and choose that backup's `.zip`.
3. The tool checks every saved game in the backup and marks any coins left on the lawn as already collected. It writes a repaired copy to `<Save to>\<date>-repaired\`. The original zip is not changed.
4. Answer **Yes** to restore the repaired copy, then finish the restore on the phone as in [Restore](#restore).

You only lose the few coins that were on the lawn. To avoid the bug, collect any coins before you leave a level.

### Example run

Repairing the backup `20261206_130443`, whose Survival: Endless save crashed after Continue. The tool checks the four saved games in it and finds 3 coins left on the Endless lawn (`game1_13.dat`). The other saves need no repair. It writes the repaired copy and asks whether to restore it now:

![Repair finished, asking whether to restore the repaired copy](docs/screenshots/repair-tool-prompt.png)

Answering **No** keeps the repaired zip on the PC so you can restore it later with **RESTORE**:

![Tool after the repair, with the repaired and original zip paths](docs/screenshots/repair-tool-done.png)

Restoring this repaired copy fixed the crash: Survival: Endless continued and played normally.

The repair only changes a save when it recognizes the board layout: Plant, Projectile, Coin and LawnMower records of the expected sizes, one after another. Anything else is left untouched and reported in the log. Tested on PvZ FREE 3.19.0 (64-bit), where repairing a crashing Survival: Endless save fixed the crash.

## Notes and limitations

- This tool depends on MIUI/HyperOS's local-backup feature and is not a general Android backup solution.
- It requires exactly one connected, authorized Android device.
- If the phone does not expose the MIUI backup activity or uses a different backup format, backup and restore will not work.
- Extracted data is for inspection/convenience. Use the original MIUI `.zip` for restoring.
- Backup archives may contain private app data. Store them securely and never commit or upload them unintentionally.

## License

This project is licensed under the [MIT License](LICENSE).

## Project layout

```text
ZenGardenBackup.slnx            solution (open in Visual Studio / Rider, or `dotnet build` from the root)
Run.bat                         build-if-needed launcher
docs/screenshots/               README images
src/ZenGardenBackup/
├── Program.cs                  entry point
├── Android/                    adb wrapper: Adb, AdbResult, DeviceInfo
├── Backup/                     MIUI backup zip parsing, save-data extraction, PvZ save repair
├── UI/                         MainForm (backup / restore / repair flows), PackagePicker
└── Utilities/                  formatting helpers
```

## Build a release executable

```powershell
dotnet build -c Release
```

The output executable is `src\ZenGardenBackup\bin\Release\net10.0-windows\ZenGardenBackup.exe`. It needs the .NET 10 Desktop Runtime installed.

To build the standalone single-file exe that's attached to releases:

```powershell
dotnet publish .\src\ZenGardenBackup -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o .\publish
```
