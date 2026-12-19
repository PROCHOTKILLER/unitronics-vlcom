using Vlcom.Core.Reporting;

namespace Vlcom.Core.Ascii;

/// <summary>Kind of PCOM protocol violation.</summary>
public enum PcomProtocolErrorKind
{
    /// <summary>The frame checksum does not match the content.</summary>
    BadChecksum,

    /// <summary>The Unit ID in the response differs from the Unit ID in the request.</summary>
    UnitIdMismatch,

    /// <summary>The two-character command code in the response differs from the expected one.</summary>
    CommandMismatch,

    /// <summary>The frame is shorter than the minimum.</summary>
    FrameTooShort,

    /// <summary>The frame does not start with the <c>/</c> character.</summary>
    BadFrameStart,

    /// <summary>The controller returned an error frame (<c>/E...</c>).</summary>
    DeviceError,

    /// <summary>The response has an unknown status character (other than <c>A</c> and <c>E</c>).</summary>
    UnexpectedStatus,

    /// <summary>The response data has a bad format or length.</summary>
    BadData,

    /// <summary>The TCP header of the response differs from the request header in bytes 0-3.</summary>
    HeaderMismatch,

    /// <summary>The serial frame exceeds the allowed length.</summary>
    FrameTooLong,
}

/// <summary>PCOM protocol error: a response arrived but is invalid (exit code 3).</summary>
public sealed class PcomProtocolException : Exception
{
    /// <summary>Creates the exception.</summary>
    /// <param name="kind">Kind of violation.</param>
    /// <param name="message">Human-readable description.</param>
    public PcomProtocolException(PcomProtocolErrorKind kind, string message)
        : base(message)
    {
        Kind = kind;
    }

    /// <summary>Kind of violation.</summary>
    public PcomProtocolErrorKind Kind { get; }

    /// <summary>Issue code in the result envelope.</summary>
    public string IssueCode => Kind == PcomProtocolErrorKind.BadChecksum
        ? ToolIssueCodes.ProtocolChecksum
        : ToolIssueCodes.ProtocolUnexpectedReply;
}
