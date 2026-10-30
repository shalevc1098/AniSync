using System;
using System.Globalization;
using Shoko.Abstractions.Metadata.Enums;
using Shoko.Abstractions.Metadata.Image;
using Shoko.Abstractions.Metadata.Services;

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
        public static string ForSourceAndResource(DataSource source, string resourceID)
            => $"/api/v3/Image/{IImageManager.GetIDForImageSourceAndResourceID(source, resourceID)}";

        /// <summary>
        /// Rewrites a stored image URL to the current scheme, or returns it unchanged when it is
        /// already current or cannot be mapped. <paramref name="imageManager"/> is only consulted
        /// for legacy integer IDs.
        /// </summary>
        public static string? Migrate(string? url, IImageManager imageManager)
        {
            if (string.IsNullOrWhiteSpace(url))
                return url;

            return TryMigrateTmdbUrl(url, out var fromTmdb) ? fromTmdb
                : TryMigrateLegacyRoute(url, imageManager, out var fromLegacy) ? fromLegacy
                : url;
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

            migrated = ForSourceAndResource(DataSource.TMDB, SafeTransformResourceID(path[slash..]));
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
