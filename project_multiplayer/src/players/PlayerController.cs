using Godot;

namespace ProjectMultiplayer.Players;

/// <summary>
/// Demo player controlled by its multiplayer authority; position and rotation
/// are synchronized to other peers by Godot's MultiplayerSynchronizer.
/// </summary>
public partial class PlayerController : CharacterBody3D
{
    private const float MoveSpeed = 5.0f;
    private const float JumpSpeed = 5.0f;
    private const float TurnSpeed = 12.0f;

    private Camera3D _camera;
    private MeshInstance3D _mesh;

    public override void _EnterTree()
    {
        var replicationConfig = new SceneReplicationConfig();
        AddReplicatedProperty(replicationConfig, ".:position");
        AddReplicatedProperty(replicationConfig, ".:rotation");

        var synchronizer = new MultiplayerSynchronizer
        {
            RootPath = new NodePath(".."),
            ReplicationConfig = replicationConfig
        };
        synchronizer.SetMultiplayerAuthority(GetMultiplayerAuthority());
        AddChild(synchronizer);
    }

    public override void _Ready()
    {
        _camera = GetNode<Camera3D>("Camera3D");
        _camera.Current = IsMultiplayerAuthority();

        _mesh = GetNode<MeshInstance3D>("MeshInstance3D");
        var hue = (GetMultiplayerAuthority() * 0.17f) % 1.0f;
        _mesh.MaterialOverride = new StandardMaterial3D
        {
            AlbedoColor = Color.FromHsv(hue, 0.7f, 0.95f)
        };
    }

    public override void _PhysicsProcess(double delta)
    {
        if (!IsMultiplayerAuthority())
        {
            return;
        }

        var input = Input.GetVector("move_left", "move_right", "move_forward", "move_back");
        var direction = new Vector3(input.X, 0, input.Y);
        if (direction.LengthSquared() > 1.0f)
        {
            direction = direction.Normalized();
        }

        if (direction.LengthSquared() > 0.001f)
        {
            var targetYaw = Mathf.Atan2(-direction.X, -direction.Z);
            var turnAmount = Mathf.Min((float)delta * TurnSpeed, 1.0f);
            Rotation = new Vector3(0, Mathf.LerpAngle(Rotation.Y, targetYaw, turnAmount), 0);
        }

        var verticalSpeed = Velocity.Y;
        if (IsOnFloor())
        {
            if (Input.IsActionJustPressed("jump"))
            {
                verticalSpeed = JumpSpeed;
            }
            else if (verticalSpeed < 0)
            {
                verticalSpeed = 0;
            }
        }
        else
        {
            verticalSpeed += GetGravity().Y * (float)delta;
        }

        Velocity = new Vector3(direction.X * MoveSpeed, verticalSpeed, direction.Z * MoveSpeed);
        MoveAndSlide();
    }

    private static void AddReplicatedProperty(SceneReplicationConfig config, string propertyPath)
    {
        var path = new NodePath(propertyPath);
        config.AddProperty(path);
        config.PropertySetSpawn(path, true);
    }
}
