using System.Collections.Generic;
using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    [TestFixture]
    public class IdleBehaviourTests : CoreTestBase
    {
        SimulationContext _sim;

        [SetUp]
        public void SetUp()
        {
            _sim = Sim().Size(20, 20).AtHour(12).Build();
        }

        IdleBehaviour IdleFor(Character c) { return new IdleBehaviour(new BrainAgent(c.Sheet, c.Body, _sim)); }

        [Test]
        public void TheLonely_WantToChat_TheContentDoNot()
        {
            float below = Config.Individuals.idle.chatBelowSocial;
            var lonely  = _sim.Tribe.Spawn(Sheet().Age(30).Social(below - 1f).Build(), new GridPos(4, 4));
            var content = _sim.Tribe.Spawn(Sheet().Age(30).Social(below + 1f).Build(), new GridPos(5, 4));
            Assert.That(IdleFor(lonely).WantsToChat,  Is.True);
            Assert.That(IdleFor(content).WantsToChat, Is.False);
        }

        [Test]
        public void Chat_WalksToTheNearestAwakePerson()
        {
            var me   = _sim.Tribe.Spawn(Sheet().Age(30).Social(10).Build(), new GridPos(4, 4));
            var near = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(7, 4));
            _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(12, 4));
            var agent = new BrainAgent(me.Sheet, me.Body, _sim);

            Assert.That(new IdleBehaviour(agent).TryChat(), Is.True);
            Assert.That(agent.CurrentTask.kind, Is.EqualTo(TaskKind.Chat));
            Assert.That(agent.CurrentTask.characterId, Is.EqualTo(near.Id));
            Assert.That(agent.State, Is.EqualTo(BrainState.Chatting));
        }

        [Test]
        public void Chat_NobodyWithinRange_DoesNotStart()
        {
            int radius = (int)Config.Individuals.idle.chatRadius;
            var me = _sim.Tribe.Spawn(Sheet().Age(30).Social(10).Build(), new GridPos(1, 1));
            _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(1 + radius + 1, 1));
            Assert.That(IdleFor(me).TryChat(), Is.False);
        }

        [Test]
        public void ChattingSideBySide_RaisesSocialAndAffection_ForBoth()
        {
            var cfg = Config.Individuals.idle;
            var me    = _sim.Tribe.Spawn(Sheet().Age(30).Social(10).Build(), new GridPos(4, 4));
            var other = _sim.Tribe.Spawn(Sheet().Age(30).Social(20).Build(), new GridPos(5, 4));

            IdleFor(me).CompleteChat(BrainTask.Chat(other.Body.TilePosition, other.Id));

            Assert.That(me.Sheet.Social,    Is.EqualTo(10f + cfg.socialPerChat).Within(0.001f));
            Assert.That(other.Sheet.Social, Is.EqualTo(20f + cfg.socialPerChat).Within(0.001f));
            Assert.That(me.Sheet.GetAffection(other.Id), Is.GreaterThan(0f));
            Assert.That(other.Sheet.GetAffection(me.Id), Is.GreaterThan(0f));
        }

        [Test]
        public void IfTheOtherWalkedOff_NoChatHappens()
        {
            var me    = _sim.Tribe.Spawn(Sheet().Age(30).Social(10).Build(), new GridPos(4, 4));
            var other = _sim.Tribe.Spawn(Sheet().Age(30).Social(20).Build(), new GridPos(9, 4));

            IdleFor(me).CompleteChat(BrainTask.Chat(new GridPos(5, 4), other.Id));

            Assert.That(me.Sheet.Social, Is.EqualTo(10f));
            Assert.That(me.Sheet.GetAffection(other.Id), Is.EqualTo(0f));
        }

        [Test]
        public void Loiter_AlwaysStarts_AndStaysClose()
        {
            int radius = Config.Individuals.idle.loiterRadius;
            var me = _sim.Tribe.Spawn(Sheet().Age(30).Build(), new GridPos(10, 10));
            var agent = new BrainAgent(me.Sheet, me.Body, _sim);
            Assert.That(new IdleBehaviour(agent).TryLoiter(), Is.True);
            Assert.That(agent.State, Is.EqualTo(BrainState.Idle));
            if (agent.CurrentTask != null)
                Assert.That(GridPos.Chebyshev(agent.CurrentTask.target, new GridPos(10, 10)), Is.LessThanOrEqualTo(radius));
        }

        [Test]
        public void TheExhausted_CollapseWhereTheyStand()
        {
            float collapse = Config.Individuals.sleep.collapseAtRest;
            var me = _sim.Tribe.Spawn(Sheet().Age(30).Rest(collapse).Build(), new GridPos(4, 4));
            var log = new List<string>();
            _sim.EventLog.EntryAdded += e => log.Add(e);

            me.OnHour();

            Assert.That(me.Sheet.isAlive, Is.True);
            Assert.That(me.Brain.IsSleeping, Is.True);
            Assert.That(log.Exists(e => e.Contains("collapses")), Is.True);
        }
    }
}
