using System;
using FluentAssertions;
using Moq;
using AniSync.Helpers;
using Shoko.Abstractions.Metadata.Enums;
using Shoko.Abstractions.Metadata.Image;
using Shoko.Abstractions.Metadata.Services;
using Xunit;

namespace AniSync.Tests;

public class ImageUrlHelperTests
{
    // Taken from a live Shoko 6 database: the image whose resource ID is
    // "mvm2fhcHaZG7wYhy6Uqh7vHHemd.jpg" is stored under this GUID. It pins our derivation to the
    // one Shoko actually performs, so a change on either side shows up here.
    private const string KnownResourceID = "mvm2fhcHaZG7wYhy6Uqh7vHHemd.jpg";
    private const string KnownGuid = "1904db5f-a70f-532f-a796-14e33cea6ee2";

    private static IImageManager ImageManagerWith(int localID, Guid id)
    {
        var image = new Mock<IImage>();
        image.Setup(i => i.ID).Returns(id);

        var manager = new Mock<IImageManager>();
#pragma warning disable CS0618
        manager.Setup(m => m.GetImageByID(It.IsAny<int>(), It.IsAny<bool>())).Returns((IImage?)null);
        manager.Setup(m => m.GetImageByID(localID, It.IsAny<bool>())).Returns(image.Object);
#pragma warning restore CS0618
        return manager.Object;
    }

    private static IImageManager EmptyImageManager()
    {
        var manager = new Mock<IImageManager>();
#pragma warning disable CS0618
        manager.Setup(m => m.GetImageByID(It.IsAny<int>(), It.IsAny<bool>())).Returns((IImage?)null);
#pragma warning restore CS0618
        return manager.Object;
    }

    [Fact]
    public void ForSourceAndResource_derives_the_guid_shoko_stores()
    {
        ImageUrlHelper.ForSourceAndResource(DataSource.TMDB, KnownResourceID)
            .Should().Be($"/api/v3/Image/{KnownGuid}");
    }

    [Theory]
    [InlineData("https://image.tmdb.org/t/p/original/" + KnownResourceID)]
    [InlineData("https://image.tmdb.org/t/p/w500/" + KnownResourceID)]
    public void Migrate_maps_absolute_tmdb_urls_regardless_of_size(string url)
    {
        ImageUrlHelper.Migrate(url, EmptyImageManager())
            .Should().Be($"/api/v3/Image/{KnownGuid}");
    }

    [Fact]
    public void Migrate_treats_tmdb_svgs_as_the_pngs_shoko_converts_them_to()
    {
        ImageUrlHelper.Migrate("https://image.tmdb.org/t/p/original/logo.svg", EmptyImageManager())
            .Should().Be(ImageUrlHelper.ForSourceAndResource(DataSource.TMDB, "logo.png"));
    }

    [Fact]
    public void Migrate_resolves_the_retired_route_through_the_legacy_id()
    {
        var id = Guid.Parse("38e489d9-74bb-5deb-8733-81600d38fd9b");

        ImageUrlHelper.Migrate("/api/v3/Image/TMDB/Backdrop/60402", ImageManagerWith(60402, id))
            .Should().Be($"/api/v3/Image/{id}");
    }

    [Fact]
    public void Migrate_leaves_a_retired_route_alone_when_the_legacy_id_is_gone()
    {
        const string url = "/api/v3/Image/TMDB/Backdrop/60402";

        ImageUrlHelper.Migrate(url, EmptyImageManager()).Should().Be(url);
    }

    [Theory]
    [InlineData("/api/v3/Image/" + KnownGuid)]                  // already current
    [InlineData("/api/v3/Episode/162988/Images/Thumbnail")]     // a route that still exists
    [InlineData("/api/v3/Image/Remote/TMDB/" + KnownResourceID)] // resolved server-side
    [InlineData(null)]
    [InlineData("")]
    public void Migrate_passes_through_what_it_should_not_touch(string? url)
    {
        ImageUrlHelper.Migrate(url, EmptyImageManager()).Should().Be(url);
    }
}
