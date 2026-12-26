using System.Diagnostics.CodeAnalysis;

namespace DoctypeHtml.Parser;

public readonly union Result<T, E>(T, E)
{
    public Result<U, E> Map<U>(Func<T, U> func) => this switch
    {
        T value => func(value),
        E error => error,
        null => throw new InvalidOperationException($"Union {typeof(Result<T, E>)} has no value. It was likely created via default. Hopefully would be fixed in next .net versions."),
    };

    public bool Try([NotNullWhen(true)] out T? value, [NotNullWhen(false)] out E? error)
    {
        switch (this)
        {
            case T v: value = v; error = default; return true;
            case E e: value = default; error = e; return false;
            case null: throw new InvalidOperationException($"Union {typeof(Result<T, E>)} has no value. It was likely created via default. Hopefully would be fixed in next .net versions.");
        }
    }

    public bool TryError([NotNullWhen(false)] out T? value, [NotNullWhen(true)] out E? error)
        => !Try(out value, out error);
}

public record EmptyUnionError(Type Type)
{
    public string StackTrace { get; } = Environment.StackTrace;
}

public readonly union OneOrMany<T>(T, IEnumerable<T>);
public readonly union Either<T, U>(T, U);