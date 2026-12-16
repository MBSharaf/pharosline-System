namespace Pharos.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; protected set; } = Guid.CreateVersion7();
    public DateTimeOffset CreatedAt { get; protected set; } = DateTimeOffset.UtcNow;
}

public interface IWorkspaceScoped
{
    Guid WorkspaceId { get; }
}

public sealed record DomainError(string Code, string Message);

public class Result
{
    public bool IsSuccess { get; }
    public DomainError? Error { get; }

    protected Result(bool isSuccess, DomainError? error)
    {
        IsSuccess = isSuccess;
        Error = error;
    }

    public static Result Success() => new(true, null);
    public static Result Failure(string code, string message) => new(false, new DomainError(code, message));
}

public sealed class Result<T> : Result
{
    public T? Value { get; }

    private Result(T value) : base(true, null) => Value = value;
    private Result(DomainError error) : base(false, error) { }

    public static Result<T> Success(T value) => new(value);
    public static new Result<T> Failure(string code, string message) => new(new DomainError(code, message));
}
