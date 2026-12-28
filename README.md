# Jet Fighter

A Unity flight prototype set above a streamed Manhattan inspired city and mountain environment. Fly from a launch deck, steer through the world, and tune the flight controls on desktop or mobile.

[Watch the gameplay video](https://youtu.be/pP5JwfgWR5g)

## Scene screenshots

These views were rendered from the Unity scene with the city chunks loaded.

<img src="docs/screenshots/04-aircraft-on-deck.jpg" alt="Aircraft on the launch deck" width="48%">
<img src="docs/screenshots/02-skyline.jpg" alt="City skyline and mountain backdrop" width="48%">
<img src="docs/screenshots/01-city-overview.jpg" alt="Overview of the city and surrounding terrain" width="48%">
<img src="docs/screenshots/05-tower-detail.jpg" alt="High rise buildings seen from above" width="48%">

## Features

- Flight controls with throttle, pitch, turns, banking, and automatic leveling.
- A Cinemachine chase camera that follows the aircraft.
- Mobile touch gestures and configurable on screen controls.
- A flight HUD for speed, altitude, throttle, hull health, and boost status.
- A temporary sonic boost with recovery and cooldown.
- A settings panel for editing control positions and sizes, plus a runtime profiler showing frame timing and memory when available.
- City chunks loaded around the aircraft, with collision geometry and a procedural mountain ring.
- Editable flight parameters in a ScriptableObject.

## Technology

| Technology | Use |
| --- | --- |
| Unity 2022.3.62f3 | Game engine and editor |
| C# | Flight, HUD, streaming, and editor tools |
| Universal Render Pipeline | Scene rendering |
| Cinemachine 2.9 | Chase camera |
| Unity Input System | Keyboard, mouse, and touch input |
| Unity UI | HUD, settings, and layout editing |

## Open in Unity

1. Install Unity **2022.3.62f3** through Unity Hub. Add Android Build Support if you plan to build for Android.
2. Clone this repository and add its root folder in Unity Hub.
3. Restore the required licensed assets described below, including their original `.meta` files. Unity uses their GUIDs to reconnect scene references.
4. Open the project and let Unity import the packages and assets.
5. Open `Assets/Scenes/ManhattanBattleScene.unity` and press Play.

The repository contains the project source and scene files. The aircraft models, city source model and textures, generated city chunks, and HUD font are excluded because their redistribution rights may differ. Restore the matching files from your licensed local project under `Assets/Raptor3D`, `Assets/Manhattan/Source`, `Assets/Manhattan/Generated`, `Assets/Resources/Manhattan`, and `Assets/FlightPrototype/UI/Fonts`. Keep the accompanying metadata. The sample scene may also reference other imported assets. Third-party assets retain their own licenses.

## Controls

| Input | Action |
| --- | --- |
| E | Toggle engine |
| W / S | Increase / decrease throttle |
| A / D | Turn left / right |
| Up / Down arrows | Pitch up / down |
| Mouse movement | Adjust pitch and turn |
| Touch and on screen buttons | Steer and operate the mobile HUD |

The aircraft starts parked with the engine off. Start the engine before increasing throttle.

## Project structure

- `Assets/FlightPrototype` contains flight logic, HUD components, and tuning assets.
- `Assets/Manhattan/Runtime` contains city streaming and catalog code.
- `Assets/Manhattan/Editor` contains tools for building the environment and city chunks.
- `Assets/Scenes` contains the main scene and the sample scene.
- `Packages` and `ProjectSettings` define the Unity dependencies and project configuration.

The repository license covers project material the owner has rights to license. Third-party assets are subject to their own terms.
