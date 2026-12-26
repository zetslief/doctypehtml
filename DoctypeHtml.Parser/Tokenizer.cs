using System.Collections.Immutable;

namespace DoctypeHtml.Parser;

public readonly union TokenizerError(UnknownEnum, UnknownInput, NotImplemented, MissingBuilder);

public record UnknownEnum(Type Type, object Value);
public record UnknownInput(string Message);
public record NotImplemented(string Message);
public record MissingBuilder(string Message, OneOrMany<Type> Expected, IBuilder? Current);

public readonly union Ok(Continue, EndOfContent);
public readonly record struct Continue(Context Context);
public readonly record struct EndOfContent;

public static class TokenizerErrorExtensions
{
    extension(TokenizerError)
    {
        public static TokenizerError UnknownEnum(Type type, object value) => new UnknownEnum(type, value);
        public static TokenizerError UnknownInput(string message) => new UnknownInput(message);
        public static TokenizerError NotImplemented(string message) => new NotImplemented(message);
        public static TokenizerError MissingBuilder<T>(string message, IBuilder? current) where T: IBuilder => new MissingBuilder(message, typeof(T), current);
        public static TokenizerError MissingBuilders(string message, IEnumerable<Type> expected, IBuilder? current) => new MissingBuilder(message, expected, current);
    }

    extension(Ok)
    {
        public static Ok Continue(Context context) => new Continue(context);
        public static Ok EndOfContent() => new EndOfContent();
    }
}

public static class Tokenizer
{
    private const char ReplacementChar = '\uFFFD';

    public static Result<Ok, TokenizerError> Run(ReadOnlyMemory<char> content, Action<Token> tokenEmitCallback)
    {
        Result<Ok, TokenizerError> result = Ok.Continue(new(content, tokenEmitCallback));
        while (result is Ok and Continue @continue)
        {
            result = ProcessNextToken(@continue.Context);
            // Console.WriteLine($"Result: {result.Value} {(result.Value as Ok?)?.Value} | {@continue.Context}");
        }
        return result;
    }

    private static Result<Ok, TokenizerError> ProcessNextToken(Context context) => context.State switch
    {
        State.Data => ProcessData(context),
        State.TagOpen => ProcessTagOpen(context),
        State.MarkupDeclarationOpen => ProcessMarkupDeclarationOpen(context),
        State.Doctype => ProcessDoctype(context),
        State.BeforeDoctypeName => ProcessBeforeDoctypeName(context),
        State.DoctypeName => ProcessDoctypeName(context),
        State.TagName => ProcessTagName(context),
        State.EndTagOpen => ProcessEndTagOpen(context),
        State.BeforeAttributeName => ProcessBeforeAttributeName(context),
        State.AttributeName => ProcessAttributeName(context),
        State.AfterAttributeName => ProcessAfterAttributeName(context),
        State.BeforeAttributeValue => ProcessBeforeAttributeValue(context),
        State.AttributeValueSingleQuoted => ProcessAttributeValueSingleQuoted(context),
        State.AttributeValueDoubleQuoted => ProcessAttributeValueDoubleQuoted(context),
        State.AfterAttributeValueQuoted => ProcessAfterAttributeValueQuoted(context),
        State.SelfClosingStartTag => ProcsesSelfClosingStartTag(context),
        State.CommentStart => ProcessCommentStart(context),
        State.Comment => ProcessComment(context),
        State.CommentEndDash => ProcessCommentEndDash(context),
        State.CommentEnd => ProcessCommentEnd(context),
        State.CommentLessThanSign => ProcessCommentLessThanSign(context),
        _ => TokenizerError.UnknownEnum(typeof(State), context.State),
    };

