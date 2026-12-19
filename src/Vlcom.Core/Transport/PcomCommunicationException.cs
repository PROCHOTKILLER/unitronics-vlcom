using Vlcom.Core.Reporting;

namespace Vlcom.Core.Transport;

/// <summary>Kind of communication failure.</summary>
public enum PcomCommunicationFailure
{
    /// <summary>The time limit elapsed.</summary>
    Timeout,

    /// <summary>Connection or input/output error.</summary>
    Error,
}

/// <summary>Communication error with the controller (exit code 2).</summary>
public sealed class PcomCommunicationException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="failure">Kind of failure.</param>
    /// <param name="message">Human-readable description.</param>
    /// <param name="innerException">Cause or <c>null</c>.</param>
    public PcomCommunicationException(PcomCommunicationFailure failure, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        Failure = failure;
    }

    /// <summary>Kind of failure.</summary>
    public PcomCommunicationFailure Failure { get; }

    /// <summary>Issue code in the result envelope.</summary>
    public string IssueCode => Failure == PcomCommunicationFailure.Timeout
        ? ToolIssueCodes.CommTimeout
        : ToolIssueCodes.CommError;
}
