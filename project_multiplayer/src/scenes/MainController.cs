using System.Collections.Generic;
using System.Linq;
using Godot;
using GodotMultiplayer.Networking;
using ProjectMultiplayer.Players;

namespace ProjectMultiplayer.Scenes;

/// <summary>
/// Runs the multiplayer demo UI and connects the scene to an interchangeable
/// network service; server-side spawning remains separate from the backend.
/// </summary>
public partial class MainController : Node3D
{
    private const string PlayerScenePath = "res://src/players/Player.tscn";

    private readonly List<string> _eventMessages = new();
    private INetworkService _network;
    private MultiplayerSpawner _spawner;
    private Node3D _players;
    private Camera3D _worldCamera;
    private PackedScene _playerScene;
    private LineEdit _addressInput;
    private LineEdit _portInput;
    private Label _connectionState;
    private Label _eventLog;
    private bool _connecting;
    private int _nextSpawnIndex;

    public override void _Ready()
    {
        var networkNode = GetNodeOrNull<Node>("NetworkManager");
        _network = networkNode as INetworkService;
        if (_network is null)
        {
            GD.PushError("The NetworkManager node must implement INetworkService.");
            return;
        }

        _spawner = GetNode<MultiplayerSpawner>("MultiplayerSpawner");
        _players = GetNode<Node3D>("Players");
        _worldCamera = GetNode<Camera3D>("WorldCamera");
        _playerScene = ResourceLoader.Load<PackedScene>(PlayerScenePath);

        if (_playerScene is null)
        {
            GD.PushError($"Could not load player scene: {PlayerScenePath}");
            return;
        }

        _spawner.SpawnPath = new NodePath("../Players");
        _spawner.SpawnFunction = Callable.From<Variant, Node>(CreatePlayer);

        _network.PeerConnected += OnPeerConnected;
        _network.PeerDisconnected += OnPeerDisconnected;
        _network.ConnectedToServer += OnConnectedToServer;
        _network.ConnectionFailed += OnConnectionFailed;
        _network.ServerDisconnected += OnServerDisconnected;

        BuildInterface();
        UpdateConnectionState();
        AddEventMessage("Ready. Host here or join from another instance.");
    }

    public override void _ExitTree()
    {
        if (_network is null)
        {
            return;
        }

        _network.PeerConnected -= OnPeerConnected;
        _network.PeerDisconnected -= OnPeerDisconnected;
        _network.ConnectedToServer -= OnConnectedToServer;
        _network.ConnectionFailed -= OnConnectionFailed;
        _network.ServerDisconnected -= OnServerDisconnected;
    }

