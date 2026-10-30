/**
 * Builds the URL an <img> loads a Shoko image from.
 *
 * Only server-relative paths get the caller's API key appended: some image routes require auth,
 * but history entries can still hold an absolute provider URL, and appending the key to one of
 * those would hand it to a third party.
 */
export const imageUrl = (path: string | null, apiKey: string) => {
    if (!path) return null;
    if (!path.startsWith("/")) return path;
    return `${path}${path.includes("?") ? "&" : "?"}apikey=${encodeURIComponent(apiKey)}`;
};
