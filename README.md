# Lenovo USB Recovery Creator: fix for USB sticks that don't show up

Lenovo's USB Recovery Creator makes a factory recovery key for Lenovo PCs. With many newer USB 3 sticks, its "Select USB key" list stays empty even though Windows, Explorer and Disk Management all see the stick. Reformatting, repartitioning and trying other ports don't help.

This repository has a small add-on that fixes that. It runs alongside Lenovo's own program and doesn't change any of Lenovo's files.

## Is this your problem?

Plug the stick in and run this in PowerShell:

```powershell
Get-CimInstance Win32_DiskDrive | Format-Table Model, InterfaceType, MediaType
```

If your stick shows `InterfaceType` as `SCSI`, this is your problem. If it shows `USB`, the tool should already list it and this add-on won't help.

```
Model                                   InterfaceType MediaType
-----                                   ------------- ---------
SKHynix_HFS001TEM4X182N                 SCSI          Fixed hard disk media
General USB Flash Disk SCSI Disk Device SCSI          Removable Media
```

## Why it happens

The tool finds USB sticks with this Windows (WMI) query:

```
SELECT * FROM Win32_DiskDrive WHERE InterfaceType='USB' and (MediaType='Removable media other than floppy' or MediaType='Removable media')
```

Fast sticks often use UAS (USB Attached SCSI). Windows drives them with a different driver, and WMI reports their interface type as `SCSI` instead of `USB`. The query skips them. If a stick offers UAS, Windows uses it, and there's no simple setting to make it use the older USB driver instead.

Other ways round it, if you'd rather not use this add-on:

- Use a USB 2.0 stick (32 GB or more). USB 2.0 sticks don't use UAS.
- Run the tool in a Windows virtual machine with a virtual USB stick, then copy the image to the real stick. It works, but it's slow.

## How to use it

1. Download Lenovo USB Recovery Creator from Lenovo as usual (`USBRecoveryCreator.exe`).
2. Download `lenovo-recovery-uas-fix.zip` from [Releases](../../releases) and unzip it.
3. Put `USBRecoveryCreator.exe` in the unzipped folder. The launcher also looks in your Downloads folder.
4. Plug in the USB stick.
5. Double-click `Start USB Recovery Creator.cmd` and accept the administrator prompt.
6. Use the tool as normal. The stick should now appear in the list.

Plug the stick in before you start the tool. If you plug it in while the tool is open, the tool may say it's not a valid drive. Close the tool and start again.

If the stick still doesn't appear, look at `%TEMP%\LenovoUasFix.log`. It says whether the fix was applied.

## How it works

.NET has a documented feature called [startup hooks](https://github.com/dotnet/runtime/blob/main/docs/design/features/host-startup-hook.md). If the `DOTNET_STARTUP_HOOKS` environment variable names a DLL, .NET runs code from that DLL inside the program before the program's own code starts. The launcher sets that variable for the tool only. Nothing is saved system-wide.

When `LenovoUasFix.dll` runs, the tool hasn't used its query yet. The DLL finds the query text in the tool's memory and overwrites it with:

```
SELECT * FROM Win32_DiskDrive WHERE (InterfaceType='USB' or InterfaceType='SCSI') and MediaType LIKE 'Removable media%'
```

The new text is the same length as the old one (padded with spaces), so it fits in place. The check for removable media stays. Internal drives also report `SCSI`, but as `Fixed hard disk media`, so they are never offered. The source is one file: [src/LenovoUasFix/StartupHook.cs](src/LenovoUasFix/StartupHook.cs).

Lenovo's program checks at startup that it is running as Lenovo's signed exe. Because the original exe is what runs, that check passes without any changes.

If the DLL doesn't find the exact query it expects, for example in a future version of the tool, it changes nothing and writes that to the log. The tool then runs exactly as it would without the add-on.

## Tested with

- Lenovo USB Recovery Creator 4.0.21 (the current version in December 2026)
- Windows 11, on a Lenovo Yoga Pro 7 and a desktop PC
- A 120 GB "General USB Flash Disk" (USB ID 21C4:3000) that uses UAS

## Building from source

You need the .NET SDK (version 6 or later):

```
dotnet build -c Release src/LenovoUasFix
```

The DLL is in `src/LenovoUasFix/bin/Release/net6.0/LenovoUasFix.dll`. Copy it next to `Start USB Recovery Creator.cmd`.

## Notes

This project isn't made by or connected with Lenovo. It contains no Lenovo code. It only works with Lenovo's own tool, which you download from Lenovo. The tool erases the USB stick you pick, as it always does, so check you've picked the right one.

Lenovo could fix this properly by changing `InterfaceType='USB'` in their query to also accept `SCSI`.

Released under the MIT licence. See [LICENSE](LICENSE).
