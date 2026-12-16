using UnityEngine;

namespace M0
{
    public enum SurfaceKind
    {
        Solid = 0,
        OneWay = 1
    }

    /// <summary>
    /// Marks a collider as level geometry. The kinematic controller only reacts to colliders that
    /// carry this component, so player/dummy props never interfere with the physics queries.
    /// </summary>
    public sealed class Surface : MonoBehaviour
    {
        public SurfaceKind Kind = SurfaceKind.Solid;
    }
}
