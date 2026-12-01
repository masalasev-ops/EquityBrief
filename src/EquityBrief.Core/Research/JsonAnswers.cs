using System.Text;
using System.Text.Json;

namespace EquityBrief.Core.Research;

// A model's JSON answer read for a field it repeats inside one object: the reader the answers are parsed with accepts the
// repeat until the object is first read and then throws, so an answer repeating a field is found here first and refused as
// a try with its reason, never left to stop a pass.
// see: A retry names each thing the check refused, and a section refused on its third retry is left out
public static class JsonAnswers
{
    // The first field an object of the answer names twice, none where it repeats none or is not JSON at all.
    public static string? RepeatedField(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        var trimmed = text.Trim();
        var start = trimmed.IndexOfAny(['{', '[']);

        if (start < 0)
        {
            return null;
        }

        var reader = new Utf8JsonReader(Encoding.UTF8.GetBytes(trimmed[start..]), new JsonReaderOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip });
        var objects = new Stack<HashSet<string>?>();

        try
        {
            while (reader.Read())
            {
                switch (reader.TokenType)
                {
                    case JsonTokenType.StartObject:
                        objects.Push(new HashSet<string>(StringComparer.Ordinal));
                        break;
                    case JsonTokenType.StartArray:
                        objects.Push(null);
                        break;
                    case JsonTokenType.EndObject:
                    case JsonTokenType.EndArray:
                        if (objects.Count > 0)
                        {
                            objects.Pop();
                        }

                        if (objects.Count == 0)
                        {
                            return null;
                        }

                        break;
                    case JsonTokenType.PropertyName:
                        if (objects.Count > 0 && objects.Peek() is { } names && !names.Add(reader.GetString() ?? string.Empty))
                        {
                            return reader.GetString();
                        }

                        break;
                }
            }
        }
        catch (JsonException)
        {
            return null;
        }

        return null;
    }
}
