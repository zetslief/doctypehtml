using System.Text;

using DoctypeHtml.Parser;

namespace HtmlT;

public readonly union Component(HtmlComponent, CssComponent, JsComponent, TextComponent, ListComponent);

public record HtmlComponent(string Content, Dictionary<string, Component> Children, Dictionary<string, string> DataSlots);
public record CssComponent(string Content);
public record JsComponent(string Content);

public record TextComponent(string Content);
public record ListComponent(IEnumerable<HtmlComponent> Components);

public sealed class HtmlTemplate()
{
    public Result<string, TokenizerError> Render(Component page)
    {
        var output = new StringBuilder(1000);
        Result<Ok, TokenizerError> result = Ok.EndOfContent();
        TokenizerError? emitError = null;
        switch (page)
        {
            case HtmlComponent html: result = Tokenizer.Run(html.Content.AsMemory(), t =>
            {
                var stringOrError = TokenToString(html, t);
                switch (stringOrError)
                {
                    case string str: output.Append(str); break;
                    case TokenizerError error: emitError = error; break;
                }
            }); break;
            case CssComponent css: output.Append($"<style>{css.Content}</style>"); break;
            case JsComponent js: output.Append($"<script>{js.Content}</script>"); break;
            case TextComponent text: output.Append(text.Content); break;
            case ListComponent list:
                foreach (var item in list.Components)
                {
                    switch (Render(item))
                    {
                        case string str:  output.Append(str); break;
                        case TokenizerError error: result = error; break;
                    }
                }
                break;
        }
        return emitError.HasValue ? emitError.Value
            : result switch
            {
                TokenizerError error => error,
                var other => output.ToString(),
            };
    }

    private Result<string, TokenizerError> TokenToString(HtmlComponent html, Token token) => token switch
    {
        DoctypeToken doctype => $"<!DOCTYPE {doctype.Name}>",
        StartTagToken startTag => startTag.SelfClosing ? SelfClosingTagToString(html, startTag) : OpenTagToString(html, startTag),
        EndTagToken endTag => $"</{endTag.Name}>",
        CharacterToken character => $"{character.Character}",
        CommentToken comment => $"<!--{comment.Data}-->",
        EndOfFileToken _ => string.Empty,
        var unknown => throw new NotImplementedException($"Token is not supported: {unknown}"),
    };

    private Result<string, TokenizerError> SelfClosingTagToString(HtmlComponent component, StartTagToken token)
        => component.Children.TryGetValue(token.Name, out var found) ? Render(found) : OpenTagToString(component, token);

    private static string OpenTagToString(HtmlComponent component, StartTagToken token)
    {
        StringBuilder builder = new(100);
        builder.Append('<');
        builder.Append(token.Name);
        foreach (var (name, value) in token.Attributes)
        {
            if (component.DataSlots.TryGetValue(name, out var nameSlot))
            {
                if (string.IsNullOrEmpty(nameSlot)) continue; // removing attribute -> full skip.
                builder.Append(' ');
                builder.Append(nameSlot);
            }
            else
            {
                builder.Append(' ');
                builder.Append(name);
            }
            if (value is null) continue;
            builder.Append("='");
            builder.Append(component.DataSlots.TryGetValue(value, out var valueSlot) ? valueSlot : value);
            builder.Append('\'');
        }
        builder.Append(token.SelfClosing ? " />" : ">");
        return builder.ToString();
    }
}

public class ComponentBuilder(Component initialComponent)
{
    private readonly Component _component = initialComponent;

    public static HtmlComponentBuilder FromHtml(string content) => new(new HtmlComponent(content, [], []));
    public static ComponentBuilder FromCss(params IEnumerable<string> styles) => new(new CssComponent(string.Join('\n', styles)));
    public static ComponentBuilder FromJs(params IEnumerable<string> scripts) => new(new JsComponent(string.Join('\n', scripts)));

    public static TextComponent Text(string content) => new(content);
    public static ListComponent List(IEnumerable<HtmlComponentBuilder> components) => new(components.Select(c => c.Build()));

    public Component Build() => _component;
}

public class HtmlComponentBuilder(HtmlComponent initialComponent)
{
    private readonly HtmlComponent _component = initialComponent;

    public HtmlComponentBuilder AddChild(string name, Component child) { _component.Children[name] = child; return this; }
    public HtmlComponentBuilder AddData(string slot, string value) { _component.DataSlots[slot] = value; return this; }

    public HtmlComponent Build() => _component;
}