using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Test wrapper for <see cref="HomeBehaviour"/> (bringing supplies home).</summary>
    [TestFixture]
    public class HomeBehaviourTests : CoreTestBase
    {
        SimulationContext _sim;
        FakeCharacterBody _body;
        BrainAgent _agent;
        HomeBehaviour _sut;
        BuildingData _hut;

        [SetUp]
        public void SetUp()
        {
            _sim  = Sim().Size(20, 20).Calendar(new GameCalendar(10, 5, 12, 900)).Build();   // a December work hour
            var sheet = Sheet().Build();
            _body  = new FakeCharacterBody(new GridPos(4, 4));
            _agent = new BrainAgent(sheet, _body, _sim);
            _sut   = new HomeBehaviour(_agent);

            _hut = _sim.Construction.PlaceBuilding(BuildingType.Hut, new GridPos(8, 8), skipResourceCheck: true);
            _sim.Construction.Complete(_hut);
            _hut.occupantIds.Add(sheet.id);
        }

        [Test]
        public void Smoke_BuildsAndRuns()
        {
            Assert.That(() => _sut.TryStartFor(_hut), Throws.Nothing);
        }

        [Test]
        public void EmptyStore_NoTrip()
        {
            Assert.That(_sut.TryStartFor(_hut), Is.False);
        }

        [Test]
        public void LowHomeStock_WalksHome_AndPutsTheLoadAway()
        {
            _sim.Dump.Add(ResourceType.Wood, 50f);
            _sim.Dump.Add(ResourceType.Berries, 50f);

            Assert.That(_sut.TryStartFor(_hut), Is.True);
            Assert.That(_agent.CurrentTask.kind, Is.EqualTo(TaskKind.StockHome));
            Assert.That(_agent.CurrentTask.target, Is.EqualTo(_hut.position));
            Assert.That(_agent.Cargo.IsEmpty, Is.False);
            Assert.That(_agent.Load, Is.LessThanOrEqualTo(1f + 1e-3f), "one comfortable load");

            _body.TilePosition = _hut.position;
            _sut.CompleteStockHome(_agent.CurrentTask);
            float home = _hut.GetStored(ResourceType.Wood) + _sim.Housing.FoodStored(_hut);
            Assert.That(home, Is.GreaterThan(0f));
        }
    }
}
