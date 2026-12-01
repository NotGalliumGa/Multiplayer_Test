# Multiplayer networking reference for Godot

This repository is a working multiplayer test project and a reusable collection of networking implementations for Godot games. The goal is to keep each backend small and easy to copy or install in other projects. **ENet is the only implemented backend so far**; the interface is intended to make additional implementations interchangeable.

## What is here

- `project_multiplayer/src/network/INetworkService.cs` defines the common host, join, disconnect, state, and connection-event contract.
- `project_multiplayer/src/network/NetworkManager.cs` implements that contract using Godot's `MultiplayerAPI` and `ENetMultiplayerPeer`.
- `project_multiplayer/src/scenes/MainController.cs` wires the UI and player spawning to the network service through `INetworkService`, rather than calling ENet directly.
- `project_multiplayer/src/players/PlayerController.cs` handles authority-owned movement and uses `MultiplayerSynchronizer` to replicate player position and rotation.
- `MultiplayerSpawner` creates player nodes on the server and removes disconnected players.

The network service handles connection lifecycle only; it does not own player spawning, gameplay RPCs, matchmaking, authentication, or server-side movement validation. The capsule scene is a test fixture, not a production authority or anti-cheat model.

## Run the test project

1. Open [`project_multiplayer/project.godot`](project_multiplayer/project.godot) in the Godot .NET editor and build the C# project.
2. Run two instances of the project.
3. In the first instance, keep port `7777` and click **Host**.
4. In the second instance, enter `127.0.0.1`, use the same port, and click **Join**.
5. Move the capsules with **W/A/S/D** and jump with **Space**. Both peers should see each other's movement.

For LAN play, use the host machine's LAN address and allow UDP traffic on the selected port through its firewall.

## Reuse the network code

The interface and current ENet implementation are distributed as both a source ZIP and a NuGet package for Godot .NET projects. The current setup targets Godot .NET SDK 4.6.2 and .NET 8; it is not compatible with GDScript-only projects. See the [network README](project_multiplayer/src/network/README.md) for installation steps, package release details, and guidance for adding a backend.

Package releases are attached to GitHub Releases and use tags in the form `network-v<version>`. Each release includes:

- `Godot.Multiplayer.Networking-<version>-source.zip`, for copying the addon source into a project.
- `Godot.Multiplayer.Networking.<version>.nupkg`, for installing from a local NuGet package source.
