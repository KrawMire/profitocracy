namespace Profitocracy.Core.Exceptions;

/// <summary>
/// The backup is damaged or contains no profiles. Nothing was imported.
/// </summary>
public class InvalidBackupException : Exception
{
    public InvalidBackupException(Exception? innerException = null)
        : base("The backup is damaged or has no profiles.", innerException) { }
}
