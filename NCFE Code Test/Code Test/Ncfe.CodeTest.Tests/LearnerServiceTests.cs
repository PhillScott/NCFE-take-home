namespace Ncfe.CodeTest.Tests
{
    [TestClass]
    public sealed class LearnerServiceTests
    {
        private readonly DateTime _now = new DateTime(2025, 1, 1, 12, 0, 0);

        [TestMethod]
        public void GetLearner_WhenRequestedAsArchived_ReturnsArchivedLearner()
        {
            var archivedLearner = new Learner { Id = 42 };
            var archiveSource = new FakeArchivedLearnerSource(archivedLearner);
            var responseSource = new FakeLearnerResponseSource();
            var entrySource = new FakeFailoverEntrySource();
            var service = CreateService(archiveSource, responseSource, entrySource, true);

            var result = service.GetLearner(42, true);

            Assert.AreSame(archivedLearner, result);
            Assert.AreEqual(1, archiveSource.CallCount);
            Assert.AreEqual(0, responseSource.PrimaryCallCount);
            Assert.AreEqual(0, responseSource.FailoverCallCount);
            Assert.AreEqual(0, entrySource.CallCount);
        }

        [TestMethod]
        public void GetLearner_UsesFailover_WhenEnabledAndThresholdExceeded()
        {
            var failoverLearner = new Learner { Id = 42, Name = "Failover" };
            var responseSource = new FakeLearnerResponseSource
            {
                FailoverResponse = new LearnerResponse { Learner = failoverLearner }
            };
            var service = CreateService(
                new FakeArchivedLearnerSource(new Learner()),
                responseSource,
                CreateEntrySource(101, _now.AddMinutes(-5)),
                true);

            var result = service.GetLearner(42, false);

            Assert.AreSame(failoverLearner, result);
            Assert.AreEqual(0, responseSource.PrimaryCallCount);
            Assert.AreEqual(1, responseSource.FailoverCallCount);
        }

        [TestMethod]
        public void GetLearner_WhenFailureCountIs100_UsesPrimarySource()
        {
            var primaryLearner = new Learner { Id = 42, Name = "Primary" };
            var responseSource = new FakeLearnerResponseSource
            {
                PrimaryResponse = new LearnerResponse { Learner = primaryLearner }
            };
            var entries = CreateEntrySource(100, _now.AddMinutes(-5));
            entries.Entries.Add(new FailoverEntry { DateTime = _now.AddMinutes(-10) });
            var service = CreateService(
                new FakeArchivedLearnerSource(new Learner()),
                responseSource,
                entries,
                true);

            var result = service.GetLearner(42, false);

            Assert.AreSame(primaryLearner, result);
            Assert.AreEqual(1, responseSource.PrimaryCallCount);
            Assert.AreEqual(0, responseSource.FailoverCallCount);
        }

        [TestMethod]
        public void GetLearner_UsesPrimary_WhenFailoverDisabled()
        {
            var primaryLearner = new Learner { Id = 42, Name = "Primary" };
            var responseSource = new FakeLearnerResponseSource
            {
                PrimaryResponse = new LearnerResponse { Learner = primaryLearner }
            };
            var service = CreateService(
                new FakeArchivedLearnerSource(new Learner()),
                responseSource,
                CreateEntrySource(101, _now.AddMinutes(-5)),
                false);

            var result = service.GetLearner(42, false);

            Assert.AreSame(primaryLearner, result);
            Assert.AreEqual(1, responseSource.PrimaryCallCount);
            Assert.AreEqual(0, responseSource.FailoverCallCount);
        } 

        
        [TestMethod]
        public void GetLearner_WhenResponseIsArchived_ReturnsArchivedLearner()
        {
            var archivedLearner = new Learner { Id = 42, Name = "Archived" };
            var archiveSource = new FakeArchivedLearnerSource(archivedLearner);
            var responseSource = new FakeLearnerResponseSource
            {
                PrimaryResponse = new LearnerResponse { IsArchived = true }
            };
            var service = CreateService(
                archiveSource,
                responseSource,
                CreateEntrySource(0, _now),
                false);

            var result = service.GetLearner(42, false);

            Assert.AreSame(archivedLearner, result);
            Assert.AreEqual(1, archiveSource.CallCount);
        }

        private LearnerService CreateService(
            FakeArchivedLearnerSource archiveSource,
            FakeLearnerResponseSource responseSource,
            FakeFailoverEntrySource entrySource,
            bool failoverEnabled)
        {
            return new LearnerService(
                archiveSource,
                responseSource,
                entrySource,
                () => failoverEnabled,
                () => _now);
        }

        private FakeFailoverEntrySource CreateEntrySource(int count, DateTime entryTime)
        {
            var entries = new List<FailoverEntry>();
            for (var index = 0; index < count; index++)
            {
                entries.Add(new FailoverEntry { DateTime = entryTime });
            }

            return new FakeFailoverEntrySource { Entries = entries };
        }

        private sealed class FakeArchivedLearnerSource : IArchivedLearnerSource
        {
            private readonly Learner _learner;

            public FakeArchivedLearnerSource(Learner learner)
            {
                _learner = learner;
            }

            public int CallCount { get; private set; }

            public Learner GetArchivedLearner(int learnerId)
            {
                CallCount++;
                return _learner;
            }
        }

        private sealed class FakeLearnerResponseSource : ILearnerResponseSource
        {
            public LearnerResponse PrimaryResponse { get; set; } =
                new LearnerResponse { Learner = new Learner() };

            public LearnerResponse FailoverResponse { get; set; } =
                new LearnerResponse { Learner = new Learner() };

            public int PrimaryCallCount { get; private set; }

            public int FailoverCallCount { get; private set; }

            public LearnerResponse LoadLearner(int learnerId)
            {
                PrimaryCallCount++;
                return PrimaryResponse;
            }

            public LearnerResponse LoadFailoverLearner(int learnerId)
            {
                FailoverCallCount++;
                return FailoverResponse;
            }
        }

        private sealed class FakeFailoverEntrySource : IFailoverEntrySource
        {
            public List<FailoverEntry> Entries { get; set; } = new List<FailoverEntry>();

            public int CallCount { get; private set; }

            public IEnumerable<FailoverEntry> GetFailOverEntries()
            {
                CallCount++;
                return Entries;
            }
        }
    }
}
