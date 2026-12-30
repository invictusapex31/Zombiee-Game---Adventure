using NUnit.Framework;
using UnityEngine;
using Wildbrush.Explore;
using Wildbrush.World;

namespace Wildbrush.Tests
{
    /// <summary>A walker and one cabin, turned a little, on the unpainted meadow.</summary>
    public sealed class CabinTests
    {
        private const float Dt = 1f / 30f;

        private WorldData world;
        private CabinLife life;
        private Cabin cabin;
        private float ground;
        private Explorer walker;

        [SetUp]
        public void Build()
        {
            world = new WorldData(5);
            cabin = new Cabin { X = 3f, Z = -4f, Yaw = 27f };
            world.Cabins.Add(cabin);
            life = new CabinLife();
            ground = CabinPlan.Base(world, cabin);
            walker = new Explorer(world, new Vector3(40, 0, 40), 0, life);
        }

        private Vector3 World(float x, float y, float z)
        {
            var at = CabinPlan.ToWorld(cabin, x, z);
            return new Vector3(at.x, ground + y, at.z);
        }

        private Vector3 Local
        {
            get
            {
                var at = CabinPlan.ToLocal(cabin, walker.Position.x, walker.Position.z);
                return new Vector3(at.x, walker.Position.y - ground, at.z);
            }
        }

        private void Set(float x, float y, float z, bool flying = false) => walker.Put(World(x, y, z), cabin.Yaw, 0, flying);

        private void Step(Controls controls, bool doors = true)
        {
            walker.Step(controls, Dt);
            if (doors) life.Tick(world, walker.Position.x, walker.Position.y, walker.Position.z, Dt);
        }

        /// <summary>Walk straight at a point of the cabin; true if it got there.</summary>
        private bool WalkTo(float x, float z, bool doors = true)
        {
            for (int i = 0; i < 400; i++)
            {
                Vector3 to = World(x, 0, z) - walker.Position;
                to.y = 0;
                if (to.magnitude < .12f) return true;
                float turn = Mathf.DeltaAngle(walker.Yaw, Mathf.Atan2(to.x, to.z) * Mathf.Rad2Deg);
                Step(new Controls { Look = new Vector2(turn / .12f, 0), Stick = new Vector2(0, 1) }, doors);
            }
            return false;
        }

        [Test]
        public void TheDoorOpensForYouAndYouWalkUpThePorchAndIn()
        {
            Set(0, -.2f, -7f);
            Assert.That(WalkTo(0, -3f), Is.True, "up the steps");
            Assert.That(WalkTo(0, -.6f), Is.True, "through the door");
            Assert.That(walker.Indoors, Is.True);
            Assert.That(Local.y, Is.EqualTo(CabinPlan.Floor).Within(.02f));
        }

        [Test]
        public void ADoorwayIsForgivingOfAnOffCentreApproach()
        {
            Set(.4f, CabinPlan.Floor, -3.2f);
            Assert.That(WalkTo(0, -.8f), Is.True);
            Set(-.45f, CabinPlan.Floor, -3.2f);
            for (int i = 0; i < 120; i++) Step(new Controls { Stick = new Vector2(0, 1) });
            Assert.That(walker.Indoors, Is.True);
        }

        [Test]
        public void AShutDoorAndTheWallsKeepYouOut()
        {
            Set(0, CabinPlan.Floor, -3f);
            Assert.That(WalkTo(0, -.6f, false), Is.False);
            Assert.That(Local.z, Is.LessThan(-2.2f));
            Set(-6f, 0, 0);
            Assert.That(WalkTo(0, 0), Is.False, "the side wall");
            Assert.That(Local.x, Is.LessThan(-3.1f));
            Set(0, 0, 6f);
            Assert.That(WalkTo(0, 0), Is.False, "the back wall");
            Assert.That(Local.z, Is.GreaterThan(2.2f));
        }

        [Test]
        public void TheDoorClosesBehindYouAndOpensAgainToLetYouOut()
        {
            Set(0, -.2f, -6f);
            Assert.That(WalkTo(0, -1f), Is.True);
            Assert.That(WalkTo(1.2f, .7f), Is.True);
            for (int i = 0; i < 60; i++) Step(default);
            Assert.That(life.Of(cabin).Door.Open, Is.EqualTo(0f));
            Assert.That(WalkTo(0, -1f), Is.True);
            Assert.That(WalkTo(0, -5f), Is.True, "out again");
        }

        [Test]
        public void ADoorShutByHandStaysShutUntilAskedAgain()
        {
            Set(0, CabinPlan.Floor, -1f);
            for (int i = 0; i < 60; i++) Step(default);
            Door door = life.Of(cabin).Door;
            door.Press();
            for (int i = 0; i < 60; i++) Step(default);
            Assert.That(door.Open, Is.EqualTo(0f));
            door.Press();
            for (int i = 0; i < 60; i++) Step(default);
            Assert.That(door.Open, Is.EqualTo(1f));
        }

