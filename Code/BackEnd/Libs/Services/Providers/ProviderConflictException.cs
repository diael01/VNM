namespace Services.Providers;

/// <summary>
/// The request conflicts with existing data (duplicate Code, or provider still in use).
/// Controllers map it to 409 Conflict. Derives from InvalidOperationException so the global
/// exception middleware still answers 400 (not 500) if a caller does not handle it.
/// </summary>
public sealed class ProviderConflictException : InvalidOperationException
{
    public ProviderConflictException(string message, Exception? innerException = null)
        : base(message, innerException)
    {
    }
}
