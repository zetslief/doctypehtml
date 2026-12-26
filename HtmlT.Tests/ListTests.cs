using DoctypeHtml.Parser;

namespace HtmlT.Tests;

public class ListTests
{
    const string BasicHtml = """
    <html>
        <htmlt-component-example />
    </html>
    """;

    const string ComponentExample1 = """
    <div>
        <h1>Hello, HTML Example 1!</h1>
    </div>
    """;

    const string ComponentExample2 = """
    <div>
        <h2>Hello, HTML Example 2!</h2>
    </div>
    """;

    const string ComponentExample3 = """
    <div>
        <h3>Hello, HTML Example 3!</h3>
    </div>
    """;

    const string Expectation = """
    <html>
        <div>
        <h1>Hello, HTML Example 1!</h1>
    </div><div>
        <h2>Hello, HTML Example 2!</h2>
    </div><div>
        <h3>Hello, HTML Example 3!</h3>
    </div>
    </html>
    """;

    [Fact]
    public async Task BasicList()
    {
        var rootComponent = ComponentBuilder.FromHtml(BasicHtml)
            .AddChild("htmlt-component-example", ComponentBuilder.List([
                ComponentBuilder.FromHtml(ComponentExample1),
                ComponentBuilder.FromHtml(ComponentExample2),
                ComponentBuilder.FromHtml(ComponentExample3),
            ]))
            .Build();
        var htmlTemplate = new HtmlTemplate();
        var page = htmlTemplate.Render(rootComponent);
        Console.WriteLine(page.Value);
        switch (page)
        {
            case string str: Assert.Equal(Expectation, str); break;
            case TokenizerError error: Assert.Fail($"Tokenizer error: {error}"); break;
        }
        Test(default);
    }

    private static void Test(A a)
    {
        switch (a)
        {
            case B: Console.WriteLine("B"); break;
            case C: Console.WriteLine("C"); break;
        };
    }
}

readonly union A(B, C);
public record B();
public record C();
