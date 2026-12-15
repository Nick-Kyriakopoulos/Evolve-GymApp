using Microsoft.EntityFrameworkCore;

namespace Evolve.Members.Application.Members.GetMember;

// Η βάση έρχεται από το DI, μέσω του interface (ADR 0002).
// Κατάληξη Handler και μέθοδος HandleAsync: η σύμβαση που αναγνωρίζει το WolverineFx
public sealed class GetMemberHandler(IMembersDbContext dbContext)
{
    // null σημαίνει «δε βρέθηκε». Το 404 το αποφασίζει το Api, όχι ο handler
    public Task<MemberResponse?> HandleAsync(GetMemberQuery query, CancellationToken cancellationToken)
    {
        return dbContext.Members
            .Where(member => member.Id == query.Id)
            // Το Select γίνεται μέρος της SQL: έρχονται μόνο αυτές οι στήλες,
            // και ο EF Core δεν παρακολουθεί αλλαγές σε κάτι που μόνο διαβάζουμε
            .Select(member => new MemberResponse(
                member.Id,
                member.FirstName,
                member.LastName,
                member.DateOfBirth,
                member.GuardianId))
            .SingleOrDefaultAsync(cancellationToken);
    }
}
