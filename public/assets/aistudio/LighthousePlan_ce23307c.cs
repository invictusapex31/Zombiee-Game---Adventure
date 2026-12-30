using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Wildbrush.World
{
    /// <summary>What E does in a lighthouse, and where.</summary>
    public enum Deed
    {
        Door,
        BalconyDoor,
        Desk,
        Bed,
        Stove,
        Lamp,
        Light,
        Telescope
    }

    public readonly struct LightSpot
    {
        public readonly Deed Deed;
        public readonly float X, Y, Z, Reach;

        public LightSpot(Deed deed, float angle, float out_, float y, float reach)
        {
            Deed = deed;
            var at = LighthousePlan.At(angle, out_);
            X = at.x;
            Z = at.z;
            Y = y;
            Reach = reach;
        }
    }

    /// <summary>
    /// The lighthouse as plain rules: what holds you up, what is in the way and where things are. Heights
    /// are above the tower's base, the door faces -z, and angles run in degrees from the door towards +x.
    ///
    /// A ground room, stairs twice round the wall up to a round room, a steeper stair above the stairwell up
    /// to the lamp room, and a balcony all round it.
    /// </summary>
    public static class LighthousePlan
    {
        public const float Ground = 2.7f, Room = 9.9f, Top = 13.5f, CapY = 16.2f, CapTop = 18.5f;
        /// <summary>Where the paint starts, on top of the stone foot: well under the ground floor.</summary>
        public const float PaintFrom = 1.2f;
        public const float Slab = .2f, StairThick = .25f;
        /// <summary>Inner face of the wall; inner edge of the stairs.</summary>
        public const float In = 2.2f, StairIn = 1.2f, Walkline = 1.7f;
        public const float OutFoot = 3.15f, OutTop = 2.43f;
        public const float Glass = 2.35f, BalconyOut = 3.35f, RailTop = Top + 1.05f, CapOut = 2.8f;
        public const float LensRadius = .55f, LampY = Top + 1.45f;

        public const float DoorHalf = .55f, DoorTop = Ground + 2.05f;
        public const float TopDoorAngle = 120f, TopDoorTop = Top + 2.05f;

        /// <summary>The first stair: where it starts and how far round it goes.</summary>
        public const float Stair1From = 40f, Stair1Turn = 720f;
        /// <summary>The second stair, above the stairwell of the first.</summary>
        public const float Stair2From = 200f, Stair2Turn = 190f;
        /// <summary>Where the lamp room's floor is open over the second stair.</summary>
        public const float TopHoleFrom = 280f, TopHoleTo = 390f;

        /// <summary>As the cabin's: what a walker steps up, and how tall one is when ducking.</summary>
        public const float Step = CabinPlan.Step, Body = CabinPlan.Body;
        /// <summary>Nothing of a lighthouse is farther than this from its middle.</summary>
        public const float Reach = 11f;

        public const float JettyY = .35f, JettyHalf = .8f, JettyEnd = -9.6f;
        /// <summary>The landing before the door and the stone stair up to it from the jetty.</summary>
        public const float LandingHalf = .9f, LandingEdge = -3.75f, StairFootZ = -5.8f;

        /// <summary>
        /// The landing, stair and jetty under this spot, or minus infinity. The stair is a slope to the feet,
        /// whatever its steps look like.
        /// </summary>
        public static float Approach(float x, float z)
        {
            if (z > -2.7f) return float.NegativeInfinity;
            if (z >= StairFootZ)
            {
                if (Math.Abs(x) > LandingHalf) return float.NegativeInfinity;
                if (z >= LandingEdge) return Ground;
                return JettyY + (Ground - JettyY) * (z - StairFootZ) / (LandingEdge - StairFootZ);
            }
            return Math.Abs(x) <= JettyHalf && z >= JettyEnd ? JettyY : float.NegativeInfinity;
        }

        /// <summary>A piece of furniture as a part of a ring: angles, radii and heights.</summary>
        public readonly struct Arc
        {
            public readonly float A0, A1, R0, R1, Y0, Y1;

            public Arc(float a0, float a1, float r0, float r1, float y0, float y1)
            {
                A0 = a0;
                A1 = a1;
                R0 = r0;
                R1 = r1;
                Y0 = y0;
                Y1 = y1;
            }

            public bool Over(float angle, float out_, float girth)
            {
                float spare = out_ > .1f ? girth / out_ * 57.3f : 180f;
                return out_ > R0 - girth && out_ < R1 + girth && Mod(angle - A0 + spare) <= A1 - A0 + 2f * spare;
            }
        }

        public static readonly Arc Desk = new Arc(70f, 98f, 1.65f, In, Room, Room + .76f);
        public static readonly Arc Chair = new Arc(79f, 89f, 1.3f, 1.55f, Room, Room + .48f);
        public static readonly Arc Bed = new Arc(108f, 172f, 1.45f, In, Room, Room + .48f);
        public static readonly Arc Stove = new Arc(182f, 194f, 1.75f, In, Room, Room + .8f);
        public static readonly Arc Stool = new Arc(228f, 236f, 1.6f, 1.85f, Top, Top + .45f);
        public static readonly Arc Telescope = new Arc(172f, 188f, 1.7f, 1.95f, Top, Top + 1.3f);
        /// <summary>Coil, oar, boots and nets against the wall of the ground room.</summary>
        public static readonly Arc Gear = new Arc(120f, 170f, 1.75f, In, Ground, Ground + .45f);

        /// <summary>Barrel, crate, oar and boots.</summary>
        public static readonly Arc Stores = new Arc(256f, 336f, 1.72f, In, Ground, Ground + .6f);

        public static readonly Arc[] Furniture = { Desk, Chair, Bed, Stove, Stool, Telescope, Gear, Stores };

        public static readonly LightSpot[] Spots =
        {
            new LightSpot(Deed.Door, 0f, 2.75f, Ground + 1.1f, 1.9f),
            new LightSpot(Deed.BalconyDoor, TopDoorAngle, 2.3f, Top + 1.1f, 1.4f),
            new LightSpot(Deed.Desk, 84f, 1.65f, Room + .75f, 1.2f),
            new LightSpot(Deed.Bed, 142f, 1.8f, Room + .5f, 1.3f),
            new LightSpot(Deed.Stove, 188f, 1.9f, Room + .6f, 1.3f),
            new LightSpot(Deed.Lamp, 72f, 1.9f, Room + 1.05f, 1.2f),
            new LightSpot(Deed.Light, 0f, 0f, Top + 1.1f, 1.45f),
            new LightSpot(Deed.Telescope, 180f, 1.8f, Top + 1.3f, 1.15f)
        };

        public static float Mod(float a)
        {
            a %= 360f;
            return a < 0 ? a + 360f : a;
        }

        /// <summary>The point this far out at this angle.</summary>
        public static (float x, float z) At(float angle, float out_)
        {
            double a = angle * Math.PI / 180;
            return ((float)Math.Sin(a) * out_, -(float)Math.Cos(a) * out_);
        }

        public static float AngleOf(float x, float z) => Mod((float)(Math.Atan2(x, -z) * 180 / Math.PI));

        /// <summary>The outer face of the wall at this height.</summary>
        public static float Out(float y) => OutFoot + (OutTop - OutFoot) * Math.Max(0f, Math.Min(1f, y / Top));

        public static float Stair1Y(float turned) => Ground + (Room - Ground) * turned / Stair1Turn;
        public static float Stair2Y(float turned) => Room + (Top - Room) * turned / Stair2Turn;

        /// <summary>Is the floor of the round room open here: the stairwell.</summary>
        public static bool RoomHole(float angle, float out_) => out_ > StairIn && Mod(angle - Stair2From) < 200f;

        public static bool TopHole(float angle, float out_) =>
            out_ > StairIn && out_ < In && Mod(angle - TopHoleFrom) < TopHoleTo - TopHoleFrom;

        private static float CapAt(float out_) => CapY + (CapTop - CapY) * (1f - out_ / CapOut);

        public static bool Indoors(float x, float y, float z) =>
            x * x + z * z < (In + .25f) * (In + .25f) && y > Ground - .3f && y < CapY;

        /// <summary>On the ground the tower, its steps and jetty take up.</summary>
        public static bool Covers(float x, float z) =>
            x * x + z * z < 3.9f * 3.9f || (Math.Abs(x) < 1.2f && z < 0f && z > JettyEnd - .2f);

        /// <summary>The highest thing here that holds up someone whose feet are at this height, or minus infinity.</summary>
        public static float Support(float x, float z, float feet)
        {
            float best = float.NegativeInfinity, reach = feet + Step;
            void Offer(float y)
            {
                if (y <= reach && y > best) best = y;
            }

            Offer(Approach(x, z));
            float out_ = (float)Math.Sqrt(x * x + z * z);
            if (out_ > BalconyOut) return best;
            float angle = AngleOf(x, z);
            if (out_ <= Out(Ground)) Offer(Ground);
            if (out_ <= In && !RoomHole(angle, out_)) Offer(Room);
            if (!TopHole(angle, out_)) Offer(Top);
            if (out_ >= StairIn - .02f && out_ <= In + .05f)
            {
                for (float s = Mod(angle - Stair1From); s <= Stair1Turn; s += 360f) Offer(Stair1Y(s));
                float t = Mod(angle - Stair2From);
                if (t <= Stair2Turn) Offer(Stair2Y(t));
            }
            foreach (Arc f in Furniture)
                if (f.Over(angle, out_, 0f))
                    Offer(f.Y1);
            if (out_ < CapOut) Offer(CapAt(out_));
            return best;
        }

        private static bool Spans(float y0, float y1, float low, float high) => y0 < high && y1 > low;

        /// <summary>A stretch of handrail at <see cref="StairIn"/> over a surface at height y.</summary>
        private static bool Rail(float y, float low, float high) => Spans(y, y + .95f, low, high);

        /// <summary>Would a walker of this girth, feet here, be inside something?</summary>
        public static bool Blocked(float x, float feet, float z, float girth, bool doorOpen, bool topOpen)
        {
            float out_ = (float)Math.Sqrt(x * x + z * z);
            if (out_ > Reach) return false;
            float low = feet + Step, high = feet + Body;
            // The stair and landing are solid stone, with a rail down each side.
            if (z < -2.7f && z > StairFootZ)
            {
                float top = Approach(x, z);
                if (top > float.NegativeInfinity && Spans(-3f, top, low, high)) return true;
                float edge = Approach(0f, z);
                if (z < -3.05f && Math.Abs(Math.Abs(x) - LandingHalf) < girth * .6f + .03f && Rail(edge, low, high)) return true;
            }
            float angle = AngleOf(x, z);

            // The front door's leaf, in the outer face of the wall.
            if (!doorOpen && Spans(Ground, DoorTop, low, high) && Math.Abs(x) < DoorHalf + girth * .5f && z < 0f
                && Math.Abs(-z - (Out(Ground) - .1f)) < girth + .05f)
                return true;

            // The base and the floors.
            if (Spans(-3f, Ground, low, high) && out_ < Out(0f) + girth * .5f) return true;
            if (Spans(Room - Slab, Room, low, high) && out_ < In && !RoomHole(angle, out_)) return true;
            if (Spans(Top - Slab - .1f, Top, low, high) && out_ < BalconyOut + girth * .5f && !TopHole(angle, out_)) return true;

            // The wall, with the doorway in it.
            if (Spans(0f, Top - Slab, low, high) && out_ + girth > In && out_ - girth < Out(low))
            {
                bool doorway = z < 0f && Math.Abs(x) < DoorHalf - girth * .8f && low >= Ground - .2f && high <= DoorTop + .05f;
                if (!doorway) return true;
            }

            // The glass of the lamp room, with the door to the balcony.
            if (Spans(Top, CapY, low, high) && out_ + girth > In && out_ - girth < Glass)
            {
                var way = At(TopDoorAngle, 1f);
                float along = x * way.x + z * way.z, aside = x * way.z - z * way.x;
                bool doorway = along > 0f && Math.Abs(aside) < DoorHalf - girth * .8f && high <= TopDoorTop + .05f;
                if (!doorway || !topOpen) return true;
            }

            // The balcony's railing.
            if (Spans(Top, RailTop, low, high) && out_ + girth > BalconyOut - .1f && out_ - girth < BalconyOut) return true;

            // Handrails along the inner edge of the stairs and round the openings in the floors.
            if (Math.Abs(out_ - StairIn) < girth * .6f + .04f)
            {
                for (float s = Mod(angle - Stair1From); s <= Stair1Turn; s += 360f)
                    if (Stair1Y(s) - Ground > .55f && Rail(Stair1Y(s), low, high))
                        return true;
                float t = Mod(angle - Stair2From);
                if (t <= Stair2Turn && Stair2Y(t) - Room > .5f && Rail(Stair2Y(t), low, high)) return true;
                if (t > 16f && t < 200f && Rail(Room, low, high)) return true;
                if (Mod(angle - TopHoleFrom) < TopHoleTo - TopHoleFrom && Rail(Top, low, high)) return true;
            }
            // The rail at the far end of the lamp room's opening.
            var end = At(TopHoleFrom, 1f);
            float on = x * end.x + z * end.z;
            if (on > StairIn - girth * .5f && on < In && Math.Abs(x * end.z - z * end.x) < girth * .6f + .03f && Rail(Top, low, high)) return true;

            // The stairs themselves: a slope one walks under only where there is room.
            if (out_ > StairIn - girth * .4f && out_ < In)
            {
                for (float s = Mod(angle - Stair1From); s <= Stair1Turn; s += 360f)
                    if (Spans(Stair1Y(s) - StairThick, Stair1Y(s), low, high))
                        return true;
                float t = Mod(angle - Stair2From);
                if (t <= Stair2Turn && Spans(Stair2Y(t) - StairThick, Stair2Y(t), low, high)) return true;
            }

            foreach (Arc f in Furniture)
                if (Spans(f.Y0, f.Y1, low, high) && f.Over(angle, out_, girth))
                    return true;
            // The great lens on its stand.
            if (Spans(Top, Top + 2.3f, low, high) && out_ < LensRadius + girth) return true;
            // The cap.
            if (high > CapY && low < CapTop && out_ - girth < CapOut && low < CapAt(Math.Max(0f, out_ - girth))) return true;
            return false;
        }

        /// <summary>The lowest thing overhead.</summary>
        public static float CeilingAt(float x, float feet, float z)
        {
            float out_ = (float)Math.Sqrt(x * x + z * z), best = float.PositiveInfinity, above = feet + .9f;
            if (out_ > In + .8f) return best;
            float angle = AngleOf(x, z);

            void Offer(float y)
            {
                if (y >= above && y < best) best = y;
            }

            if (out_ <= In && !RoomHole(angle, out_)) Offer(Room - Slab);
            if (!TopHole(angle, out_)) Offer(Top - Slab);
            if (out_ >= StairIn && out_ <= In)
            {
                for (float s = Mod(angle - Stair1From); s <= Stair1Turn; s += 360f) Offer(Stair1Y(s) - StairThick);
                float t = Mod(angle - Stair2From);
                if (t <= Stair2Turn) Offer(Stair2Y(t) - StairThick);
            }
            Offer(CapY);
            if (z < 0f && out_ > In && Math.Abs(x) < DoorHalf && feet < Ground + .5f) Offer(DoorTop);
            return best;
        }

        public static (float x, float z) ToLocal(in Thing tower, float x, float z)
        {
            double turn = tower.Yaw * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn), dx = x - tower.X, dz = z - tower.Z;
            return (dx * cos - dz * sin, dx * sin + dz * cos);
        }

        public static (float x, float z) ToWorld(in Thing tower, float x, float z)
        {
            double turn = tower.Yaw * Math.PI / 180;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            return (tower.X + x * cos + z * sin, tower.Z - x * sin + z * cos);
        }

        /// <summary>The height a lighthouse stands at: no ground shows through its floor, and never under water.</summary>
        public static float Base(WorldData world, in Thing tower)
        {
            float high = WorldData.WaterLevel;
            for (float x = -3f; x <= 3f; x += .5f)
            for (float z = -3f; z <= 3f; z += .5f)
                if (x * x + z * z <= 9.1f)
                {
                    var at = ToWorld(tower, x, z);
                    high = Math.Max(high, world.Height(at.x, at.z) - Ground + .15f);
                }
            return high;
        }
    }

    /// <summary>What has been done in one lighthouse this session.</summary>
    public sealed class LighthouseState
    {
        public readonly Door Door = new Door(), TopDoor = new Door();
        public bool LampOn = true;
        /// <summary>0 to 1: how much the stove is flaring.</summary>
        public float Fire;
        /// <summary>The great light as set by hand; null while it follows the evening.</summary>
        public bool? Set;
        /// <summary>Someone has their eye to the telescope.</summary>
        public bool Peering;
        private bool dark;

        /// <summary>Is the great light on?</summary>
        public bool Lit => Set ?? dark;

        public void Switch() => Set = !Lit;

        /// <summary>Tell it the clock's beacon, 0 by day. A new evening takes the light over again.</summary>
        public void Evening(float beacon)
        {
            bool now = beacon > .01f;
            if (now && !dark) Set = null;
            dark = now;
        }

        /// <summary>Doors and stove, once a frame, for someone here (the tower's own space).</summary>
        public void Tick(float x, float y, float z, float dt)
        {
            float front = (float)Math.Sqrt(x * x + (z + LighthousePlan.Out(LighthousePlan.Ground)) * (z + LighthousePlan.Out(LighthousePlan.Ground)));
            if (front < 4f && Math.Abs(y - LighthousePlan.Ground) > 1.6f) front = 4f;
            Door.Tick(front, dt);
            var way = LighthousePlan.At(LighthousePlan.TopDoorAngle, 2.3f);
            float top = (float)Math.Sqrt((x - way.x) * (x - way.x) + (z - way.z) * (z - way.z));
            if (Math.Abs(y - LighthousePlan.Top) > 1.2f) top = 4f;
            TopDoor.Tick(top, dt);
            Fire = Math.Max(0f, Fire - dt / 25f);
        }
    }

    /// <summary>The lighthouses of each world this session.</summary>
    public static class LighthouseLife
    {
        private static readonly ConditionalWeakTable<WorldData, Dictionary<(float, float), LighthouseState>> worlds =
            new ConditionalWeakTable<WorldData, Dictionary<(float, float), LighthouseState>>();

        public static LighthouseState Of(WorldData world, in Thing tower)
        {
            var states = worlds.GetValue(world, _ => new Dictionary<(float, float), LighthouseState>());
            if (!states.TryGetValue((tower.X, tower.Z), out LighthouseState state))
                states[(tower.X, tower.Z)] = state = new LighthouseState();
            return state;
        }
    }
}
