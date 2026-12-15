using Microsoft.AspNetCore.Http.HttpResults;

namespace Evolve.Members.Api;

// Το μοναδικό σημείο που ορίζει πώς μοιάζει ένα λάθος: ProblemDetails με code (ADR 0011)
public static class ApiProblem
{
    public static ProblemHttpResult Create(int statusCode, string code, string detail)
    {
        return TypedResults.Problem(
            detail: detail,
            statusCode: statusCode,
            extensions: new Dictionary<string, object?> { ["code"] = code });
    }
}