    private void BuildInterface()
    {
        var canvasLayer = new CanvasLayer { Name = "UI" };
        AddChild(canvasLayer);

        var panel = new PanelContainer
        {
            Name = "ConnectionPanel",
            Position = new Vector2(16, 16),
            CustomMinimumSize = new Vector2(360, 0)
        };
        canvasLayer.AddChild(panel);

        var layout = new VBoxContainer();
        panel.AddChild(layout);

        var title = new Label
        {
            Text = "ENet multiplayer test",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        layout.AddChild(title);

        var addressRow = new HBoxContainer();
        layout.AddChild(addressRow);
        addressRow.AddChild(new Label { Text = "Address" });
        _addressInput = new LineEdit
        {
            Name = "AddressInput",
            Text = "127.0.0.1",
            PlaceholderText = "Host address",
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        addressRow.AddChild(_addressInput);

        var portRow = new HBoxContainer();
        layout.AddChild(portRow);
        portRow.AddChild(new Label { Text = "Port" });
        _portInput = new LineEdit
        {
            Name = "PortInput",
            Text = "7777",
            PlaceholderText = "1-65535",
            MaxLength = 5,
            SizeFlagsHorizontal = Control.SizeFlags.ExpandFill
        };
        portRow.AddChild(_portInput);

        var buttonRow = new HBoxContainer();
        layout.AddChild(buttonRow);
        var hostButton = new Button { Name = "HostButton", Text = "Host" };
        hostButton.Pressed += HostSession;
        buttonRow.AddChild(hostButton);

        var joinButton = new Button { Name = "JoinButton", Text = "Join" };
        joinButton.Pressed += JoinSession;
        buttonRow.AddChild(joinButton);

        var disconnectButton = new Button { Name = "DisconnectButton", Text = "Disconnect" };
        disconnectButton.Pressed += DisconnectSession;
        buttonRow.AddChild(disconnectButton);

        _connectionState = new Label
        {
            Name = "ConnectionState",
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        layout.AddChild(_connectionState);

        _eventLog = new Label
        {
            Name = "EventLog",
            CustomMinimumSize = new Vector2(0, 150),
            AutowrapMode = TextServer.AutowrapMode.WordSmart
        };
        layout.AddChild(_eventLog);

        var help = new Label
        {
            Text = "Move: WASD   Jump: Space",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        layout.AddChild(help);
    }

    private void HostSession()
    {
        GetViewport().GuiReleaseFocus();
        var error = _network.Host(ReadPort());
        if (error != Error.Ok)
        {
            AddEventMessage($"Host failed: {error}");
            return;
        }

        _connecting = false;
        SpawnPlayer(Multiplayer.GetUniqueId());
        AddEventMessage("Hosting started.");
        UpdateConnectionState();
    }

    private void JoinSession()
    {
        GetViewport().GuiReleaseFocus();
        var address = _addressInput.Text.Trim();
        var error = _network.Join(address, ReadPort());
        if (error != Error.Ok)
        {
            AddEventMessage($"Join failed: {error}");
            return;
        }

        _connecting = true;
        AddEventMessage($"Joining {address}:{_portInput.Text.Trim()}...");
        UpdateConnectionState();
    }

    private void DisconnectSession()
    {
        GetViewport().GuiReleaseFocus();
        _network.Disconnect();
        RemoveAllPlayers();
        _connecting = false;
        _worldCamera.Current = true;
        AddEventMessage("Disconnected.");
        UpdateConnectionState();
    }

    private int ReadPort()
    {
        return int.TryParse(_portInput.Text, out var port) ? port : -1;
    }

    private Node CreatePlayer(Variant data)
    {
        var spawnData = data.AsGodotDictionary();
        var peerId = (int)spawnData["peer_id"].AsInt64();
        var spawnIndex = (int)spawnData["spawn_index"].AsInt64();

        var player = _playerScene.Instantiate<PlayerController>();
        player.Name = $"Player_{peerId}";
        player.SetMultiplayerAuthority(peerId);
        player.Position = new Vector3((spawnIndex % 3 - 1) * 2.5f, 0.05f, (spawnIndex / 3) * 2.5f);
        return player;
    }

    private void SpawnPlayer(long peerId)
    {
        // MultiplayerSpawner may only be instructed to create players by the server.
        if (!_network.IsServer)
        {
            return;
        }

        var data = new Godot.Collections.Dictionary
        {
            ["peer_id"] = peerId,
            ["spawn_index"] = _nextSpawnIndex++
        };
        _spawner.Spawn(data);
    }

    private void OnPeerConnected(long peerId)
    {
        AddEventMessage($"Peer connected: {peerId}");
        if (_network.IsServer)
        {
            SpawnPlayer(peerId);
        }

        UpdateConnectionState();
    }

    private void OnPeerDisconnected(long peerId)
    {
        AddEventMessage($"Peer disconnected: {peerId}");
        if (_network.IsServer)
        {
            RemovePlayer(peerId);
        }

        UpdateConnectionState();
    }

    private void OnConnectedToServer()
    {
        _connecting = false;
        AddEventMessage("Connected to server.");
        UpdateConnectionState();
    }

    private void OnConnectionFailed()
    {
        _connecting = false;
        _network.Disconnect();
        RemoveAllPlayers();
        _worldCamera.Current = true;
        AddEventMessage("Connection failed. Check the address and port.");
        UpdateConnectionState();
    }

    private void OnServerDisconnected()
    {
        _connecting = false;
        RemoveAllPlayers();
        _worldCamera.Current = true;
        AddEventMessage("Server disconnected.");
        UpdateConnectionState();
    }

    private void RemovePlayer(long peerId)
    {
        _players.GetNodeOrNull<Node>($"Player_{peerId}")?.QueueFree();
    }

    private void RemoveAllPlayers()
    {
        foreach (var child in _players.GetChildren().OfType<Node>())
        {
            child.QueueFree();
        }
    }

    private void UpdateConnectionState()
    {
        if (_connectionState is null)
        {
            return;
        }

        var role = _network.IsServer
            ? "Host"
            : _network.IsNetworkConnected
                ? "Client"
                : _connecting
                    ? "Connecting"
                    : "Offline";

        _connectionState.Text = $"Role: {role} | Connected: {_network.IsNetworkConnected}";
    }

    private void AddEventMessage(string message)
    {
        _eventMessages.Add(message);
        if (_eventMessages.Count > 7)
        {
            _eventMessages.RemoveAt(0);
        }

        if (_eventLog is not null)
        {
            _eventLog.Text = string.Join("\n", _eventMessages);
        }

        GD.Print($"[Network test] {message}");
        UpdateConnectionState();
    }
}
