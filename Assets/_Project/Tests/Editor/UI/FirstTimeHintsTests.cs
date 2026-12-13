using LabyrinthOfEndless.UI;
using NUnit.Framework;

namespace LabyrinthOfEndless.Tests.Editor.UI
{
    public sealed class FirstTimeHintsTests
    {
        private MemorySettingsStore _store;
        private HintScheduler _scheduler;
        private float _now;

        [SetUp]
        public void SetUp()
        {
            _store = new MemorySettingsStore();
            _scheduler = new HintScheduler(_store, HintCatalog.All);
            _now = 100f;
        }

        private HintDef? Poll(float sinceSpawn = 600f, bool blocked = false) => _scheduler.Update(_now, sinceSpawn, blocked);

        private void Wait(float seconds) => _now += seconds;

        [Test]
        public void Catalog_HasNoEmptyOrDuplicateEntries()
        {
            var ids = new System.Collections.Generic.HashSet<string>();
            foreach (HintDef def in HintCatalog.All)
            {
                Assert.That(def.IsValid, def.Id);
                Assert.That(ids.Add(def.Id), "duplicate " + def.Id);
            }
        }

        [Test]
        public void EveryHint_FiresOnce_AndIsRemembered()
        {
            foreach (HintDef def in HintCatalog.All)
            {
                _scheduler.Trigger(def.Id);
                HintDef? shown = Poll();
                Assert.That(shown.HasValue, def.Id);
                Assert.That(shown.Value.Id, Is.EqualTo(def.Id));
                Assert.That(_scheduler.IsSeen(def.Id), def.Id);
                Wait(HintScheduler.ShowSeconds + HintScheduler.GapSeconds + 1f);

                _scheduler.Trigger(def.Id);
                Assert.That(Poll(), Is.Null, "second time " + def.Id);
            }
        }

        [Test]
        public void SeenHints_AreRemembered_ByANewScheduler()
        {
            _scheduler.Trigger(HintCatalog.Pickup);
            Poll();

            var later = new HintScheduler(_store, HintCatalog.All);
            later.Trigger(HintCatalog.Pickup);
            Assert.That(later.Update(_now + 60f, 600f, false), Is.Null);
        }

        [Test]
        public void ShowAgain_ClearsTheRememberedHints()
        {
            foreach (HintDef def in HintCatalog.All)
            {
                _scheduler.Trigger(def.Id);
                Poll();
                Wait(10f);
            }

            _scheduler.ResetSeen();

            foreach (HintDef def in HintCatalog.All)
            {
                Assert.That(_scheduler.IsSeen(def.Id), Is.False, def.Id);
            }

            _scheduler.Trigger(HintCatalog.Flare);
            Assert.That(Poll()?.Id, Is.EqualTo(HintCatalog.Flare));
        }

        [Test]
        public void ClearSeen_WorksWithoutAScheduler()
        {
            _scheduler.Trigger(HintCatalog.Stone);
            Poll();
            HintScheduler.ClearSeen(_store, HintCatalog.All);
            Assert.That(new HintScheduler(_store, HintCatalog.All).IsSeen(HintCatalog.Stone), Is.False);
        }

        [Test]
        public void Hints_DoNotOverlap_AndWaitForTheirTurn()
        {
            _scheduler.Trigger(HintCatalog.Pickup);
            _scheduler.Trigger(HintCatalog.Wound);

            Assert.That(Poll()?.Id, Is.EqualTo(HintCatalog.Pickup));
            Wait(1f);
            Assert.That(Poll(), Is.Null, "one hint at a time");
            Wait(HintScheduler.ShowSeconds - 1f);
            Assert.That(Poll(), Is.Null, "a gap after a hint");
            Wait(HintScheduler.GapSeconds + 0.1f);
            Assert.That(Poll()?.Id, Is.EqualTo(HintCatalog.Wound));
        }

