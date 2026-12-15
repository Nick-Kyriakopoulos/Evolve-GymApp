using Evolve.Members.Application;
using Evolve.Members.Domain.Members;

using Microsoft.EntityFrameworkCore;

namespace Evolve.Members.Infrastructure.Persistence;

// Η πραγματική σύνδεση με τη βάση. Το Application βλέπει μόνο το IMembersDbContext (ADR 0002).
// Τα options (provider, connection string, retry) έρχονται απέξω, από το AddMembersInfrastructure
public sealed class MembersDbContext(DbContextOptions<MembersDbContext> options)
    : DbContext(options), IMembersDbContext
{
    // Χωρίς set, όπως το ζητά το interface. Το Set<Member>() δίνει το DbSet που κρατά ήδη ο EF Core
    public DbSet<Member> Members => Set<Member>();

    // Φορτώνει κάθε IEntityTypeConfiguration αυτού του project, άρα νέα entity δεν αλλάζει αυτό το αρχείο
    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(MembersDbContext).Assembly);
    }
}
