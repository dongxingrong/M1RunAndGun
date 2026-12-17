using UnityEngine;

namespace M0.Sim
{
    /// <summary>
    /// World collision queries for the kinematic controller. No Rigidbody2D is used anywhere:
    /// actors are moved by hand and Physics2D is only queried for static level geometry.
    /// </summary>
    public sealed class CollisionWorld
    {
        const int HitBufferSize = 32;

        readonly RaycastHit2D[] hits = new RaycastHit2D[HitBufferSize];

        public static Vector2 ToCenter(Vector2 feet, Vector2 size)
        {
            return feet + new Vector2(0f, size.y * 0.5f);
        }

        static Vector2 Inset(Vector2 size)
        {
            return new Vector2(
                Mathf.Max(0.02f, size.x - SimConst.Skin * 2f),
                Mathf.Max(0.02f, size.y - SimConst.Skin * 2f));
        }

        static bool TrySurface(Collider2D col, out Surface surface)
        {
            surface = null;
            if (col == null)
            {
                return false;
            }

            surface = col.GetComponent<Surface>();
            return surface != null;
        }

        /// <summary>Moves the feet position horizontally, stopping at solid geometry.</summary>
        static bool loggedStartInside;

        public bool MoveX(ref Vector2 feet, Vector2 size, float dx)
        {
            if (Mathf.Abs(dx) <= 0f)
            {
                return false;
            }

            Vector2 dir = new Vector2(Mathf.Sign(dx), 0f);
            Vector2 center = ToCenter(feet, size);
            float castDistance = Mathf.Abs(dx) + SimConst.Skin;
            int count = Physics2D.BoxCastNonAlloc(center, Inset(size), 0f, dir, hits, castDistance, Physics2D.AllLayers);

            float blocked = castDistance;
            bool hitSomething = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                Surface surface;
                if (!TrySurface(hit.collider, out surface))
                {
                    continue;
                }

                // One-way platforms never block horizontal movement.
                if (surface.Kind == SurfaceKind.OneWay)
                {
                    continue;
                }

                // Already overlapping (bad spawn / teleport): blocking here would pin the player
                // forever, so let them walk out of it instead.
                if (hit.distance <= 0.0001f)
                {
                    if (!loggedStartInside)
                    {
                        loggedStartInside = true;
                        Debug.LogWarning("[M12] move: starting inside collider '" + hit.collider.name
                                         + "'; ignoring it so the player can walk out.");
                    }

                    continue;
                }

                if (hit.distance < blocked)
                {
                    blocked = hit.distance;
                    hitSomething = true;
                }
            }

            float move = hitSomething ? Mathf.Min(blocked, Mathf.Abs(dx)) : Mathf.Abs(dx);
            feet.x += Mathf.Sign(dx) * Mathf.Max(0f, move);

            // The cast shape is inset by the skin, so stopping at 'blocked' leaves the body one skin
            // inside the wall. The next cast then starts touching (distance 0) and the start-inside
            // guard ignores the block, which is how a player could slide through a wall he had just
            // bumped into. Snapping back by the skin leaves him flush instead.
            if (hitSomething && blocked <= Mathf.Abs(dx))
            {
                feet.x -= Mathf.Sign(dx) * SimConst.Skin;
            }

            return hitSomething;
        }

        /// <summary>
        /// Moves the feet position vertically. Returns true when the move was blocked;
        /// <paramref name="grounded"/> is true when the block came from below.
        /// </summary>
        public bool MoveY(ref Vector2 feet, Vector2 size, float dy, out bool grounded)
        {
            grounded = false;
            if (Mathf.Abs(dy) <= 0f)
            {
                return false;
            }

            bool falling = dy < 0f;
            Vector2 dir = falling ? Vector2.down : Vector2.up;
            Vector2 center = ToCenter(feet, size);
            float castDistance = Mathf.Abs(dy) + SimConst.Skin;
            int count = Physics2D.BoxCastNonAlloc(center, Inset(size), 0f, dir, hits, castDistance, Physics2D.AllLayers);

            float blocked = castDistance;
            bool hitSomething = false;
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                Surface surface;
                if (!TrySurface(hit.collider, out surface))
                {
                    continue;
                }

                if (surface.Kind == SurfaceKind.OneWay)
                {
                    // Only land on a one-way platform when falling and already above its top edge.
                    if (!falling)
                    {
                        continue;
                    }

                    float top = hit.collider.bounds.max.y;
                    if (feet.y < top - 0.02f)
                    {
                        continue;
                    }
                }

                // Already overlapping (bad spawn / teleport): blocking here would pin the player
                // forever, so let them walk out of it instead.
                if (hit.distance <= 0.0001f)
                {
                    if (!loggedStartInside)
                    {
                        loggedStartInside = true;
                        Debug.LogWarning("[M12] move: starting inside collider '" + hit.collider.name
                                         + "'; ignoring it so the player can walk out.");
                    }

                    continue;
                }

                if (hit.distance < blocked)
                {
                    blocked = hit.distance;
                    hitSomething = true;
                }
            }

