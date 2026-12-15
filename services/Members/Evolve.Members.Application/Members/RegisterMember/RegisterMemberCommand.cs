namespace Evolve.Members.Application.Members.RegisterMember;

// Command σημαίνει ότι αλλάζει δεδομένα, σε αντίθεση με το Query.
// DateOnly χωρίς ερωτηματικό: όταν φτάσει εδώ, η ημερομηνία υπάρχει σίγουρα
public sealed record RegisterMemberCommand(string FirstName, string LastName, DateOnly DateOfBirth);
