using System;
using Godot;

namespace GodotMultiplayer.Networking;

/// <summary>
/// Defines the session lifecycle shared by network backends. Attach a Node that
/// implements this contract where the scene expects its network service.
/// </summary>
public interface INetworkService
{
    bool IsServer { get; }
    bool IsNetworkConnected { get; }

    /// <summary>Raised when a peer joins the session.</summary>
    event Action<long> PeerConnected;
    /// <summary>Raised when a peer leaves the session.</summary>
    event Action<long> PeerDisconnected;
    /// <summary>Raised after this client connects to a server.</summary>
    event Action ConnectedToServer;
    /// <summary>Raised when this client's connection attempt fails.</summary>
    event Action ConnectionFailed;
    /// <summary>Raised when the connected server goes away.</summary>
    event Action ServerDisconnected;

    /// <summary>Starts a server, returning an error if the request cannot be started.</summary>
    Error Host(int port, int maxClients = 32);
    /// <summary>Starts connecting to a server, returning an error if the request cannot be started.</summary>
    Error Join(string address, int port);
    /// <summary>Closes this service's current peer, if any.</summary>
    void Disconnect();
}
