using System;
using System.Collections.Generic;

namespace Wildbrush.World
{
    /// <summary>A door that swings open for whoever comes near and closes behind them.</summary>
    public sealed class Door
    {
        private const float Near = 1.9f, Gone = 2.7f, Seconds = .9f;
        private bool shutByHand, openByHand;

        /// <summary>0 shut, 1 wide open.</summary>
        public float Open { get; private set; }
        public bool Wanted { get; private set; }

        /// <summary>E: shut it, or open it again. Holds until one has walked away.</summary>
        public void Press()
        {
            bool shut = Wanted;
            shutByHand = shut;
            openByHand = !shut;
            Wanted = !shut;
        }

        /// <summary><paramref name="distance"/> is from the walker to the doorway.</summary>
        public void Tick(float distance, float dt)
        {
            if (distance > Gone) shutByHand = openByHand = false;
            if (openByHand || (distance < Near && !shutByHand)) Wanted = true;
            else if (distance > Gone || shutByHand) Wanted = false;
            // Never close on someone standing in the doorway.
            if (distance < .65f && Open > .5f) Wanted = true;
            Open = Math.Max(0f, Math.Min(1f, Open + (Wanted ? dt : -dt) / Seconds));
        }

        public bool Passable => Open > .7f;
    }

    /// <summary>What has been done in one cabin this session.</summary>
    public sealed class CabinState
    {
        public readonly Door Door = new Door();
        public readonly bool[] LampOn = { true, true };
        /// <summary>0 to 1: how much a fresh log is flaring.</summary>
        public float Fire;
    }

    public sealed class CabinLife
    {
        private readonly Dictionary<(float, float), CabinState> states = new Dictionary<(float, float), CabinState>();

        public CabinState Of(in Cabin cabin)
        {
            if (!states.TryGetValue((cabin.X, cabin.Z), out CabinState state))
                states[(cabin.X, cabin.Z)] = state = new CabinState();
            return state;
        }

        /// <summary>Doors and fires, once a frame, for a walker at this place.</summary>
        public void Tick(WorldData world, float x, float y, float z, float dt)
        {
            foreach (Cabin cabin in world.Cabins)
            {
                CabinState state = Of(cabin);
                var at = CabinPlan.ToLocal(cabin, x, z);
                float dx = at.x, dz = at.z - CabinPlan.DoorZ, distance = (float)Math.Sqrt(dx * dx + dz * dz);
                // Flying high above, or in the loft, is not coming to the door.
                if (distance < 4f && Math.Abs(y - CabinPlan.Base(world, cabin) - CabinPlan.Floor) > 1.6f) distance = 4f;
                state.Door.Tick(distance, dt);
                state.Fire = Math.Max(0f, state.Fire - dt / 25f);
            }
        }
    }
}
