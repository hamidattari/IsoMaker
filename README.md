# IsoMaker

Turn selected files and folders into a `.iso` image, straight from the Explorer right-click menu.

## What it makes

A **hybrid optical disc image** that every operating system can read:

| Layer | Why |
| --- | --- |
| ISO9660 Level 3 | the universal baseline; old Windows, DOS tools, DVD players |
| Joliet | long file names for Windows readers |
| UDF 1.02 | Unicode names, long paths, what modern readers and virtual CD drives use |
| El Torito (optional) | a bootable disc, if you supply a boot image |

Rock Ridge and HFS are deliberately **not** written: they are POSIX/macOS specific metadata, and
the goal here is one disc that behaves the same everywhere.

The same `.iso` mounts in Windows, opens in macOS's Disk Utility, and reads in Linux — one image,
no per-OS variants.

## Install

1. Open the `bin\Release` folder.
2. Double-click **`Install-IsoMaker.cmd`** (keep the `.cmd` files in the same folder as `IsoMaker.exe`).
3. The menu entry appears; no Explorer windows are closed.

Everything is per-user (HKCU): no administrator rights, nothing system-wide.

## Use

1. Select one or more files and/or folders in Explorer.
2. Right-click → **Make ISO with IsoMaker**.
3. The window opens with your selection already listed, a volume label and a save path suggested.
4. Press **Create ISO**.

Accepted combinations:

- **One folder** — its *contents* become the disc root (as if you dragged the contents onto a disc).
- **Several items** — each keeps its own name at the disc root.
- **Right-click a folder, "Make ISO"** — same as above for that folder.

## Requirements

The ISO is written by `mkisofs`, which IsoMaker looks for in this order:

1. `tools\mkisofs.exe` next to `IsoMaker.exe` (bundled copy, portable)
2. `C:\Program Files (x86)\VMware\VMware Workstation\mkisofs.exe`
3. `C:\Program Files\VMware\VMware Workstation\mkisofs.exe`
4. `CDRTools` installs
5. `genisoimage` inside WSL, if that is working

If none is found, IsoMaker falls back to its own built-in writer and says so in the window.
`IsoMaker.exe --engine` reports which one will be used.

### Known limitation

The mkisofs build shipped with VMware has no UTF-8 input charset, so **non-ASCII file names
(Persian, Chinese, emoji…) cannot be read** and are reported as skipped. ASCII names work normally.
Dropping a Cygwin `genisoimage.exe` into the `tools` folder fixes this if you need it.

## Command line

```
IsoMaker.exe --install             add the right-click menu (this account only)
IsoMaker.exe --uninstall           remove it
IsoMaker.exe --restart-explorer    restart Explorer so the menu shows up
IsoMaker.exe --installed           report whether the menu is registered
IsoMaker.exe --engine              report which ISO engine will be used

IsoMaker.exe --cli [-o out.iso] [-l LABEL] [-b boot.img] [--no-udf] [--no-joliet] [--no-engine] <file|folder> ...
IsoMaker.exe --cli --verify image.iso     read an image back and check its trees
IsoMaker.exe --cli --dump   image.iso     list the ISO9660 directory records
IsoMaker.exe --cli --pvd    image.iso     print the volume descriptor fields
```

## Layout

```
IsoMaker.csproj              the project (build and publish settings)
Program.cs                   entry point and switches
MainForm.cs                  the window logic
MainForm.Designer.cs         the window layout (Visual Studio designer file)
Theme.cs                     dark theme and custom controls
SingleInstance.cs            sends several selected files into one window
ShellMenu.cs                 Explorer integration
Cli.cs                       headless mode and diagnostics
IconMaker.cs                 draws the app icon
Iso\                         the ISO engine and writers
IsoMaker.ico                 the app icon
Install-IsoMaker.cmd         registers the menu (copied to bin\Release\)
Uninstall-IsoMaker.cmd       removes it (copied to bin\Release\)
tools\                       optional bundled mkisofs.exe goes here
bin\Debug\                   debug build
bin\Release\                 final app: IsoMaker.exe, the .cmd files, README.md
```

Build and publish with:

```
dotnet build -c Debug
dotnet publish -c Release
```

## Licence note

`mkisofs`/`genisoimage` are GPL-licensed third-party tools. If you bundle a copy in `tools\`,
include their licence and source accordingly.