namespace PowerBIAgent.Runtime.ProjectModel;

/// <summary>
/// Base exception for all Power BI Agent errors, carrying a structured error code.
/// </summary>
public class AgentException : Exception
{
    /// <summary>Structured error code (PBI-{DOMAIN}-{NUMBER}).</summary>
    public string ErrorCode { get; }

    /// <summary>Additional context details.</summary>
    public Dictionary<string, object>? Details { get; }

    /// <summary>Creates a new AgentException.</summary>
    public AgentException(string errorCode, string message, Dictionary<string, object>? details = null)
        : base(message)
    {
        ErrorCode = errorCode;
        Details = details;
    }

    /// <summary>Creates a new AgentException with an inner exception.</summary>
    public AgentException(string errorCode, string message, Exception innerException, Dictionary<string, object>? details = null)
        : base(message, innerException)
    {
        ErrorCode = errorCode;
        Details = details;
    }
}
