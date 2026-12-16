using Evolve.Members.Application.Members.GetMember;
using Evolve.Members.Application.Members.RegisterMember;

using Microsoft.AspNetCore.Http.HttpResults;

using Wolverine;

namespace Evolve.Members.Api.Members;

public static class MemberEndpoints
{
    // Όχι στο Member.ErrorCodes: αυτά τα δύο τα διαπιστώνει το Api, δεν τα πετά ο Domain
    private const string MemberNotFoundCode = "Member.NotFound";
    private const string DateOfBirthRequiredCode = "Member.DateOfBirthRequired";

    public static IEndpointRouteBuilder MapMemberEndpoints(this IEndpointRouteBuilder endpoints)
    {
        // Κοινό πρόθεμα για όλα τα endpoints των μελών
        RouteGroupBuilder members = endpoints.MapGroup("/members");

        // Το :guid απορρίπτει το /members/abc πριν φτάσει στη βάση
        members.MapGet("/{id:guid}", GetMemberAsync);
        members.MapPost("/", RegisterMemberAsync);

        return endpoints;
    }

    // Ο τύπος επιστροφής δηλώνει όλες τις απαντήσεις, και ο compiler δεν επιτρέπει άλλη.
    // Τον handler τον δίνει το DI, το id έρχεται από το URL
    private static async Task<Results<Ok<MemberResponse>, ProblemHttpResult>> GetMemberAsync(
        Guid id,
        GetMemberHandler handler,
        CancellationToken cancellationToken)
    {
        MemberResponse? member = await handler.HandleAsync(new GetMemberQuery(id), cancellationToken);

        if (member is null)
        {
            // Ο κωδικός ξεχωρίζει το «δεν υπάρχει μέλος» από το «δεν υπάρχει τέτοιο URL»
            return ApiProblem.Create(StatusCodes.Status404NotFound, MemberNotFoundCode, "Member was not found.");
        }

        return TypedResults.Ok(member);
    }

    // Το request έρχεται από το σώμα (JSON)
    private static async Task<Results<Created<RegisterMemberResponse>, ProblemHttpResult>> RegisterMemberAsync(
        RegisterMemberRequest request,
        IMessageBus bus,
        CancellationToken cancellationToken)
    {
        // Αν η ημερομηνία υπάρχει, μπαίνει στο dateOfBirth ως κανονικό DateOnly
        if (request.DateOfBirth is not DateOnly dateOfBirth)
        {
            return ApiProblem.Create(
                StatusCodes.Status400BadRequest,
                DateOfBirthRequiredCode,
                "Date of birth is required.");
        }

        // Όνομα που λείπει γίνεται κενό, και ο Domain απαντά FirstNameRequired ή LastNameRequired
        RegisterMemberCommand command = new(
            request.FirstName ?? string.Empty,
            request.LastName ?? string.Empty,
            dateOfBirth);

        // Το WolverineFx βρίσκει τον handler από τον τύπο του command και τον τυλίγει σε transaction.
        // InvokeAsync: εκτέλεση τώρα, στο ίδιο request, και αναμονή για το αποτέλεσμα
        Guid id = await bus.InvokeAsync<Guid>(command, cancellationToken);

        // 201 με header Location: πού θα βρει ο client το νέο μέλος
        return TypedResults.Created($"/members/{id}", new RegisterMemberResponse(id));
    }
}
