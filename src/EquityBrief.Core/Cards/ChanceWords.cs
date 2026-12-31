using System.Globalization;

namespace EquityBrief.Core.Cards;

// The chance that luck alone would have done as well, said one way on every page: "about 1 in 12, needs about 1 in 240". The
// stored chance and the odds it is held to are read, and neither is worked again.
// see: Every chance is drawn as about 1 in N beside the odds it needs
public static class ChanceWords
{
    public const string Unread = "not measured";

    // A chance rarer than this is said as rarer than it, since no test here tells one so rare from the next.
    public const int Rarest = 100_000;

    // The right end of the scale a chance is placed on, the left end being a certainty.
    const double ScaleEnd = 10_000;

    // The one in so many a result has to be as rare as.
    public static int Needed(double needs) => (int)Math.Round(1 / needs, MidpointRounding.AwayFromZero);

    // A level a test is read at, which is set and not measured.
    public static string Level(double level) => One(Needed(level));

    // A chance as one in so many, to the whole number. Read against the odds it needs it is never rounded up to them where it falls
    // short of them, so the words never say otherwise than the test did.
    public static string Odds(double chance, double? needs = null)
    {
        if (chance * Rarest < 1)
        {
            return "under " + One(Rarest);
        }

        var odds = (int)Math.Round(1 / chance, MidpointRounding.AwayFromZero);

        if (needs is { } held && !Meets(chance, held))
        {
            odds = Math.Min(odds, Needed(held) - 1);
        }

        return odds < 2 ? "more than " + One(2) : "about " + One(odds);
    }

    public static bool Meets(double chance, double needs) => chance <= needs;

    public static string Needs(double needs) => "needs about " + One(Needed(needs));

    public static string Said(double? chance, double needs) => (chance is { } read ? Odds(read, needs) : Unread) + ", " + Needs(needs);

    // The same inside a sentence.
    public static string Told(double? chance, double needs) => (chance is { } read ? Odds(read, needs) : Unread) + ", and it " + Needs(needs);

    // Where a chance stands on the scale every page draws, from a certainty at nought to one in ten thousand or rarer at one, each
    // tenfold the same length.
    public static double Place(double chance) => Math.Clamp(-Math.Log(Math.Max(chance, 1 / ScaleEnd), ScaleEnd), 0, 1);

    // So many of a count, which is no chance, as one in so many.
    public static string ShareOf(int part, int whole) => "about " + One((int)decimal.Round(decimal.Divide(whole, part), 0, MidpointRounding.AwayFromZero));

    static string One(int of) => "1 in " + of.ToString("#,0", CultureInfo.InvariantCulture);
}
