namespace EquityBrief.Core.Cloudflare;

// What the read-only copy of the site on Cloudflare Pages is called and where it lives, stated once for the read surface
// that writes it and the worker that checks and uploads it: the verb both are started with, the folder under the data root
// the copy is written into, the report on it written beside that folder and never inside it, the Cloudflare Pages project it
// is uploaded to, and the two settings in the secrets file the upload is gated on. Everything the copy is made by sits under
// a folder of this name in each project, apart from the read surface the operator runs.
// see: The read-only copy is published to Cloudflare Pages with no control and no part of the method, and its upload refuses a page that leaks one
public static class PublishedSite
{
    public const string Verb = "publish-site";

    // From 22.17 what the read surface's verb ends with where a file it wrote carries the method, each named in its lines,
    // which the worker reads as a refusal of the upload.
    public const int Leaked = 2;

    // From the operator's correction of 2026-11-26 what the verb ends with where a page of the copy stands apart from the app's,
    // each fault on a line opening as the line below does, which the worker reads as a refusal of the upload.
    // see: The read-only copy draws each page as the app draws it, and a link it does not hold keeps its element
    public const int Unlike = 3;

    public const string UnlikeLine = Verb + ": unlike the app: ";

    public const string Folder = "site";

    public const string ReportFile = "site-report.txt";

    // Beside the copy: what the check of the whole copy last written said of it, Passed or Refused.
    // see: A publish after a check draws into a whole copy only where that copy's own check passed, and a heading is worded as the copy words it
    public const string CheckFile = "site-check.txt";

    public const string Passed = "passed";

    public const string Refused = "refused";

    // The file in the copy the host reads its headers from, which is sent beside the deployment rather than as a page.
    public const string HeadersFile = "_headers";

    // The project the copy is uploaded to, and the operator's other site, which no upload ever names.
    public const string Project = "equitybrief";

    public const string NeverProject = "premarketdesk";

    // The branch a deployment is made on, which is the project's production branch.
    public const string Branch = "main";

    public const string TokenKey = "EquityBrief:Providers:CloudFlare:API_TOKEN";

    public const string AccountKey = "EquityBrief:Providers:CloudFlare:ACCOUNT_ID";

    // The flag that uploads the copy once its check finds nothing to refuse; without it the verb writes the copy and its
    // report and sends nothing.
    public const string Upload = "--upload";

    // The flag that draws Reached today alone into the copy a whole publish wrote, after each of the session's checks.
    // see: The read-only copy holds Reached today and is published again after each check, the one page of it drawing a live quote
    public const string ReachedOnly = "--reached";

    // What every page of the copy names itself, so it is never taken for the read surface the operator runs.
    public const string Name = "EquityBrief, read-only copy";

    // The read surface's last line, naming the night the copy holds, which the worker reads back for the upload's record.
    public static string NightLine(DateOnly night, int screens) =>
        FormattableString.Invariant($"{Verb}: night {night:yyyy-MM-dd}, {screens} screens held");

    public static DateOnly? NightOf(IEnumerable<string> lines) =>
        lines.Select(line => System.Text.RegularExpressions.Regex.Match(line, $@"^{Verb}: night (?<night>\d{{4}}-\d{{2}}-\d{{2}}), \d+ screens held$"))
            .Where(match => match.Success)
            .Select(match => (DateOnly?)DateOnly.ParseExact(match.Groups["night"].Value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture))
            .LastOrDefault();
}
