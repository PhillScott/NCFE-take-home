using System;
using System.Collections.Generic;
using System.Configuration;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Ncfe.CodeTest
{
    public class LearnerService
    {
        private const int FailoverFailureThreshold = 100;
        private static readonly TimeSpan FailoverWindow = TimeSpan.FromMinutes(10);

        private readonly IArchivedLearnerSource _archivedLearnerSource;
        private readonly ILearnerResponseSource _learnerResponseSource;
        private readonly IFailoverEntrySource _failoverEntrySource;
        private readonly Func<bool> _isFailoverModeEnabled;
        private readonly Func<DateTime> _getCurrentTime;

        public LearnerService(
            IArchivedLearnerSource archivedLearnerSource,
            ILearnerResponseSource learnerResponseSource,
            IFailoverEntrySource failoverEntrySource,
            Func<bool> isFailoverModeEnabled,
            Func<DateTime> getCurrentTime)
        {
            _archivedLearnerSource = archivedLearnerSource;
            _learnerResponseSource = learnerResponseSource;
            _failoverEntrySource = failoverEntrySource;
            _isFailoverModeEnabled = isFailoverModeEnabled;
            _getCurrentTime = getCurrentTime;
        }
        public Learner GetLearner(int learnerId, bool isLearnerArchived)
        {
            Learner archivedLearner = null;

            if (isLearnerArchived)
            {
                return _archivedLearnerSource.GetArchivedLearner(learnerId);
            }

            var cutoff = _getCurrentTime().Subtract(FailoverWindow);
            var failedRequests = _failoverEntrySource
                .GetFailOverEntries()
                .Count(entry => entry.DateTime > cutoff);


            var response = failedRequests > FailoverFailureThreshold && _isFailoverModeEnabled()
                 ? _learnerResponseSource.LoadFailoverLearner(learnerId)
                 : _learnerResponseSource.LoadLearner(learnerId);

            return response.IsArchived
                ? _archivedLearnerSource.GetArchivedLearner(learnerId)
                : response.Learner;

        }

        private static bool IsFailoverModeEnabledInConfiguration()
        {
            bool isEnabled;
            return bool.TryParse(
                ConfigurationManager.AppSettings["IsFailoverModeEnabled"],
                out isEnabled) && isEnabled;
        }

        private sealed class ArchivedLearnerSource : IArchivedLearnerSource
        {
            public Learner GetArchivedLearner(int learnerId)
            {
                return new ArchivedDataService().GetArchivedLearner(learnerId);
            }
        }

        private sealed class LearnerResponseSource : ILearnerResponseSource
        {
            public LearnerResponse LoadLearner(int learnerId)
            {
                return new LearnerDataAccess().LoadLearner(learnerId);
            }

            public LearnerResponse LoadFailoverLearner(int learnerId)
            {
                return FailoverLearnerDataAccess.GetLearnerById(learnerId);
            }
        }

        private sealed class FailoverEntrySource : IFailoverEntrySource
        {
            public IEnumerable<FailoverEntry> GetFailOverEntries()
            {
                return new FailoverRepository().GetFailOverEntries();
            }
        }
    }

    public interface IArchivedLearnerSource
    {
        Learner GetArchivedLearner(int learnerId);
    }

    public interface ILearnerResponseSource
    {
        LearnerResponse LoadLearner(int learnerId);

        LearnerResponse LoadFailoverLearner(int learnerId);
    }

    public interface IFailoverEntrySource
    {
        IEnumerable<FailoverEntry> GetFailOverEntries();
    }
}
