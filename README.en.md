[繁體中文](README.md) | **English** | [日本語](README.ja.md)

# Meow Cursor

Turns your Mac's mouse pointer into a little animated cat. It chases a red laser dot, and the dot is where you click.

![A calico walks across the desktop, presses a button, pushes yarn and gets dizzy](docs/images/readme/hero.gif)

- 14 moves that react to moving, clicking, dragging, scrolling and changing the volume.
- 13 basic coats. You can change every color and marking, and the body shape too.
- Make your own cat from photos, or save a cat as a file and send it to a friend.
- No network access and no system permissions needed.
- Available in English, Traditional Chinese, Japanese, Thai, Korean and Spanish. It follows your system language.

## Moves

**Click**

<table>
<tr>
<td align="center"><img src="docs/images/readme/actions/pawL.gif" width="150" alt="Left paw"><br><b>Left paw</b><br>Left click</td>
<td align="center"><img src="docs/images/readme/actions/pawR.gif" width="150" alt="Right paw"><br><b>Right paw</b><br>Right click</td>
<td align="center"><img src="docs/images/readme/actions/both.gif" width="150" alt="Arms wide"><br><b>Arms wide</b><br>Middle click</td>
<td align="center"><img src="docs/images/readme/actions/drag.gif" width="150" alt="Push yarn"><br><b>Push yarn</b><br>Hold and drag</td>
</tr>
</table>

**Move**

<table>
<tr>
<td align="center"><img src="docs/images/readme/actions/roll.gif" width="150" alt="Roll up"><br><b>Roll up</b><br>Scroll</td>
<td align="center"><img src="docs/images/readme/actions/meow.gif" width="150" alt="Meow"><br><b>Meow</b><br>Volume keys</td>
<td align="center"><img src="docs/images/readme/actions/purr.gif" width="150" alt="Purr & spin"><br><b>Purr & spin</b><br>Gentle shake</td>
<td align="center"><img src="docs/images/readme/actions/dizzy.gif" width="150" alt="Get dizzy"><br><b>Get dizzy</b><br>Hard shake</td>
<td align="center"><img src="docs/images/readme/actions/load.gif" width="150" alt="Swirly eyes"><br><b>Swirly eyes</b><br>System busy</td>
</tr>
</table>

**Idle**

<table>
<tr>
<td align="center"><img src="docs/images/readme/actions/sit.gif" width="150" alt="Sit"><br><b>Sit</b><br>Stop moving</td>
<td align="center"><img src="docs/images/readme/actions/groom.gif" width="150" alt="Groom"><br><b>Groom</b><br>After a bit</td>
<td align="center"><img src="docs/images/readme/actions/lie.gif" width="150" alt="Lie down"><br><b>Lie down</b><br>A bit longer</td>
<td align="center"><img src="docs/images/readme/actions/sleep.gif" width="150" alt="Sleep"><br><b>Sleep</b><br>Left alone</td>
<td align="center"><img src="docs/images/readme/actions/stretch.gif" width="150" alt="Stretch"><br><b>Stretch</b><br>On waking</td>
</tr>
</table>

Walking and running follow the direction and speed of your mouse. Over something clickable, the laser dot grows and gains a ring. Over text, you see the normal text cursor.

## Coats

<table>
<tr>
<td align="center"><img src="docs/images/readme/coats/white.png" height="120" alt="White"><br>White</td>
<td align="center"><img src="docs/images/readme/coats/black.png" height="120" alt="Black"><br>Black</td>
<td align="center"><img src="docs/images/readme/coats/grey.png" height="120" alt="Gray"><br>Gray</td>
<td align="center"><img src="docs/images/readme/coats/tuxedo.png" height="120" alt="Tuxedo"><br>Tuxedo</td>
<td align="center"><img src="docs/images/readme/coats/greywhite.png" height="120" alt="Gray & white"><br>Gray & white</td>
</tr>
<tr>
<td align="center"><img src="docs/images/readme/coats/cow.png" height="120" alt="Cow cat"><br>Cow cat</td>
<td align="center"><img src="docs/images/readme/coats/orange.png" height="120" alt="Orange tabby"><br>Orange tabby</td>
<td align="center"><img src="docs/images/readme/coats/orangewhite.png" height="120" alt="Orange & white"><br>Orange & white</td>
<td align="center"><img src="docs/images/readme/coats/tabby.png" height="120" alt="Brown tabby"><br>Brown tabby</td>
<td align="center"><img src="docs/images/readme/coats/silver.png" height="120" alt="Silver tabby"><br>Silver tabby</td>
</tr>
<tr>
<td align="center"><img src="docs/images/readme/coats/calico.png" height="120" alt="Calico"><br>Calico</td>
<td align="center"><img src="docs/images/readme/coats/tortie.png" height="120" alt="Tortoiseshell"><br>Tortoiseshell</td>
<td align="center"><img src="docs/images/readme/coats/siamese.png" height="120" alt="Siamese"><br>Siamese</td>
</tr>
</table>

