using UnityEngine;

/// Something the waiter stands on and steers: the scooter, the boat. It moves him, WaiterBody only asks where hands and feet go.
public interface IRide
{
    /// What one stands on, as it is drawn.
    Transform Frame { get; }
    /// Which way it is drawn to face right now.
    float Heading { get; }
    /// Where a hand holds on: 1 is the right one, -1 the left. Its right is along the bar. Null = nothing to hold.
    Transform Handle(float side);
    /// The sole of a foot, on a deck that may lean.
    Pose Foot(float side);
    /// How far the hips come down, so that the knees are never stiff.
    float Crouch { get; }
}
