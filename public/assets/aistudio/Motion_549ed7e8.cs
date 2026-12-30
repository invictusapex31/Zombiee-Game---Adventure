using UnityEngine;

namespace Wildbrush.Explore
{
    public enum Jump
    {
        None,
        Normal,
        Super
    }

    /// <summary>What the walker remembers between steps about jumping and flying.</summary>
    public struct Pilot
    {
        public bool Flying;
        /// <summary>Space has been let go since it was last used, so it counts again.</summary>
        public bool SpaceReady;
        public float AirTime;
        public bool Jumped;
        /// <summary>A flight started on the ground only ends on it after having left it.</summary>
        public bool LeftGround;
    }

    /// <summary>The rules of moving: jumps, falling and flight. No scene access.</summary>
    public static class Motion
    {
        public const float WalkSpeed = 2.8f;
        public const float RunSpeed = 5.5f;
        public const float JumpSpeed = 4.6f;
        /// <summary>Height grows with the square of the speed: this is about eight normal jumps.</summary>
        public const float SuperJumpSpeed = 13f;
        public const float Gravity = 13f;
        public const float MaxFall = 9f;
        public const float FlySpeed = 5f;
        public const float FlyFast = 11f;
        public const float TakeOff = 3f;
        private const float FlyEase = 2.8f;
        /// <summary>Stairs leave the walker in the air for a moment; a jump still counts then.</summary>
        private const float Coyote = 0.12f;
        private const float LimitMargin = 6f;

        /// <summary>
        /// Turns this step's keys into a jump, or starts and ends flight (read <c>pilot.Flying</c>).
        /// A second Space in the air flies; F flies from anywhere and stops; the ground ends it.
        /// </summary>
        public static Jump Step(ref Pilot pilot, bool grounded, bool spaceHeld, bool spacePressed, bool shift,
            bool flyPressed, float dt)
        {
            pilot.AirTime = grounded ? 0f : pilot.AirTime + dt;
            if (!spaceHeld) pilot.SpaceReady = true;
            if (grounded) pilot.Jumped = false;

            if (pilot.Flying)
            {
                if (!grounded) pilot.LeftGround = true;
                else if (pilot.LeftGround) pilot.Flying = false;
            }

            if (flyPressed)
            {
                pilot.Flying = !pilot.Flying;
                pilot.LeftGround = !grounded;
                if (spaceHeld) pilot.SpaceReady = false;
                return Jump.None;
            }

            // A press is always new, but the Space that dropped us in has to be let go first.
            if (!spacePressed || !pilot.SpaceReady || pilot.Flying) return Jump.None;
            pilot.SpaceReady = false;
            if (grounded || !pilot.Jumped && pilot.AirTime <= Coyote)
            {
                pilot.Jumped = true;
                return shift ? Jump.Super : Jump.Normal;
            }
            pilot.Flying = true;
            pilot.LeftGround = true;
            return Jump.None;
        }

        /// <summary>Vertical speed for this step, on foot.</summary>
        public static float Vertical(float speed, bool grounded, float dt)
        {
            if (grounded && speed <= 0f) return -1.5f; // stay pressed to the ground on stairs
            speed -= Gravity * dt;
            return speed < -MaxFall ? -MaxFall : speed;
        }

        /// <summary>
        /// Velocity in flight. Forward goes where the camera looks (pitch is negative looking up),
        /// sideways stays level, rise and sink are straight up and down. Eases towards what is asked.
        /// </summary>
        public static Vector3 Fly(Vector3 velocity, Vector2 stick, float yaw, float pitch, bool rise, bool sink,
            bool fast, float dt)
        {
            Vector3 wish = Quaternion.Euler(pitch, yaw, 0) * Vector3.forward * stick.y
                           + Quaternion.Euler(0, yaw, 0) * Vector3.right * stick.x
                           + Vector3.up * ((rise ? 1f : 0f) - (sink ? 1f : 0f));
            if (wish.sqrMagnitude > 1f) wish.Normalize();
            return Vector3.Lerp(velocity, wish * (fast ? FlyFast : FlySpeed), 1f - Mathf.Exp(-FlyEase * dt));
        }

        /// <summary>
        /// Slows outward movement near the edges of the space to fly in, so there is no wall to hit.
        /// </summary>
        public static Vector3 Limit(Vector3 velocity, Vector3 position, Vector3 centre, float radius, float floor,
            float ceiling)
        {
            if (velocity.y > 0f) velocity.y *= Mathf.Clamp01((ceiling - position.y) / LimitMargin);
            else velocity.y *= Mathf.Clamp01((position.y - floor) / LimitMargin);
            if (position.y < floor) velocity.y = Mathf.Max(velocity.y, Mathf.Min(floor - position.y, FlySpeed));

            Vector3 flat = position - centre;
            flat.y = 0f;
            float distance = flat.magnitude;
            if (distance < 0.001f) return velocity;
            Vector3 outward = flat / distance;
            float leaving = Vector3.Dot(velocity, outward);
            if (leaving > 0f) velocity -= outward * (leaving * (1f - Mathf.Clamp01((radius - distance) / LimitMargin)));
            return velocity;
        }
    }
}
