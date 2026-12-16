using Evolve.Members.Domain.Members;

namespace Evolve.Members.Application.Members.RegisterMember;

public sealed class RegisterMemberHandler(IMembersDbContext dbContext, GymClock clock)
{
    // Επιστρέφει μόνο το Id. Όποιος θέλει όλο το μέλος καλεί το GET
    public Guid Handle(RegisterMemberCommand command)
    {
        // Όλοι οι κανόνες είναι στον Domain. Αν κάποιος παραβιαστεί, πετά DomainException
        // και το WolverineFx ακυρώνει το transaction
        Member member = Member.Create(
            command.FirstName,
            command.LastName,
            command.DateOfBirth,
            clock.GetToday());

        // Χωρίς SaveChangesAsync: το καλεί το WolverineFx μετά τον handler,
        // ώστε δεδομένα και μηνύματα να γράφονται στο ίδιο transaction (ADR 0002)
        dbContext.Members.Add(member);

        return member.Id;
    }
}
