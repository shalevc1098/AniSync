using System;
using FluentAssertions;
using Moq;
using AniSync.Helpers;
using Shoko.Abstractions.Metadata;
using Shoko.Abstractions.Metadata.Image;
using Shoko.Abstractions.Metadata.Image.Options;
using Shoko.Abstractions.Metadata.Services;
using Xunit;

namespace AniSync.Tests;

public class ImageUrlHelperTests
{
    // Taken from a live Shoko 6 database: the image whose resource ID is
    // "mvm2fhcHaZG7wYhy6Uqh7vHHemd.jpg" is stored under this GUID. It pins our derivation to the
    // one Shoko actually performs, so a change on either side shows up here.
    private const string KnownResourceID = "mvm2fhcHaZG7wYhy6Uqh7vHHemd.jpg";
    private const string KnownGuid = "fd416cf0-2457-528a-a46e-ed0e261b52bf";
    private const string RetiredGuid = "1904db5f-a70f-532f-a796-14e33cea6ee2";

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
        ImageUrlHelper.ForSourceAndResource(MetadataSource.TMDB, KnownResourceID)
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
            .Should().Be(ImageUrlHelper.ForSourceAndResource(MetadataSource.TMDB, "logo.png"));
    }

    [Fact]
    public void Migrate_resolves_the_retired_route_through_the_legacy_id()
    {
        var id = Guid.Parse("38e489d9-74bb-5deb-8733-81600d38fd9b");

        ImageUrlHelper.Migrate("/api/v3/Image/TMDB/Backdrop/60402", ImageManagerWith(60402, id))
            .Should().Be($"/api/v3/Image/{id}");
    }

    [Fact]
    public void Migrate_maps_a_guid_hashed_from_the_old_source_spelling()
    {
        var image = new Mock<IImage>();
        image.Setup(i => i.ID).Returns(Guid.Parse(KnownGuid));
        image.Setup(i => i.Source).Returns(MetadataSource.TMDB);
        image.Setup(i => i.ResourceID).Returns(KnownResourceID);

        var manager = new Mock<IImageManager>();
        manager.Setup(m => m.GetAllImages(It.IsAny<ImageFilteringOptions?>())).Returns([image.Object]);

        ImageUrlHelper.Migrate($"/api/v3/Image/{RetiredGuid}", manager.Object)
            .Should().Be($"/api/v3/Image/{KnownGuid}");
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void Resolves_only_images_shoko_can_serve(bool isAvailable, bool expected)
    {
        var image = new Mock<IImage>();
        image.Setup(i => i.IsAvailable).Returns(isAvailable);
        var manager = new Mock<IImageManager>();
        manager.Setup(m => m.GetImageByID(Guid.Parse(KnownGuid), It.IsAny<bool>())).Returns(image.Object);

        ImageUrlHelper.Resolves($"/api/v3/Image/{KnownGuid}", manager.Object).Should().Be(expected);
        ImageUrlHelper.Resolves("/api/v3/Image/TMDB/Backdrop/60402", manager.Object).Should().BeFalse();
    }

    [Fact]
    public void Migrate_leaves_an_unknown_guid_alone()
    {
        const string url = "/api/v3/Image/" + RetiredGuid;

        ImageUrlHelper.Migrate(url, EmptyImageManager()).Should().Be(url);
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
