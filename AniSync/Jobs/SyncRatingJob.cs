using System.Collections.Generic;
using System.Threading.Tasks;
using Shoko.QueueProcessor.Abstractions;
using Shoko.QueueProcessor.Acquisition.Attributes;
using Shoko.QueueProcessor.Builder;
using Shoko.QueueProcessor.Concurrency;

namespace AniSync.Jobs
{
    [NetworkRequired]
    [JobKeyGroup("AniSync")]
    [DisallowConcurrencyGroup("AniSync")]
    [DisallowConcurrentExecution]
    [RetryPolicy(MaxRetries = 5, BaseDelaySeconds = 30, MaxDelaySeconds = 1800)]
    public class SyncRatingJob(ShokoAniSyncPlugin plugin) : IQueueJob
    {
        [JobKeyMember("user", 0)]
        public string Username { get; set; } = string.Empty;

        [JobKeyMember("series", 1)]
        public int SeriesId { get; set; }

        public string SeriesTitle { get; set; } = string.Empty;

        public string TypeName => "Sync Series Rating to Providers";

        public string Title => "Syncing Series Rating";

        public Dictionary<string, object> Details => new()
        {
            { "Series", string.IsNullOrEmpty(SeriesTitle) ? SeriesId.ToString() : SeriesTitle },
            { "User", Username }
        };

        public Task Process() => plugin.SyncSeriesRatingAsync(Username, SeriesId);
    }
}
