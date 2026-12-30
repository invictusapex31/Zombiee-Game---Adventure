using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Wildbrush.Core;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>What is held and pressed this step.</summary>
    public struct Controls
    {
        public Vector2 Stick, Look;
        public bool Space, SpacePressed, Shift, Sink, Fly;
    }

    /// <summary>
    /// First person in the painted world. No physics: the ground is the world's own height, and only
    /// trunks and cabin walls are in the way.
    /// </summary>
    public sealed partial class Explorer
    {
        public const float EyeHeight = 1.65f;
        private const float BodyRadius = .3f, Crouch = .14f, Wade = .35f, Ceiling = 70f;

        private readonly WorldData world;
        private readonly List<Plant> trunks = new List<Plant>();
        private Vector2Int trunkCell = new Vector2Int(int.MinValue, 0);
        private Pilot pilot;
        private CliffWalls walls;
        private Vector3 feet, flight;
        private float speedY, crouching, bob, stride, dip;
        private bool grounded = true;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public Vector3 Position => feet;
        public bool Grounded => grounded;
        public bool Flying => pilot.Flying;
        public Vector3 Eye { get; private set; }

        public Explorer(WorldData world, Vector3 spot, float yaw, CabinLife life = null)
        {
            this.world = world;
            Life = life ?? new CabinLife();
            feet = Standing(spot);
            Yaw = yaw;
            Pitch = -2f;
            Eye = Ducked(feet + Vector3.up * EyeHeight);
        }

        /// <summary>
        /// Back where the walker left, looking the same way. If something was painted there since, the
        /// nearest free place, on the ground as it is now.
        /// </summary>
        public Explorer(WorldData world, Departure left, CabinLife life = null)
        {
            this.world = world;
            Life = life ?? new CabinLife();
            Yaw = left.Yaw;
            Pitch = left.Pitch;
            // Back into the boat, if it is still there.
            if (left.Boat > 0 && Board(left.Boat))
            {
                Yaw = left.Yaw;
                Pitch = left.Pitch;
                return;
            }
            feet = Return(left);
            if (left.Flying)
            {
                pilot.Flying = true;
                pilot.LeftGround = true;
                grounded = false;
            }
            Eye = Ducked(feet + Vector3.up * EyeHeight);
        }

        /// <summary>What to remember so the walker can come back to this.</summary>
        public Departure Leaving => new Departure { X = feet.x, Y = feet.y, Z = feet.z, Yaw = Yaw, Pitch = Pitch, Flying = pilot.Flying, Boat = Rowing };

        private Vector3 Return(Departure left)
        {
            var wanted = new Vector3(left.X, left.Y, left.Z);
            if (Free(wanted, left, out Vector3 there)) return there;
            for (float far = .5f; far <= 60f; far += .5f)
            {
                int around = Mathf.CeilToInt(far * 8f);
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    if (Free(wanted + new Vector3(Mathf.Sin(a) * far, 0f, Mathf.Cos(a) * far), left, out there)) return there;
                }
            }
            return Standing(wanted);
        }

        private bool Free(Vector3 at, Departure left, out Vector3 there)
        {
            float ground = world.Height(at.x, at.z);
            float held = Ground(at.x, at.z, left.Y + .05f);
            if (!left.Flying && InTower(at.x, at.z, 0f)) { there = at; return false; }
            there = new Vector3(at.x, left.Flying ? Mathf.Max(left.Y, held) : held, at.z);
            // Water painted over the spot: not somewhere to be put down, unless one was wading there.
            if (!left.Flying && held <= ground && ground < WorldData.WaterLevel - Wade && ground < left.Y - .3f) return false;
            if (new Vector2(at.x, at.z).magnitude > WorldData.WalkRadius) return false;
            return !InCabin(there, true) && (Trunks(there) - there).sqrMagnitude < 1e-6f;
        }

        /// <summary>Set down exactly here (scripted pictures and the film).</summary>
        public void Put(Vector3 at, float yaw, float pitch, bool flying)
        {
            feet = at;
            Yaw = yaw;
            Pitch = pitch;
            flight = Vector3.zero;
            speedY = 0f;
            pilot = new Pilot { Flying = flying, LeftGround = flying };
            grounded = !flying;
            Seated = false;
            Rowing = 0;
            Eye = Ducked(feet + Vector3.up * EyeHeight);
        }

        /// <summary>Where someone put down at this point stands: inside the world, not in a cabin or trunk.</summary>
        private Vector3 Standing(Vector3 at)
        {
            var flat = Vector2.ClampMagnitude(new Vector2(at.x, at.z), WorldData.WalkRadius - 4f);
            for (float far = 0f; far <= 90f; far += .5f)
            {
                int around = Mathf.Max(1, Mathf.CeilToInt(far * 8f));
                for (int i = 0; i < around; i++)
                {
                    float a = i * Mathf.PI * 2f / around;
                    float x = flat.x + Mathf.Sin(a) * far, z = flat.y - Mathf.Cos(a) * far;
                    var spot = new Vector3(x, world.Height(x, z), z);
                    if (OnOpenLand(spot) && spot.y > WorldData.WaterLevel - Deepest && !InTower(x, z, .3f) && (Trunks(spot) - spot).sqrMagnitude < 1e-6f)
                        return spot;
                }
            }
            return new Vector3(flat.x, world.Height(flat.x, flat.y), flat.y);
        }

        public void Tick(Keyboard keys, Mouse mouse, float dt)
        {
            var controls = new Controls();
            if (mouse != null) controls.Look = mouse.delta.ReadValue();
            if (keys != null)
            {
                controls.Stick = new Vector2(
                    Axis(keys.dKey.isPressed || keys.rightArrowKey.isPressed, keys.aKey.isPressed || keys.leftArrowKey.isPressed),
                    Axis(keys.wKey.isPressed || keys.upArrowKey.isPressed, keys.sKey.isPressed || keys.downArrowKey.isPressed));
                controls.Space = keys.spaceKey.isPressed;
                controls.SpacePressed = keys.spaceKey.wasPressedThisFrame;
                controls.Shift = keys.shiftKey.isPressed;
                // Not Ctrl in a browser: with W it closes the tab.
                bool ctrl = Application.platform != RuntimePlatform.WebGLPlayer && keys.leftCtrlKey.isPressed;
                controls.Sink = keys.cKey.isPressed || ctrl;
                controls.Fly = keys.fKey.wasPressedThisFrame;
            }
            Step(controls, dt);
        }

        /// <summary>One step of walking or flying with these controls held.</summary>
        public void Step(in Controls controls, float dt)
        {
            dt = Mathf.Min(dt, 1f / 30f);
            Yaw += controls.Look.x * .12f;
            Pitch = Mathf.Clamp(Pitch - controls.Look.y * .10f, -80f, 80f);
            if (Row(controls, dt)) return;
            if (Sitting(controls, dt)) return;
            Vector2 stick = controls.Stick;
            bool space = controls.Space, pressed = controls.SpacePressed, shift = controls.Shift, sink = controls.Sink, fly = controls.Fly;
            if (Enclosed && !pilot.Flying) pressed = fly = false;

            bool wasFlying = pilot.Flying;
            Jump jump = Motion.Step(ref pilot, grounded, space, pressed, shift, fly, dt);
            Vector3 move = Quaternion.Euler(0, Yaw, 0) * new Vector3(stick.x, 0, stick.y).normalized;
            float deep = Mathf.InverseLerp(WorldData.WaterLevel, WorldData.WaterLevel - Wade, world.Height(feet.x, feet.z));
            if (Indoors || feet.y > WorldData.WaterLevel - .02f) deep = 0f;
            Vector3 velocity;
            if (pilot.Flying)
            {
                if (!wasFlying)
                {
                    flight = move * Motion.WalkSpeed + Vector3.up * (grounded ? Motion.TakeOff : speedY);
                    crouching = 0f;
                }
                flight = Motion.Fly(flight, stick, Yaw, Pitch, space && pilot.SpaceReady, sink, shift, dt);
                flight = Motion.Limit(flight, feet, new Vector3(0, 0, 0), WorldData.WalkRadius, -20f, Ceiling);
                velocity = flight;
            }
            else
            {
                if (wasFlying) speedY = grounded ? 0f : flight.y;
                if (jump == Jump.Super && crouching <= 0f) crouching = Crouch;
                else if (jump == Jump.Normal && crouching <= 0f) speedY = Motion.JumpSpeed;
                else if (crouching > 0f && (crouching -= dt) <= 0f)
                {
                    speedY = Motion.SuperJumpSpeed;
                    pilot.Jumped = true;
                }
                else speedY = Motion.Vertical(speedY, grounded, dt);
                float pace = (shift ? Motion.RunSpeed : Motion.WalkSpeed) * (grounded ? Mathf.Lerp(1f, .5f, deep) : 1f);
                Vector3 along = Motion.Limit(move * pace, feet, Vector3.zero, WorldData.WalkRadius, -100f, 1000f);
                velocity = new Vector3(along.x, speedY, along.z);
            }

            Vector3 next = Trunks(Slide(feet, velocity * dt));
            float rise = velocity.y * dt;
            var raised = new Vector3(next.x, next.y + rise, next.z);
            bool wasGrounded = grounded;
            float ground = Ground(next.x, next.z, next.y);
            // A head against the loft or the roof stops there.
            if (rise > 0f && InCabin(raised, false) && !InCabin(next, false))
            {
                speedY = 0f;
                flight.y = Mathf.Min(flight.y, 0f);
            }
            else next = raised;
            if (next.y <= ground + 1e-3f)
            {
                next.y = ground;
                grounded = true;
                if (pilot.Flying) flight.y = Mathf.Max(flight.y, 0f);
            }
            // Walking downhill or down stairs stays on the ground instead of skipping off it.
            else if (wasGrounded && !pilot.Flying && speedY <= 0f && next.y - ground < .45f)
            {
                next.y = ground;
                grounded = true;
            }
            else grounded = false;
            float walked = new Vector2(next.x - feet.x, next.z - feet.z).magnitude;
            feet = next;

            bob += dt;
            if (grounded) stride += walked * 3.4f;
            float step = grounded && walked > .001f ? Mathf.Abs(Mathf.Sin(stride)) * .045f : 0f;
            float hover = pilot.Flying ? Mathf.Sin(bob * 2.2f) * .06f : 0f;
            dip = Mathf.MoveTowards(dip, crouching > 0f ? .35f : 0f, dt * 3f);
            Eye = Ducked(feet + Vector3.up * (EyeHeight + step + hover - dip));
        }

        private static float Axis(bool plus, bool minus) => (plus ? 1f : 0f) - (minus ? 1f : 0f);

        /// <summary>Push a body out of any trunk it would be inside.</summary>
        private Vector3 Trunks(Vector3 p)
        {
            var cell = new Vector2Int(Mathf.FloorToInt(p.x / 8f), Mathf.FloorToInt(p.z / 8f));
            if (cell != trunkCell)
            {
                trunkCell = cell;
                trunks.Clear();
                Scatter.Trees(world, (cell.x - 1) * 8f, (cell.y - 1) * 8f, 24f, trunks);
            }
            foreach (Plant tree in trunks)
            {
                if (p.y > tree.Y + tree.Height) continue;
                var away = new Vector2(p.x - tree.X, p.z - tree.Z);
                float keep = BodyRadius + .1f + tree.Height * .012f, distance = away.magnitude;
                if (distance >= keep) continue;
                away = distance > .001f ? away / distance : Vector2.right;
                p.x = tree.X + away.x * keep;
                p.z = tree.Z + away.y * keep;
            }
            (walls ??= new CliffWalls(world)).Push(ref p.x, ref p.z, p.y, BodyRadius);
            return p;
        }
    }
}
