using System;
using System.Collections.Generic;
using System.Globalization;
using Shoko.Abstractions.Metadata;
using Shoko.Abstractions.Metadata.Image;
using Shoko.Abstractions.Metadata.Services;
using Shoko.Abstractions.Utilities;

namespace AniSync.Helpers
{
    /// <summary>
    /// Builds and repairs Shoko image URLs.
    ///
    /// Shoko 6 dropped the old <c>/api/v3/Image/{source}/{type}/{intID}</c> route in favour of
    /// <c>/api/v3/Image/{guid}</c>. The GUID is derived deterministically from the image's source
    /// and resource ID, so a URL stored under an older scheme can be rewritten rather than
    /// re-resolved -- the same approach Shoko's own database migration takes: derive where the
    /// resource ID is known, and fall back to the legacy integer ID, which survives as
    /// <see cref="IImage.LocalID"/> for exactly this purpose.
    /// </summary>
    public static class ImageUrlHelper
    {
        /// <summary>Builds the URL the frontend fetches an image from.</summary>
        public static string ForImage(IImage image)
            => $"/api/v3/Image/{image.ID}";

        /// <summary>
        /// Builds an image URL from a source and remote resource ID, deriving the same GUID Shoko
        /// would. Useful when only the remote identifier is known, e.g. an absolute provider URL.
        /// </summary>
        public static string ForSourceAndResource(MetadataSource source, string resourceID)
            => $"/api/v3/Image/{IImageManager.GetIDForImageSourceAndResourceID(source, resourceID)}";

        /// <summary>
        /// Rewrites a stored image URL to the current scheme, or returns it unchanged when it is
        /// already current or cannot be mapped.
        /// </summary>
        public static string? Migrate(string? url, IImageManager imageManager)
            => Migrate(url, imageManager, RetiredIDMap(imageManager));

        /// <inheritdoc cref="Migrate(string?, IImageManager)"/>
        /// <param name="retiredIDs">Shared across calls so the image table is only walked once.</param>
        public static string? Migrate(string? url, IImageManager imageManager, Lazy<IReadOnlyDictionary<Guid, Guid>> retiredIDs)
        {
            if (string.IsNullOrWhiteSpace(url))
                return url;

            return TryMigrateTmdbUrl(url, out var fromTmdb) ? fromTmdb
                : TryMigrateLegacyRoute(url, imageManager, out var fromLegacy) ? fromLegacy
                : TryMigrateRetiredID(url, imageManager, retiredIDs, out var fromRetired) ? fromRetired
                : url;
        }

        /// <summary>
        /// Maps every image's ID as hashed from the old <c>DataSource</c> enum spelling to its
        /// current ID, mirroring Shoko's own image identity migration.
        /// </summary>
        public static Lazy<IReadOnlyDictionary<Guid, Guid>> RetiredIDMap(IImageManager imageManager)
            => new(() =>
            {
                var map = new Dictionary<Guid, Guid>();
                foreach (var image in imageManager.GetAllImages())
                {
                    if (OldSourceSpellings.TryGetValue(image.Source.Value, out var oldName))
                        map.TryAdd(GetRetiredID(oldName, image.ResourceID), image.ID);
                }
                return map;
            });

        private static Guid GetRetiredID(string oldSourceName, string resourceID)
            => UuidUtility.GetV5($"ImageSource={oldSourceName},ResourceID={resourceID}", IImageManager.ImageIdentifierNamespace);

        private static readonly IReadOnlyDictionary<string, string> OldSourceSpellings = new Dictionary<string, string>
        {
            ["anidb"] = "AniDB",
            ["tmdb"] = "TMDB",
            ["tvdb"] = "TvDB",
            ["anilist"] = "AniList",
            ["animeshon"] = "Animeshon",
            ["kitsu"] = "Kitsu",
            ["mal"] = "MAL",
            ["fanart-tv"] = "FanartTV",
            ["imdb"] = "IMDB",
            ["omdb"] = "OMDB",
            ["trakt"] = "TraktTv",
            ["tpdb"] = "TPDB",
            ["mediux"] = "MediUX",
            ["simkl"] = "SimKL",
            ["plugin"] = "Plugin",
            ["generated"] = "LocallyGenerated",
            ["user"] = "User",
            ["shoko"] = "Shoko",
        };

        /// <summary>Whether the URL is on the GUID route and Shoko can still serve that image.</summary>
        public static bool Resolves(string? url, IImageManager imageManager)
            => TryParseImageID(url, out var id) && imageManager.GetImageByID(id) is { IsAvailable: true };

        private static bool TryParseImageID(string? url, out Guid id)
        {
            id = Guid.Empty;
            const string prefix = "/api/v3/Image/";
            return url is not null
                && url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                && Guid.TryParse(url[prefix.Length..], out id);
        }

        /// <summary>
        /// Maps a GUID URL that no longer resolves onto the image whose retired ID it carries.
        /// </summary>
        private static bool TryMigrateRetiredID(string url, IImageManager imageManager, Lazy<IReadOnlyDictionary<Guid, Guid>> retiredIDs, out string? migrated)
        {
            migrated = null;
            if (!TryParseImageID(url, out var id) || imageManager.GetImageByID(id) is not null || !retiredIDs.Value.TryGetValue(id, out var currentID))
                return false;

            migrated = $"/api/v3/Image/{currentID}";
            return true;
        }

        /// <summary>
        /// Maps an absolute TMDB URL (<c>https://image.tmdb.org/t/p/{size}/{file}</c>) onto the
        /// GUID route. The file name is the remote resource ID, so the GUID follows from it.
        /// </summary>
        private static bool TryMigrateTmdbUrl(string url, out string? migrated)
        {
            migrated = null;
            if (!url.StartsWith("https://image.tmdb.org/t/p/", StringComparison.OrdinalIgnoreCase))
                return false;

            // Strip the host and the size segment ("original", "w500", ...), keeping the file path
            // TMDB itself reports, which is what Shoko stores as the resource ID.
            var path = url["https://image.tmdb.org/t/p/".Length..];
            var slash = path.IndexOf('/');
            if (slash < 0 || slash == path.Length - 1)
                return false;

            migrated = ForSourceAndResource(MetadataSource.TMDB, SafeTransformResourceID(path[slash..]));
            return true;
        }

        /// <summary>
        /// Maps the retired <c>/api/v3/Image/{source}/{type}/{intID}</c> route by looking the image
        /// up through its legacy integer ID.
        /// </summary>
        private static bool TryMigrateLegacyRoute(string url, IImageManager imageManager, out string? migrated)
        {
            migrated = null;
            const string prefix = "/api/v3/Image/";
            if (!url.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return false;

            var segments = url[prefix.Length..].Split('/');
            if (segments.Length != 3 || !int.TryParse(segments[2], NumberStyles.None, CultureInfo.InvariantCulture, out var localID))
                return false;

#pragma warning disable CS0618 // The legacy ID lookup is the only way back from these URLs.
            var image = imageManager.GetImageByID(localID);
#pragma warning restore CS0618
            if (image is null)
                return false;

            migrated = ForImage(image);
            return true;
        }

        /// <summary>
        /// Mirrors Shoko's own transform of a TMDB file path into a resource ID: drop the leading
        /// slash, and treat SVGs as the PNGs they get converted to on download.
        /// </summary>
        private static string SafeTransformResourceID(string filePath)
            => filePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)
                ? filePath[1..^4] + ".png"
                : filePath[1..];
    }
}