            float move = hitSomething ? Mathf.Min(blocked, Mathf.Abs(dy)) : Mathf.Abs(dy);
            if (falling)
            {
                feet.y -= move;

                // Same skin correction as MoveX: landing on 'blocked' put the feet one skin below the
                // surface, the next downward cast then started at distance 0, the start-inside guard
                // ignored the floor and the player sank through it - the death/respawn loop.
                if (hitSomething && blocked <= Mathf.Abs(dy))
                {
                    feet.y += SimConst.Skin;
                }

                grounded = hitSomething;
            }
            else
            {
                feet.y += move;
            }

            return hitSomething;
        }

        /// <summary>Short downward probe used to keep the grounded flag stable while standing still.</summary>
        public bool IsGrounded(Vector2 feet, Vector2 size)
        {
            const float probe = 0.06f;
            Vector2 center = ToCenter(feet, size);
            int count = Physics2D.BoxCastNonAlloc(center, Inset(size), 0f, Vector2.down, hits, probe, Physics2D.AllLayers);

            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                Surface surface;
                if (!TrySurface(hit.collider, out surface))
                {
                    continue;
                }

                if (surface.Kind == SurfaceKind.OneWay)
                {
                    float top = hit.collider.bounds.max.y;
                    if (feet.y < top - 0.02f)
                    {
                        continue;
                    }
                }

                if (hit.distance <= probe)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Distance to the first solid surface along a ray, or maxDistance when clear.</summary>
        public float RaycastSolid(Vector2 origin, Vector2 direction, float maxDistance)
        {
            float best = maxDistance;
            int count = Physics2D.RaycastNonAlloc(origin, direction, hits, maxDistance, Physics2D.AllLayers);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                Surface surface;
                if (!TrySurface(hit.collider, out surface))
                {
                    continue;
                }

                if (hit.distance < best)
                {
                    best = hit.distance;
                }
            }

            return best;
        }

        /// <summary>
        /// Highest walkable surface directly under a point: platform top, crate lid or floor.
        /// Used by decals and drops so blood also lands on one-way platforms (M2 only painted y=0).
        /// </summary>
        public bool SurfaceTopBelow(Vector2 from, float maxDistance, out float topY)
        {
            topY = from.y;
            if (maxDistance <= 0f)
            {
                return false;
            }

            bool found = false;
            float best = float.MaxValue;
            int count = Physics2D.RaycastNonAlloc(from, Vector2.down, hits, maxDistance, Physics2D.AllLayers);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                Surface surface;
                if (!TrySurface(hit.collider, out surface))
                {
                    continue;
                }

                if (hit.distance < best)
                {
                    best = hit.distance;
                    found = true;
                }
            }

            if (found)
            {
                topY = from.y - best;
            }

            return found;
        }

        /// <summary>
        /// Top of the highest <see cref="SurfaceKind.Solid"/> surface under a point. Used to place a
        /// respawn: a one-way platform is not safe ground, the player would fall straight through it.
        /// </summary>
        public bool SolidTopBelow(Vector2 from, float maxDistance, out float topY)
        {
            topY = from.y;
            if (maxDistance <= 0f)
            {
                return false;
            }

            bool found = false;
            float best = float.MaxValue;
            int count = Physics2D.RaycastNonAlloc(from, Vector2.down, hits, maxDistance, Physics2D.AllLayers);
            for (int i = 0; i < count; i++)
            {
                RaycastHit2D hit = hits[i];
                Surface surface;
                if (!TrySurface(hit.collider, out surface) || surface.Kind != SurfaceKind.Solid)
                {
                    continue;
                }

                if (hit.distance < best)
                {
                    best = hit.distance;
                    found = true;
                }
            }

            if (found)
            {
                topY = from.y - best;
            }

            return found;
        }
    }
}
