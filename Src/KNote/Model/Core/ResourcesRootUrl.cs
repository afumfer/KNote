using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace KNote.Model;

/// <summary>
/// The root URL of the resources of a repository (RepositoryRef.ResourcesContainerRootUrl) in the desktop app: the file:/// URL of
/// their root folder, unless the user writes another one. Not for the Server: there an empty URL is its own address.
/// </summary>
public static class ResourcesRootUrl
{
    /// <summary>
    /// The file URL of a folder, without a separator at the end (KNote adds the container to it), or empty if it is not a full path.
    /// Only the ASCII symbols are escaped, not the accents: the HTML editor (the engine of Internet Explorer) doesn't find a file whose
    /// URL has them escaped in UTF-8, as Uri.AbsoluteUri does.
    /// </summary>
    public static string FromFolder(string folder)
    {
        var path = (folder ?? "").Trim().Replace('\\', '/').TrimEnd('/');
        var isShare = path.StartsWith("//") && path.Length > 2;
        var isDrive = path.Length >= 2 && char.IsAsciiLetter(path[0]) && path[1] == ':' && (path.Length == 2 || path[2] == '/');
        if (!isShare && !isDrive)
            return "";

        var url = new StringBuilder(isShare ? "file:" : "file:///");
        foreach (var c in path)
        {
            if (c > 127 || char.IsAsciiLetterOrDigit(c) || "-._~/:".Contains(c))
                url.Append(c);
            else
                url.Append('%').Append(((int)c).ToString("X2", CultureInfo.InvariantCulture));
        }
        return url.ToString();
    }

    /// <summary>The URL given or, if it is empty, the one of the folder.</summary>
    public static string OrFromFolder(string url, string folder) => string.IsNullOrWhiteSpace(url) ? FromFolder(folder) : url.Trim();

    /// <summary>
    /// The URL when its folder changes: the one of the new folder if it was empty or the one of the old folder (also as KNote wrote it
    /// before, without escaping anything); one the user wrote is kept.
    /// </summary>
    public static string Follow(string url, string oldFolder, string newFolder)
    {
        var current = (url ?? "").Trim().TrimEnd('/');
        var unescaped = "file:///" + (oldFolder ?? "").Trim().Replace('\\', '/').TrimEnd('/');
        var followed = current.Length == 0 || new[] { FromFolder(oldFolder), unescaped }.Contains(current, StringComparer.OrdinalIgnoreCase);
        return followed ? FromFolder(newFolder) : url;
    }
}
