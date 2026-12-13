using LabyrinthOfEndless.Footprints;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.Footprints
{
    /// <summary>The gait numbers: step spacing, depth by gait, the silent crouch-creep, and the fade the player reads age from.</summary>
    public sealed class FootprintRulesTests
    {
        [Test]
        public void StepLength_FollowsTheGait_LikeThePlayerMotor()
        {
            Assert.That(FootprintRules.StepLength(1.8f, true), Is.EqualTo(0.65f), "crouch");
            Assert.That(FootprintRules.StepLength(3.5f, false), Is.EqualTo(0.8f), "walk: a normal step, not the motor's 1.1 m bob step");
            Assert.That(FootprintRules.StepLength(6f, false), Is.EqualTo(1.6f), "sprint");
        }

        [Test]
        public void RunningPressesDeeperThanWalking_AndWalkingDeeperThanCrouching()
        {
            float run = FootprintRules.DepthFor(6f, false);
            float walk = FootprintRules.DepthFor(3.5f, false);
            float crouch = FootprintRules.DepthFor(1.8f, true);

            Assert.That(run, Is.GreaterThan(walk));
            Assert.That(walk, Is.GreaterThan(crouch));
            Assert.That(run, Is.EqualTo(1f));
        }

        [Test]
        public void TheCarefulCrouchCreep_LeavesNoPrint()
        {
            Assert.That(FootprintRules.LeavesPrint(0.6f, true, true), Is.False, "crouching below the careful speed");
            Assert.That(FootprintRules.LeavesPrint(FootprintRules.CarefulSpeed, true, true), Is.True, "at the careful speed a print returns");
            Assert.That(FootprintRules.LeavesPrint(1.8f, true, true), Is.True, "ordinary crouch walk prints, faintly");
        }

        [Test]
        public void StillnessAndAir_LeaveNoPrint()
        {
            Assert.That(FootprintRules.LeavesPrint(0f, false, true), Is.False);
            Assert.That(FootprintRules.LeavesPrint(0.2f, false, true), Is.False, "shuffling in place");
            Assert.That(FootprintRules.LeavesPrint(3.5f, false, false), Is.False, "mid-jump");
            Assert.That(FootprintRules.LeavesPrint(3.5f, false, true), Is.True);
            Assert.That(FootprintRules.LeavesPrint(0.6f, false, true), Is.True, "slow but upright still presses the ash");
        }

        [Test]
        public void Visibility_FadesWithWear_AndScalesWithDepth()
        {
            Assert.That(FootprintRules.Visibility(0f, 1f), Is.EqualTo(1f).Within(1e-4f));
            Assert.That(FootprintRules.Visibility(1f, 1f), Is.EqualTo(0f).Within(1e-4f));
            Assert.That(FootprintRules.Visibility(0.4f, 1f), Is.LessThan(FootprintRules.Visibility(0.1f, 1f)),
                "older is fainter: the player reads age from it");
            Assert.That(FootprintRules.Visibility(0.2f, 0.35f), Is.LessThan(FootprintRules.Visibility(0.2f, 1f)),
                "a crouched print is fainter than a running one of the same age");
        }

        [Test]
        public void Darkness_FreshDeepPrintDarkensToTheDesignMultiplier_AndOldPrintsFadeToTheGround()
        {
            // docs/krainy/popielisko.md section 2: the print is darker than the ash,
            // multiplier about 0.55. muse15: the view used to brighten fresh prints.
            Assert.That(FootprintRules.Darkness(0f, 1f), Is.EqualTo(0.55f).Within(1e-4f), "fresh running print");
            Assert.That(FootprintRules.Darkness(0f, FootprintRules.WalkDepth),
                Is.LessThan(0.8f), "fresh walking print still darkens clearly");
            Assert.That(FootprintRules.Darkness(1f, 1f), Is.EqualTo(1f).Within(1e-4f), "a worn-out print multiplies by 1 (it is gone anyway)");
            Assert.That(FootprintRules.Darkness(0.4f, 1f), Is.GreaterThan(FootprintRules.Darkness(0f, 1f)),
                "older prints darken less: they fade toward the ground colour");
        }

        [Test]
        public void Alpha_FreshWalkLandsAlmostSolid_AndGonePrintsAreTransparent()
        {
            Assert.That(FootprintRules.Alpha(0f, FootprintRules.WalkDepth), Is.GreaterThan(0.8f),
                "an ordinary fresh walking print must reach the ash, not wash out at 0.65");
            Assert.That(FootprintRules.Alpha(0f, 1f), Is.EqualTo(1f).Within(1e-4f), "fresh running print is solid");
            Assert.That(FootprintRules.Alpha(1f, 1f), Is.EqualTo(0f).Within(1e-4f), "worn out");
            Assert.That(FootprintRules.Alpha(0.4f, 1f), Is.LessThan(FootprintRules.Alpha(0.1f, 1f)),
                "older is fainter, the existing fade timings unchanged");
        }

        [Test]
        public void Stride_SpacesFootfallsByTheStepLength_AndAlternatesFeet()
        {
            var stride = new StrideAccumulator();
            Assert.That(stride.Advance(0.5f, 1.1f), Is.False);
            Assert.That(stride.Advance(0.5f, 1.1f), Is.False);
            Assert.That(stride.Advance(0.2f, 1.1f), Is.True, "1.2 m walked: a footfall");
            Assert.That(stride.Foot, Is.EqualTo(FootSide.Left), "the first footfall is the left foot");

            Assert.That(stride.Advance(1.05f, 1.1f), Is.True, "the 0.1 m remainder counts");
            Assert.That(stride.Foot, Is.EqualTo(FootSide.Right));
            Assert.That(stride.StepCount, Is.EqualTo(2));
        }

        [Test]
        public void Stride_ATeleportRestartsIt_WithoutAFootfall()
        {
            var stride = new StrideAccumulator();
            stride.Advance(1f, 1.1f);
            Assert.That(stride.Advance(50f, 1.1f), Is.False, "a jump across the world is not a walk");
            Assert.That(stride.Advance(0.2f, 1.1f), Is.False, "and the stride starts over");
            Assert.That(stride.Advance(1f, 1.1f), Is.True);
        }

        [Test]
        public void Stride_OneLongFrameStillLandsOneFoot()
        {
            var stride = new StrideAccumulator();
            Assert.That(stride.Advance(3.9f, 1.1f), Is.True);
            Assert.That(stride.StepCount, Is.EqualTo(1));
        }
    }
}
