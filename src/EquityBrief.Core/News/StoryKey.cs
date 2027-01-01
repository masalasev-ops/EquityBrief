using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace EquityBrief.Core.News;

// What tells one story from another across the feeds and the tables that carry it: the first sixteen hex characters of a hash of
// its link, or of its title and its instant where the feed gave no link. The same story read by the night's count, by the morning's
// read and for an industry has one key, so a press on any of them is a press on all.
public static class StoryKey
{
    public static string Of(string link) => Hashed(link.Trim());

    public static string Of(string? link, string title, DateTimeOffset at) =>
        string.IsNullOrWhiteSpace(link) ? Hashed(title.Trim() + "|" + at.UtcDateTime.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)) : Of(link);

    static string Hashed(string said) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(said)))[..16];
}
