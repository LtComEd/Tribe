using NUnit.Framework;

namespace TribeGame.Core.Tests
{
    /// <summary>Test wrapper for <see cref="Agenda"/>: the active task and the paused stack.</summary>
    [TestFixture]
    public class AgendaTests : CoreTestBase
    {
        static GameTask T(GameTaskKind k, float p) { return new GameTask { kind = k, priority = p }; }

        [Test]
        public void Pausing_PushesTheActiveTask_NewestOnTop()
        {
            var a = new Agenda();
            a.SetActive(T(GameTaskKind.Work, 40));
            a.PauseActive(1, 3);
            a.SetActive(T(GameTaskKind.Housekeeping, 50));
            a.PauseActive(2, 3);

            Assert.That(a.Active, Is.Null);
            Assert.That(a.TopPaused.kind, Is.EqualTo(GameTaskKind.Housekeeping));
            Assert.That(a.PopPaused().kind, Is.EqualTo(GameTaskKind.Housekeeping));
            Assert.That(a.TopPaused.kind, Is.EqualTo(GameTaskKind.Work));
            Assert.That(a.TopPaused.status, Is.EqualTo(GameTaskStatus.Paused));
        }

        [Test]
        public void TheOldest_IsDropped_BeyondTheLimit()
        {
            var a = new Agenda();
            for (int i = 0; i < 3; i++) { a.SetActive(T(GameTaskKind.Work, i)); a.PauseActive(i, 2); }
            Assert.That(a.Paused.Count, Is.EqualTo(2));
            Assert.That(a.Paused[0].priority, Is.EqualTo(1f));
        }

        [Test]
        public void StaleTasks_AreDropped()
        {
            var a = new Agenda();
            a.SetActive(T(GameTaskKind.Work, 40));
            a.PauseActive(10, 3);
            Assert.That(a.DropStale(20, 24).Count, Is.EqualTo(0));
            Assert.That(a.DropStale(34, 24).Count, Is.EqualTo(1));
            Assert.That(a.Paused.Count, Is.EqualTo(0));
        }
    }
}
