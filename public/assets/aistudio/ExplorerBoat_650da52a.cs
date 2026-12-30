using UnityEngine;
using Wildbrush.World;

namespace Wildbrush.Explore
{
    /// <summary>Rowing: slow and heavy, in strokes. The boat cannot run aground or leave the world.</summary>
    public sealed partial class Explorer
    {
        private const float SitHeight = 1.25f, TopSpeed = 2.4f, TurnSpeed = 34f, BoardReach = 2.8f;

        private float rowSpeed, rowTurn, phase;

        /// <summary>One more than the number of the boat one sits in; 0 on foot.</summary>
        public int Rowing { get; private set; }
        /// <summary>Where the oars are in their stroke, 0 to 1, and how hard they pull.</summary>
        public float Stroke => phase;
        public float Pull { get; private set; }
        public float BoatSpeed => rowSpeed;

        /// <summary>A boat close enough to get into, as its number plus one; 0 if there is none.</summary>
        public int BoatNear()
        {
            if (Rowing > 0 || pilot.Flying) return 0;
            int best = 0;
            float nearest = BoardReach * BoardReach;
            for (int i = 0; i < world.Things.Count; i++)
            {
                Thing t = world.Things[i];
                if (t.Kind != ThingKind.Boat) continue;
                float far = (t.X - feet.x) * (t.X - feet.x) + (t.Z - feet.z) * (t.Z - feet.z);
                if (far >= nearest) continue;
                nearest = far;
                best = i + 1;
            }
            return best;
        }

        public bool Board(int boat)
        {
            if (boat <= 0 || boat > world.Things.Count || world.Things[boat - 1].Kind != ThingKind.Boat) return false;
            Rowing = boat;
            rowSpeed = rowTurn = 0f;
            Seated = false;
            pilot = default;
            Thing t = world.Things[boat - 1];
            Yaw = t.Yaw;
            Pitch = 8f;
            feet = new Vector3(t.X, WorldData.WaterLevel, t.Z);
            Eye = feet + Vector3.up * SitHeight;
            return true;
        }

        /// <summary>Out onto the pier or the shore, if one is beside the boat.</summary>
        public bool Disembark()
        {
            if (Rowing == 0) return false;
            Thing boat = world.Things[Rowing - 1];
            Vector3 best = default;
            float score = float.MaxValue;
            for (float far = 1f; far <= 4.5f; far += .35f)
            for (int i = 0; i < 24; i++)
            {
                float a = i * Mathf.PI / 12f;
                float x = boat.X + Mathf.Sin(a) * far, z = boat.Z + Mathf.Cos(a) * far;
                float held = Ground(x, z, WorldData.WaterLevel + .9f);
                if (held < WorldData.WaterLevel + .02f || held > WorldData.WaterLevel + 1.3f) continue;
                var spot = new Vector3(x, held, z);
                if (InCabin(spot, false) || InTower(x, z, .4f) || (Trunks(spot) - spot).sqrMagnitude > 1e-6f) continue;
                // The deck first, so that one can get out half way along a pier.
                float s = far - (held > world.Height(x, z) + .05f ? 1.5f : 0f);
                if (s >= score) continue;
                score = s;
                best = spot;
            }
            if (score == float.MaxValue) return false;
            Rowing = 0;
            Pull = 0f;
            feet = best;
            speedY = 0f;
            grounded = true;
            Eye = feet + Vector3.up * EyeHeight;
            return true;
        }

        private bool Row(in Controls controls, float dt)
        {
            if (Rowing == 0) return false;
            if (Rowing > world.Things.Count || world.Things[Rowing - 1].Kind != ThingKind.Boat)
            {
                // Erased or undone from under one.
                Rowing = 0;
                feet = Standing(feet);
                grounded = true;
                return false;
            }
            Thing boat = world.Things[Rowing - 1];
            // Painted over since: to the nearest water, so one is never stuck on land.
            if (!Things.Floats(world, boat.X, boat.Z, boat.Yaw)
                && Things.Afloat(world, boat.X, boat.Z, boat.Yaw, 40f, out float wx, out float wz))
            {
                boat.X = wx;
                boat.Z = wz;
            }
            float push = controls.Stick.y, steer = controls.Stick.x;
            Pull = Mathf.MoveTowards(Pull, push != 0f || steer != 0f ? 1f : 0f, dt * 2f);
            if (Pull > 0f) phase = Mathf.Repeat(phase + dt * .55f * (push < 0f ? -1f : 1f), 1f);
            // The way comes with each pull of the oars and runs out slowly.
            float drive = Mathf.Max(0f, Mathf.Sin(phase * Mathf.PI * 2f)) * 2.6f + .35f;
            rowSpeed += push * drive * (push < 0f ? .6f : 1f) * dt;
            rowSpeed *= Mathf.Exp(-.55f * dt);
            rowSpeed = Mathf.Clamp(rowSpeed, -TopSpeed * .6f, TopSpeed);
            rowTurn = Mathf.Lerp(rowTurn, steer * TurnSpeed, 1f - Mathf.Exp(-1.4f * dt));

            float turned = boat.Yaw + rowTurn * dt;
            if (Things.Floats(world, boat.X, boat.Z, turned))
            {
                Yaw += turned - boat.Yaw;
                boat.Yaw = turned;
            }
            else rowTurn = 0f;
            Things.Way(boat.Yaw, out float ax, out float az);
            float mx = ax * rowSpeed * dt, mz = az * rowSpeed * dt;
            if (Things.Floats(world, boat.X + mx, boat.Z + mz, boat.Yaw))
            {
                boat.X += mx;
                boat.Z += mz;
            }
            // Along the shore rather than into it.
            else if (Things.Floats(world, boat.X + mx, boat.Z, boat.Yaw))
            {
                boat.X += mx;
                rowSpeed *= Mathf.Exp(-1.5f * dt);
            }
            else if (Things.Floats(world, boat.X, boat.Z + mz, boat.Yaw))
            {
                boat.Z += mz;
                rowSpeed *= Mathf.Exp(-1.5f * dt);
            }
            else rowSpeed *= -.25f;
            world.Things[Rowing - 1] = boat;

            bob += dt;
            feet = new Vector3(boat.X, WorldData.WaterLevel, boat.Z);
            float lean = Mathf.Sin(bob * 1.3f) * .03f;
            // One sits towards the stern, looking the way the boat goes.
            Eye = feet + new Vector3(-ax * .6f, SitHeight + lean, -az * .6f);
            return true;
        }
    }
}
