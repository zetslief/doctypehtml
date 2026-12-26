using System.Diagnostics.CodeAnalysis;

namespace DoctypeHtml.Parser;

public readonly union Result<T, E>(T, E, EmptyUnionError)
{
    public Result<U, E> Map<U>(Func<T, U> func) => this switch
    {
        T value => func(value),
        E error => error,
        EmptyUnionError empty => empty,
        null => new EmptyUnionError(typeof(Result<,>)),
    };

    public bool Try([NotNullWhen(true)] out T? value, [NotNullWhen(false)] out Either<E, EmptyUnionError>? error)
    {
        switch (this)
        {
            case T v: value = v; error = null; return true;
            case E e: value = default; error = e; return false;
            case EmptyUnionError empty: value = default; error = empty; return false;
            case null: value = default; error = new EmptyUnionError(typeof(Result<T, E>)); return false;
        }
    }

    public bool TryError([NotNullWhen(false)] out T? value, [NotNullWhen(true)] out Either<E, EmptyUnionError>? error)
        => !Try(out value, out error);
}

public record EmptyUnionError(Type Type)
{
    public string StackTrace { get; } = Environment.StackTrace;
}

public readonly union OneOrMany<T>(T, IEnumerable<T>);
public readonly union Either<T, U>(T, U);