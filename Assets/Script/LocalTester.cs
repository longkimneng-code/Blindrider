using BlindRide.Menu;
using BlindRide.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Solo editor test tool: enforces role rules without a 3-player lobby.
/// F1 = Blind Driver, F2 = Deaf Passenger, F3 = Mute Backseat.
/// Automatically disables itself when a real networked ride takes over.
/// </summary>
public class LocalRoleTester : MonoBehaviour
{
    public RideRole testRole = RideRole.BlindDriver;

    private void Awake()
    {
        // The lobby assigns seats before the scene loads, before the ride is initialized.
        if (!Application.isEditor || LobbySession.SelectedRole != RideRole.Unselected)
        {
            enabled = false;
            return;
        }

        Apply(testRole);
    }

    private void Update()
    {
        // If a lobby ride is running, IT owns the rules - stay out of its way
        var ride = FindFirstObjectByType<MultiplayerRide>();
        if (ride != null && ride.LocalRole != RideRole.Unselected) return;

        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb.f1Key.wasPressedThisFrame) Apply(RideRole.BlindDriver);
        if (kb.f2Key.wasPressedThisFrame) Apply(RideRole.DeafPassenger);
        if (kb.f3Key.wasPressedThisFrame) Apply(RideRole.MuteBackseat);
    }

    public void Apply(RideRole role)
    {
        testRole = role;

        // RULE 1 (Section 3): Deaf passenger hears NOTHING
        AudioListener.volume = role == RideRole.DeafPassenger ? 0f : 1f;

        // RULE 2 (Section 3): Only the Blind Driver touches the pedals
        var move = FindFirstObjectByType<CarMovement>();
        if (move != null) move.enabled = role == RideRole.BlindDriver;

        // RULE 3: Switch to this role's camera rig
        var rig = FindFirstObjectByType<RidePlayerRig>();
        if (rig != null) rig.Configure(role);

        Debug.Log("[LocalRoleTester] Now testing as: " + role);
    }
}