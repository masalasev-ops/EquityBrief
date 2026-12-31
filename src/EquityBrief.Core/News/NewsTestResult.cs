namespace EquityBrief.Core.News;

// What one reading of the marked stories came to, beside the lines the pages drew of the same stories before the question asked whose
// news each is: how many lines were drawn, how many of them were about another company or said what their story does not, how many of
// a company's own stories were left out, and how much real bad news no line and no hold told of.
// see: A change of the news question or its model goes live only after the marked stories are read again
public sealed record NewsTestResult(
    DateTimeOffset ReadAt,
    int Random,
    int Marked,
    int ShownBefore,
    int ShownNow,
    int CompanyBefore,
    int CompanyNow,
    int LabelBefore,
    int LabelNow,
    int LeftOut,
    int BadNews,
    int MissedBefore,
    int MissedNow,
    int NewlyMissed,
    int NotAnswered)
{
    // The aim: at most one line in twenty wrong, and no real bad news missed that was caught before.
    public const int OneIn = 20;

    public int WrongBefore => CompanyBefore + LabelBefore;

    public int WrongNow => CompanyNow + LabelNow;

    public bool FewEnoughWrong => WrongNow * OneIn <= ShownNow;

    public bool InsideTheAim => FewEnoughWrong && NewlyMissed == 0;
}
