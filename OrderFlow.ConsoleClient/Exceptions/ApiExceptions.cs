using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading.Tasks;

namespace OrderFlow.ConsoleClient.Exceptions;
public sealed class ApiException : Exception
{
    public HttpStatusCode? StatusCode { get; }
    public string? RawBody { get; }

    public ApiException(
        string message,
        HttpStatusCode? statusCode = null,
        string? rawBody = null)
        : base(message)
    {
        StatusCode = statusCode;
        RawBody = rawBody;
    }
}
