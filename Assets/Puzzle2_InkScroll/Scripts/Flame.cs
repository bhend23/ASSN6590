using UnityEngine;

/// <summary>
/// Marks an object as a fire source (e.g. the grabbable candle).
/// Any collider on this object or its children can light a Brazier by touching it.
/// The object also needs a Rigidbody (the Interaction SDK grab setup adds one), or
/// Unity won't send trigger events.
/// </summary>
public class Flame : MonoBehaviour
{
}
