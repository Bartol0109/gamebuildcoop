using UnityEngine;

/// A chair at a table. It slides out when a guest sits down or gets up.
public class Seat : MonoBehaviour
{
    public Transform table;
    [Tooltip("The number on the table, as shown on orders.")]
    public int number;
    [Tooltip("Which side of the table, and which end of that side (-1 or 1).")]
    public int side = 1, end = 1;

    /// How far it is pulled out to let somebody in, and how far it stays out while they sit.
    public const float Open = .42f, Used = .05f;
    /// From the middle of the chair to the edge of the table, when pushed in.
    public const float Edge = .325f;
    public const float Cushion = .42f, TableTop = .752f;

    public Guest Taken { get; set; }
    [System.NonSerialized] public TableService service;
    public float Out { get; private set; }

    Vector3 home;
    Vector3 forward;
    bool known;

    void Awake() => Remember();

    void Remember()
    {
        if (known) return;
        known = true;
        home = transform.position;
        forward = transform.forward;
    }

    public Vector3 Forward { get { Remember(); return forward; } }
    public float Yaw => Quaternion.LookRotation(Forward).eulerAngles.y;
    /// Away from the neighbouring chair: the side a guest comes in from.
    public Vector3 Outward => table.forward * end;

    /// A spot on the floor, measured from the pushed-in chair: outward, and toward the table.
    public Vector3 Point(float outward, float ahead)
    {
        Remember();
        return home + Outward * outward + forward * ahead;
    }

    public Vector3 Middle => Point(0, -Out);

    public void Slide(float distance)
    {
        Remember();
        Out = distance;
        transform.position = home - forward * distance;
    }
}
