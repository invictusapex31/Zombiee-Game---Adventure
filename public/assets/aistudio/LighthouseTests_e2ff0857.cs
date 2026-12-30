using NUnit.Framework;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.World;
using Plan = Wildbrush.World.LighthousePlan;

namespace Wildbrush.Tests
{
    /// <summary>A walker and one lighthouse, turned a little, standing in the unpainted meadow.</summary>
    public sealed class LighthouseTests
    {
        private const float Dt = 1f / 30f;

        private WorldData world;
        private Thing tower;
        private float ground;
        private Explorer walker;
        private LighthouseState state;

        [SetUp]
        public void Build()
        {
            world = new WorldData(5);
            tower = new Thing { Kind = ThingKind.Lighthouse, X = 3f, Z = -4f, Yaw = 27f };
            world.Things.Add(tower);
            ground = Plan.Base(world, tower);
            walker = new Explorer(world, new Vector3(40, 0, 40), 0);
            state = LighthouseLife.Of(world, tower);
        }

        private Vector3 World(float x, float y, float z)
        {
            var at = Plan.ToWorld(tower, x, z);
            return new Vector3(at.x, ground + y, at.z);
        }

        private Vector3 Local
        {
            get
            {
                var at = Plan.ToLocal(tower, walker.Position.x, walker.Position.z);
                return new Vector3(at.x, walker.Position.y - ground, at.z);
            }
        }

        private void Set(float angle, float out_, float y, bool flying = false)
        {
            var at = Plan.At(angle, out_);
            walker.Put(World(at.x, y, at.z), tower.Yaw, 0, flying);
        }

        private void Step(Controls controls)
        {
            walker.Step(controls, Dt);
            Vector3 p = Local;
            state.Tick(p.x, p.y, p.z, Dt);
        }

