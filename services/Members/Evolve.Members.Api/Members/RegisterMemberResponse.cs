namespace Evolve.Members.Api.Members;

// Αντικείμενο και όχι σκέτο Guid, ώστε να προστεθεί πεδίο χωρίς να σπάσει ο client
public sealed record RegisterMemberResponse(Guid Id);
