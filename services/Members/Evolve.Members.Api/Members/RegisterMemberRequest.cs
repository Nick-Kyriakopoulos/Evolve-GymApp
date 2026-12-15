namespace Evolve.Members.Api.Members;

// Ό,τι στέλνει ο client, πριν ελεγχθεί. Όλα με ερωτηματικό, γιατί όλα μπορεί να λείπουν.
// Με σκέτο DateOnly, μια ημερομηνία που λείπει θα γινόταν σιωπηλά 0001-01-01
public sealed record RegisterMemberRequest(string? FirstName, string? LastName, DateOnly? DateOfBirth);
