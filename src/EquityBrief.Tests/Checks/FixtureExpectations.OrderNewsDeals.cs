using System.Text.RegularExpressions;

using EquityBrief.Core.OrderNews;
using EquityBrief.Core.Paper;
using EquityBrief.Core.Releases;
using EquityBrief.Data;
using EquityBrief.Tests.Harness;
using EquityBrief.Web.App;
using EquityBrief.Worker.OrderNews;

using Microsoft.Data.Sqlite;

using Xunit;

namespace EquityBrief.Tests.Checks;

// The stop on a company being bought out: what one filing says of its own company, worked by hand from the words of each kind of deal
// a made-up filer could report; how long a deal stands; and the mornings of the constructed store over companies that agreed to be
// bought, bought another, ended a deal or filed no paper of one.
// see: A company that has agreed to be bought out is bought by no order while the deal stands
public partial class FixtureExpectations
{
    static readonly string[] HarwickNames = ["HARWICK TOOLS, INC."];

    // A report of 6 October 2026 of a deal signed the day before, which names both sides and says nothing yet of which is bought.
    const string HarwickEnters = """On October 5, 2026, Harwick Tools, Inc., a Delaware corporation (the "Company"), entered into an Agreement and Plan of Merger (the "Merger Agreement") with Onward Holdco LLC ("Parent") and Onward Merger Sub LLC, a wholly owned subsidiary of Parent ("Merger Sub"). """;

    static BuyoutRead ReportOf(string words, params string[] items) => BuyoutRule.Of(words, items, HarwickNames, OnDay("6 Oct 2026"));

    [Theory]
    [InlineData("Pursuant to the Merger Agreement, Merger Sub will merge with and into the Company, with the Company surviving the Merger as a wholly owned subsidiary of Parent.")]
    [InlineData("At the effective time of the Merger, each share of common stock, par value $0.01 per share, of the Company issued and outstanding immediately before it will be converted into the right to receive $31.50 in cash, without interest.")]
    [InlineData("At the effective time of the Merger, each share of common stock of the Company will be converted into the right to receive 0.425 of a share of common stock of Parent.")]
    [InlineData("Under the Merger Agreement, the Company will merge with and into Onward Bancorp, with Onward Bancorp as the surviving corporation.")]
    [InlineData("Merger Sub will commence a tender offer to purchase all of the outstanding shares of common stock of the Company at a price of $31.50 per share in cash.")]
    [InlineData("Onward Holdco LLC will acquire the entire issued and to be issued ordinary share capital of the Company by means of a scheme of arrangement.")]
    [InlineData("Upon completion of the transaction, holders of common stock of the Company will receive $31.50 in cash for each share they own.")]
    [InlineData("(i) Harwick Realty LLC, a wholly owned subsidiary of the Company, will sell its land to Farrow Capital LLC and (ii) Merger Sub will merge with and into the Company.")]
    [InlineData("(i) Farrow Works LLC will merge with and into Dunmore Works LLC and (ii) Onward Merger Sub LLC, a Delaware company, will merge with and into the Company.")]
    [InlineData("""(i) Merger Sub will merge with and into the Company, with the Company surviving such merger (the "Surviving Entity"), (ii) immediately following such merger, the Surviving Entity will merge with and into Onward Bancorp, and (iii) Onward Realty LLC will merge with and into Harwick Realty LLC, a wholly owned subsidiary of the Company.""")]
    public void AFilingSaysItsCompanyIsBeingBoughtOutByEachWayADealIsWordedAndRestsOnThatSentence(string sentence)
    {
        var read = ReportOf(HarwickEnters + sentence, "1.01", "9.01");

        Assert.Equal(new BuyoutRead(BuyoutWord.Agreed, sentence.Replace("the Company", "the company", StringComparison.Ordinal)), read);

        // What could end the deal is no end of it, and the agreement's own sentence alone says neither side is bought.
        Assert.Equal(read, ReportOf(HarwickEnters + sentence + " The Merger Agreement may be terminated by either party if the Merger is not completed by June 30, 2027.", "1.01", "9.01"));
        Assert.Equal(BuyoutWord.Nothing, ReportOf(HarwickEnters, "1.01", "9.01").Word);
    }

    // What the company or a subsidiary of its own buys on the way, its bank going into its buyer's, what becomes of its buyer's own
    // form and a state's name in short take nothing from it.
    [Theory]
    [InlineData("Merger Sub will then merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Parent.", "Harwick Operating LLC, a wholly owned subsidiary of the Company, will first merge with and into Farrow Industries LLC. Merger Sub will then merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Parent.")]
    [InlineData("Onward Holdco LLC will acquire all of the outstanding shares of common stock of the Company.", "Onward Holdco LLC will acquire all of the outstanding shares of common stock of the Company. Each share of common stock of the Company will be converted into the right to receive $31.50 in cash. Before then Farrow Industries LLC will become a wholly owned subsidiary of the Company.")]
    [InlineData("The Company will merge with and into Onward Bancorp, with Onward Bancorp as the surviving corporation.", "The Company will merge with and into Onward Bancorp, with Onward Bancorp as the surviving corporation. The holding company structure of Onward Bancorp will not change.")]
    [InlineData("Onward Holdco LLC will acquire all of the outstanding shares of common stock of the Company.", "Onward Holdco LLC will acquire all of the outstanding shares of common stock of the Company. The holding company structure of Onward Holdco LLC will not change.")]
    [InlineData("Merger Sub, a US Delaware company, will merge with and into the Company.", "Merger Sub, a U.S. Delaware company, will merge with and into the Company.")]
    [InlineData("Merger Sub will then merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Parent.", "The Company will merge with and into HTI Delaware LLC, a wholly owned subsidiary of the Company. Merger Sub will then merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Parent.")]
    [InlineData("Each share of common stock of the Company will be converted into the right to receive $31.50 in cash.", "Each share of common stock of the Company will be converted into the right to receive $31.50 in cash. Following the Merger, Harwick State Bank, a wholly owned subsidiary of the Company, will merge with and into Onward State Bank.")]
    [InlineData("Each share of common stock of the Company will be converted into the right to receive 0.425 of a share of common stock of Parent.", "Each share of common stock of the Company will be converted into the right to receive 0.425 of a share of common stock of Parent. Before then a subsidiary of the Company will acquire Farrow Works.")]
    [InlineData("Each share of common stock of the Company will be converted into the right to receive 0.425 of a share of common stock of Parent.", "Each share of common stock of the Company will be converted into the right to receive 0.425 of a share of common stock of Parent. Before then the Company will acquire Farrow's interest in a mill they share.")]
    [InlineData("Each share of common stock of the Company will be converted into the right to receive 0.425 of a share of common stock of Parent.", "Each share of common stock of the Company will be converted into the right to receive 0.425 of a share of common stock of Parent. Before then the Company will acquire control of a mill it leases.")]
    [InlineData("Onward Holdco LLC will acquire all of the outstanding shares of common stock of the Company.", "Onward Holdco LLC will acquire all of the outstanding shares of common stock of the Company. Before then the Company will acquire Farrow Works from its founder.")]
    public void AFilingOfABuyoutThatTellsOfMoreBesideItIsABuyoutStill(string rests, string words) =>
        Assert.Equal(new BuyoutRead(BuyoutWord.Agreed, rests.Replace("The Company", "the company", StringComparison.Ordinal).Replace("the Company", "the company", StringComparison.Ordinal)), ReportOf(HarwickEnters + words, "1.01", "9.01"));

