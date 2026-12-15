namespace ClaimBridge.Domain.Common;

public abstract class DomainException : Exception
{
    public string ErrorCode { get; }
    public int StatusCode { get; }

    protected DomainException(string message, string errorCode, int statusCode)
        : base(message)
    {
        ErrorCode = errorCode;
        StatusCode = statusCode;
    }
}

public sealed class NotFoundException : DomainException
{
    public NotFoundException(string message, string errorCode = "resource_not_found")
        : base(message, errorCode, 404)
    {
    }
}

public sealed class ConflictException : DomainException
{
    public ConflictException(string message, string errorCode = "resource_conflict")
        : base(message, errorCode, 409)
    {
    }
}

public sealed class UnauthorizedDomainException : DomainException
{
    public UnauthorizedDomainException(string message, string errorCode = "unauthorized")
        : base(message, errorCode, 401)
    {
    }
}

public sealed class ForbiddenException : DomainException
{
    public ForbiddenException(string message, string errorCode = "forbidden")
        : base(message, errorCode, 403)
    {
    }
}

public sealed class BusinessRuleException : DomainException
{
    public BusinessRuleException(string message, string errorCode = "business_rule_violation")
        : base(message, errorCode, 422)
    {
    }
}