        private bool Walk(float x, float z)
        {
            for (int i = 0; i < 200; i++)
            {
                Vector3 to = World(x, 0, z) - walker.Position;
                to.y = 0;
                if (to.magnitude < .12f) return true;
                float turn = Mathf.DeltaAngle(walker.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                Step(new Controls { Look = new Vector2(turn / .12f, 0), Stick = new Vector2(0, 1) });
            }
            return false;
        }

        private bool WalkTo(float angle, float out_)
        {
            var at = Plan.At(angle, out_);
            return Walk(at.x, at.z);
        }

        /// <summary>Follow the circle from one angle to another, never letting the height jump.</summary>
        private void Round(float from, float to, float out_ = Plan.Walkline)
        {
            float way = Mathf.Sign(to - from);
            for (float a = from; way * (to - a) > 0f;)
            {
                a = way > 0 ? Mathf.Min(to, a + 12f) : Mathf.Max(to, a - 12f);
                float before = walker.Position.y;
                Assert.That(WalkTo(a, out_), Is.True, $"at angle {a}, height {Local.y}");
                Assert.That(Mathf.Abs(walker.Position.y - before), Is.LessThan(.5f), $"a jump at {a}");
            }
        }

        private float Look(Deed deed)
        {
            foreach (LightSpot s in Plan.Spots)
                if (s.Deed == deed)
                {
                    Vector3 to = World(s.X, s.Y, s.Z) - walker.Position;
                    float turn = Mathf.DeltaAngle(walker.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                    walker.Step(new Controls { Look = new Vector2(turn / .12f, 0) }, Dt);
                }
            return 0;
        }

        [Test]
        public void FromTheSeaStepsUpAndInThroughTheDoor()
        {
            walker.Put(World(0, Plan.JettyY, -7.8f), tower.Yaw, 0, false);
            Assert.That(Walk(0, -3.2f), Is.True, "along the jetty and up the steps");
            Assert.That(Local.y, Is.EqualTo(Plan.Ground).Within(.02f));
            Assert.That(Walk(0, -1f), Is.True, "through the door");
            Assert.That(walker.Indoors, Is.True);
        }

        [Test]
        public void AShutDoorAndTheWallKeepYouOutAndIn()
        {
            Set(0, 3.4f, Plan.Ground);
            for (int i = 0; i < 20; i++) walker.Step(new Controls { Stick = new Vector2(0, 1) }, Dt);
            Assert.That(Local.z, Is.LessThan(-2.8f), "shut door");
            for (int a = 30; a < 360; a += 45)
            {
                Set(a, .8f, Plan.Ground);
                WalkTo(a, 6f);
                Assert.That(new Vector2(Local.x, Local.z).magnitude, Is.LessThan(Plan.In), $"out through the wall at {a}");
                Set(a, 4.6f, 0);
                WalkTo(a, .5f);
                if (a > 30 && a < 330)
                    Assert.That(new Vector2(Local.x, Local.z).magnitude, Is.GreaterThan(Plan.OutFoot), $"in through the wall at {a}");
            }
        }

        private void Climb()
        {
            Set(20f, Plan.Walkline, Plan.Ground);
            Round(20f, Plan.Stair1From + Plan.Stair1Turn + 12f);
            Assert.That(Local.y, Is.EqualTo(Plan.Room).Within(.05f), "in the round room");
        }

        private void ClimbOn()
        {
            Assert.That(WalkTo(60f, .7f), Is.True);
            Assert.That(WalkTo(150f, .7f), Is.True, "across the room");
            Assert.That(WalkTo(208f, .7f), Is.True);
            Assert.That(WalkTo(208f, Plan.Walkline), Is.True, "to the foot of the lamp stair");
            Round(208f, Plan.Stair2From + Plan.Stair2Turn + 12f);
            Assert.That(Local.y, Is.EqualTo(Plan.Top).Within(.05f), "in the lamp room");
        }

        [Test]
        public void EveryStepFromTheDoorToTheBalconyAndBack()
        {
            Climb();
            ClimbOn();
            Assert.That(WalkTo(60f, 1.6f), Is.True);
            Assert.That(WalkTo(Plan.TopDoorAngle, 1.6f), Is.True);
            Assert.That(WalkTo(Plan.TopDoorAngle, 2.9f), Is.True, "out onto the balcony");
            Assert.That(walker.OnBalcony, Is.True);
            // All the way round it and in again.
            for (float a = Plan.TopDoorAngle + 20f; a <= Plan.TopDoorAngle + 360f; a += 20f)
                Assert.That(WalkTo(a, 2.9f), Is.True, $"round the balcony at {a}");
            Assert.That(WalkTo(Plan.TopDoorAngle, 1.6f), Is.True, "in again");
            Assert.That(WalkTo(60f, 1.6f), Is.True);
            Assert.That(WalkTo(30f, Plan.Walkline), Is.True);
            Round(390f, Plan.Stair2From + 8f);
            // A walk ends a few degrees short, so still up the stair: on its slope, not at the room's height.
            float turned = Plan.AngleOf(Local.x, Local.z) - Plan.Stair2From;
            Assert.That(Local.y, Is.EqualTo(Plan.Stair2Y(turned)).Within(.05f), "standing on the stair");
            Assert.That(WalkTo(208f, .7f), Is.True);
            Assert.That(Local.y, Is.EqualTo(Plan.Room).Within(.05f), "off the stair into the round room");
            Assert.That(WalkTo(60f, .7f), Is.True);
            Assert.That(WalkTo(48f, Plan.Walkline), Is.True);
            Round(Plan.Stair1From + Plan.Stair1Turn - 6f, 30f);
            Assert.That(Local.y, Is.EqualTo(Plan.Ground).Within(.05f));
            Assert.That(WalkTo(0, 1.2f), Is.True);
            Assert.That(Walk(0, -4f), Is.True, "and out");
        }

        [Test]
        public void TheFootOfTheLampStairMeetsTheRoundRoom()
        {
            for (float turned = 0; turned <= 12f; turned++)
            {
                var at = Plan.At(Plan.Stair2From + turned, Plan.Walkline);
                float step = Plan.Stair2Y(turned);
                Assert.That(Plan.Support(at.x, at.z, step), Is.EqualTo(step).Within(.001f), $"{turned} up the stair");
            }
            Assert.That(Plan.Stair2Y(0), Is.EqualTo(Plan.Room));
            var inner = Plan.At(208f, .7f);
            Assert.That(Plan.Support(inner.x, inner.z, Plan.Stair2Y(12f)), Is.EqualTo(Plan.Room), "and down off its side");
        }

        [Test]
        public void TheRailingsHoldYou()
        {
            Set(60f, 3f, Plan.Top);
            WalkTo(60f, 6f);
            Assert.That(Local.y, Is.EqualTo(Plan.Top).Within(.02f));
            Assert.That(new Vector2(Local.x, Local.z).magnitude, Is.LessThan(Plan.BalconyOut));
            // Over the stairwell from the middle of the round room.
            Set(300f, .5f, Plan.Room);
            WalkTo(300f, 1.9f);
            Assert.That(Local.y, Is.EqualTo(Plan.Room).Within(.02f));
            // Over the lamp room's opening, from the middle and from its end.
            Set(320f, .85f, Plan.Top);
            WalkTo(320f, 1.8f);
            Assert.That(Local.y, Is.EqualTo(Plan.Top).Within(.02f));
            Set(250f, Plan.Walkline, Plan.Top);
            WalkTo(300f, Plan.Walkline);
            Assert.That(Local.y, Is.EqualTo(Plan.Top).Within(.02f));
        }

        [Test]
        public void TheSeatsBedAndLampsAreInReach()
        {
            Set(60f, .9f, Plan.Room);
            Assert.That(WalkTo(84f, .9f), Is.True);
            Look(Deed.Desk);
            Assert.That(walker.BuildingHint, Is.EqualTo("E  sit at the desk"));
            walker.Act();
            Assert.That(walker.Seated, Is.True);
            walker.Step(new Controls { Stick = new Vector2(0, -1) }, Dt);
            Assert.That(WalkTo(140f, 1.05f), Is.True);
            Look(Deed.Bed);
            Assert.That(walker.BuildingHint, Is.EqualTo("E  lie down"));
            walker.Act();
            Assert.That(walker.Abed, Is.True);
            Assert.That(walker.Act(), Is.True, "E again sleeps");
            walker.Step(new Controls { Stick = new Vector2(0, -1) }, Dt);
            Assert.That(WalkTo(188f, 1.3f), Is.True);
            Look(Deed.Stove);
            Assert.That(walker.BuildingHint, Is.EqualTo("E  stoke the stove"));
            walker.Act();
            Assert.That(state.Fire, Is.EqualTo(1f));

            Set(90f, .95f, Plan.Top);
            Look(Deed.Light);
            Assert.That(walker.BuildingHint, Is.EqualTo("E  light the great lamp"));
        }

        [Test]
        public void TheGreatLightStaysAsSetUntilTheNextEvening()
        {
            state.Evening(0f);
            Assert.That(state.Lit, Is.False);
            state.Switch();
            state.Evening(0f);
            Assert.That(state.Lit, Is.True);
            state.Evening(1f);
            Assert.That(state.Lit, Is.True, "a new evening follows the clock again");
            state.Switch();
            state.Evening(1f);
            Assert.That(state.Lit, Is.False, "put out for the night");
            state.Evening(0f);
            Assert.That(state.Lit, Is.False);
            state.Evening(1f);
            Assert.That(state.Lit, Is.True);
        }

        [Test]
        public void ComingBackPutsYouExactlyThere()
        {
            Climb();
            foreach (bool upstairs in new[] { false, true })
            {
                if (upstairs) ClimbOn();
                Departure left = walker.Leaving;
                var back = new Explorer(world, left);
                Assert.That(Vector3.Distance(back.Position, walker.Position), Is.LessThan(.02f));
                Assert.That(back.Indoors, Is.True);
            }
        }

        [Test]
        public void YouCanFlyOntoTheBalcony()
        {
            Set(70f, 7f, Plan.Top + 1.6f, true);
            var to = World(0, 0, 0) - walker.Position;
            walker.Step(new Controls { Look = new Vector2(Mathf.DeltaAngle(walker.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg) / .12f, 0) }, Dt);
            for (int i = 0; i < 200 && new Vector2(Local.x, Local.z).magnitude > 3f; i++)
                walker.Step(new Controls { Stick = new Vector2(0, .4f) }, Dt);
            for (int i = 0; i < 150 && !walker.Grounded; i++) walker.Step(new Controls { Sink = true }, Dt);
            Assert.That(walker.Grounded, Is.True);
            Assert.That(Local.y, Is.EqualTo(Plan.Top).Within(.05f));
        }

        [Test]
        public void FromTheBoatOneGetsOutOntoTheJetty()
        {
            var sea = new WorldData(7);
            var brush = new Painting(sea);
            foreach (float x in new[] { 45f, 90f, 135f })
            {
                brush.Begin(Tool.Sea, 30f, x, -90f);
                brush.Extend(x, 90f);
                brush.End();
            }
            var house = new Thing { Kind = ThingKind.Lighthouse, X = 60f, Z = 0f, Yaw = 90f };
            sea.Things.Add(house);
            var beside = Plan.ToWorld(house, 1.7f, -7f);
            sea.Things.Add(new Thing { Kind = ThingKind.Boat, X = beside.x, Z = beside.z, Yaw = house.Yaw });
            var rower = new Explorer(sea, new Vector3(0, 0, 0), 0);
            Assert.That(rower.Board(2), Is.True);
            Assert.That(rower.Disembark(), Is.True);
            var at = Plan.ToLocal(house, rower.Position.x, rower.Position.z);
            Assert.That(Mathf.Abs(at.x), Is.LessThanOrEqualTo(Plan.JettyHalf));
            Assert.That(rower.Position.y - Plan.Base(sea, house), Is.EqualTo(Plan.JettyY).Within(.02f));
        }
    }
}
