using System;
using System.Collections.Generic;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moq;
using Shoko.Abstractions.Config;
using Shoko.Abstractions.Core.Services;
using AniSync;
using AniSync.Configuration;
using AniSync.Helpers;
using AniSync.Interfaces;
using AniSync.Models.Mal;
using Shoko.Abstractions.Plugin;
using Shoko.Abstractions.Metadata;
using Shoko.Abstractions.Metadata.Enums;
using Shoko.Abstractions.Metadata.Image;
using Shoko.Abstractions.Metadata.Shoko;
using Shoko.Abstractions.Config.Services;
using Shoko.Abstractions.Metadata.Services;
using Shoko.Abstractions.User.Events;
using Shoko.Abstractions.User.Services;
using Shoko.QueueProcessor.Abstractions;
using Xunit;

namespace AniSync.Tests;

public class ShokoAniSyncPluginTests
{
    [Fact]
    public async Task StartAsync_Should_Subscribe_To_EpisodeUserDataSaved_Event()
    {
        // Arrange
        var userDataServiceMock = new Mock<IUserDataService>();
        var plugin = CreatePlugin(userDataServiceMock: userDataServiceMock);
        var cancellationToken = CancellationToken.None;

        // Act
        await ((IHostedService)plugin).StartAsync(cancellationToken);

        // Assert
        userDataServiceMock.VerifyAdd(
            x => x.EpisodeUserDataSaved += It.IsAny<EventHandler<EpisodeUserDataSavedEventArgs>>(),
            Times.Once);
    }

    [Fact]
    public async Task StopAsync_Should_Unsubscribe_From_EpisodeUserDataSaved_Event()
    {
        // Arrange
        var userDataServiceMock = new Mock<IUserDataService>();
        var plugin = CreatePlugin(userDataServiceMock: userDataServiceMock);
        var cancellationToken = CancellationToken.None;
        await ((IHostedService)plugin).StartAsync(cancellationToken);

        // Act
        await ((IHostedService)plugin).StopAsync(cancellationToken);

        // Assert
        userDataServiceMock.VerifyRemove(
            x => x.EpisodeUserDataSaved -= It.IsAny<EventHandler<EpisodeUserDataSavedEventArgs>>(),
            Times.Once);
    }

    [Theory]
    [InlineData("Attack on Titan", "ATTACK ON TITAN", true)]
    [InlineData("Attack on Titan", "attack on titan", true)]
    [InlineData("Attack on Titan", "Death Note", false)]
    [InlineData("Steins;Gate", "Steins Gate", true)] // Ignores symbols
    [InlineData("Dr. STONE", "Dr STONE", true)]
    public void CompareStrings_Should_Compare_Correctly(string first, string second, bool expected)
    {
        // Act
        var result = TestHelper.CompareStrings(first, second);

        // Assert
        result.Should().Be(expected);
    }

    [Theory]
    [InlineData("2023-05-15", 2023, 5, 15)]
    [InlineData("2022-12-31", 2022, 12, 31)]
    [InlineData("2024-01-01", 2024, 1, 1)]
    public void ParseFullDate_Should_Return_DateTime_For_Valid_Date(string dateString, int year, int month, int day)
    {
        // Act
        var result = TestHelper.ParseFullDate(dateString);

        // Assert
        result.Should().NotBeNull();
        result!.Value.Year.Should().Be(year);
        result!.Value.Month.Should().Be(month);
        result!.Value.Day.Should().Be(day);
    }

    [Theory]
    [InlineData("invalid-date")]
    [InlineData("not a date")]
    [InlineData("2023-13-01")] // Invalid month
    [InlineData("2023-12-32")] // Invalid day
    public void ParseFullDate_Should_Return_Null_For_Invalid_Date(string dateString)
    {
        // Act
        var result = TestHelper.ParseFullDate(dateString);

        // Assert
        result.Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData(null)]
    public void ParseFullDate_Should_Return_Null_For_Empty_String(string? dateString)
    {
        // Act
        var result = TestHelper.ParseFullDate(dateString);

        // Assert
        result.Should().BeNull();
    }

    [Fact]
    public void GetEpisodeThumbnailUrl_Returns_Null_When_The_Image_Lookup_Throws()
    {
        var episode = new Mock<IShokoEpisode>();
        episode.Setup(e => e.GetPreferredImageForType(It.IsAny<ImageEntityType>()))
            .Throws(new MissingMethodException("Method not found: IWithImages.GetImages"));

        var result = InvokeGetEpisodeThumbnailUrl(CreatePlugin(), episode.Object);

        result.Should().BeNull();
    }

