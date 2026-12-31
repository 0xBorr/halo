<p align="center"><img src="docs/banner.png" alt="Halo: Windows 11, reborn"></p>

<p align="center">
  <b>Windows 11, reborn. Your bar, your dock, your rules.</b><br>
  One program that gives Windows 11 its own bar, dock, search, settings and lock screen. Make it look like macOS, Ubuntu or Hyprland, or like nothing you have seen before.<br>
  Pick a style, change every part of it, and take it off again when you want: Halo puts back the settings it changed.
</p>

<p align="center">
  <a href="#download">Download</a> &nbsp;·&nbsp; <a href="#eight-styles">Styles</a> &nbsp;·&nbsp; <a href="#themes-that-live">Themes</a> &nbsp;·&nbsp; <a href="#what-is-in-it">What is in it</a> &nbsp;·&nbsp; <a href="#good-to-know">Good to know</a> &nbsp;·&nbsp; <a href="#build-it-yourself">Build it</a>
</p>

<p align="center">
  See it move: <a href="https://www.tiktok.com/@halo.desktop"><b>TikTok</b></a> &nbsp;·&nbsp; <a href="https://www.instagram.com/halo.desktop/"><b>Instagram</b></a>
</p>

## Download

**[Download HaloSetup.exe](https://github.com/0xBorr/halo/raw/main/HaloSetup.exe)** and open it. The setup shows every step, and most can be skipped. After that Halo finds new versions by itself, under Settings > Updates.

You need Windows 11, 64-bit. Halo installs for your own account. A few parts ask for administrator rights, and only when you choose them.

> [!IMPORTANT]
> **Windows may warn you about Halo. It is not a virus.**
>
> Halo has no paid certificate, so Windows does not know who made it. On top of that it changes the taskbar, the search and the lock screen, and that is the kind of thing Windows Security watches closely. That is why you can see:
> - **"Windows protected your PC"**: click **More info**, then **Run anyway**
> - **A message that Halo is dangerous**, or the file disappears: this has happened during testing. It is a false alarm.
>
> **Check it yourself:** all the code is [in this repository](src), you can [build it yourself](#build-it-yourself), and the SHA-256 of the download is on line 4 of [halo-update.txt](halo-update.txt). Only download Halo from this page, and leave Windows Security on.

> **An early version.** Halo is made by one person. If Windows keeps blocking it, wait for a later version, or let [Microsoft check the file](https://www.microsoft.com/wdsi/filesubmission). It has been tried on only a few PCs, so make a restore point first.

## Eight styles

A style sets the bar, the dock, the windows and the colours at once. Try one, change what you like, or go back with one click.

| | | |
|:---:|:---:|:---:|
| <img src="docs/style-halo.png" width="270" alt="Halo style"><br>**Halo** | <img src="docs/style-mac.png" width="270" alt="macOS style"><br>**macOS style** | <img src="docs/style-win11.png" width="270" alt="Windows 11 style"><br>**Windows 11 style** |
| <img src="docs/style-ubuntu.png" width="270" alt="Ubuntu style"><br>**Ubuntu style** | <img src="docs/style-hypr.png" width="270" alt="Hyprland style"><br>**Hyprland style** | <img src="docs/style-win10.png" width="270" alt="Windows 10 style"><br>**Windows 10 style** |

There are two more: a quiet one with only a search bar, and one that shows a lot at once.

## Themes that live

Twenty-four themes for the glass of the bar, the dock and every panel, such as Liquid Glass, Red Dragon, Starlight, Orbit, Misty Peaks and Northern Lights. They fit over every style, move when you use them, and stand still during a game and on battery saver. Rather calm? Choose Plain, or let them never move.

<p align="center"><img src="docs/themes.png" width="820" alt="Twelve of the themes of Halo"></p>

You find them under **Settings > Personalise > Style**, beside the layouts and the colours.

## What is in it

<img align="right" width="46%" src="docs/personalise.png" alt="Choosing a style in the settings of Halo">

- **A control panel you arrange like widgets on a phone**: hold a tile, then drag it, resize it, remove it or add another
- **Top bar and dock**: workspaces, weather, music, sound, network and battery, and your apps on every screen
- **Search**: the Windows key finds apps, files, settings, sums and commands
- **Settings**: Windows and Halo in one window. Just start typing
- **Personalise**: themes, colours, fonts, pointers, borders and animations
- **Windows and workspaces**: places to drop a window on, tiling, Alt + Tab and an overview
- **Apps**: Files, Notes with spelling, Photos, Paint, Calculator, Task Manager and a terminal
- **Sound and music**: devices, volume per app, a round volume bar that also shows over most games, and your song near the clock
- **Power**: Power saving, Balanced and Performance, and lighter effects for older PCs

<br clear="right">

<img align="right" width="46%" src="docs/setup.png" alt="The setup of Halo">

### A setup that explains itself

Every step says what it does, and most can be skipped. Choose your look, clean up the apps and adverts of Windows you do not want, look for drivers, and install the apps you tick. Halo remembers what it changed.

<br clear="right">

## New

<!-- new -->
**Version 18**

- Themes that live: twenty-three of them, such as Halo Light, Silk, Orbit, Liquid Glass, Starlight, Misty Peaks, Bubbles and Northern Lights
- They move evenly, in step with your screen, and start and stop softly
- Notifications are ready sooner, and the theme on them moves smoothly
- Layout, themes and colours are one place now, under Personalise > Style. The examples show your own wallpaper, bar and apps
- macOS style comes with Liquid Glass
- The volume bar is a round pill with Halo’s own ring, which fills with the volume, and it wears your living look
- The volume bar over games can be switched off, and Halo tells you when a game does not let it through
- Quit completely stops an app at once, also what runs in the background. Save your work in it first
- An app that you open again right after closing it from the dock stays open
<!-- /new -->

## Good to know

- **Removing it**: Settings > Install and setup > Uninstall Halo. It asks first, and then puts the settings of Windows back.
- **Your PIN stays with Windows**: Halo can stand before the sign-in screen, but never sees what you type there.
- **Privacy**: Halo has no accounts and no tracking. What it does ask the internet: open-meteo.com for the weather in the city you type, news sites, Google News and Bing for the headlines beside it, the makers of your apps through Microsoft's winget, and this page for new versions.
- **Language**: English for now.
- **Something wrong?** Open an [issue](https://github.com/0xBorr/halo/issues) and write what you did, what happened, and your version of Windows.

## Build it yourself

You need nothing but Windows 11: Halo is C# 5 and WPF, and uses the compiler that comes with Windows.

```powershell
git clone https://github.com/0xBorr/halo.git
cd halo
powershell -NoProfile -ExecutionPolicy Bypass -File build.ps1
```

This makes `Halo.new.exe`. The code is in `src/`, the font in `assets/`, the shader of the sign-in screen in `shader/`.

## Credits

The font is [Inter](https://rsms.me/inter/), under the [SIL Open Font License](assets/Inter-LICENSE.txt). App logos come from [Simple Icons](https://simpleicons.org) and belong to their owners. Halo is not made by or connected to Microsoft, Apple, Canonical or Hyprland.

No licence has been chosen for the code yet, so all rights are reserved for now.
