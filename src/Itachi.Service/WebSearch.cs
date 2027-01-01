using System.Net;
using System.Text.RegularExpressions;

namespace Itachi.Service;

/// <summary>General web search through DuckDuckGo's plain HTML page, which needs no key. Results are untrusted text.</summary>
public static class WebSearch
{
    static readonly Regex Link = new(@"<a[^>]*class=""result__a""[^>]*href=""(?<u>[^""]+)""[^>]*>(?<t>.*?)</a>", RegexOptions.Singleline);
    static readonly Regex Snip = new(@"class=""result__snippet""[^>]*>(?<s>.*?)</a>", RegexOptions.Singleline);
    static string Clean(string h) => WebUtility.HtmlDecode(Regex.Replace(h, "<[^>]+>", "")).Trim();

    /// <summary>The real address behind a DuckDuckGo redirect, or null when it is not a public page.</summary>
    static string? Unwrap(string href)
    {
        var m = Regex.Match(href, @"[?&]uddg=(?<u>[^&]+)"); var u = m.Success ? Uri.UnescapeDataString(m.Groups["u"].Value) : href.StartsWith("//") ? "https:" + href : href;
        return u.StartsWith("http://") || u.StartsWith("https://") ? u : null;
    }

    public static async Task<List<(string Title, string Url, string Snippet)>> Find(string q, int limit, CancellationToken c)
    {
        var html = await Web.Text($"https://html.duckduckgo.com/html/?q={Uri.EscapeDataString(q)}", 3_000_000, c);
        var links = Link.Matches(html); var snips = Snip.Matches(html); var found = new List<(string Title, string Url, string Snippet)>();
        for (var i = 0; i < links.Count && found.Count < limit; i++)
        {
            var u = Unwrap(links[i].Groups["u"].Value); if (u == null || found.Any(x => x.Url == u)) continue;
            found.Add((Clean(links[i].Groups["t"].Value), u, i < snips.Count ? Clean(snips[i].Groups["s"].Value) : ""));
        }
        return found;
    }
}
