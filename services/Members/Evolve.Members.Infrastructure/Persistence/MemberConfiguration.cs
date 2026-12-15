using Evolve.Members.Domain.Members;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace Evolve.Members.Infrastructure.Persistence;

// internal: τη χρησιμοποιεί μόνο το MembersDbContext
internal sealed class MemberConfiguration : IEntityTypeConfiguration<Member>
{
    public void Configure(EntityTypeBuilder<Member> builder)
    {
        // Το Id το δίνει πάντα ο Domain με Guid v7 (ADR 0011), ποτέ ο EF Core ή η βάση
        builder.Property(member => member.Id).ValueGeneratedNever();

        // Το όριο έρχεται από τον Domain, ώστε στήλη και κανόνας να μη διαφέρουν ποτέ
        builder.Property(member => member.FirstName).HasMaxLength(Member.NameMaxLength);
        builder.Property(member => member.LastName).HasMaxLength(Member.NameMaxLength);

        // Ο κηδεμόνας είναι άλλο μέλος στον ίδιο πίνακα (ADR 0012).
        // Κενά HasOne/WithMany: το Member κρατά μόνο το GuardianId, όχι αντικείμενα ή λίστα παιδιών
        builder.HasOne<Member>()
            .WithMany()
            .HasForeignKey(member => member.GuardianId)
            // Ο EF Core δεν αγγίζει τα παιδιά, άρα η βάση απορρίπτει πάντα τη διαγραφή κηδεμόνα
            .OnDelete(DeleteBehavior.ClientNoAction);
    }
}
