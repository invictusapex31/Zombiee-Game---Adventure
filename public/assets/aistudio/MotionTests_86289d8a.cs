using NUnit.Framework;
using UnityEngine;
using Wildbrush.Explore;
using Motion = Wildbrush.Explore.Motion;

namespace Wildbrush.Tests
{
    public class MotionTests
    {
        private const float Dt = 1f / 60f;

        private static float JumpHeight(float speed)
        {
            float height = 0f, top = 0f;
            for (int i = 0; i < 300; i++)
            {
                speed = Motion.Vertical(speed, false, Dt);
                height += speed * Dt;
                top = Mathf.Max(top, height);
            }
            return top;
        }

        /// <summary>A walker on the ground that has let go of Space.</summary>
        private static Pilot Standing()
        {
            var pilot = new Pilot();
            Motion.Step(ref pilot, true, false, false, false, false, Dt);
            return pilot;
        }

        private static void InAir(ref Pilot pilot, int steps, bool space)
        {
            for (int i = 0; i < steps; i++) Motion.Step(ref pilot, false, space, false, false, false, Dt);
        }

        [Test]
        public void SuperJumpIsAboutEightNormalJumps()
        {
            float ratio = JumpHeight(Motion.SuperJumpSpeed) / JumpHeight(Motion.JumpSpeed);
            Assert.That(ratio, Is.InRange(7.5f, 8.8f));
            Assert.Greater(JumpHeight(Motion.SuperJumpSpeed), 6f);
        }

        [Test]
        public void ShiftChoosesTheSuperJump()
        {
            Pilot pilot = Standing();
            Assert.AreEqual(Jump.Super, Motion.Step(ref pilot, true, true, true, true, false, Dt));
        }

        [Test]
        public void OneJumpNeverStartsFlight()
        {
            Pilot pilot = Standing();
            Assert.AreEqual(Jump.Normal, Motion.Step(ref pilot, true, true, true, false, false, Dt));
            InAir(ref pilot, 40, true); // still holding
            Assert.IsFalse(pilot.Flying);
        }

        [Test]
        public void SecondPressInTheAirFliesAndThatPressDoesNotRise()
        {
            Pilot pilot = Standing();
            Motion.Step(ref pilot, true, true, true, false, false, Dt);
            InAir(ref pilot, 3, false);
            Motion.Step(ref pilot, false, true, true, false, false, Dt);
            Assert.IsTrue(pilot.Flying);
            Assert.IsFalse(pilot.SpaceReady, "rising waits until Space is let go");
            InAir(ref pilot, 1, false);
            Assert.IsTrue(pilot.SpaceReady);
        }

        [Test]
        public void TheSpaceThatDroppedYouInDoesNothing()
        {
            var pilot = new Pilot();
            InAir(ref pilot, 30, true);
            Assert.AreEqual(Jump.None, Motion.Step(ref pilot, true, true, false, false, false, Dt));
            Assert.IsFalse(pilot.Flying);
        }

        [Test]
        public void FliesFromTheGroundWithFAndTheGroundEndsItOnlyAfterLeaving()
        {
            Pilot pilot = Standing();
            Motion.Step(ref pilot, true, false, false, false, true, Dt);
            Motion.Step(ref pilot, true, false, false, false, false, Dt);
            Assert.IsTrue(pilot.Flying);
            InAir(ref pilot, 5, false);
            Motion.Step(ref pilot, true, false, false, false, false, Dt);
            Assert.IsFalse(pilot.Flying);
        }

        [Test]
        public void FInTheAirStopsFlightAndYouFall()
        {
            var pilot = new Pilot();
            InAir(ref pilot, 30, false);
            Motion.Step(ref pilot, false, false, false, false, true, Dt);
            Assert.IsTrue(pilot.Flying);
            Motion.Step(ref pilot, false, false, false, false, true, Dt);
            Assert.IsFalse(pilot.Flying);
            Assert.Less(Motion.Vertical(0f, false, Dt), 0f);
        }

        private static Vector3 FlyFor(float seconds, Vector2 stick, float pitch, bool rise = false, bool sink = false,
            bool fast = false)
        {
            Vector3 velocity = Vector3.zero, position = Vector3.zero;
            for (float t = 0; t < seconds; t += Dt)
            {
                velocity = Motion.Fly(velocity, stick, 0f, pitch, rise, sink, fast, Dt);
                position += velocity * Dt;
            }
            return position;
        }

        [Test]
        public void HoveringLosesNoHeight() => Assert.AreEqual(0f, FlyFor(10f, Vector2.zero, 40f).y);

        [Test]
        public void LookingUpAndForwardClimbs()
        {
            Vector3 moved = FlyFor(3f, Vector2.up, -60f);
            Assert.Greater(moved.y, 8f);
            Assert.Greater(moved.z, 4f);
        }

        [Test]
        public void SpaceRisesAndCSinks()
        {
            Assert.Greater(FlyFor(2f, Vector2.zero, 0f, rise: true).y, 5f);
            Assert.Less(FlyFor(2f, Vector2.zero, 0f, sink: true).y, -5f);
        }

        [Test]
        public void ShiftIsFaster() =>
            Assert.Greater(FlyFor(3f, Vector2.up, 0f, fast: true).z, FlyFor(3f, Vector2.up, 0f).z * 2f);

        [Test]
        public void TheLimitsSlowYouWithoutAWall()
        {
            Vector3 position = Vector3.zero;
            float last = float.MaxValue;
            for (int i = 0; i < 1200; i++)
            {
                Vector3 v = Motion.Limit(new Vector3(5, 5, 0), position, Vector3.zero, 20f, -10f, 15f);
                Assert.LessOrEqual(v.x, last + 1e-4f);
                last = v.x;
                position += v * Dt;
            }
            Assert.That(position.x, Is.InRange(15f, 20.01f));
            Assert.That(position.y, Is.InRange(12f, 15.01f));
            Vector3 back = Motion.Limit(new Vector3(-5, -5, 0), position, Vector3.zero, 20f, -10f, 15f);
            Assert.AreEqual(-5f, back.x, 1e-4f, "coming back is never slowed");
        }
    }
}