    private static Result<Ok, TokenizerError> ProcessData(Context context)
    {
        if (!context.TryConsumeNextInput(out var currentInput))
        {
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }
        switch (currentInput)
        {
            case '&':
                return TokenizerError.UnknownInput($"{nameof(ProcessData)} cannot handle '{currentInput}' yet.");
            case '<':
                context.State = State.TagOpen;
                return Ok.Continue(context);
            case '\u0000':
                // TODO: process parse error properly.
                context.Emit(new CharacterToken(currentInput.Value));
                return Ok.Continue(context);
            default:
                context.Emit(new CharacterToken(currentInput.Value));
                return Ok.Continue(context);
        }
    }

    private static Result<Ok, TokenizerError> ProcessTagOpen(Context context)
    {
        if (!context.TryConsumeNextInput(out var currentInput))
        {
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent(); ;
        }
        switch (currentInput)
        {
            case '!':
                context.State = State.MarkupDeclarationOpen; return Ok.Continue(context);
            case '/':
                context.State = State.EndTagOpen; return Ok.Continue(context);
            case var asciiAlpha when char.IsAsciiLetter(currentInput.Value):
                context.CurrentTokenBuilder = new StartTagToken.Builder();
                context.ReconsumeInState(State.TagName);
                return Ok.Continue(context);
            default:
                return TokenizerError.UnknownInput($"{nameof(ProcessTagOpen)} cannot handle '{currentInput}' yet.");
        }
    }

    private static Result<Ok, TokenizerError> ProcessMarkupDeclarationOpen(Context context)
    {
        const string doctype = "DOCTYPE";
        const string twoHyphenMinus = "--";
        var maybeDoctype = context.TryPeek(doctype.Length);
        if (maybeDoctype.Equals(doctype, StringComparison.InvariantCultureIgnoreCase))
        {
            context.Consume(doctype.Length);
            context.State = State.Doctype;
            return Ok.Continue(context);
        }
        var maybeTwoHyphenMinus = context.TryPeek(twoHyphenMinus.Length);
        if (maybeTwoHyphenMinus.Equals(twoHyphenMinus, StringComparison.InvariantCultureIgnoreCase))
        {
            context.Consume(twoHyphenMinus.Length);
            context.CurrentTokenBuilder = new CommentToken.Builder();
            context.State = State.CommentStart;
            return Ok.Continue(context);
        }
        else return TokenizerError.NotImplemented($"{nameof(ProcessMarkupDeclarationOpen)}");
    }

    private static Result<Ok, TokenizerError> ProcessDoctype(Context context)
    {
        if (!context.TryConsumeNextInput(out var currentInput)) return TokenizerError.NotImplemented($"EOF in {nameof(ProcessDoctype)} is not implemented.");
        if (IsWhiteSpaceOrSeparator(currentInput.Value))
        {
            context.State = State.BeforeDoctypeName;
            return Ok.Continue(context);
        }
        return TokenizerError.NotImplemented($"{nameof(ProcessDoctype)}: '{currentInput}' {context}");
    }

