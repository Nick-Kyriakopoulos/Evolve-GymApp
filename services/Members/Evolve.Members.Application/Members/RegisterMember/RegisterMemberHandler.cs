using Evolve.Members.Domain.Members;

namespace Evolve.Members.Application.Members.RegisterMember;

public sealed class RegisterMemberHandler(IMembersDbContext dbContext, GymClock clock)
{
    // Επιστρέφει μόνο το Id. Όποιος θέλει όλο το μέλος καλεί το GET
    public async Task<Guid> HandleAsync(RegisterMemberCommand command, CancellationToken cancellationToken)
    {
        // Όλοι οι κανόνες είναι στον Domain. Αν κάποιος παραβιαστεί, πετά DomainException
        // και δεν φτάνουμε ποτέ στην αποθήκευση
        Member member = Member.Create(
            command.FirstName,
            command.LastName,
            command.DateOfBirth,
            clock.GetToday());

        // Το Add μόνο σημειώνει το μέλος. Το INSERT γίνεται στο SaveChangesAsync
        dbContext.Members.Add(member);
        await dbContext.SaveChangesAsync(cancellationToken);

        return member.Id;
    }
}