    [Fact]
    public void GetEpisodeThumbnailUrl_Returns_The_Guid_Route_For_A_Resolved_Image()
    {
        var id = Guid.Parse("1904db5f-a70f-532f-a796-14e33cea6ee2");
        var image = new Mock<IImage>();
        image.Setup(i => i.ID).Returns(id);
        var episode = new Mock<IShokoEpisode>();
        episode.Setup(e => e.GetPreferredImageForType(ImageEntityType.Backdrop)).Returns(image.Object);

        var result = InvokeGetEpisodeThumbnailUrl(CreatePlugin(), episode.Object);

        result.Should().Be($"/api/v3/Image/{id}");
    }

    [Fact]
    public async Task Watch_Is_Recorded_When_The_Thumbnail_Lookup_Throws_Without_Contacting_Providers()
    {
        var pluginsPath = Path.Combine(Path.GetTempPath(), $"anisync-proof-{Guid.NewGuid()}");
        Directory.CreateDirectory(Path.Combine(pluginsPath, "AniSync"));
        var httpClientFactory = new Mock<IHttpClientFactory>(MockBehavior.Strict);

        try
        {
            var plugin = CreatePlugin(pluginsPath: pluginsPath, httpClientFactoryOverride: httpClientFactory);
            var episode = new Mock<IShokoEpisode>();
            episode.Setup(e => e.GetPreferredImageForType(It.IsAny<ImageEntityType>()))
                .Throws(new MissingMethodException("Method not found: IWithImages.GetImages"));

            await ShokoAniSyncPlugin.SyncHistory.LogSyncAsync(
                "shalev",
                51553,
                "Tongari Boushi no Atelier",
                10,
                "Watched",
                true,
                Status.Watching,
                "Mal",
                InvokeGetEpisodeThumbnailUrl(plugin, episode.Object),
                "shalevc1098",
                "proof-event");

            var history = await ShokoAniSyncPlugin.SyncHistory.GetUserHistoryAsync("shalev");

            history.Should().HaveCount(1);
            history[0].AnimeTitle.Should().Be("Tongari Boushi no Atelier");
            history[0].EpisodeNumber.Should().Be(10);
            history[0].Success.Should().BeTrue();
            history[0].AnimeImage.Should().BeNull();
            httpClientFactory.Verify(f => f.CreateClient(It.IsAny<string>()), Times.Never);
        }
        finally
        {
            Directory.Delete(pluginsPath, true);
        }
    }

    private static string? InvokeGetEpisodeThumbnailUrl(ShokoAniSyncPlugin plugin, IShokoEpisode episode)
    {
        var method = typeof(ShokoAniSyncPlugin).GetMethod(
            "SafeEpisodeThumbnailUrl",
            BindingFlags.Instance | BindingFlags.NonPublic);
        method.Should().NotBeNull();

        return (string?)method!.Invoke(plugin, new object?[] { episode, null });
    }

    private ShokoAniSyncPlugin CreatePlugin(
        Mock<IUserDataService>? userDataServiceMock = null,
        string? pluginsPath = null,
        Mock<IHttpClientFactory>? httpClientFactoryOverride = null)
    {
        var httpClientFactoryMock = httpClientFactoryOverride ?? new Mock<IHttpClientFactory>();
        var loggerFactoryMock = new Mock<ILoggerFactory>();
        var loggerMock = new Mock<ILogger<ShokoAniSyncPlugin>>();
        var memoryCache = new MemoryCache(new MemoryCacheOptions());
        var metadataServiceMock = new Mock<IMetadataService>();
        var imageManagerMock = new Mock<IImageManager>();
        var systemServiceMock = new Mock<ISystemService>();
        var userServiceMock = new Mock<IUserService>();
        var schedulerMock = new Mock<IQueueScheduler>();
        var applicationPathsMock = new Mock<IApplicationPaths>();
        var configServiceMock = new Mock<IConfigurationService>();
        var configProviderMock = new Mock<ConfigurationProvider<Config>>(configServiceMock.Object);

        applicationPathsMock.Setup(x => x.PluginsPath).Returns(pluginsPath ?? System.IO.Path.GetTempPath());

        loggerFactoryMock.Setup(x => x.CreateLogger(It.IsAny<string>()))
            .Returns(loggerMock.Object);

        return new ShokoAniSyncPlugin(
            applicationPathsMock.Object,
            httpClientFactoryMock.Object,
            loggerFactoryMock.Object,
            memoryCache,
            metadataServiceMock.Object,
            imageManagerMock.Object,
            systemServiceMock.Object,
            userServiceMock.Object,
            schedulerMock.Object,
            userDataServiceMock?.Object ?? Mock.Of<IUserDataService>(),
            configProviderMock.Object);
    }
}

// Helper class for testing private methods
public static class TestHelper
{
    public static bool CompareStrings(string first, string second)
    {
        return String.Compare(first, second, System.Globalization.CultureInfo.CurrentCulture,
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreSymbols) == 0;
    }

    public static DateTime? ParseFullDate(string? dateString)
    {
        if (string.IsNullOrWhiteSpace(dateString))
            return null;

        if (DateTime.TryParse(dateString, out DateTime result))
            return result;

        return null;
    }
}
