using System.Net;

namespace HelpDesk.Mvc.Services;

public sealed class ApiRequestException : Exception
{
    public ApiRequestException(HttpStatusCode? statusCode, string message, Exception? innerException = null)
        : base(message, innerException)
    {
        StatusCode = statusCode;
    }

    public HttpStatusCode? StatusCode { get; }
}
