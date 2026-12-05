namespace Infrastructure.Exceptions;

/// <summary>
/// The request conflicts with the current state of a resource (duplicate unique value,
/// resource still in use, ...). Controllers map it to HTTP 409.
/// Derives from InvalidOperationException so that, if not caught, the global
/// ExceptionMiddleWare still answers 400 instead of 500.
/// </summary>
public class ConflictException : InvalidOperationException
{
    public ConflictException(string message) : base(message) { }
}
