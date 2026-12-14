# VR Dance Mirror 0.9.5

by **NexRush** - [X @nexrushvr](https://x.com/nexrushvr). Free and open source (Apache License 2.0, see LICENSE.txt and NOTICE.txt).

A personal mirror for VRChat avatars. It follows your view and shows **you plus the people near you** (in front of a cut-off you set), not the whole instance.

## Install

1. Select your avatar (a humanoid avatar: the object with the VRC Avatar Descriptor).
2. **Tools > VR Dance Mirror > Install on selected avatar...**, pick the menu folder and the starting choices, press **Install**.
3. Upload as usual. In VRChat the mirror is in your Expressions menu, in the folder you picked.

Running Install again replaces the mirror on that avatar, so you can change the install settings at any time.
**Updating:** import the new version over the old one, then run Install again on each avatar that has the mirror.

## Needs

The Unity 2022.3 version VRChat uses, the VRChat Avatars SDK and VRCFury (tested: SDK 3.10.6, VRCFury 1.1437.0). PC only: VRChat turns off avatar cameras on Android / Quest.

## Remove

Delete the `VRDanceMirror` object under your avatar. Delete the `Assets/VRDanceMirror` folder only when no avatar in the project uses the mirror.