These are starting points. After picking one, you can recolor the base, markings, eyes and nose, and turn each patch on or off.

## Control panel

Open it from the cat face in the menu bar. The panel takes its colors from the cat you pick.

<table>
<tr>
<td align="center"><img src="docs/images/readme/panel/en-actions.jpg" width="410" alt="Try moves"><br><b>Try moves</b><br>Click any move to see it. Size and effects are here too</td>
<td align="center"><img src="docs/images/readme/panel/en-shape.jpg" width="410" alt="Shape"><br><b>Shape</b><br>4 presets and 11 sliders</td>
</tr>
<tr>
<td align="center"><img src="docs/images/readme/panel/en-coat.jpg" width="410" alt="Coat"><br><b>Coat</b><br>Change colors, toggle markings, export</td>
<td align="center"><img src="docs/images/readme/panel/en-new.jpg" width="410" alt="Add a cat"><br><b>Add a cat</b><br>Pick a coat and a name, or import a cat</td>
</tr>
</table>

## Install

There is no ready-made download yet, so you need to build it. It takes about a minute.

You need macOS 14 or later, a Mac with Apple silicon, and Xcode or the Command Line Tools (`xcode-select --install`). Intel Macs are untested.

```bash
# in this repo's folder
scripts/build.sh
open dist/CatCursor.app
```

On first launch your pointer becomes a calico, and the app asks you to pick your first cat.

- **Pause, switch cats or quit**: click the cat face in the menu bar. Your normal pointer comes back when you quit.
- **Giving the app to someone else**: it isn't notarized by Apple, so macOS will block it the first time. They need to allow it in System Settings → Privacy & Security.

## Share your cat

1. On the Coat page, click Export… to get a `.meowcat` file. It is only a few KB.
2. Send it. The other person double-clicks it, or drags it into the control panel, and gets the same cat.

The file holds only the name, colors, marking shapes and body shape. It contains no photos.

## Make your own cat from photos

A tool traces the markings from your photos into a first draft, which you then correct against the photos. Everything runs on your Mac.

You need at least these four angles, with 2 or 3 photos of each. Left and right are the cat's own, and the two sides usually differ.

| Angle | How to take it |
|---|---|
| Face, front | Get down to the cat's height, face toward the camera, eyes open |
| Whole left side | Head toward the left of the picture, standing or walking |
| Whole right side | Head toward the right of the picture, standing or walking |
| Above and behind | Cat facing away, shot downward, from both ears to the back. This one is missed most often, and without it the nape comes out wrong |

The easiest way is to open [Claude Code](https://claude.com/claude-code) in this folder and say "add a new cat from the photos in this folder". The included `new-cat` skill checks the photos, makes the draft, corrects it and asks you to confirm.

You can also run it yourself:

```bash
swift build -c release
.build/release/CatCursor --new-cat mimi --name Mimi --photos ~/Pictures/mimi --out preview/mimi
# compare the images in preview/mimi/mimi-check/, edit preview/mimi/mimi.json, then export
.build/release/CatCursor --cats preview/mimi --export-cats ~/Desktop
```

Double-click `Mimi.meowcat` on your desktop to add it to the app. The full guide is [docs/03_new_cat.md](docs/03_new_cat.md) (in Chinese).

## Good to know

- The cat shows up in screenshots and screen recordings.
- It uses about 6% of one CPU core when still and 15–40% while moving, with about 185 MB of memory (measured on one Mac).
- Hiding the system pointer relies on private macOS features. The app can't go on the App Store, and a future macOS update may break it.
- If the app crashes, your normal pointer comes back by itself.
- Mac only. For Windows there is just a [feasibility note](docs/09_mac_windows.md) (in Chinese).

## Development

Written in Swift with AppKit, SwiftUI and Metal, with no third-party packages. The cat isn't a set of images: a skeleton and a shader draw it live, so it can face any direction.

![Skeleton](docs/images/skeleton.png)

The docs are in Traditional Chinese.

| Topic | File |
|---|---|
| Overview and list of docs | [docs/01_flow.md](docs/01_flow.md) |
| Architecture and marking coordinates | [docs/02_architecture.md](docs/02_architecture.md) |
| Skeleton and moves | [docs/04_rig.md](docs/04_rig.md), [docs/07_motion.md](docs/07_motion.md) |
| Translations and adding a language | [docs/10_languages.md](docs/10_languages.md) |

```bash
scripts/check.sh std       # motion and rendering checks
scripts/check/panel.sh     # control panel checks
scripts/readme.sh          # redo the pictures on this page (needs ffmpeg)
```

## License

[MIT](LICENSE)
