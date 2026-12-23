# VR Dance Mirror

> **AI-assisted:** built with help from AI coding tools.

**A personal mirror for VRChat dancers that shows you and the people near you, not the whole room.** You add it to your
avatar and turn it on from your Expressions menu. It follows your view, and only you see it. Free and open source, PC only.

![The mirror seen from above. Everyone: the whole room is in the mirror. Within range or Nearest people: people behind the cut-off are not drawn.](docs/cutoff.png)

VRChat's own personal mirror shows either nobody else or the whole instance. This one has a cut-off: you choose how far
behind you it reaches, or about how many people it shows.

## What you need

- A PC avatar with a **humanoid** rig, in a Unity 2022.3 avatar project with the **VRChat Avatars SDK**.
- [VRCFury](https://vrcfury.com), a free Unity tool that adds the mirror's menu to your avatar when you upload.

Back up your project first. Then choose **one** way to install.

## Install with VCC or ALCOM

1. Add the [VRCFury listing](https://vcc.vrcfury.com) to VCC or ALCOM.
2. Add the listing that holds this mirror: <https://nexrushvr.github.io/vpm/index.json>.
3. Open **Manage Project** for your avatar project and install **VR Dance Mirror**. VRCFury comes with it if you don't have it yet.

Already have the mirror from a .unitypackage? Read [Switching to VCC or ALCOM](#switching-to-vcc-or-alcom) first.

## Or install from a .unitypackage

1. Install [VRCFury](https://vrcfury.com) in your avatar project.
2. Download `VRDanceMirror-0.9.7.unitypackage` from [Releases](../../releases/latest).
3. Open your avatar project in Unity, double-click the file and import everything.

## Add it to your avatar

1. In Unity's Hierarchy, select your avatar (the object with the **VRC Avatar Descriptor**).
2. Open **Tools > VR Dance Mirror > Install on selected avatar...**
3. Check that the right avatar is shown and press **Install**. The default settings work for most people.
4. Save your scene and upload your avatar as usual.

## Turn it on in VRChat

Open your Expressions menu, go to **VR Dance Mirror** and turn on **Mirror**. It is off again each time you load the avatar.

It starts in **Within range**. Turn **Range** up or down until you see the people you want. To pick about how many people
instead, choose **Show > Nearest people**.

| Control | What it does |
| --- | --- |
| **Mirror** | On / off. |
| **Show > Within range** | You and the people in front of the cut-off. |
| **Show > Nearest people** | You and about N people behind and beside you. |
| **Show > Only me** | Just you. |
| **Show > Everyone** | Like a normal mirror. |
| **Show > How many people** | The N for Nearest people. 0 % = 1 person, 100 % = the top of the dial (5 unless you changed it). |
| **Range** | The cut-off for Within range, 0.4 to 8 m behind you. |
| **Size / Height / Opacity** | How big the mirror is, how far it tilts up or down, how see-through the whole mirror is. |
| **Options > World background** | Also draws the world, up to the same cut-off. The sky still shows. |
| **Options > See-through** | No background, only the people. With World background on, the world still shows; Debug view puts its magenta background back. |
| **Options > Stereo 3D** | Real depth: one camera per eye, so everything in the mirror is rendered twice. |
| **Options > Level camera** | Keeps the picture level when you nod or tilt your head. |
| **Options > Pin in place** | Leaves the mirror where it is in the world, like a wall mirror. |
| **Options > Hide edge** | Removes the coloured border. |
| **Options > Debug view** | A strip that shows how many spots Nearest people counted, and a magenta background. |

## Changing settings, updating, removing

**Change settings:** open the install window again. It loads the settings your mirror has now. Change what you want under
**Settings**, press **Update**, upload. You can set the menu folder, the starting mode, how high the How many people dial
goes (up to 8), and whether people side by side count separately (if not, the dial goes up to 7).

**Update to a new version:** update the package in VCC or ALCOM, or import the new .unitypackage over the old one. Mirrors
already on your avatars keep working. To give an avatar everything that is new, open the install window, press **Update**
and upload. **Do this for every avatar whose scale in Unity is not 1:** before 0.9.7 the mirror stood in the wrong place on those.

**Remove:** press **Remove from avatar** in the install window. Install, Update and Remove can all be undone with Ctrl+Z.
When no avatar uses the mirror any more, remove the package in VCC or ALCOM, or delete `Assets/VRDanceMirror`. If you
changed the starting mode, the edge or the people dial, a small settings file stays in `Assets/VR Dance Mirror Installed`.

VRChat remembers your menu values for each avatar, so after an update your last values can win over new starting values.

### Switching to VCC or ALCOM

Keep this order, so the mirrors on your avatars stay linked:

1. In Unity's Project window, look for a folder `Assets/VRDanceMirror/Installed`. If it is there, move it directly under
   `Assets` and rename it to `VR Dance Mirror Installed`. If that folder already exists, move the files into it.
2. Delete `Assets/VRDanceMirror`.
3. Install the package in VCC or ALCOM.

If you did it the other way round and Unity reports GUID conflicts: do step 1 first if you have not (that folder holds your
settings), then delete `Assets/VRDanceMirror`, remove VR Dance Mirror in VCC or ALCOM, and install it again.

## If something is wrong

- **It behaves like the old version after an update.** Unity can keep running old code. In the Project window, right-click the
  whole **VR Dance Mirror** folder (under Packages, or `Assets/VRDanceMirror`) and choose **Reimport**.
- **The Install button is grey.** The message above it says what is missing and how to fix it.
- **Nearest people shows too many people.** It opens up to 4.9 m behind you when it finds fewer people than you asked for. It
  can only sense players your **Avatar Interactions** setting allows. Turn on **Debug view** to see what it counted.
- **Someone looks sliced.** The cut-off is a flat plane. A person standing right on it is cut.
- **You also upload this avatar for Quest or Android.** VRChat allows no cameras on avatars there and the SDK shows an error.
  Remove the mirror from the avatar you upload for mobile.
- **Anything else:** press **Copy details** in the install window and paste it into a [bug report](../../issues/new/choose).

## Good to know

- **"About N" people:** an avatar can't count players. Nearest people counts occupied spots behind and beside you. Two people
  close together can count as one, and someone far in front of you isn't counted.
- **Only you:** every setting is local and uses **0 synced parameter bits**. The cameras run only on your PC while the mirror is on,
  never on your friends' PCs. The panel, cameras and constraints still count in your avatar's performance stats.
- **Contacts:** Nearest people uses 14 contact receivers, or 7 with **Count side by side** off. They are Local Only, so they don't
  count toward your performance rank, but they do count toward VRChat's limit of 256 contacts per avatar.
- **Avatar scale:** distances follow your avatar when you change its size in VRChat.
- **Cameras and mirrors:** the panel is set to stay out of VRChat's photo and stream camera and out of world mirrors. That is
  checked in Unity only. Try it before you rely on it for a recording.

## What has been tested

| Version | In VRChat | In Unity |
| --- | --- | --- |
| **0.9.7** | not yet | installing, updating from 0.9.5 and both 0.9.6 betas, removing and undo. SDK 3.10.6 with VRCFury 1.1437.0, and SDK 3.10.7 with VRCFury 1.1557.0 |
| **0.9.5** | on the author's avatar, in private and in a busy public instance | yes |

**1.0.0** comes after the current version has been checked in VRChat.

**Cost:** in a busy public instance with about 64 players, frame times with the mirror off, with this mirror and with VRChat's
personal mirror were within normal variation on the author's PC, so there is no saving or cost to quote. In a Unity editor
test with 40 avatars packed behind the wearer, on a high-end desktop GPU, drawing everyone with the world in stereo took about
4.0 ms a frame, Within range about 1.1 ms and Only me about 0.6 ms. Your PC and the avatars around you change these numbers.

## How it works

A camera on your avatar renders into a texture on a panel in front of you, flipped like a real mirror. The panel follows your
head with a VRChat constraint. The camera's far clip plane is the cut-off: whoever is beyond it is not drawn. For Nearest people,
contact receivers in zones behind you sense other players, an animator tree adds them up, and the cut-off moves just behind the
Nth occupied spot. Everything runs in your avatar's own animator. No OSC and no other app.

## License and credit

Apache License 2.0 ([LICENSE](LICENSE)). Use it, change it, share it and build on it, for free or commercial work, including
avatars you sell. If you redistribute it or a modified version, follow section 4 of the license: include the license, mark files
you changed, keep the existing copyright and attribution notices, and carry over [NOTICE](NOTICE).

**A request, not a license condition:** the mirror carries an inactive credit object named after NexRush. Leaving it in is
appreciated.

Made by NexRush ([@nexrushvr on X](https://x.com/nexrushvr)). Not affiliated with VRChat Inc. or VRCFury.
