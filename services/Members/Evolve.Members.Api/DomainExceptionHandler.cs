using Evolve.Members.Domain;

using Microsoft.AspNetCore.Diagnostics;

namespace Evolve.Members.Api;

// Μετατρέπει κάθε κανόνα που παραβιάστηκε σε 400, για όλα τα endpoints μαζί (ADR 0011)
public sealed class DomainExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        // false σημαίνει «δεν είναι δικό μου». Κάθε άλλο exception είναι bug και μένει 500
        if (exception is not DomainException domainException)
        {
            return false;
        }

        await ApiProblem
            .Create(StatusCodes.Status400BadRequest, domainException.Code, domainException.Message)
            .ExecuteAsync(httpContext);

        return true;
    }
}
