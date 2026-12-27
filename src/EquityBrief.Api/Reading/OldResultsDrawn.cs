namespace EquityBrief.Api.Reading;

// Whether the pages draw the old results of past years. The site never does; a store constructed for a test holds runs of days
// before the tests were corrected, so a test of how a result is drawn asks for them.
// see: A past result of an older rule or a faulty test stands on no page and in no count, and every row of it stays stored
public sealed record OldResultsDrawn(bool Here);
