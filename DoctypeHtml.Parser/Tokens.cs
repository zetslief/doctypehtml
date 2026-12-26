using System.Text;

namespace DoctypeHtml.Parser;

public interface IBuilder
{
    Token Build();
}

public readonly union Token(DoctypeToken, StartTagToken, CommentToken, EndTagToken, CharacterToken, EndOfFileToken)
{
    internal static EndOfFileToken CreateEndOfFileToken() => new();
}

public record DoctypeToken(string Name)
{
    public sealed class Builder : IBuilder
    {
        private StringBuilder NameBuilder => field ??= new();
        public Builder AppendToName(char @char) { NameBuilder.Append(@char); return this; }
        public DoctypeToken Build() => new(NameBuilder.ToString());
        Token IBuilder.Build() => Build();
    }
}

public record StartTagToken(string Name, bool SelfClosing, List<(string Name, string? Value)> Attributes)
{
    public sealed class Builder : IBuilder
    {
        private StringBuilder NameBuilder => field ??= new();
        private (string Name, string? Value)? _attribute = null;
        private readonly List<(string, string?)> _attributes = [];

        public bool SelfClosing { get; set; } = false;

        public Builder AppendToName(char @char) { NameBuilder.Append(@char); return this; }

        public Builder StartAttribute()
        {
            if (_attribute.HasValue) _attributes.Add((_attribute.Value.Name, _attribute.Value.Value));
            _attribute = (string.Empty, null);
            return this;
        }

        public Builder AppendAttributeName(char value)
        {
            if (_attribute is null) throw new InvalidOperationException("Cannot append to attribute name - attribute not started.");
            _attribute = (_attribute.Value.Name + value, _attribute.Value.Value);
            return this;
        }

        public Builder AppendAttributeValue(char value)
        {
            if (_attribute is null) throw new InvalidOperationException("Cannot append to attribute value - attribute not started.");
            _attribute = (_attribute.Value.Name, (_attribute.Value.Value ?? "") + value);
            return this;
        }

        public StartTagToken Build()
        {
            if (_attribute.HasValue) _attributes.Add((_attribute.Value.Name, _attribute.Value.Value));
            return new(NameBuilder.ToString(), SelfClosing, _attributes);
        }

        Token IBuilder.Build() => Build();
    }
}

public record CommentToken(string Data)
{
    public sealed class Builder() : IBuilder
    {
        public StringBuilder Data { get; set; } = new();

        public CommentToken Build() => new(Data.ToString());
        Token IBuilder.Build() => Build();
    }
}

public record EndTagToken(string Name)
{
    public sealed class Builder : IBuilder
    {
        private StringBuilder NameBuilder => field ??= new();
        public Builder AppendToName(char @char) { NameBuilder.Append(@char); return this; }
        public EndTagToken Build() => new(NameBuilder.ToString());
        Token IBuilder.Build() => Build();
    }
}

public record CharacterToken(char Character);
public record EndOfFileToken;