        [Test]
        public void Blocked_NothingShows_AndTheHintWaits()
        {
            _scheduler.Trigger(HintCatalog.Dark);
            Assert.That(Poll(blocked: true), Is.Null);
            Assert.That(_scheduler.IsSeen(HintCatalog.Dark), Is.False);
            Assert.That(_scheduler.IsPending(HintCatalog.Dark));
            Assert.That(Poll()?.Id, Is.EqualTo(HintCatalog.Dark));
        }

        [Test]
        public void NothingShows_InTheFirstSecondsAfterSpawning()
        {
            _scheduler.Trigger(HintCatalog.Move);
            Assert.That(Poll(sinceSpawn: HintScheduler.SpawnGraceSeconds - 0.5f), Is.Null);
            Assert.That(Poll(sinceSpawn: HintScheduler.SpawnGraceSeconds + 0.1f)?.Id, Is.EqualTo(HintCatalog.Move));
        }

        [Test]
        public void SprintAndWeapon_WaitForTheirTime()
        {
            _scheduler.Trigger(HintCatalog.SprintCrouch);
            _scheduler.Trigger(HintCatalog.Weapon);
            Assert.That(Poll(sinceSpawn: 5f), Is.Null);
            Assert.That(Poll(sinceSpawn: 20f)?.Id, Is.EqualTo(HintCatalog.SprintCrouch));
            Wait(10f);
            Assert.That(Poll(sinceSpawn: 25f), Is.Null);
            Assert.That(Poll(sinceSpawn: 40f)?.Id, Is.EqualTo(HintCatalog.Weapon));
        }

        [Test]
        public void Interrupt_TakesTheHintDown_ButKeepsItRemembered()
        {
            _scheduler.Trigger(HintCatalog.Night);
            Poll();
            _scheduler.Interrupt(_now);
            Assert.That(_scheduler.Current, Is.Null);
            Assert.That(_scheduler.IsSeen(HintCatalog.Night));
        }

        [Test]
        public void SwitchedOff_NothingShows_AndNothingIsRemembered()
        {
            _scheduler.Enabled = false;
            _scheduler.Trigger(HintCatalog.Pickup);
            Assert.That(Poll(), Is.Null);
            Assert.That(_scheduler.IsSeen(HintCatalog.Pickup), Is.False);

            _scheduler.Enabled = true;
            Assert.That(new HintScheduler(_store, HintCatalog.All).Enabled);
        }

