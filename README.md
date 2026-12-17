# VR Dance Mirror

**A personal mirror for VRChat dancers that shows you plus the people close to you, not the whole instance.** Free and open source.

VRChat's built-in personal mirror shows either nobody or the whole instance. In a packed club that means every avatar in the
room (or a crowd of ghost diamonds) is drawn a second time. VR Dance Mirror is an avatar add-on: a mirror panel that follows
your view and doesn't draw people beyond the distance you pick, so you see yourself and the people dancing near you.

**Status: version 0.9.6, pre-1.0.** It works in game. In-game performance and efficiency testing is still ongoing, so there
are no in-game frame-time numbers to quote yet (see [Cost](#how-it-works)).

## What it does

- **Within range:** you plus people in front of a cut-off you set, 0.4 to 8 m behind you at avatar scale 1. The default.
- **Nearest people:** you plus about **N** people behind and beside you, with N from a dial (1 to 5 by default, up to 8).
- **Only me:** just you. The lightest mode.
- **Everyone:** like a normal mirror.
- **Options:** world background, see-through (transparent background), stereo 3D, level camera, pin in place (leave it
  in the world like a wall mirror), low res, hide edge, and a debug view for Nearest people.
- **Size, Height and Opacity** radials.
- **Local only:** every setting is local to you and uses **0 synced parameter bits**. The cameras only run on your own PC,
  and only while the mirror is on; they never render on your friends' PCs. The mirror's panel, cameras and constraints are
  still part of your avatar and count in its performance stats (the contacts don't count toward rank, see below).

## Requirements

- A **humanoid** PC avatar (its Animator needs a Head bone), in the Unity 2022.3 version VRChat uses, with the **VRChat Avatars SDK**.
- [VRCFury](https://vrcfury.com) (free).
- Tested with VRChat Avatars SDK 3.10.6 and VRCFury 1.1437.0. Other versions may work but are not tested.
- **PC only.** VRChat turns off avatar cameras on Android / Quest.

## Install with ALCOM / VCC

1. Add the [VRCFury listing](https://vcc.vrcfury.com) first.
2. Add the listing at <https://nexrushvr.github.io/vpm/index.json>.
3. Open **Manage Project** in ALCOM or VRChat Creator Companion and install **VR Dance Mirror**.
   To install a beta, enable **Show pre-release packages** in the settings first.

**Switching from the .unitypackage:** Before installing through ALCOM or VCC, open Unity's Project window.
If you have an `Assets/VRDanceMirror/Installed` folder, move it directly under `Assets` and rename it
`VR Dance Mirror Installed` so the final path is `Assets/VR Dance Mirror Installed`. If that folder
already exists, move the contents of the old `Installed` folder into it in the Project window.
Then delete `Assets/VRDanceMirror` and install the package through ALCOM or VCC.
Keep this order: if the package is installed while `Assets/VRDanceMirror` is still there, Unity reports GUID
conflicts and gives the package's files new IDs, so mirrors already on your avatars lose their links. To fix that,
delete `Assets/VRDanceMirror`, then remove VR Dance Mirror in ALCOM or VCC and install it again.

## Install from a .unitypackage

Download `VRDanceMirror-<version>.unitypackage` from [Releases](../../releases) and import it into your avatar project.

## Add the mirror to your avatar

1. Select your avatar (the object with the VRC Avatar Descriptor).
2. Open **Tools > VR Dance Mirror > Install on selected avatar...** and choose:
   - **Menu folder:** where the mirror goes in your Expressions menu.
   - **Start in:** the Show mode it starts with.
   - **Most people on the dial:** 2 to 8 (default 5), and where the dial starts.
   - **Count side by side:** on watches your left and right side as separate spots; off uses half the contacts (with it
     off, keep the dial at 7 or less: there are only 7 spots to count).
   - **Start with the edge hidden.**
3. Press **Install**, then upload as usual.

Running Install again replaces the mirror on that avatar, so you can change the install settings at any time. VRChat
remembers your menu values per avatar, so after a reinstall your saved values may win over the new start values (reset
the avatar's saved settings in VRChat to start fresh).

**Updating:** update the package in ALCOM or VCC, or import the new .unitypackage over the old one.
Then run Install again on each avatar that has the mirror.

**Removing:** delete the `VRDanceMirror` object under your avatar. Once no avatar in the project uses the mirror,
remove the package in ALCOM or VCC, or delete `Assets/VRDanceMirror` if you installed from a .unitypackage.
Installs with custom settings keep a small file per avatar in `Assets/VR Dance Mirror Installed`.

## In VRChat

| Control | What it does |
| --- | --- |
| **Mirror** | On / off. |
| **Show > Within range / Nearest people / Only me / Everyone** | Who the mirror draws. |
| **Show > How many people** | The N for Nearest people. 0 % = 1 person, 100 % = the top of the dial. |
| **Range** | The distance for Within range. |
| **Size / Height / Opacity** | Panel size, tilt up or down, and how see-through it is. |
| **Options > World background** | Also draws the world. Its geometry is cut at the same distance; the sky still shows. |
| **Options > See-through** | The cleared background is transparent. With World background on, the world still shows. |
| **Options > Stereo 3D** | Real depth: one camera per eye, so everything is rendered twice. |
| **Options > Level camera** | Keeps the view level when you nod or tilt your head. |
| **Options > Pin in place** | Leaves the mirror where it is, like a wall mirror. |
| **Options > Low res (faster)** | Experimental. Editor tests showed little or no saving. |
| **Options > Hide edge** | Removes the coloured border. |
| **Options > Debug view** | A strip showing how many occupied spots Nearest people counted, and a magenta background when World background is off. |

## How it works

One camera on your avatar renders into a texture shown on a panel in front of you, flipped like a real mirror. The panel
follows your head with a VRChat constraint. The camera's **far clip plane is the cut-off**: anyone beyond it is simply not
drawn, so it draws the people in range instead of the whole instance. It is a flat plane across the view, not a circle,
and the distances scale with your avatar.

An avatar can't count players, so **Nearest people** counts occupied spots instead: local-only contact receivers in zones
behind you sense other players' head and torso contacts, an animator tree adds them up, and the far plane moves just behind
the Nth occupied spot. Everything runs inside your avatar's own animator (a VRCFury Full Controller). No OSC, no external app.

**Cost:** in a Unity editor test with 40 avatars packed behind the wearer on a high-end desktop GPU, a normal stereo
mirror with the world took about 4.0 ms a frame, Within range at 1.9 m about 1.1 ms, Nearest people (N = 2) about 1.0 ms
and Only me about 0.6 ms. These are editor measurements, not in-game numbers; your GPU and the avatars around you change them. In-game testing
is still ongoing: in a first run in a busy public instance, frame times with the mirror on and off were within normal
run-to-run variation, so there is no in-game saving or cost to quote yet.

## Good to know

- **"About N" people:** Nearest people counts occupied spots, not players. Two people close together can count as one, the
  spots sit mostly behind and beside you, and someone far in front of you isn't counted.
- **Nearest people senses only players your safety settings allow** (it uses your Avatar Interactions setting).
- **Contacts and performance rank:** Nearest people adds 14 contact receivers (7 with side-by-side counting off). They are
  Local Only, so they don't count toward your performance rank (SDK 3.7.5 and later), but they do count toward VRChat's
  overall limit on contact components per avatar. They are active whenever the mirror is on, in every Show mode.
- **The cut-off is a flat plane behind you:** someone standing right on it can look sliced.
- **Large effects:** avatars with very large effects (big particles) may still show partly.
- **Cameras and mirrors:** the panel is set to stay out of VRChat's photo / stream camera and world mirrors. That is checked
  in the editor; check it in game before you rely on it for a recording.

## Something wrong?

Open a [GitHub issue](../../issues) with what you did, what you expected and what happened, plus your Unity, VRChat SDK and
VRCFury versions.

## License and credit

Apache License 2.0 ([LICENSE](LICENSE)). Use it, change it, share it, build on it, for free or commercial work, including
avatars you sell. If you redistribute it or a modified version, follow section 4 of the license: include the license,
mark files you changed, keep the existing copyright and attribution notices, and carry over [NOTICE](NOTICE).

**A request, not a license condition:** the installed mirror carries an inactive credit object named after NexRush. Leaving
it in is appreciated.

Made by NexRush ([@nexrushvr on X](https://x.com/nexrushvr)). Built AI-assisted.

Not affiliated with VRChat Inc. or VRCFury.
