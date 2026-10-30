using FluentAssertions;
using AniSync.Jobs;
using Shoko.QueueProcessor.Builder;
using Xunit;

namespace AniSync.Tests;

public class SyncJobKeyTests
{
    private static string EpisodeKey(string username, int seriesId, int unwatchedEpisodeNumber = 0, string title = "")
        => JobKeyBuilder.BuildFor(new SyncEpisodeJob(null!)
        {
            Username = username,
            SeriesId = seriesId,
            UnwatchedEpisodeNumber = unwatchedEpisodeNumber,
            SeriesTitle = title
        });

    private static string RatingKey(string username, int seriesId)
        => JobKeyBuilder.BuildFor(new SyncRatingJob(null!) { Username = username, SeriesId = seriesId });

    [Fact]
    public void Two_episodes_of_the_same_series_collapse_onto_one_key()
    {
        EpisodeKey("shalev", 533).Should().Be(EpisodeKey("shalev", 533));
    }

    [Fact]
    public void Episode_number_and_title_stay_out_of_the_key()
    {
        EpisodeKey("shalev", 533, unwatchedEpisodeNumber: 11, title: "Nisemonogatari")
            .Should().Be(EpisodeKey("shalev", 533));
    }

    [Fact]
    public void Different_series_do_not_collapse()
    {
        EpisodeKey("shalev", 533).Should().NotBe(EpisodeKey("shalev", 430));
    }

    [Fact]
    public void Different_users_do_not_collapse()
    {
        EpisodeKey("shalev", 533).Should().NotBe(EpisodeKey("someone-else", 533));
    }

    [Fact]
    public void Rating_and_episode_syncs_do_not_collapse_into_each_other()
    {
        RatingKey("shalev", 533).Should().NotBe(EpisodeKey("shalev", 533));
    }
}
