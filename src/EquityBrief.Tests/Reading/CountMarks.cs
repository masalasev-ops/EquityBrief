using System.Text.RegularExpressions;

namespace EquityBrief.Tests.Reading;

// A page's counts as a reader reads them: the spans naming what each counts taken off and their words kept.
static class CountMarks
{
    public static string Off(string html) =>
        Regex.Replace(html, "<span data-count-of=\"[^\"]*\" data-count=\"\\d+\" data-count-(?:same|at=\"[^\"]*\")>(.*?)</span>", "$1", RegexOptions.Singleline);
}