        [Test]
        public void TheStairsLeadToTheLoftAndBackDown()
        {
            Set(0, CabinPlan.Floor, -1f);
            Assert.That(WalkTo(1.2f, -.3f), Is.True);
            Assert.That(WalkTo(1.2f, 1.57f), Is.True, "past the table");
            Assert.That(WalkTo(1.82f, 1.57f), Is.True, "to the foot of the stairs");
            Assert.That(WalkTo(1.82f, -.45f), Is.True, "up");
            Assert.That(Local.y, Is.EqualTo(CabinPlan.Loft).Within(.02f));
            Assert.That(WalkTo(-.4f, -.8f), Is.True, "to the bed");
            Assert.That(WalkTo(-.4f, 1f), Is.False, "the railing holds");
            Assert.That(Local.y, Is.EqualTo(CabinPlan.Loft).Within(.02f));
            Assert.That(WalkTo(1.82f, -.45f), Is.True);
            Assert.That(WalkTo(1.82f, 1.57f), Is.True, "down");
            Assert.That(Local.y, Is.EqualTo(CabinPlan.Floor).Within(.02f));
        }

        [Test]
        public void FurnitureIsSolid()
        {
            Set(.4f, CabinPlan.Floor, -.6f);
            Assert.That(WalkTo(.4f, .96f), Is.False, "the table");
            Set(-1.9f, CabinPlan.Floor, .7f);
            Assert.That(WalkTo(-2.6f, .75f), Is.False, "the fireplace");
            Assert.That(Local.x, Is.GreaterThan(-2.1f));
        }

        [Test]
        public void OneCannotFlyThroughWallsOrRoof()
        {
            Set(0, 1f, -.4f, true);
            for (int i = 0; i < 90; i++) Step(new Controls { Space = true, Shift = true }, false);
            Assert.That(Local.y + 1.1f, Is.LessThan(CabinPlan.RoofY(0)), "under the roof from inside");

            Set(0, 8f, 0, true);
            for (int i = 0; i < 150; i++) Step(new Controls { Sink = true, Shift = true }, false);
            Assert.That(Local.y, Is.GreaterThanOrEqualTo(CabinPlan.RoofY(0) - .05f), "on top of the roof from above");

            Set(-7f, 1.5f, 0, true);
            walker.Put(World(-7f, 1.5f, 0), cabin.Yaw + 90f, 0, true);
            for (int i = 0; i < 90; i++) Step(new Controls { Stick = new Vector2(0, 1), Shift = true }, false);
            Assert.That(Local.x, Is.LessThan(-3.1f), "against the side wall");
        }

        [Test]
        public void TabInsideComesBackInside()
        {
            foreach (var (y, x, z) in new[] { (CabinPlan.Floor, -.4f, -.3f), (CabinPlan.Loft, -.4f, -.8f) })
            {
                Set(x, y, z);
                Step(default);
                Departure left = walker.Leaving;
                var back = new Explorer(world, left, new CabinLife());
                Assert.That(Vector3.Distance(back.Position, new Vector3(left.X, left.Y, left.Z)), Is.LessThan(.01f));
                Assert.That(back.Indoors, Is.True);
            }
        }

        [Test]
        public void SittingEndsWithAMoveKey()
        {
            Set(-.6f, CabinPlan.Floor, .5f);
            walker.Put(walker.Position, cabin.Yaw - 40f, 0, false);
            Spot? spot = walker.Looking(out _);
            Assert.That(spot.HasValue && spot.Value.Use == Use.Armchair, Is.True);
            walker.Act();
            Vector3 stood = walker.Position;
            for (int i = 0; i < 60; i++) Step(default);
            Assert.That(walker.Seated, Is.True);
            Assert.That(walker.Position, Is.EqualTo(stood));
            Step(new Controls { Stick = new Vector2(0, -1) });
            Assert.That(walker.Seated, Is.False);
        }

        [Test]
        public void LampsAndFireAnswerE()
        {
            Set(1.1f, CabinPlan.Floor, .9f);
            walker.Put(walker.Position, cabin.Yaw - 90f, 0, false);
            walker.Act();
            Assert.That(life.Of(cabin).LampOn[0], Is.False);
            Set(-1.9f, CabinPlan.Floor, .4f);
            walker.Put(walker.Position, cabin.Yaw - 60f, 0, false);
            walker.Act();
            Assert.That(life.Of(cabin).Fire, Is.EqualTo(1f));
        }
    }
}
