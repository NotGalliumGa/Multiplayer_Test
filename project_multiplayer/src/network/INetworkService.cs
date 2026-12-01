using System;
using Godot;

namespace ProjectMultiplayer.Network;

public interface INetworkService
{
    bool IsServer { get; }
    bool IsNetworkConnected { get; }

    event Action<long> PeerConnected;
    event Action<long> PeerDisconnected;
    event Action ConnectedToServer;
    event Action ConnectionFailed;
    event Action ServerDisconnected;

    Error Host(int port, int maxClients = 32);
    Error Join(string address, int port);
    void Disconnect();
}
