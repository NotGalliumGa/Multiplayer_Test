using System;
using Godot;

namespace GodotMultiplayer.Networking;

/// <summary>
/// ENet implementation of <see cref="INetworkService"/>. It owns the peer
/// lifecycle and forwards multiplayer events without managing game objects.
/// </summary>
public partial class NetworkManager : Node, INetworkService
{
    private ENetMultiplayerPeer _peer;

    public bool IsServer => IsNetworkConnected && Multiplayer.IsServer();

    public bool IsNetworkConnected =>
        _peer is not null &&
        _peer.GetConnectionStatus() == MultiplayerPeer.ConnectionStatus.Connected;

    public event Action<long> PeerConnected;
    public event Action<long> PeerDisconnected;
    public event Action ConnectedToServer;
    public event Action ConnectionFailed;
    public event Action ServerDisconnected;

    public override void _Ready()
    {
        // Keep the service's public events independent from Godot's MultiplayerAPI.
        Multiplayer.PeerConnected += OnPeerConnected;
        Multiplayer.PeerDisconnected += OnPeerDisconnected;
        Multiplayer.ConnectedToServer += OnConnectedToServer;
        Multiplayer.ConnectionFailed += OnConnectionFailed;
        Multiplayer.ServerDisconnected += OnServerDisconnected;
    }

    public override void _ExitTree()
    {
        Multiplayer.PeerConnected -= OnPeerConnected;
        Multiplayer.PeerDisconnected -= OnPeerDisconnected;
        Multiplayer.ConnectedToServer -= OnConnectedToServer;
        Multiplayer.ConnectionFailed -= OnConnectionFailed;
        Multiplayer.ServerDisconnected -= OnServerDisconnected;
        Disconnect();
    }

    public Error Host(int port, int maxClients = 32)
    {
        if (port is < 1 or > 65535 || maxClients < 1)
        {
            return Error.InvalidParameter;
        }

        var stateError = EnsureIdle();
        if (stateError != Error.Ok)
        {
            return stateError;
        }

        var peer = new ENetMultiplayerPeer();
        var error = peer.CreateServer(port, maxClients);
        if (error != Error.Ok)
        {
            return error;
        }

        SetPeer(peer);
        return Error.Ok;
    }

    public Error Join(string address, int port)
    {
        if (string.IsNullOrWhiteSpace(address) || port is < 1 or > 65535)
        {
            return Error.InvalidParameter;
        }

        var stateError = EnsureIdle();
        if (stateError != Error.Ok)
        {
            return stateError;
        }

        var peer = new ENetMultiplayerPeer();
        var error = peer.CreateClient(address, port);
        if (error != Error.Ok)
        {
            return error;
        }

        SetPeer(peer);
        return Error.Ok;
    }

    public void Disconnect()
    {
        if (_peer is null)
        {
            return;
        }

        var peer = _peer;
        _peer = null;
        Multiplayer.MultiplayerPeer = null;
        peer.Close();
    }

    private Error EnsureIdle()
    {
        return _peer is not null &&
            _peer.GetConnectionStatus() != MultiplayerPeer.ConnectionStatus.Disconnected
                ? Error.Busy
                : Error.Ok;
    }

    private void SetPeer(ENetMultiplayerPeer peer)
    {
        _peer?.Close();
        _peer = peer;
        Multiplayer.MultiplayerPeer = peer;
    }

    private void OnPeerConnected(long peerId) => PeerConnected?.Invoke(peerId);

    private void OnPeerDisconnected(long peerId) => PeerDisconnected?.Invoke(peerId);

    private void OnConnectedToServer() => ConnectedToServer?.Invoke();

    private void OnConnectionFailed() => ConnectionFailed?.Invoke();

    private void OnServerDisconnected() => ServerDisconnected?.Invoke();
}
