using Evolve.Members.Contracts;
using Evolve.Members.Domain.Members;

namespace Evolve.Members.Application.Members.RegisterMember;

public sealed class RegisterMemberHandler(IMembersDbContext dbContext, GymClock clock)
{
    // Δύο αποτελέσματα: το Guid πάει στο endpoint που περιμένει απάντηση,
    // το MemberRegistered το στέλνει το WolverineFx στα άλλα services
    public (Guid, MemberRegistered) Handle(RegisterMemberCommand command)
    {
        // Όλοι οι κανόνες είναι στον Domain. Αν κάποιος παραβιαστεί, πετά DomainException,
        // το WolverineFx ακυρώνει το transaction και δεν φεύγει κανένα event
        Member member = Member.Create(
            command.FirstName,
            command.LastName,
            command.DateOfBirth,
            clock.GetToday());

        // Χωρίς SaveChangesAsync: το καλεί το WolverineFx μετά τον handler,
        // ώστε δεδομένα και μηνύματα να γράφονται στο ίδιο transaction (ADR 0002)
        dbContext.Members.Add(member);

        // Από το member και όχι από το command: ο Domain έχει κάνει trim στα ονόματα
        MemberRegistered memberRegistered = new(
            member.Id,
            member.FirstName,
            member.LastName,
            member.DateOfBirth);

        return (member.Id, memberRegistered);
    }
}
