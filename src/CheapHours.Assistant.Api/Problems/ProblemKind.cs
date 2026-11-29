namespace CheapHours.Assistant.Api;

/// <summary>What went wrong: one member per CheapHours problem type, plus the client's own.</summary>
public enum ProblemKind
{
    /// <summary>Problem Details with a type the client does not know; its type, status, title and detail are kept.</summary>
    Unknown = 0,

    Validation,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict,
    IdempotencyKeyReused,
    PlanExpired,
    Unprocessable,
    CapabilityNotSupported,
    RateLimited,
    Internal,
    NotImplemented,

    /// <summary>A body that is not Problem Details, or a success body that cannot be read. Only the status is kept.</summary>
    UnexpectedResponse,

    /// <summary>CheapHours did not answer in time, or could not be reached.</summary>
    Unreachable,

    /// <summary>The call needs a setting that is not configured (the execute key); nothing was sent.</summary>
    NotConfigured,
}
