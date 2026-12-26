using System.Text;
using DoctypeHtml.Parser;

namespace DoctypeHtml.Tests;

public class TokenizerTests
{
    [Fact] public Task Basic() => Match("Basic.html");
    [Fact] public Task Attributes() => Match("Attributes.html");
    [Fact] public Task Comments() => Match("Comments.html");
    [Fact] public Task Meta() => Match("Meta.html");
    [Fact] public Task Popover() => Match("Popover.html");
    [Fact] public Task Script() => Match("Script.html");
    [Fact] public Task Styles() => Match("Styles.html");
    [Fact] public Task Fragment() => Match("Fragment.html");
    private static async Task Match(string file)
    {
        var content = File.ReadAllText($"./TestData/{file}");
        var firstPass = new StringBuilder(content.Length);
        var firstResult = Tokenizer.Run(content.AsMemory(), TokenPrinter(m => firstPass.Append(m)));
        Assert.True(firstResult is Ok and EndOfContent);
        var firstResultString = firstPass.ToString();
        var secondPass = new StringBuilder(firstPass.Length);
        var secondResult = Tokenizer.Run(firstResultString.AsMemory(), TokenPrinter(m => secondPass.Append(m)));
        Assert.True(secondResult is Ok and EndOfContent);
        var secondResultString = secondPass.ToString();
        Console.WriteLine(firstResultString);
        Assert.Equal(firstResultString, secondResultString);
    }

    private static Action<Token> TokenPrinter(Action<string> write) => (token) =>
    {
        static string AttributeToString((string Name, string? Value) attribute)
            => attribute.Value is null ? $"{attribute.Name}"
                : attribute.Value.Length > 0 ? $"{attribute.Name}=\"{attribute.Value}\"" : $"{attribute.Name}";

        static string AttributesToString(IReadOnlyCollection<(string, string?)> attributes)
            => attributes.Count == 0 ? string.Empty : ' ' + string.Join(' ', attributes.Select(AttributeToString));

        write(token switch
        {
            DoctypeToken doctype => $"<!DOCTYPE {doctype.Name}>",
            StartTagToken start => start.SelfClosing ? $"<{start.Name}{AttributesToString(start.Attributes)} />" : $"<{start.Name}{AttributesToString(start.Attributes)}>",
            EndTagToken end => $"</{end.Name}>",
            CommentToken comment => $"<!--{comment.Data}-->",
            CharacterToken character => $"{character.Character}",
            EndOfFileToken _ => string.Empty,
            var other => throw new NotImplementedException($"Token Printer is not implemented for {other}."),
        });
    };
}