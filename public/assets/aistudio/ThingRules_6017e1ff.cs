using System;

namespace Wildbrush.World
{
    /// <summary>How one kind of thing behaves in the world, one class per <see cref="ThingKind"/>.</summary>
    public abstract class ThingRule
    {
        public abstract ThingKind Kind { get; }
        /// <summary>Until this is true the thing cannot be chosen.</summary>
        public virtual bool Ready => true;
        public virtual string Name => Kind.ToString().ToLowerInvariant();
        /// <summary>Said when a click finds no place for it.</summary>
        public virtual string Refusal => "no room here";
        /// <summary>The radius of the ring under the pointer.</summary>
        public virtual float Ring => 2f;
        /// <summary>May one stand here? <paramref name="turn"/> is the player's, in degrees.</summary>
        public virtual bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made)
        {
            made = default;
            return false;
        }
        /// <summary>How far round it the world is drawn again when it comes or goes.</summary>
        public virtual float Reach(in Thing thing) => Math.Max(2f, thing.Size * 2f);
        /// <summary>Does it keep plants away from this spot?</summary>
        public virtual bool Clears(in Thing thing, float x, float z, float margin) => false;

        protected static bool Within(in Thing thing, float x, float z, float radius) =>
            (x - thing.X) * (x - thing.X) + (z - thing.Z) * (z - thing.Z) < radius * radius;
    }

    public static class ThingRules
    {
        private static readonly ThingRule[] all = Make();

        private static ThingRule[] Make()
        {
            var found = new ThingRule[Things.Kinds];
            foreach (ThingRule rule in new ThingRule[]
            {
                new PierRule(), new BoatRule(), new LighthouseRule(), new RockRule(), new BoulderRule(), new SeaStackRule(),
                new TreeRule(), new BushRule(), new PlantRule(), new ShellRule(), new DriftwoodRule()
            })
                found[(int)rule.Kind] = rule;
            return found;
        }

        public static ThingRule Of(ThingKind kind) => all[(int)kind];
    }

    internal sealed class PierRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Pier;
        public override string Refusal => "a pier needs a shore beside it";

        public override bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made) =>
            Things.Pier(world, x, z, turn, out made);

        public override float Reach(in Thing thing) => thing.Length + 2f;

        public override bool Clears(in Thing thing, float x, float z, float margin)
        {
            Things.Local(thing, x, z, out float along, out float aside);
            return along > -1.5f - margin && along < thing.Length && Math.Abs(aside) < Things.DeckHalf + margin;
        }
    }

    internal sealed class BoatRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Boat;
        public override string Refusal => "a boat needs water";

        public override bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made) =>
            Things.Boat(world, x, z, turn, out made);

        public override float Reach(in Thing thing) => Things.RockRadius + 1f;
    }

    internal sealed class LighthouseRule : ThingRule
    {
        public override ThingKind Kind => ThingKind.Lighthouse;
        public override string Refusal => "no room for a lighthouse here";
        public override float Ring => 5f;

        public override bool Fits(WorldData world, float x, float z, float turn, int seed, out Thing made) =>
            Things.Lighthouse(world, x, z, turn, out made);

        public override float Reach(in Thing thing) => Things.RockRadius + 1f;

        public override bool Clears(in Thing thing, float x, float z, float margin) =>
            Within(thing, x, z, Things.RockRadius - 1.5f + margin);
    }
}