    [Theory]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into an Agreement and Plan of Merger with Farrow Industries LLC. Farrow Industries LLC will merge with and into the Company, with the Company as the surviving corporation.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Harwick Acquisition LLC, a wholly owned subsidiary of the Company, will merge with and into the Company.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. A wholly owned subsidiary of the Company will merge with and into Farrow Industries LLC.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Harwick Merger Sub LLC will merge with and into Farrow Industries LLC, which will then be wholly owned by the Company.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Each share of common stock of Farrow will be converted into the right to receive 0.5 of a share of common stock of the Company. Farrow will become a wholly owned subsidiary of the Company.""")]
    [InlineData(BuyoutWord.Buyer, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") told of its plans. Harwick Purchaser LLC, a wholly owned subsidiary of the Company, will commence a tender offer to purchase all of the outstanding shares of common stock of Farrow Industries, Inc.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Farrow will become a wholly owned subsidiary of the Company. To pay for it Farrow Capital LLC will purchase shares of common stock of the Company.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Farrow will become a wholly owned subsidiary of the Company. Each share of Class B common stock of the Company will be converted into the right to receive one share of its Class A common stock.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Parent") signed a merger agreement with Farrow Industries, Inc. (the "Company"). Each share of Class B common stock of Parent will be converted into the right to receive one share of its Class A common stock.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. The Company will merge with and into HTI Delaware LLC, a wholly owned subsidiary of the Company.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc., a New York corporation (the "Company"), and its wholly owned subsidiary, Harwick Delaware LLC ("Harwick Delaware"), signed a merger agreement. The Company will merge with and into Harwick Delaware, with Harwick Delaware as the surviving corporation. Each share of common stock of the Company will be converted into one share of common stock of Harwick Delaware.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") adopted a rights plan. Holders of common stock of the Company will receive one right for each share of common stock of the Company, to be used where another makes a tender offer for it.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") made its staff a cash offer. Each option to buy a share of common stock of the Company will be converted into the right to receive $4.00 in cash.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") sold warrants. In the event of a merger, each share of common stock of the Company will be converted into the right to receive what every other share of it receives.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Each share of common stock of the Company will be converted into one share of common stock of the surviving corporation.""")]
    [InlineData(BuyoutWord.Nothing, "5.01", """On October 5, 2026, the Farrow Family Trust bought 51% of the common stock of Harwick Tools, Inc. (the "Company").""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into an Agreement and Plan of Merger with Farrow Industries LLC ("Farrow") and Harwick Merger Sub LLC, a wholly owned subsidiary of the Company ("Merger Sub"). Merger Sub will merge with and into Farrow, with Farrow surviving the Merger as a wholly owned subsidiary of the Company. Each share of common stock of Farrow will be converted into the right to receive $12.00 in cash.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Farrow Industries, Inc. (the "Company") entered into an Agreement and Plan of Merger with Harwick Tools, Inc. ("Parent") and Harwick Merger Sub LLC, a wholly owned subsidiary of Parent ("Merger Sub"). Merger Sub will merge with and into the Company, with the Company surviving the Merger as a wholly owned subsidiary of Parent.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into an Agreement and Plan of Merger with Harwick Holdings, Inc. to carry out a holding company reorganization under Section 251(g) of the Delaware General Corporation Law. Each share of common stock of the Company will be converted into one share of common stock of Harwick Holdings, Inc.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc., a New York corporation (the "Company"), and its wholly owned subsidiary, Harwick Delaware LLC ("Harwick Delaware"), entered into an Agreement and Plan of Merger. The Company will merge with and into Harwick Delaware, with Harwick Delaware as the surviving corporation.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") commenced a tender offer to purchase all of its outstanding Notes, secured by the stock of the subsidiaries of the Company.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a Credit Agreement with its lenders. The Company will not merge with any other person, nor permit any other person to merge with and into the Company as a subsidiary of such person, except under a merger agreement the lenders allow.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a securities purchase agreement with Farrow Capital LLC. On that day each ten shares of common stock of the Company were converted into one share of common stock of the Company in a reverse split.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a purchase agreement with Onward Holdco LLC. Onward Holdco LLC will acquire the Company's marine division for $40.0 million in cash. The Company will purchase 2,000,000 shares of its common stock from Farrow Capital LLC.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") and Farrow Capital LLC entered into a purchase agreement with the underwriters. Under the agreement the underwriters have an option to purchase all of the remaining shares of common stock of the Company.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Farrow Industries, Inc. (the "Company") entered into an Agreement and Plan of Merger with Onward Holdco LLC ("Parent") and Onward Merger Sub LLC. Onward Merger Sub LLC will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Parent. Harwick Tools, Inc. owns 4% of the Company's common stock.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a lease of an office in Dayton.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Parent") and Onward Merger Sub LLC signed a merger agreement with Harwick Works Trust (the "Company"). The Company will merge with and into Onward Merger Sub LLC, with Onward Merger Sub LLC as the surviving entity.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a definitive agreement with Farrow Capital LLC. Farrow Capital LLC agreed not to acquire securities of the Company where it would then hold more than 29.9% of them.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement with Dunmore Bancorp, Inc. Dunmore Bancorp will merge with and into the Company, and Dunmore Bank, will be merged with and into HNB.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement with Farrow Industries, Inc. ("Farrow"). Farrow will merge with and into the Merger Subsidiary, with Farrow surviving the merger (the "first merger") and then merging with and into the Company.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement with Farrow Industries, Inc. ("Farrow"). (i) Merger Sub will merge with and into Farrow, with Farrow as the surviving corporation and a wholly owned subsidiary of the Company, and (ii) immediately following it, the surviving corporation will merge with and into Dunmore LLC.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Merger Sub will merge with and into the Company, with the Company as the surviving corporation. HARWICK TOOLS, INC. TO ACQUIRE FARROW INDUSTRIES.""")]
    [InlineData(BuyoutWord.Buyer, "2.01,3.03", """On October 5, 2026, Harwick Tools, Inc. (the "Company") completed what its Agreement and Plan of Merger set out. Merger Sub merged with and into Farrow, with Farrow surviving as a wholly owned subsidiary of the Company.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company"), Dunmore, Inc. ("Parent" or "DSub"), a Delaware corporation and wholly owned subsidiary of the Company, and Farrow Industries, Inc. ("Farrow") signed a merger agreement. Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of Parent. Each share of common stock of the Company will be converted into the right to receive one share of its Class A common stock.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company"), Dunmore, Inc. ("Parent" or "DSub"), a Delaware corporation and wholly owned subsidiary of the Company, and Farrow Industries, Inc. ("Farrow") signed a merger agreement. Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of DSub. Each share of common stock of the Company will be converted into the right to receive one share of its Class A common stock.""")]
    [InlineData(BuyoutWord.Buyer, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick"), Harwick Operating LLC, a wholly owned subsidiary of Harwick, and Farrow Industries, Inc. ("Farrow") signed a merger agreement. Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of Harwick Operating LLC. Each share of common stock of Harwick will be converted into the right to receive one share of its Class A common stock.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick") signed a merger agreement. Harwick will merge with and into Harwick Delaware LLC.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. The Company will merge with and into its wholly-owned bank subsidiary, Dunmore Bank.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. The Company will merge with and into a newly formed, wholly owned subsidiary of the Company.""")]
    [InlineData(BuyoutWord.OwnChange, "1.01", """On October 5, 2026, Harwick Tools, Inc., a New York corporation (the "Company"), and its wholly owned subsidiary, Harwick Delaware LLC ("HD"), signed a merger agreement. The Company will merge with and into HD.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement for its banks. Dunmore Bank, a subsidiary of Farrow, will merge with and into the Company's banking subsidiary.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a definitive agreement to part with its marine business. Holders of common stock of the Company will receive one share of Farrow for each share they own and need take no action.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a definitive agreement to part with its marine business. In the spin-off, holders of common stock of the Company will receive one share of Farrow for each share they own.""")]
    [InlineData(BuyoutWord.Nothing, "8.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a definitive agreement to part with its marine business. On the day of the distribution, holders of common stock of the Company will receive one share of Farrow for each share they own.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick") signed a merger agreement for a part of itself. Each share of common stock of Harwick Realty LLC will be converted into the right to receive $5.00 in cash.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick") signed a merger agreement for a part of itself. Each share of common stock of Harwick State Bank will be converted into the right to receive $5.00 in cash.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick") signed a merger agreement for Harwick Marine Holdings LLC ("Harwick Marine"), a part of itself. Each share of common stock of Harwick Marine will be converted into the right to receive $5.00 in cash.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Farrow Capital LLC and Harwick Holdings LLC, a part of Harwick Tools, Inc. (the "Company"), signed a purchase agreement. Onward Holdco LLC will acquire the Company Interests from Farrow Capital LLC.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement for a part of itself. Of all classes of shares of common stock of the Company those of Class B can be converted into Class A.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick") signed a merger agreement for a part of itself. Each Harwick stock unit will be converted into the right to receive $5.00 in cash.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick") signed a merger agreement for a part of itself. Each Harwick time-based award over shares of common stock of Harwick will be converted into the right to receive $5.00 in cash.""")]
    [InlineData(BuyoutWord.Nothing, "1.01", """On October 5, 2026, Harwick Tools, Inc. ("Harwick") signed a merger agreement for a part of itself. Farrow awards become ones of Harwick (each, a "Harwick stock award"), to be exchanged for cash.""")]
    public void AFilingOfACompanyThatBuysAnotherChangesItsOwnFormOrTellsOfNoSaleOfItselfIsNoBuyout(BuyoutWord word, string items, string words) =>
        Assert.Equal(new BuyoutRead(word), ReportOf(words, items.Split(',')));

    // The company forms a parent of its own and comes under it. Alone there it has changed its form and nothing more. Where that
    // parent is then taken over, so is the company; and another company that comes under it too joins the two where the other's
    // holders take shares alone, and is bought by the company where they are paid.
    const string HarwickFormsAParent = """On October 5, 2026, Harwick Tools, Inc. (the "Company"), New Harwick Holdco, Inc. (the "Holding Company"), a newly formed Delaware corporation and wholly owned subsidiary of the Company, """;

    [Theory]
    [InlineData(BuyoutWord.OwnChange, null, "and its lenders signed a merger agreement. A newly formed subsidiary of the Holding Company will merge with and into the Company, with the Company as the surviving corporation. The Company will then continue as a wholly owned subsidiary of the Holding Company.")]
    [InlineData(BuyoutWord.OwnChange, null, "and its lenders signed a merger agreement. Merger Sub will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of New Harwick Holdco.")]
    [InlineData(BuyoutWord.OwnChange, null, "and its lenders signed a merger agreement. A newly formed subsidiary of the Holding Company will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of the Holding Company. Farrow Holding Company will merge with and into Dunmore LLC.")]
    [InlineData(BuyoutWord.Agreed, "the company will then merge with and into Onward Merger Sub LLC, with Onward Merger Sub LLC as the surviving entity.", "and Onward Merger Sub LLC, a wholly owned subsidiary of Onward Holdings LLC, entered into an Agreement and Plan of Merger. A newly formed subsidiary of the Holding Company will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of the Holding Company. New Harwick Holdco will then merge with and into Onward Merger Sub LLC, with Onward Merger Sub LLC as the surviving entity.")]
    [InlineData(BuyoutWord.Agreed, "Onward Merger Sub LLC will then merge with and into the company, with the company surviving as a wholly owned subsidiary of Onward Holdings LLC.", "and Onward Merger Sub LLC, a wholly owned subsidiary of Onward Holdings LLC, entered into an Agreement and Plan of Merger. The Company will become a wholly owned subsidiary of New Harwick Holdco. Onward Merger Sub LLC will then merge with and into New Harwick Holdco, with New Harwick Holdco surviving as a wholly owned subsidiary of Onward Holdings LLC.")]
    [InlineData(BuyoutWord.Agreed, "Farrow Merger Sub LLC will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of New Harwick Holdco.", """and Farrow Industries, Inc. ("Farrow") entered into an Agreement and Plan of Merger. A newly formed subsidiary of New Harwick Holdco will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of New Harwick Holdco. Farrow Merger Sub LLC will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of New Harwick Holdco. Each share of common stock of Farrow will be converted into the right to receive 0.8 of a share of common stock of New Harwick Holdco.""")]
    [InlineData(BuyoutWord.Agreed, "Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of the Holding Company.", """and Farrow Industries, Inc. ("Farrow") entered into an Agreement and Plan of Merger. The Company will become a direct, wholly owned subsidiary of the Holding Company. Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of the Holding Company.""")]
    [InlineData(BuyoutWord.Agreed, "A newly formed subsidiary of New Harwick Holdco will merge with and into Farrow, with Farrow as the surviving corporation.", """and Farrow Industries, Inc. ("Farrow") entered into an Agreement and Plan of Merger. The Company and Farrow will each become a wholly owned subsidiary of New Harwick Holdco. A newly formed subsidiary of New Harwick Holdco will merge with and into Farrow, with Farrow as the surviving corporation.""")]
    [InlineData(BuyoutWord.Agreed, "Merger Sub will merge with and into Farrow, which will then be wholly owned by New Harwick Holdco.", """and Farrow Industries, Inc. ("Farrow") entered into an Agreement and Plan of Merger. The Company will become a wholly owned subsidiary of New Harwick Holdco. Merger Sub will merge with and into Farrow, which will then be wholly owned by New Harwick Holdco.""")]
    [InlineData(BuyoutWord.Buyer, null, """and Farrow Industries, Inc. ("Farrow") entered into an Agreement and Plan of Merger. The Company will become a wholly owned subsidiary of New Harwick Holdco. Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of New Harwick Holdco. Each share of common stock of Farrow will be converted into the right to receive $66.00 in cash and 2.323 shares of common stock of New Harwick Holdco.""")]
    [InlineData(BuyoutWord.Buyer, null, """and Farrow Industries, Inc. ("Farrow") entered into an Agreement and Plan of Merger. The Company will become a wholly owned subsidiary of New Harwick Holdco. Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of New Harwick Holdco. Each share of common stock of Farrow will be converted into the right to receive 2.323 shares of common stock of New Harwick Holdco and $66.00 per share in cash.""")]
    [InlineData(BuyoutWord.Buyer, null, """and Dunmore LLC, a wholly owned subsidiary of the Company, signed a merger agreement with Farrow Industries, Inc. ("Farrow"). A newly formed subsidiary of New Harwick Holdco will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of New Harwick Holdco. Merger Sub will merge with and into Farrow, with Farrow surviving as a wholly owned subsidiary of Dunmore LLC.""")]
    public void ACompanyUnderAParentItFormedIsBoughtOnlyWhereThatParentIsTakenOverOrAnotherJoinsItThereForSharesAlone(BuyoutWord word, string? rests, string words) =>
        Assert.Equal(new BuyoutRead(word, rests), ReportOf(HarwickFormsAParent + words, "1.01"));

    // Every wording of one step of a deal the rule reads, each in a report that would read as another kind without it.
    [Fact]
    public void EveryWordingOfAStepOfADealIsReadAlike()
    {
        static BuyoutWord Read(string words) => ReportOf(words, "1.01").Word;

        // The company comes under the parent it formed, which is then taken over.
        Assert.All(
            ["with the Company surviving as", "with the Company as the surviving corporation and", "with the Company being the surviving corporation and", "with the Company continuing as", "for the Company to become", "and the Company will become", "and the Company shall become", "and the Company would become", "and the Company will then become", "and the Company will thereafter become"],
            comes => Assert.Equal((BuyoutWord.Agreed, comes), (Read(HarwickFormsAParent + $"and Onward Merger Sub LLC entered into an Agreement and Plan of Merger. Merger Sub will merge with and into the Company, {comes} a wholly owned subsidiary of New Harwick Holdco. New Harwick Holdco will then merge with and into Onward Merger Sub LLC."), comes)));

        // The company takes another over, whatever its own shares go through on the way.
        Assert.All(
            [" will acquire", " would acquire", " shall acquire", " to acquire", " has agreed to acquire", " agreed to acquire", " agrees to acquire", " is to acquire", ", through its subsidiaries, will acquire", " will acquire all of the outstanding shares of", " will acquire 100% of the stock of", " will acquire substantially all of the assets of the"],
            buys => Assert.Equal((BuyoutWord.Buyer, buys), (Read($"""On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement. Merger Sub will merge with and into the Company, with the Company as the surviving corporation. The Company{buys} Farrow Industries."""), buys)));

        // Its bank takes in the other's after the two have merged, which says nothing of who takes over whom.
        Assert.All(
            ["immediately following the Merger", "promptly after it", "then", "thereafter", "following the Merger", "after the Merger", "as soon as it can be done"],
            when => Assert.Equal((BuyoutWord.Buyer, when), (Read($"""On October 5, 2026, Harwick Tools, Inc. ("Harwick") and Dunmore Bancorp, Inc. ("Dunmore") entered into an Agreement and Plan of Merger. Dunmore will merge with and into Harwick and, {when}, Dunmore State Bank, a wholly owned subsidiary of Dunmore, will merge with and into Harwick State Bank."""), when)));

        // Each kind of share the company's holders are paid for, and what else of its own is held and is no share.
        Assert.All(
            ["common stock", "ordinary shares", "shares", "stock", "Class A common stock", "capital stock"],
            kind => Assert.Equal((BuyoutWord.Agreed, kind), (Read($"""On October 5, 2026, Harwick Tools, Inc. (the "Company") signed a merger agreement with Onward Holdco LLC. All Company {kind} outstanding will be converted into the right to receive $31.50 in cash."""), kind)));
        Assert.All(
            [("shares", BuyoutWord.Agreed), ("3.550% notes due 2027", BuyoutWord.Nothing), ("Perpetual Preferred Stock", BuyoutWord.Nothing), ("debentures", BuyoutWord.Nothing), ("bonds", BuyoutWord.Nothing), ("warrants", BuyoutWord.Nothing), ("options", BuyoutWord.Nothing)],
            held => Assert.Equal((held.Item2, held.Item1), (Read($"""On October 5, 2026, Harwick Tools, Inc. (the "Company") signed an underwriting agreement beside its merger agreement with Farrow. Holders of the Company's {held.Item1} will receive their share of the proceeds in cash."""), held.Item1)));

        // An end that is a condition is no end.
        Assert.All(
            ["upon termination", "upon the termination", "upon a termination", "upon any termination", "upon any valid termination", "upon any such termination", "at the closing or the termination", "at the closing or on any termination", "prior to terminating", "prior to the termination"],
            when => Assert.Equal((BuyoutWord.Nothing, when), (Read($"""On October 5, 2026, Harwick Tools, Inc. (the "Company") agreed to pay a fee of $10.0 million {when} of the Merger Agreement."""), when)));
        Assert.Equal(BuyoutWord.Ended, Read("""On October 5, 2026, Harwick Tools, Inc. (the "Company") agreed to pay a fee of $10.0 million for the termination of the Merger Agreement."""));
    }

    [Theory]
    [InlineData(BuyoutWord.Completed, "2.01,3.01")]
    [InlineData(BuyoutWord.Completed, "2.01,5.01,9.01")]
    [InlineData(BuyoutWord.Completed, "5.01")]
    [InlineData(BuyoutWord.Completed, "1.01,2.01,5.01")]
    [InlineData(BuyoutWord.Completed, "2.01,3.03")]
    [InlineData(BuyoutWord.Agreed, "1.01,3.03")]
    [InlineData(BuyoutWord.Agreed, "1.01,5.01")]
    [InlineData(BuyoutWord.Agreed, "2.01")]
    [InlineData(BuyoutWord.Agreed, "3.01")]
    public void ASaleCompletedIsToldByTheItemsItIsReportedUnder(BuyoutWord word, string items) =>
        Assert.Equal(word, ReportOf(HarwickEnters + "Merger Sub will merge with and into the Company, with the Company surviving the Merger as a wholly owned subsidiary of Parent.", items.Split(',')).Word);

    [Fact]
    public void ADealEndedAndAnotherSignedInOneFilingIsTheNewDealAndAnEndAloneIsTheEnd()
    {
        const string Ends = """On October 5, 2026, Harwick Tools, Inc. (the "Company") terminated the Agreement and Plan of Merger, dated July 1, 2026, with Farrow Industries LLC. """;
        const string WouldHave = "Under it Onward Merger Sub LLC would have merged with and into the Company, with the Company surviving as a wholly owned subsidiary of Onward Holdco LLC.";

        static string Words(string who) => Ends + who + " entered into an Agreement and Plan of Merger with Onward Holdco LLC and Onward Merger Sub LLC. Under it Onward Merger Sub LLC will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Onward Holdco LLC.";

        static string Signed(string on) => Words($"On {on}, the Company");

        var newer = new BuyoutRead(BuyoutWord.Agreed, "Under it Onward Merger Sub LLC will merge with and into the company, with the company surviving as a wholly owned subsidiary of Onward Holdco LLC.", Anew: true);
        var ended = new BuyoutRead(BuyoutWord.Ended, """On October 5, 2026, the company (the "Company") terminated the Agreement and Plan of Merger, dated July 1, 2026, with Farrow Industries LLC.""");

        Assert.Equal(newer, ReportOf(Signed("October 5, 2026"), "1.01", "1.02"));
        Assert.Equal(newer, ReportOf(Words("The Company then"), "1.01", "1.02"));
        Assert.Equal(ended, ReportOf(Signed("October 5, 2026"), "1.02"));

        // One signed 31 days before the filing is new and one signed 32 days before it was reported then, whatever later day it names.
        Assert.Equal(newer, ReportOf(Signed("September 5, 2026"), "1.01", "1.02"));
        Assert.Equal(ended, ReportOf(Signed("September 4, 2026"), "1.01", "1.02"));
        Assert.Equal(ended, ReportOf(Words("On September 4, 2026, for a merger due by June 30, 2027, the Company"), "1.01", "1.02"));

        // Another company's agreement is none of its own, and one under which the company buys another is no sale of it.
        Assert.Equal(ended, ReportOf(Ends + "On October 5, 2026, Farrow Industries LLC entered into an Agreement and Plan of Merger with Onward Holdco LLC. " + WouldHave, "1.01", "1.02"));
        Assert.Equal(ended, ReportOf(Ends + "On October 5, 2026, the Company entered into an Agreement and Plan of Merger with Dunmore LLC, which will become a wholly owned subsidiary of the Company.", "1.01", "1.02"));

        // Nor is what ends the deal, signed now itself, or the deal it ends, told again beside its end within a month of its signing.
        Assert.Equal(
            new BuyoutRead(BuyoutWord.Ended, """On October 5, 2026, the company (the "Company") entered into a mutual agreement to terminate the Agreement and Plan of Merger, dated July 1, 2026."""),
            ReportOf("""On October 5, 2026, Harwick Tools, Inc. (the "Company") entered into a mutual agreement to terminate the Agreement and Plan of Merger, dated July 1, 2026. """ + WouldHave, "1.01", "1.02"));
        Assert.Equal(
            new BuyoutRead(BuyoutWord.Ended, "On October 5, 2026, the company terminated the Agreement and Plan of Merger."),
            ReportOf("""As previously announced, on September 20, 2026, Harwick Tools, Inc. (the "Company") entered into an Agreement and Plan of Merger with Onward Holdco LLC. """ + WouldHave + " On October 5, 2026, the Company terminated the Agreement and Plan of Merger.", "1.01", "1.02"));
        Assert.Equal(
            new BuyoutRead(BuyoutWord.Ended, """On October 5, 2026, the company (the "Company") and Onward Holdco LLC agreed to terminate the Agreement and Plan of Merger, dated July 1, 2026."""),
            ReportOf("""On October 5, 2026, Harwick Tools, Inc. (the "Company") and Onward Holdco LLC agreed to terminate the Agreement and Plan of Merger, dated July 1, 2026. """ + WouldHave, "1.02"));
    }

    [Fact]
    public void AFilingIsReadUnderTheNamesItsCompanyWentByThatDayAndTheNameItWritesItself()
    {
        const string Release = """Harwick Tools, Inc. ("Harwick") today announced that Harwick has entered into a definitive agreement to be acquired by Onward Partners in an all-cash transaction.""";

        static BuyoutRead Under(string words, params string[] names) => BuyoutRule.Of(words, ["8.01", "9.01"], names, OnDay("6 Oct 2026"));

        Assert.Equal(new BuyoutRead(BuyoutWord.Agreed, """the company ("the company") today announced that the company has entered into a definitive agreement to be acquired by Onward Partners in an all-cash transaction."""), Under(Release, "HARWICK TOOLS, INC."));
        Assert.Equal(BuyoutWord.Nothing, Under(Release, "ONWARD BRANDS, INC.").Word);
        Assert.Equal(BuyoutWord.Agreed, Under(Release, "ONWARD BRANDS, INC.", "HARWICK TOOLS, INC.").Word);
        Assert.Equal(BuyoutWord.Agreed, Under("""On October 5, 2026, 99¢ Only Stores (the "Company") entered into an Agreement and Plan of Merger with Onward Holdco LLC ("Parent"). Onward Merger Sub LLC will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Parent.""", "99 CENTS ONLY STORES").Word);
        Assert.Equal(BuyoutWord.Agreed, Under(Release, "HARWICK TOOLS INC /DE/").Word);

        // The company it calls the Company under a name that shares a telling word with its filer's is the filer, whatever the filer is
        // called further down; so is the one under a name of its own where the filer's stands nowhere in it, the Company where nothing
        // says who that is, and the Corporation or Parent where that is its word for its filer.
        const string Sold = "Onward Merger Sub LLC will merge with and into the Company, with the Company surviving as a wholly owned subsidiary of Onward Holdco LLC.";

        Assert.Equal(BuyoutWord.Agreed, Under("""Harwick Tool Works, Inc. (the "Company") signed a merger agreement with Onward Holdco LLC. """ + Sold + " Harwick Tools, Inc. is listed on the New York Stock Exchange.", "HARWICK TOOLS, INC.").Word);
        Assert.Equal(BuyoutWord.Agreed, Under("""Drimoor Corp (the "Company") signed a merger agreement with Onward Holdco LLC. """ + Sold, "WESTERLEA UTILITY PARTNERS").Word);
        Assert.Equal(BuyoutWord.Agreed, Under("The Company has signed a merger agreement with Onward Holdco LLC. " + Sold, "HARWICK TOOLS, INC.").Word);
        Assert.Equal(BuyoutWord.Agreed, Under("""Harwick Tools, Inc. (the "Corporation") signed a merger agreement with Onward Holdco LLC. """ + Sold.Replace("Company", "Corporation", StringComparison.Ordinal), "HARWICK TOOLS, INC.").Word);
        Assert.Equal(BuyoutWord.Agreed, Under("""Harwick Tools, Inc. ("Parent") and its subsidiary Farrow LLC (the "Company") signed a merger agreement with Onward Holdco LLC. """ + Sold.Replace("the Company", "Parent", StringComparison.Ordinal), "HARWICK TOOLS, INC.").Word);

        var (_, _, held) = OrderFilings.Listed("""{"cik":"900001","name":"ONWARD BRANDS, INC.","formerNames":[{"name":"HARWICK TOOLS, INC.","from":"2004-03-01T05:00:00.000Z","to":"2026-11-30T05:00:00.000Z"},{"name":"HARWICK","from":null,"to":null}],"filings":{"recent":{}}}""");

        Assert.Equal("HARWICK TOOLS, INC.", Assert.Single(held.Left).Name);

        foreach (var (day, names) in new[] { ("29 Feb 2004", "ONWARD BRANDS, INC.|Onward Outfitters"), ("1 Mar 2004", "HARWICK TOOLS, INC."), ("30 Nov 2026", "HARWICK TOOLS, INC."), ("1 Dec 2026", "ONWARD BRANDS, INC.|Onward Outfitters") })
        {
            Assert.Equal(names, string.Join('|', held.On(OnDay(day), "Onward Outfitters")));
        }

        Assert.Equal("ONWARD BRANDS, INC.", Assert.Single(held.On(OnDay("1 Dec 2026"), "Onward Brands, Inc.")));
        Assert.Equal("ONWARD BRANDS, INC.", Assert.Single(held.On(OnDay("1 Dec 2026"), null)));
        Assert.Equal("Onward Outfitters", Assert.Single(OrderFilings.Listed("""{"cik":"900001","filings":{"recent":{}}}""").Names.On(OnDay("1 Dec 2026"), "Onward Outfitters")));

        // Harwick bought Onward and took its name, so the report it made of that as Harwick tells of a buyer, and would tell of a
        // company bought under the name it goes by today.
        const string Buys = """Harwick Tools, Inc. ("Harwick") and Harwick Merger Sub LLC, a wholly owned subsidiary of Harwick ("Merger Sub"), signed a merger agreement with Onward Brands, Inc. ("Onward"). Merger Sub will merge with and into Onward, with Onward continuing as the surviving company and a wholly owned subsidiary of Harwick.""";

        Assert.Equal(BuyoutWord.Buyer, Under(Buys, [.. held.On(OnDay("6 Oct 2026"), "Onward Brands, Inc.")]).Word);
        Assert.Equal(BuyoutWord.Agreed, Under(Buys, "Onward Brands, Inc.").Word);

        // Another company that bears the filer's name in its own is no part of the filer, and stands in the sentence kept as it was written.
        Assert.Equal(
            new BuyoutRead(BuyoutWord.Agreed, "the company will merge with and into Harwick Merger Sub LLC, a wholly owned subsidiary of Onward Holdco LLC."),
            Under("""Harwick Tools, Inc. ("Harwick") signed a merger agreement with Onward Holdco LLC. Harwick will merge with and into Harwick Merger Sub LLC, a wholly owned subsidiary of Onward Holdco LLC.""", "HARWICK TOOLS, INC."));
    }

    const string IsSold = " has entered into a definitive agreement to be acquired by Onward Partners in cash.";

    // A longer name that ends on the filer's is another company's where the text calls that company by a name of its own, and one
    // that goes on from it is unless it is the filer's own. A name and a text can write one company in two ways.
    [Theory]
    [InlineData(BuyoutWord.Buyer, "HARWICK, INC.", """Harwick, Inc. (the "Company"), Liberty Harwick Holdings, Inc. ("LHWK") and Merger Sub, a wholly owned subsidiary of the Company, signed a merger agreement. Merger Sub will merge with and into LHWK, with LHWK surviving as a wholly owned subsidiary of the Company. Each share of common stock of Liberty Harwick Holdings will be converted into the right to receive $0.25 in cash.""")]
    [InlineData(BuyoutWord.Nothing, "HARWICK, INC.", """LIBERTY HARWICK HOLDINGS, INC. ("LHWK")""" + IsSold + " Liberty Harwick is led by its founder.")]
    [InlineData(BuyoutWord.Agreed, "FARROW HARWICK, INC.|HARWICK INC", """Farrow Harwick, Inc. ("FHI") today said that Farrow Harwick""" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK, INC.", """Business Wire Harwick, Inc. ("HWK") today said that HWK""" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK, INC.", "Greater Harwick, Inc." + IsSold + " Greater Harwick is led by its founder.")]
    [InlineData(BuyoutWord.Agreed, "HARWICK, INC.", """Greater Harwick, Inc. (the "Company") told its holders of it. Greater Harwick""" + IsSold)]
    [InlineData(BuyoutWord.Buyer, "HARWICK, INC.", """Greater Harwick, Inc. ("Parent") and Farrow signed a merger agreement. Greater Harwick is led by its founder. Each share of Class B common stock of Parent will be converted into the right to receive one share of its Class A common stock.""")]
    [InlineData(BuyoutWord.Agreed, "HARWICK, INC.", """Greater Harwick, Inc. ("Harwick") told its holders of it. Greater Harwick""" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK STATE BANK OF OHIO", """Harwick State Bank of Ohio ("Harwick") told its holders of it. Harwick State Bank of Ohio""" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK, INC.", "Harwick Holdings, Inc." + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK & COMPANY INC", "Harwick & Company, Inc." + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK & COMPANY INC", """Harwick and Company, Inc. ("HCI") told its holders of it. HCI""" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK, INC.", """Harwick Realty LLC ("Harwick") told its holders of it. Harwick""" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK & DUNMORE INC", "Harwick and Dunmore, Inc." + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK AND DUNMORE INC", "Harwick & Dunmore, Inc." + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK CORP OF OHIO", "Harwick Corporation of Ohio" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK CORPORATION OF OHIO", "Harwick Corp of Ohio" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK CO OF OHIO", "Harwick Company of Ohio" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK COMPANY OF OHIO", "Harwick Co of Ohio" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "DUNMORES CORP", "Dunmore's Corporation" + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK TOOLS INC \\OH\\", "Harwick Tools, Inc." + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARW\u00cdCK, INC.", "Harwick, Inc." + IsSold)]
    [InlineData(BuyoutWord.Agreed, "HARWICK, INC.", "Harw\u00edck, Inc." + IsSold)]
    public void AFilingThatNamesACompanyOfALongerNameOrWritesItsFilersOwnAnotherWayIsReadForItsFiler(BuyoutWord word, string names, string words) =>
        Assert.Equal(word, BuyoutRule.Of(words, ["8.01", "9.01"], names.Split('|'), OnDay("6 Oct 2026")).Word);

    // The word a sentence opens on, and one that tells the company from what it was, is no part of another company's name.
    [Fact]
    public void AWordBeforeTheFilersNameIsPartOfAnothersOnlyWhereItIsOne() =>
        Assert.All(
            "The A An And Or Of By For From In On At To With Between Among Under If When As That This Each Both Old New Legacy Former Formerly Liberty".Split(' '),
            before => Assert.Equal(
                (before == "Liberty" ? BuyoutWord.Nothing : BuyoutWord.Agreed, before),
                (BuyoutRule.Of($"""{before} Harwick, Inc. ("HWK") says so. {before} Harwick told its holders that HWK""" + IsSold, ["8.01", "9.01"], ["HARWICK, INC."], OnDay("6 Oct 2026")).Word, before)));

    // From 5 January 2027 the 120th day back is 7 September 2026.
    [Fact]
    public void ADealStandsFor120DaysOnItsOwnReportAndLongerOnlyWithAPaperOfItFiledSinceUntilItEnds()
    {
        var (agreed, anew, ended, completed) = (new BuyoutRead(BuyoutWord.Agreed), new BuyoutRead(BuyoutWord.Agreed, Anew: true), new BuyoutRead(BuyoutWord.Ended), new BuyoutRead(BuyoutWord.Completed));

        static string? Standing(string[] papers, params (string Filing, string At, BuyoutRead Read)[] filings)
        {
            var read = filings.Select(one => (one.Filing, InUtc(one.At), one.Read)).ToArray();
            DateOnly[] days = [.. papers.Select(OnDay)];
            var stands = BuyoutRule.Standing(read, days, OrderReadDay);

            // Handed in the other way round they are read in the order they were filed all the same.
            Assert.Equal(stands, BuyoutRule.Standing(Enumerable.Reverse(read), days, OrderReadDay));

            return stands;
        }

        Assert.Equal("first", Standing([], ("first", "2026-09-07T15:00:00Z", agreed)));
        Assert.Null(Standing([], ("first", "2026-09-06T15:00:00Z", agreed)));
        Assert.Null(Standing([], ("first", "2026-09-07T03:00:00Z", agreed)));

        foreach (var (paper, stands) in new[] { ("5 Sep 2026", false), ("6 Sep 2026", true), ("5 Jan 2027", true), ("6 Jan 2027", false) })
        {
            Assert.Equal(stands ? "first" : null, Standing([paper], ("first", "2026-09-06T15:00:00Z", agreed)));
        }

        Assert.Null(Standing([], ("first", "2026-10-06T15:00:00Z", agreed), ("then", "2026-12-10T15:00:00Z", ended)));
        Assert.Null(Standing(["20 Nov 2026"], ("first", "2026-10-06T15:00:00Z", agreed), ("then", "2026-12-10T15:00:00Z", completed)));
        Assert.Equal("first", Standing([], ("before", "2026-07-01T15:00:00Z", ended), ("first", "2026-10-06T15:00:00Z", agreed)));

        // Told again it is the first still; one that took its place is the newer; and one agreed after another had lapsed is its own.
        Assert.Equal("first", Standing([], ("first", "2026-10-06T15:00:00Z", agreed), ("again", "2026-11-20T15:00:00Z", agreed)));
        Assert.Equal("newer", Standing([], ("first", "2026-10-06T15:00:00Z", agreed), ("newer", "2026-11-20T15:00:00Z", anew)));
        Assert.Equal("second", Standing([], ("first", "2026-03-02T15:00:00Z", agreed), ("second", "2026-10-06T15:00:00Z", agreed)));
        Assert.Equal("first", Standing(["20 Apr 2026"], ("first", "2026-03-02T15:00:00Z", agreed), ("second", "2026-10-06T15:00:00Z", agreed)));

        foreach (var word in new[] { BuyoutWord.Nothing, BuyoutWord.Buyer, BuyoutWord.OwnChange })
        {
            Assert.Equal("first", Standing([], ("first", "2026-10-06T15:00:00Z", agreed), ("other", "2026-11-20T15:00:00Z", new BuyoutRead(word))));
        }
    }

    [Fact]
    public void ThePapersOfADealAreTheFormsADealAloneFiles()
    {
        Assert.All(["DEFM14A", "PREM14A", "PREM14C", "DEFM14C", "SC 14D9", "SC 14D9/A", "SC TO-T", "SC TO-T/A", "SC 13E3", "425"], form => Assert.True(BuyoutRule.IsAPaper(form), form));
        Assert.All(["DEF 14A", "8-K", "SC 13D", "SC TO-I", "S-4", "10-Q"], form => Assert.False(BuyoutRule.IsAPaper(form), form));
    }

    // A deal a check of the day finds is told with when it came out beside the morning's answer, and one the morning held is told as it
    // told it and stands to the day's end, whatever the check reads.
    [Fact]
    public void ADealACheckOfTheDayFindsStandsBesideTheMorningsAnswerAndOneItHeldStaysToTheDaysEnd()
    {
        var morning = MorningOf(null) with { At = InNewYork(OrderReadDay, 8, 30) };
        var later = morning with { At = InNewYork(OrderReadDay, 15, 1) };
        var seen = new PriceSeen(new TimeOnly(10, 0), InNewYork(OrderReadDay, 10, 0));
        var (early, late) = (Agreement("early", "2027-01-05T13:05:00Z"), Agreement("late", "2027-01-05T18:12:00Z"));

        static StoryRead Agreement(string id, string at) => Found(StoryRead.Agreed, at, id, title: "8-K: an agreement signed", source: OrderFilings.Source);

        static string Said(OrderDayNews news) => OrderNewsWords.Text(OrderNewsWords.Line(news, "AAA"));

        const string Told = "News read from 17 Dec. Its company has agreed to be bought out, 5 Jan";
        const string Stops = ". It stops buys for as long as the deal stands";

        Assert.Equal(Told + ", came out at 1:12 pm, after the buy" + Stops, Said(new(morning, later with { BoughtOut = late }, seen)));
        Assert.Equal(Told + Stops, Said(new(morning with { BoughtOut = early }, later with { BoughtOut = early }, seen)));
        Assert.Equal(Told + Stops, Said(new(morning with { BoughtOut = early }, later, seen)));
        Assert.Equal(Told + Stops, Said(new(morning with { BoughtOut = early }, later with { BoughtOut = late }, seen)));
    }

    // ---- the mornings --------------------------------------------------------------

    static string NumberAt(string ticker) => SecNumberOf(EveryNewsOrder.Single(order => order.Ticker == ticker))!;

    // A company's 8-K, numbered by its day, its own body its only document.
    static FiledStub EightK(string ticker, string accepted, string items, string words) => new(
        $"{NumberAt(ticker)}-{accepted[2..4]}-{accepted[5..7]}{accepted[8..10]}00", "8-K", accepted, items,
        ("8-K", "CURRENT REPORT", ticker.ToLowerInvariant() + accepted[..10].Replace("-", string.Empty, StringComparison.Ordinal) + ".htm", "<p>" + words + "</p>"));

    static FiledStub PaperOf(string ticker, string accepted) => new($"{NumberAt(ticker)}-{accepted[2..4]}-{accepted[5..7]}{accepted[8..10]}99", "DEFM14A", accepted, string.Empty);

    static string AgreesToBeBought(string company) => $"""{company} (the "Company") entered into an Agreement and Plan of Merger with Onward Holdco LLC ("Parent") and Onward Merger Sub LLC ("Merger Sub"). Merger Sub will merge with and into the Company, with the Company surviving the Merger as a wholly owned subsidiary of Parent.""";

    static string EndsItsDeal(string company) => $"""{company} (the "Company") and Onward Holdco LLC agreed to terminate the Agreement and Plan of Merger.""";

    // Beside the filings every morning reads: six companies being bought, one of them 155 days ago with a paper since and one told of
    // under other events within the days read; one agreed as long ago with no paper; one whose deal ended before the days read; one
    // sold since; one that bought another; one told of under other events before the days read, which nothing asks for; and one agreed
    // three years to the day before the read, with one of the day before that, which nothing asks for either.
    static Dictionary<string, FiledStub[]> DealFilings()
    {
        var filings = NewsFilings();

        void Filed(string ticker, params FiledStub[] own) => filings[NumberAt(ticker)] = [.. own, .. filings.GetValueOrDefault(NumberAt(ticker), [])];

        Filed("HEVA", PaperOf("HEVA", "2026-11-20T21:05:00.000Z"), EightK("HEVA", "2026-10-06T20:30:00.000Z", "1.01,7.01,9.01", AgreesToBeBought("Hevland Corp")));
        Filed("IMPB", PaperOf("IMPB", "2026-10-01T20:30:00.000Z"), EightK("IMPB", "2026-08-03T20:30:00.000Z", "1.01", AgreesToBeBought("Impstead Inc")));
        Filed("QUAB", EightK("QUAB", "2026-11-02T21:30:00.000Z", "1.01", AgreesToBeBought("Quastone Inc")));
        Filed("DIPA", EightK("DIPA", "2026-10-06T20:30:00.000Z", "1.01,9.01", """Harwick Tools, Inc. ("Harwick") today announced that Harwick has entered into a definitive agreement to be acquired by Onward Partners in an all-cash transaction."""));
        Filed("DRIA", EightK("DRIA", "2026-12-28T21:30:00.000Z", "8.01,9.01", "Drimoor Corp today announced that Drimoor has entered into a definitive agreement to be acquired by Onward Partners in an all-cash transaction."));
        Filed("PARA", EightK("PARA", "2026-10-06T20:30:00.000Z", "1.01", AgreesToBeBought("Parwood Corp")));
        Filed("PULC", EightK("PULC", "2026-08-03T20:30:00.000Z", "1.01", AgreesToBeBought("Pulcova Inc")));
        Filed("BROA", EightK("BROA", "2026-12-01T21:30:00.000Z", "1.02", EndsItsDeal("Brodale Corp")), EightK("BROA", "2026-11-02T21:30:00.000Z", "1.01", AgreesToBeBought("Brodale Corp")));
        Filed("BROC", EightK("BROC", "2026-10-06T20:30:00.000Z", "1.01", """Farrow Industries, Inc. ("Farrow") and Farrow Merger Sub LLC, a wholly owned subsidiary of Farrow ("Merger Sub"), entered into an Agreement and Plan of Merger with Brovane Inc ("Brovane"). Merger Sub will merge with and into Brovane, with Brovane continuing as the surviving company and a wholly owned subsidiary of Farrow."""));
        Filed("DRIB", EightK("DRIB", "2026-10-06T20:30:00.000Z", "8.01", AgreesToBeBought("Dristone Inc")));
        Filed("PULB", EightK("PULB", "2026-12-01T21:30:00.000Z", "5.01", """Onward Merger Sub LLC merged with and into Pulbrook Inc (the "Company") under the Agreement and Plan of Merger, a change in control of the Company."""), EightK("PULB", "2026-10-06T20:30:00.000Z", "1.01", AgreesToBeBought("Pulbrook Inc")));
        Filed("PULA", EightK("PULA", "2024-01-05T21:30:00.000Z", "1.01", AgreesToBeBought("Pulmont Corp")), EightK("PULA", "2024-01-04T21:30:00.000Z", "1.01", AgreesToBeBought("Pulmont Corp")));

        return filings;
    }

    // Dipford went by another name when it agreed to be bought, Brovane by another when it bought the company whose name it then took,
    // and the SEC holds Drimoor under one its own release never writes.
    static Dictionary<string, (string Now, (string Name, string From, string To)[] Left)> DealNames() => new()
    {
        [NumberAt("DIPA")] = ("DIPFORD CORP", [("HARWICK TOOLS, INC.", "2004-03-01T05:00:00.000Z", "2026-11-30T05:00:00.000Z")]),
        [NumberAt("BROC")] = ("BROVANE INC", [("FARROW INDUSTRIES, INC.", "2004-03-01T05:00:00.000Z", "2026-11-30T05:00:00.000Z")]),
        [NumberAt("DRIA")] = ("WESTERLEA UTILITY PARTNERS", []),
    };

    static readonly (string Ticker, string State, string Reasons, string Line)[] DealAnswers =
    [
        ("HEVA", "held", "bought-out", "News read from 17 Dec. Its company has agreed to be bought out, 6 Oct 2026, before it was picked. It stops buys for as long as the deal stands"),
        ("IMPB", "held", "bought-out", "News read from 17 Dec. Its company has agreed to be bought out, 3 Aug 2026, before it was picked. It stops buys for as long as the deal stands. No results date on file"),
        ("QUAB", "held", "bought-out,results", "News read from 17 Dec. Its company has agreed to be bought out, 2 Nov 2026, before it was picked. It stops buys for as long as the deal stands. Results expected about 8 Jan, in 3 trading days"),
        ("DIPA", "held", "bought-out", "News read from 7 Dec. Its company has agreed to be bought out, 6 Oct 2026, before it was picked. It stops buys for as long as the deal stands. An analyst cut its rating: \"Dipford loses a fan\", example.invalid, 23 Dec. It stops no buy"),
        ("DRIA", "held", "bought-out", "News read from 7 Dec. Its company has agreed to be bought out, 28 Dec 2026. It stops buys for as long as the deal stands"),
        ("PARA", "held", "bought-out", "News read from 17 Dec. Its company has agreed to be bought out, 6 Oct 2026, before it was picked. It stops buys for as long as the deal stands"),
    ];

    // The morning whole over those filings: each order's own answer where a deal stands, and every other as it reads with none.
    static (string Ticker, string State, string Reasons, string Line)[] MorningOverDeals => [.. MorningAnswers.Select(answer => DealAnswers.Where(deal => deal.Ticker == answer.Ticker).DefaultIfEmpty(answer).First())];

    static FiledArchive DealArchive() => new(DealFilings()) { Names = DealNames() };

    [Fact]
    public async Task AnOrderOfACompanyBeingBoughtOutIsHeldThatMorningAndEveryOtherReadsAsItDidWithNoDeal()
    {
        using var store = await OrderNewsStore();
        var clock = new CallClock(InNewYork(OrderReadDay, 8, 30));
        var (model, archive, output) = (new RulingModel(), DealArchive(), new StringWriter());
        var run = await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), model, archive), OrderReadDay, output);

        Assert.Equal(MorningOverDeals, run.Orders.Select(read => (read.Order.Ticker, read.Morning.State, string.Join(',', read.Morning.Reasons), SaidOf(read))));
        // The partner's order is held as the strategies' are, where the picker's own, with a bad story and no deal, is shown and stands.
        // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
        Assert.Equal(["clear 6", "held 16", "shown 1"], run.Orders.GroupBy(read => read.Morning.State).Select(state => $"{state.Key} {state.Count()}").Order(StringComparer.Ordinal));

        // Each report under a deal's items is fetched back to three years before, the thirteen here beside the two filings any morning
        // reads, and one under other events only within the days read. No model is asked of a deal: what it is asked is those two and
        // the one report of the days read, as any filing of them is, and whose news a story is of the news stories any morning asks it.
        Assert.Equal(15, archive.Asked.Count(asked => asked.StartsWith("page ", StringComparison.Ordinal)));
        Assert.DoesNotContain(archive.Asked, asked => asked.StartsWith("document drib", StringComparison.Ordinal));
        Assert.Equal((38, 74), (run.Asked, model.Requests));
        Assert.All(model.Asked, request => Assert.DoesNotContain("with and into", request.Text, StringComparison.Ordinal));

        // Each is kept with its words, once and for good, and only one of the days read stands among its stock's stories too. The
        // order's own row keeps the sentence its answer rests on.
        Assert.Equal(
            ["BROA|1.01|2026-11-02T21:30:00Z", "BROA|1.02|2026-12-01T21:30:00Z", "BROC|1.01|2026-10-06T20:30:00Z", "DIPA|1.01,9.01|2026-10-06T20:30:00Z", "DRIA|8.01,9.01|2026-12-28T21:30:00Z", "HEVA|1.01,7.01,9.01|2026-10-06T20:30:00Z", "IMPB|1.01|2026-08-03T20:30:00Z", "PARA|1.01|2026-10-06T20:30:00Z", "PULA|1.01|2024-01-05T21:30:00Z", "PULB|1.01|2026-10-06T20:30:00Z", "PULB|5.01|2026-12-01T21:30:00Z", "PULC|1.01|2026-08-03T20:30:00Z", "QUAB|1.01|2026-11-02T21:30:00Z", "QUAC|7.01,9.01|2026-12-30T21:05:00Z"],
            Query(store, "SELECT ticker, items, published_at FROM order_agreement ORDER BY ticker, published_at;"));
        Assert.Equal(
            ["DRIA|2026-12-28T21:30:00Z", "QUAC|2026-12-30T21:05:00Z"],
            Query(store, "SELECT r.ticker, r.published_at FROM order_agreement r JOIN order_story s ON s.ticker = r.ticker AND s.story_id = r.accession ORDER BY r.ticker;"));
        Assert.Equal(
            "Merger Sub will merge with and into the company, with the company surviving the Merger as a wholly owned subsidiary of Parent.",
            Assert.Single(Query(store, "SELECT json_extract(detail, '$.boughtOut.sentence') FROM order_news WHERE ticker = 'HEVA';")));
        Assert.Equal(["6|14|6"], Query(store, $"SELECT json_extract(detail, '$.boughtOut'), json_extract(detail, '$.reports'), json_extract(detail, '$.deals') FROM run_log WHERE run_id = '{run.RunId}';"));

        // From that morning each of the six stands as being bought out, by the filing that says so, and no stock with no deal has a row;
        // the table takes inserts alone.
        // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
        Assert.Equal(
            ["DIPA|2027-01-05|1|2026-10-06T20:30:00Z", "DRIA|2027-01-05|1|2026-12-28T21:30:00Z", "HEVA|2027-01-05|1|2026-10-06T20:30:00Z", "IMPB|2027-01-05|1|2026-08-03T20:30:00Z", "PARA|2027-01-05|1|2026-10-06T20:30:00Z", "QUAB|2027-01-05|1|2026-11-02T21:30:00Z"],
            Query(store, "SELECT ticker, from_day, stands, published_at FROM stock_deal ORDER BY ticker;"));
        Assert.Equal("Merger Sub will merge with and into the company, with the company surviving the Merger as a wholly owned subsidiary of Parent.", Assert.Single(Query(store, "SELECT sentence FROM stock_deal WHERE ticker = 'HEVA';")));
        Assert.Contains("takes inserts alone", Assert.Throws<SqliteException>(() => store.Execute("UPDATE stock_deal SET stands = 0;")).Message, StringComparison.Ordinal);
        Assert.Contains("takes inserts alone", Assert.Throws<SqliteException>(() => store.Execute("DELETE FROM stock_deal;")).Message, StringComparison.Ordinal);
        Assert.Contains("6 could buy, 16 would be held and 1 of the AI stock picker's shown; 1 not read, 6 in a company being bought out, 8 with bad company news", output.ToString(), StringComparison.Ordinal);
    }

    // A report whose words cannot be fetched leaves its order not read while what it reports could still be a deal, and is passed over
    // once it could not: Pulcova's of 3 August, with no paper of a deal since. The next read asks for it again.
    [Theory]
    [InlineData("HEVA", "heva20261006.htm")]
    [InlineData("IMPB", "impb20260803.htm")]
    [InlineData("DRIA", "dria20261228.htm")]
    [InlineData("PULC", "pulc20260803.htm")]
    public async Task AReportWhoseWordsCannotBeFetchedLeavesItsOrderNotReadWhileItCouldStillBeADeal(string ticker, string document)
    {
        using var store = await OrderNewsStore();
        var (first, second) = (new CallClock(InNewYork(OrderReadDay, 8, 30)), new CallClock(InNewYork(OrderReadDay, 8, 50)));
        var run = await ReadTheMorning(NewsReader(store, first, new StockNews(NewsStories(), first), new RulingModel(), new FiledArchive(DealFilings()) { Names = DealNames(), Missing = document }), OrderReadDay);
        var morning = Of(run, ticker).Morning;

        if (ticker == "PULC")
        {
            Assert.Equal(("clear", 0, null), (morning.State, morning.NotRead.Count, morning.BoughtOut));
        }
        else
        {
            Assert.Equal(("held", "the words of 1 of its filings could not be fetched", null), (morning.State, Assert.Single(morning.NotRead), morning.BoughtOut));
            Assert.Equal("not-read", string.Join(',', morning.Reasons));
        }

        // Every other order is answered as it is with the whole archive.
        Assert.Equal(
            MorningOverDeals.Where(answer => answer.Ticker != ticker).Select(answer => (answer.Ticker, answer.Reasons)),
            run.Orders.Where(read => read.Order.Ticker != ticker).Select(read => (read.Order.Ticker, string.Join(',', read.Morning.Reasons))));

        var again = await ReadTheMorning(NewsReader(store, second, new StockNews(NewsStories(), second), new RulingModel(), DealArchive()), OrderReadDay);

        Assert.Equal(MorningOverDeals.Single(answer => answer.Ticker == ticker) is var whole ? (whole.State, whole.Reasons) : default, (Of(again, ticker).Morning.State, string.Join(',', Of(again, ticker).Morning.Reasons)));
    }

    // The morning after, the SEC's list of the day is read again for every stock and no filing kept already is. Hevland's report of
    // the evening between ended its deal, so its order is clear and buys; Impstead's stands on both its mornings; and Drimoor's waits
    // on with days left. One kept of Impworth's, over three years old, tells of none though a paper followed it. Then the same morning
    // with the SEC giving no list, when what was kept says nothing of a deal.
    [Fact]
    public async Task ADealThatEndedFreesItsOrderTheNextMorningAndOneThatStandsKeepsItToItsLastDay()
    {
        using var store = await TradedOrderStore();

        async Task<(OrderNewsRun Run, FiledArchive Archive)> Read(DateOnly day, int minute, FiledArchive archive)
        {
            var clock = new CallClock(InNewYork(day, 8, minute));

            return (await ReadTheMorning(NewsReader(store, clock, new StockNews(NewsStories(), clock), new RulingModel(), archive), day), archive);
        }

        var held = MorningOverDeals.Where(answer => answer.State == "held").Select(answer => answer.Ticker).ToHashSet(StringComparer.Ordinal);

        await Read(OrderReadDay, 30, DealArchive());
        AllBoughtOnTheFifth(store);
        await FillsOf(store, OrderReadDay);
        await AccountsOf(store, OrderReadDay);

        Assert.Equal(16, held.Count);
        Assert.Equal(EachOrder(order => held.Contains(order.Ticker) ? "waiting" : order.Monthly ? "bought, 01-05 at 100.00" : "bought, 01-05 at 49.00"), (await AccountsOn(store, OrderReadDay)).Said);

        var (unanswered, _) = await Read(OrderSecondDay, 28, new FiledArchive(DealFilings()) { Names = DealNames(), Fails = () => new HttpRequestException("no answer") });

        Assert.All(new[] { "HEVA", "IMPB", "DRIA" }.Select(ticker => Of(unanswered, ticker).Morning), morning => Assert.Equal(("held", "not-read", OrderNewsReader.FilingsNotAnswered, null), (morning.State, string.Join(',', morning.Reasons), Assert.Single(morning.NotRead), morning.BoughtOut)));

        var filings = DealFilings();
        var (old, sha256, characters) = ResultsReleases.Compressed(AgreesToBeBought("Impworth Corp"));

        filings[NumberAt("HEVA")] = [EightK("HEVA", "2027-01-05T22:05:00.000Z", "1.02", EndsItsDeal("Hevland Corp")), .. filings[NumberAt("HEVA")]];
        filings[NumberAt("IMPA")] = [PaperOf("IMPA", "2024-02-15T21:30:00.000Z")];
        store.Execute($"INSERT INTO order_agreement VALUES ('IMPA', 'kept', '8-K', '1.01', '2024-01-05T21:30:00Z', '8-K: an agreement signed', 'https://example.invalid/kept', X'{Convert.ToHexString(old)}', '{sha256}', {characters}, '2024-01-08T13:30:00Z', 'constructed');");

        var (run, archive) = await Read(OrderSecondDay, 30, new FiledArchive(filings) { Names = DealNames() });

        Assert.Equal(["page 0000900016-27-010500", "document heva20270105.htm"], archive.Asked.Where(asked => !asked.StartsWith("submissions ", StringComparison.Ordinal)));
        Assert.Equal(("clear", "News read from 17 Dec. Nothing bad found, read at 8:30 am"), (Of(run, "HEVA").Morning.State, SaidOf(Of(run, "HEVA"))));
        // Parwood's order ended on the 5th, the morning its buyout stood, and is read no second time.
        Assert.Equal(
            ["DIPA", "DRIA", "IMPB", "QUAB"],
            run.Orders.Where(read => read.Morning.Reasons.Contains(OrderMorning.BoughtOutReason)).Select(read => read.Order.Ticker).Order(StringComparer.Ordinal));

        // Only what changed is written: Hevland stands no longer from the 6th, by no filing, and each of the others as it was.
        // see: A buyout stops the AI stock picker's buys and those of every account it is compared with
        Assert.Equal(
            ["DIPA|2027-01-05|1", "DRIA|2027-01-05|1", "HEVA|2027-01-05|1", "HEVA|2027-01-06|0", "IMPB|2027-01-05|1", "PARA|2027-01-05|1", "QUAB|2027-01-05|1"],
            Query(store, "SELECT ticker, from_day, stands FROM stock_deal ORDER BY ticker, from_day;"));

        var told = (await new PaperReads(store.DatabaseFile).StockDealsAsync())["HEVA"];

        Assert.Equal(
            [false, true, false, false],
            new[] { OrderReadNight, OrderReadDay, OrderSecondDay, OrderSecondDay.AddDays(30) }.Select(day => StockDeals.StandsOn(told, day)));

        TradedAt(store, OrderSecondDay, 48.50m, 100.50m);
        await FillsOf(store, OrderSecondDay);
        await AccountsOf(store, OrderSecondDay);

        Assert.Equal(
            EachOrder(order => order.Ticker switch
            {
                "IMPA" or "QUAA" or "HEVA" => "bought, 01-06 at 100.50",
                "PULB" => "bought, 01-06 at 48.50",
                "QUAB" or "IMPC" or "QUAC" or "HEVC" or "IMPB" => "not-bought, held back by the news on both its mornings",
                "DIPA" => "not-bought, held back by the news to its last day",
                "DIPB" or "DRIC" or "BROB" or "PULA" or "DRIA" => "waiting",
                _ => order.Monthly ? "bought, 01-05 at 100.00" : "bought, 01-05 at 49.00",
            }),
            (await AccountsOn(store, OrderSecondDay)).Said);
    }

    // Every place an order is drawn that morning: the message, Orders, Reached today, Home and Plans, on the three indexes.
    // see: Every page reads the state of an order or trade from one read of the accounts, and no page works it out for itself
    [Fact]
    public async Task EveryPageAndTheMessageSayWhichOrdersAreHeldForACompanyBeingBoughtOut()
    {
        using var store = await PagedOrderStore();
        var lines = WholeLines(Traded(MorningOverDeals), OrderReadDay);
        var started = await StartedAt(store, InNewYork(OrderReadDay, 8, 30), archive: DealArchive());
        var text = Assert.Single(started.Phone).Text;

        Assert.Equal(
            [
                "- DIPA, Short-term dip on the S&P 500: its company is being bought out",
                "- DRIA, Strong earnings on the S&P 500: its company is being bought out",
                "- HEVA, Sector heavyweights on the S&P 500: its company is being bought out",
                "- PARA, Statistics only, no AI, kept on paper to compare, on the S&P 500: its company is being bought out",
                "- IMPB, Fundamentals on the S&P 400: its company is being bought out",
                "- QUAB, Quality at a fair price on the S&P 400: its company is being bought out and results expected about 8 Jan",
            ],
            text.Split('\n').Where(line => line.Contains("bought out", StringComparison.Ordinal)));
        Assert.Contains("Held back by the news (16), so cancel any of these you have placed:", text, StringComparison.Ordinal);

        await TheMessageNamesWhatOrdersDraws(store, OrderReadDay, text);
        await CheckedAt(store, OrderReadDay, new TimeOnly(10, 0), OnTheFifth);

        var (orders, sent) = (await PagesAt(store, "paper/orders", InNewYork(OrderReadDay, 8, 50)), await PagesAt(store, "paper/orders", InNewYork(OrderReadDay, 8, 52), asSent: true));
        var (home, plans, reached) = (await PagesAt(store, "home", InNewYork(OrderReadDay, 8, 54)), await PagesAt(store, "tonight", InNewYork(OrderReadDay, 8, 56)), await ReachedPages(store, InNewYork(OrderReadDay, 10, 5)));

        foreach (var index in new[] { 500, 400, 600 })
        {
            var code = Universes.Of(FormattableString.Invariant($"{index}")).Code;
            string[] held = [.. MorningOverDeals.Where(answer => answer.State == "held" && NewsOrders.Any(order => order.Ticker == answer.Ticker && order.Index == code)).Select(answer => answer.Ticker).Order(StringComparer.Ordinal)];
            string[] said = [.. held.Select(ticker => ticker + ": " + lines[ticker])];

            Assert.Equal(said, OrdersNews(TabOf(orders[index], "rules"), SinglePageApp.HeldList));
            Assert.Equal(said, OrdersNews(TabOf(sent[index], "rules"), SinglePageApp.HeldList).Select(line => line.Replace(" · ", ". ", StringComparison.Ordinal)));
            Assert.Equal(
                said.Where(line => !line.StartsWith("PULB", StringComparison.Ordinal)).Concat(index == 500 ? ["PARA: " + lines["PARA"]] : Array.Empty<string>()).Order(StringComparer.Ordinal),
                LinesIn(reached[index], "held-back"));

            foreach (var drawn in new[] { OrdersOnHome(home[index]), OrdersOnPlans(plans[index]) })
            {
                Assert.Equal(held, drawn.Where(one => one.Value.Held).Select(one => one.Key).Order(StringComparer.Ordinal));
                Assert.All(drawn, one => Assert.Equal(lines[one.Key], one.Value.News));
            }
        }

        // The partner's order says so among those to cancel and none to place, and the filing is one press from the line.
        Assert.Equal(["PARA: " + lines["PARA"]], OrdersNews(TabOf(orders[500], "partner"), SinglePageApp.HeldList));
        Assert.Empty(OrdersNews(TabOf(orders[500], "partner"), OrderChanges.NewOrders));
        Assert.Matches(new Regex("<a class=\"news-title\" href=\"https://www\\.sec\\.gov/Archives/[^\"]*000090001626100600[^\"]*\"[^>]*>Its company has agreed to be bought out</a>, 6 Oct 2026, before it was picked"), orders[500]);
    }
}
