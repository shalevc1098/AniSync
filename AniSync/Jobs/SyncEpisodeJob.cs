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
    public class SyncEpisodeJob(ShokoAniSyncPlugin plugin) : IQueueJob
    {
        [JobKeyMember("user", 0)]
        public string Username { get; set; } = string.Empty;

        [JobKeyMember("series", 1)]
        public int SeriesId { get; set; }

        public string SeriesTitle { get; set; } = string.Empty;

        public int UnwatchedEpisodeNumber { get; set; }

        public string TypeName => "Sync Watched Episodes to Providers";

        public string Title => "Syncing Watched Episodes";

        public Dictionary<string, object> Details => new()
        {
            { "Series", string.IsNullOrEmpty(SeriesTitle) ? SeriesId.ToString() : SeriesTitle },
            { "User", Username }
        };

        public Task Process() => plugin.SyncSeriesEpisodesAsync(Username, SeriesId, UnwatchedEpisodeNumber);
    }
}