        [Test]
        public void EveryHintText_UsesTheKeysOfTheControlsTable()
        {
            string text(string id)
            {
                foreach (HintDef def in HintCatalog.All)
                {
                    if (def.Id == id) return def.Text;
                }

                return string.Empty;
            }

            StringAssert.Contains(ControlsTable.Keys(ControlId.Move), text(HintCatalog.Move));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Look), text(HintCatalog.Move));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Interact), text(HintCatalog.Pickup));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Aim), text(HintCatalog.Weapon));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Fire), text(HintCatalog.Weapon));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Flashlight), text(HintCatalog.Dark));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Bandage), text(HintCatalog.Wound));
            StringAssert.Contains(ControlsTable.Keys(ControlId.BarDoor), text(HintCatalog.Hideout));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Interact), text(HintCatalog.Note));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Journal), text(HintCatalog.Journal));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Sketchbook), text(HintCatalog.Sketchbook));
            StringAssert.Contains(ControlsTable.Keys(ControlId.PageTurn), text(HintCatalog.Sketchbook));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Stone), text(HintCatalog.Stone));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Flare), text(HintCatalog.Flare));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Chalk), text(HintCatalog.Chalk));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Reload), text(HintCatalog.Weapon));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Sprint), text(HintCatalog.SprintCrouch));
            StringAssert.Contains(ControlsTable.Keys(ControlId.Crouch), text(HintCatalog.SprintCrouch));
            // Night names no key on purpose: it tells where the night is safer, there is no action.
        }

        // Every key a hint names must be one of its own actions' keys from the controls table:
        // a hint never mentions a key that does not exist there. Longer key phrases win, so the
        // E inside "Przytrzymaj E" does not count as the Interact key.
        [Test]
        public void ANewRun_IsToldWhereToGoBeforeTheControlsAndWarnedOfAStrangerFirst()
        {
            _scheduler.Trigger(HintCatalog.SprintCrouch);
            _scheduler.Trigger(HintCatalog.Goal);
            _scheduler.Trigger(HintCatalog.Stranger);

            Assert.That(Poll(sinceSpawn: 20f)?.Id, Is.EqualTo(HintCatalog.Stranger));
            _now += HintScheduler.ShowSeconds + HintScheduler.GapSeconds;
            Assert.That(Poll(sinceSpawn: 30f)?.Id, Is.EqualTo(HintCatalog.Goal));
        }

        [Test]
        public void NoHint_MentionsAKeyItShouldNot()
        {
            var expected = new System.Collections.Generic.Dictionary<string, System.Collections.Generic.HashSet<ControlId>>
            {
                { HintCatalog.Move, new System.Collections.Generic.HashSet<ControlId> { ControlId.Move, ControlId.Look } },
                { HintCatalog.SprintCrouch, new System.Collections.Generic.HashSet<ControlId> { ControlId.Sprint, ControlId.Crouch } },
                { HintCatalog.Pickup, new System.Collections.Generic.HashSet<ControlId> { ControlId.Interact } },
                { HintCatalog.Weapon, new System.Collections.Generic.HashSet<ControlId> { ControlId.Aim, ControlId.Fire, ControlId.Reload } },
                { HintCatalog.Dark, new System.Collections.Generic.HashSet<ControlId> { ControlId.Flashlight } },
                { HintCatalog.Wound, new System.Collections.Generic.HashSet<ControlId> { ControlId.Bandage } },
                { HintCatalog.Hideout, new System.Collections.Generic.HashSet<ControlId> { ControlId.BarDoor } },
                { HintCatalog.Note, new System.Collections.Generic.HashSet<ControlId> { ControlId.Interact } },
                { HintCatalog.Journal, new System.Collections.Generic.HashSet<ControlId> { ControlId.Journal } },
                { HintCatalog.Sketchbook, new System.Collections.Generic.HashSet<ControlId> { ControlId.Sketchbook, ControlId.PageTurn } },
                { HintCatalog.Stone, new System.Collections.Generic.HashSet<ControlId> { ControlId.Stone } },
                { HintCatalog.Flare, new System.Collections.Generic.HashSet<ControlId> { ControlId.Flare } },
                { HintCatalog.Chalk, new System.Collections.Generic.HashSet<ControlId> { ControlId.Chalk } },
                { HintCatalog.Night, new System.Collections.Generic.HashSet<ControlId>() },
                { HintCatalog.Goal, new System.Collections.Generic.HashSet<ControlId>() },
                { HintCatalog.Stranger, new System.Collections.Generic.HashSet<ControlId> { ControlId.Crouch } },
            };

            foreach (HintDef def in HintCatalog.All)
            {
                Assert.That(expected.ContainsKey(def.Id), "hint without a key map: " + def.Id);
                string rest = def.Text;
                var mentioned = new System.Collections.Generic.HashSet<ControlId>();
                var longestFirst = new System.Collections.Generic.List<ControlEntry>(ControlsTable.All);
                longestFirst.Sort((a, b) => b.Keys.Length.CompareTo(a.Keys.Length));
                foreach (ControlEntry entry in longestFirst)
                {
                    var match = System.Text.RegularExpressions.Regex.Match(rest,
                        @"\b" + System.Text.RegularExpressions.Regex.Escape(entry.Keys) + @"\b");
                    if (match.Success)
                    {
                        mentioned.Add(entry.Id);
                        rest = rest.Remove(match.Index, match.Length);
                    }
                }

                Assert.That(mentioned, Is.EquivalentTo(expected[def.Id]), "hint '" + def.Id + "'");
            }
        }
    }
}
