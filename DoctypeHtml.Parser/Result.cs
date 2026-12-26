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
}

public record EmptyUnionError(Type Type)
{
    public string StackTrace { get; } = Environment.StackTrace;
}

public readonly union OneOrMany<T>(T, IEnumerable<T>);