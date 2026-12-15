namespace Evolve.Members.Application.Members.GetMember;

// Τι ζητάμε. Query σημαίνει ότι μόνο διαβάζει και δεν αλλάζει τίποτα
public sealed record GetMemberQuery(Guid Id);