    private static Result<Ok, TokenizerError> ProcessBeforeDoctypeName(Context context)
    {
        var success = context.TryConsumeNextInput(out var maybeCurrentInput);
        while (success && IsWhiteSpaceOrSeparator(maybeCurrentInput!.Value))
        {
            success = context.TryConsumeNextInput(out maybeCurrentInput);
        }
        if (!success) return TokenizerError.NotImplemented($"{nameof(ProcessBeforeDoctypeName)}: '{maybeCurrentInput}' {context}");
        var currentInput = maybeCurrentInput!.Value;
        if (char.IsAsciiLetterUpper(currentInput))
        {
            context.CurrentTokenBuilder = new DoctypeToken.Builder().AppendToName(currentInput);
            context.State = State.DoctypeName;
        }
        else if (IsNull(currentInput))
        {
            context.CurrentTokenBuilder = new DoctypeToken.Builder().AppendToName('\uFFFD');
            context.State = State.DoctypeName;
        }
        else if (currentInput == '>') return TokenizerError.NotImplemented($"{nameof(ProcessBeforeDoctypeName)}: handling '>' token.");
        else
        {
            context.CurrentTokenBuilder = new DoctypeToken.Builder().AppendToName(currentInput);
            context.State = State.DoctypeName;
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessDoctypeName(Context context)
    {
        if (context.CurrentTokenBuilder is not DoctypeToken.Builder doctypeTokenBuilder) return TokenizerError.MissingBuilder<DoctypeToken.Builder>($"Doctype token builder is not present.", context.CurrentTokenBuilder);
        if (!context.TryConsumeNextInput(out var maybeCurrentInput)) return TokenizerError.NotImplemented($"EOF in {nameof(ProcessDoctypeName)} is not implemented.");
        var currentInput = maybeCurrentInput.Value;
        if (IsWhiteSpaceOrSeparator(currentInput))
        {
            context.State = State.AfterDoctypeName;
        }
        else if (currentInput == '>')
        {
            context.State = State.Data;
            context.EmitCurrent();
        }
        else if (char.IsAsciiLetterUpper(currentInput))
        {
            doctypeTokenBuilder.AppendToName(char.ToLowerInvariant(currentInput));
        }
        else if (IsNull(currentInput))
        {
            // TODO: handle parse error.
            doctypeTokenBuilder.AppendToName(ReplacementChar);
        }
        else
        {
            doctypeTokenBuilder.AppendToName(currentInput);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessTagName(Context context)
    {
        if (!context.TryConsumeNextInput(out var maybeCurrentInput)) return TokenizerError.NotImplemented($"EOF in {nameof(ProcessDoctypeName)} is not implemented.");
        var currentInput = maybeCurrentInput.Value;
        char? addToBuilder = null;
        if (IsWhiteSpaceOrSeparator(currentInput)) context.State = State.BeforeAttributeName;
        else if (char.IsAsciiLetterUpper(currentInput)) addToBuilder = char.ToLowerInvariant(currentInput);
        else if (IsNull(currentInput))
        {
            // TODO: process parse error properly.
            addToBuilder = ReplacementChar;
        }
        else if (currentInput == '>')
        {
            context.State = State.Data;
            context.EmitCurrent();
        }
        else addToBuilder = currentInput;
        if (addToBuilder is null) return Ok.Continue(context);
        switch (context.CurrentTokenBuilder)
        {
            case StartTagToken.Builder startBuilder: startBuilder.AppendToName(addToBuilder.Value); break;
            case EndTagToken.Builder endBuilder: endBuilder.AppendToName(addToBuilder.Value); break;
            default: return TokenizerError.MissingBuilders("Start tag token builder is not present.", [typeof(StartTagToken.Builder), typeof(EndTagToken.Builder)], context.CurrentTokenBuilder);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessEndTagOpen(Context context)
    {
        if (!context.TryConsumeNextInput(out var maybeCurrentInput)) return TokenizerError.NotImplemented($"EOF in {nameof(ProcessDoctypeName)} is not implemented.");
        var currentInput = maybeCurrentInput.Value;
        if (char.IsAsciiLetter(currentInput))
        {
            context.CurrentTokenBuilder = new EndTagToken.Builder();
            context.ReconsumeInState(State.TagName);
        }
        else if (currentInput == '>')
        {
            // TODO: process parse error properly.
            context.State = State.Data;
        }
        else
        {
            // TODO: This is an invalid-first-character-of-tag-name parse error. Create a comment token whose data is the empty string. Reconsume in the bogus comment state.
            return TokenizerError.NotImplemented($"{nameof(ProcessEndTagOpen)}: '{currentInput}' {context}");
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessBeforeAttributeName(Context context)
    {
        var maybeCurrentInput = ConsumeAndSkipAllOf(context, '\t', '\n', '\f', ' ');
        if (maybeCurrentInput is null or '/' or '>')
        {
            context.ReconsumeInState(State.AfterAttributeName);
            return Ok.Continue(context);
        }
        var currentInput = maybeCurrentInput.Value;
        if (IsWhiteSpaceOrSeparator(currentInput)) return Ok.Continue(context);
        else if (currentInput == '=') return TokenizerError.NotImplemented($"{nameof(ProcessBeforeAttributeName)} is not implemented for '=' case");
        else
        {
            var builder = context.GetCurrentTokenBuilder<StartTagToken.Builder>();
            builder.StartAttribute();
            context.ReconsumeInState(State.AttributeName);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessAttributeName(Context context)
    {
        context.TryConsumeNextInput(out var maybeCurrentInput);
        if (maybeCurrentInput is null or '\t' or '\n' or '\f' or ' ' or '/' or '>')
        {
            context.ReconsumeInState(State.AfterAttributeName);
            return Ok.Continue(context);
        }
        var currentInput = maybeCurrentInput.Value;
        if (currentInput == '=')
        {
            context.State = State.BeforeAttributeValue;
            return Ok.Continue(context);
        }
        var builder = context.GetCurrentTokenBuilder<StartTagToken.Builder>();
        if (char.IsAsciiLetterUpper(currentInput)) builder.AppendAttributeName(char.ToLowerInvariant(currentInput));
        else if (currentInput == '\0')
        {
            // TODO: This is an unexpected-null-character parse error.
            builder.AppendAttributeName(ReplacementChar);
        }
        else if (currentInput is '"' or '\'' or '<')
        {
            // TODO: This is an unexpected-character-in-attribute-name parse error.
            builder.AppendAttributeName(currentInput);
        }
        else
        {
            builder.AppendAttributeName(currentInput);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessAfterAttributeName(Context context)
    {
        var maybeCurrentInput = ConsumeAndSkipAllOf(context, '\t', '\n', '\f', ' ');
        if (maybeCurrentInput is null)
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }
        var currentInput = maybeCurrentInput.Value;
        if (currentInput is '/') context.State = State.SelfClosingStartTag;
        else if (currentInput is '=') context.State = State.BeforeAttributeValue;
        else if (currentInput is '>')
        {
            context.State = State.Data;
            context.EmitCurrent();
        }
        else
        {
            context.GetCurrentTokenBuilder<StartTagToken.Builder>()
                .StartAttribute();
            context.ReconsumeInState(State.AttributeName);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessBeforeAttributeValue(Context context)
    {
        var maybeCurrentInput = ConsumeAndSkipAllOf(context, '\t', '\n', '\f', ' ');
        if (maybeCurrentInput is '"') context.State = State.AttributeValueDoubleQuoted;
        else if (maybeCurrentInput is '\'') context.State = State.AttributeValueSingleQuoted;
        else if (maybeCurrentInput is '>')
        {
            // TODO: This is a missing-attribute-value parse error.
            context.State = State.Data;
            context.EmitCurrent();
        }
        else context.ReconsumeInState(State.AttributeValueUnquoted);
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessAttributeValueSingleQuoted(Context context)
    {
        context.TryConsumeNextInput(out var maybeCurrentInput);
        if (maybeCurrentInput is null)
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }
        var currentInput = maybeCurrentInput.Value;
        if (currentInput is '\'') context.State = State.AfterAttributeValueQuoted;
        else if (currentInput is '&')
        {
            context.ReturnState = State.AttributeValueSingleQuoted;
            context.State = State.CharacterReference;
        }
        else
        {
            var builder = context.GetCurrentTokenBuilder<StartTagToken.Builder>();
            if (currentInput is '\0')
            {
                // TODO: This is an unexpected-null-character parse error.
                builder.AppendAttributeValue(ReplacementChar);
            }
            else builder.AppendAttributeValue(currentInput);
        }
        return Ok.Continue(context);
    }


    private static Result<Ok, TokenizerError> ProcessAttributeValueDoubleQuoted(Context context)
    {
        context.TryConsumeNextInput(out var maybeCurrentInput);
        if (maybeCurrentInput is null)
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }
        var currentInput = maybeCurrentInput.Value;
        if (currentInput is '"')
        {
            context.State = State.AfterAttributeValueQuoted;
        }
        else if (currentInput is '&')
        {
            context.ReturnState = State.AttributeValueDoubleQuoted;
            context.State = State.CharacterReference;
        }
        else
        {
            var builder = context.GetCurrentTokenBuilder<StartTagToken.Builder>();
            if (currentInput is '\0')
            {
                // TODO: This is an unexpected-null-character parse error.
                builder.AppendAttributeValue(ReplacementChar);
            }
            else builder.AppendAttributeValue(currentInput);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessAfterAttributeValueQuoted(Context context)
    {
        context.TryConsumeNextInput(out var maybeCurrentInput);
        if (maybeCurrentInput is null)
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }

        var currentInput = maybeCurrentInput.Value;
        if (currentInput is '\t' or '\n' or '\f' or ' ')
        {
            context.State = State.BeforeAttributeName;
        }
        else if (currentInput is '/')
        {
            context.State = State.SelfClosingStartTag;
        }
        else if (currentInput is '>')
        {
            context.State = State.Data;
            context.EmitCurrent();
        }
        else
        {
            // TODO: This is a missing-whitespace-between-attributes parse error.
            context.ReconsumeInState(State.BeforeAttributeName);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcsesSelfClosingStartTag(Context context)
    {
        if (!context.TryConsumeNextInput(out var currentInput))
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }
        if (currentInput is '>')
        {
            var builder = context.GetCurrentTokenBuilder<StartTagToken.Builder>();
            builder.SelfClosing = true;
            context.State = State.Data;
            context.EmitCurrent();
        }
        else
        {
            // TODO:  This is an unexpected-solidus-in-tag parse error. Reconsume in the before attribute name state.
            context.ReconsumeInState(State.BeforeAttributeName);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessCommentStart(Context context)
    {
        context.TryConsumeNextInput(out var maybeCurrentInput);
        if (maybeCurrentInput is '-') context.State = State.CommentStartDash;
        else if (maybeCurrentInput is '>')
        {
            // TODO:  This is an abrupt-closing-of-empty-comment parse error. Switch to the data state. Emit the current comment token.
            context.State = State.Data;
            context.EmitCurrent();
        }
        else context.ReconsumeInState(State.Comment);
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessComment(Context context)
    {
        if (!context.TryConsumeNextInput(out var currentInput))
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }

        if (currentInput is '-')
        {
            context.State = State.CommentEndDash;
            return Ok.Continue(context);
        }

        var builder = context.GetCurrentTokenBuilder<CommentToken.Builder>();
        if (currentInput is '<')
        {
            builder.Data.Append(currentInput);
            context.State = State.CommentLessThanSign;
        }
        else if (currentInput is '\0')
        {
            // TODO: This is an unexpected-null-character parse error. Append a U+FFFD REPLACEMENT CHARACTER character to the comment token's data.
            builder.Data.Append(ReplacementChar);
        }
        else builder.Data.Append(currentInput);
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessCommentEndDash(Context context)
    {
        if (!context.TryConsumeNextInput(out var currentInput))
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }
        if (currentInput is '-') context.State = State.CommentEnd;
        else
        {
            var builder = context.GetCurrentTokenBuilder<CommentToken.Builder>();
            builder.Data.Append(currentInput);
            context.ReconsumeInState(State.Comment);
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessCommentEnd(Context context)
    {
        if (!context.TryConsumeNextInput(out var currentInput))
        {
            // This is an eof-in-tag parse error. Emit an end-of-file token.
            context.Emit(new EndOfFileToken());
            return Ok.EndOfContent();
        }
        if (currentInput is '>')
        {
            context.State = State.Data;
            context.EmitCurrent();
        }
        else if (currentInput is '!') context.State = State.CommentEndBang;
        else
        {
            var builder = context.GetCurrentTokenBuilder<CommentToken.Builder>();
            if (currentInput is '-')
            {
                builder.Data.Append(currentInput);
            }
            else
            {
                builder.Data.Append("--");
                context.ReconsumeInState(State.Comment);
            }
        }
        return Ok.Continue(context);
    }

    private static Result<Ok, TokenizerError> ProcessCommentLessThanSign(Context context)
    {
        context.TryConsumeNextInput(out var maybeCurrentInput);
        if (maybeCurrentInput is '!')
        {
            var builder = context.GetCurrentTokenBuilder<CommentToken.Builder>();
            builder.Data.Append(maybeCurrentInput.Value);
            context.State = State.CommentLessThanSignBang;
        }
        else if (maybeCurrentInput is '<') context.GetCurrentTokenBuilder<CommentToken.Builder>().Data.Append(maybeCurrentInput.Value);
        else context.ReconsumeInState(State.Comment);
        return Ok.Continue(context);
    }

    private static bool IsWhiteSpaceOrSeparator(char value) => value == ' ' || value == '\t' || value == '\u000A' || value == '\u000C';
    private static bool IsNull(char value) => value == '\u0000';

    private static char? ConsumeAndSkipAllOf(Context context, params ImmutableArray<char> chars)
    {
        context.TryConsumeNextInput(out var maybeCurrentInput);
        while (maybeCurrentInput is not null && chars.Contains(maybeCurrentInput.Value))
        {
            context.TryConsumeNextInput(out maybeCurrentInput);
            continue;
        }
        return maybeCurrentInput;
    }

    public enum State
    {
        Data,
        RcDatA,
        RawText,
        ScriptData,
        PlainText,
        TagOpen,
        EndTagOpen,
        TagName,
        RcDataLessThanSign,
        RcDataEndTagOpen,
        RcDataEndTagName,
        RawTextLessThanSign,
        RawTextEndTagOpen,
        RawTextEndTagName,
        ScriptDataLessThanSign,
        ScriptDataEndTagOpen,
        ScriptDataEndTagName,
        ScriptDataEscapeStart,
        ScriptDataEscapeStartDash,
        ScriptDataEscaped,
        ScriptDataEscapedDash,
        ScriptDataEscapedDashDash,
        ScriptDataEscapedLessThanSign,
        ScriptDataEscapedEndTagOpen,
        ScriptDataEscapedEndTagName,
        ScriptDataDoubleEscapeStart,
        ScriptDataDoubleEscaped,
        ScriptDataDoubleEscapedDash,
        ScriptDataDoubleEscapedDashDash,
        ScriptDataDoubleEscapedLessThanSign,
        ScriptDataDoubleEscapeEnd,
        BeforeAttributeName,
        AttributeName,
        AfterAttributeName,
        BeforeAttributeValue,
        AttributeValueDoubleQuoted,
        AttributeValueSingleQuoted,
        AttributeValueUnquoted,
        AfterAttributeValueQuoted,
        SelfClosingStartTag,
        BogusComment,
        MarkupDeclarationOpen,
        CommentStart,
        CommentStartDash,
        Comment,
        CommentLessThanSign,
        CommentLessThanSignBang,
        CommentLessThanSignBangDash,
        CommentLessThanSignBangDashDash,
        CommentEndDash,
        CommentEnd,
        CommentEndBang,
        Doctype,
        BeforeDoctypeName,
        DoctypeName,
        AfterDoctypeName,
        AfterDoctypePublicKeyword,
        BeforeDoctypePublicIdentifier,
        DoctypePublicIdentifierDoubleQuoted,
        DoctypePublicIdentifierSingleQuoted,
        AfterDoctypePublicIdentifier,
        BetweenDoctypePublicAndSystemIdentifiers,
        AfterDoctypeSystemKeyword,
        BeforeDoctypeSystemIdentifier,
        DoctypeSystemIdentifierDoubleQuoted,
        DoctypeSystemIdentifierSingleQuoted,
        AfterDoctypeSystemIdentifier,
        BogusDoctype,
        CdataSection,
        CdataSectionBracket,
        CdataSectionEnd,
        CharacterReference,
        NamedCharacterReference,
        AmbiguousAmpersand,
        NumericCharacterReference,
        HexadecimalCharacterReferenceStart,
        DecimalCharacterReferenceStart,
        HexadecimalCharacterReference,
        DecimalCharacterReference,
        NumericCharacterReferenceEnd,
    }
}