using Evolve.Members.Domain.Members;

using Microsoft.EntityFrameworkCore;

namespace Evolve.Members.Application;

public interface IMembersDbContext
{
    // Ο πίνακας των μελών. Μόνο get: ο handler κάνει queries και Add, δεν αντικαθιστά το DbSet
    DbSet<Member> Members { get; }

    // Γράφει όλες τις εκκρεμείς αλλαγές σε ένα transaction και επιστρέφει πόσες εγγραφές άλλαξαν.
    // Χωρίς = default: ο compiler υποχρεώνει τον handler να περάσει το token του request
    Task<int> SaveChangesAsync(CancellationToken cancellationToken);
}
