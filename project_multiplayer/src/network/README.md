# Networking and multiplayer test

The network layer is split into two small pieces:

- `INetworkService` describes the host/join/disconnect contract.
- `NetworkManager` implements that contract with Godot's `MultiplayerAPI` and ENet. It owns the peer lifecycle and exposes connection events; it does not spawn gameplay objects.

The main scene uses the network manager to run a small multiplayer playground. Each peer gets a controllable capsule. `MultiplayerSpawner` creates/destroys players, and each player's `MultiplayerSynchronizer` replicates its position and rotation from that player's authority.

## Run the playground

1. Open `project_multiplayer/project.godot` with the Godot **.NET/Mono** editor and build the C# project.
2. Run the project in two instances. You can start the same project twice from the editor, or launch the Godot .NET executable twice with `--path` set to the `project_multiplayer` directory, for example: `<Godot .NET executable> --path /path/to/Multiplayer_Test/project_multiplayer`.
3. In the first instance, keep port `7777` and click **Host**.
4. In the second instance, enter `127.0.0.1`, use the same port, and click **Join**.
5. Move either capsule with **W/A/S/D** and jump with **Space**. After Host/Join/Disconnect is clicked, the UI releases keyboard focus so gameplay keys are not interpreted as button shortcuts. Each instance should see both players, and the other player's capsule should follow its movement.
6. Click **Disconnect** in one instance to end that peer's session. The event log and other instance should reflect the disconnect.

The connection panel shows the current role and connection state. The event log displays connection and error events. On a LAN, use the host machine's LAN IP instead of `127.0.0.1`; allow UDP traffic on the selected port through the host firewall.

## Test `NetworkManager` behavior

Use the following checklist to exercise the network class through the playground UI:

| Behavior | Steps | Expected result |
| --- | --- | --- |
| Host success | In a fresh instance, enter port `7777` and click **Host**. | The host gets a local capsule; the panel reports `Role: Host` and `Connected: True`. |
| Join success | From a second instance, join `127.0.0.1:7777`. | The client reports connected; the host logs `Peer connected`; both instances see both capsules. |
| Player replication | Move with **W/A/S/D** and jump with **Space** in either instance. | The other instance sees that peer's capsule move, turn, and jump. |
| Invalid host port | Try port `0` or `65536`, then click **Host**. | `Host` returns `InvalidParameter`; no session starts. |
| Invalid join address/port | Leave Address empty or use port `0`/`65536`, then click **Join**. | `Join` returns `InvalidParameter`; no session starts. |
| Active-session guard | Click **Host** again while hosting, or **Join** again after connecting. | The second request reports `Busy`; the existing session remains active. |
| Host port already in use | Keep one host running, then click **Host** on a second instance using the same port. | The second host attempt reports a non-`Ok` ENet error and stays offline. |
| Peer connected/disconnected | Join from a client, then click **Disconnect** in that client. | The host logs both `Peer connected` and `Peer disconnected`, and removes that player's capsule. |
| Connection failure | With no host listening, join `127.0.0.1` on an unused port such as `7778`; wait for ENet's connection timeout. | The request starts, then the client logs `Connection failed` and returns to offline state. |
| Server disconnected | Connect a client, then click **Disconnect** in the host instance. | The client logs `Server disconnected`, returns to offline state, and removes remote players. |
| State properties | Observe the panel before joining, while connecting, after joining, and after disconnecting. | `IsNetworkConnected` is false offline/while connecting and true once connected; `IsServer` is true only on the host. |

`Host` also validates `maxClients`. To check that parameter directly before starting a session, call it with zero:

```csharp
var network = GetNode<NetworkManager>("NetworkManager");
var error = network.Host(port: 7777, maxClients: 0);
GD.Print(error); // InvalidParameter
```

To check the low-level server-creation error path, start one host and try to host the same port from another instance. The UI displays the `Error` returned by ENet.

For code that subscribes directly to the interface, `PeerConnected` and `PeerDisconnected` report peer IDs; a client also sees the server as peer `1`. `ConnectedToServer` fires after a successful client connection, `ConnectionFailed` after an unsuccessful attempt, and `ServerDisconnected` when the connected server goes away. `Disconnect()` closes the local peer; check its effect through the state properties and the remote peer's lifecycle events.

## Current scope

The capsule controller is intentionally a test fixture: its owning peer controls movement and the transform is synchronized to other peers. This is not server-validated movement and should not be treated as an anti-cheat or competitive-game authority model. Lobby/matchmaking, authentication, retries, gameplay RPCs, and broader replication are out of scope.
