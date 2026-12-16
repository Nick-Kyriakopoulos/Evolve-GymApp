namespace Evolve.Members.Contracts;

// Γεγονός που έχει ήδη συμβεί, γι' αυτό σε παρελθόντα χρόνο.
// Όνομα, namespace και πεδία δεν μετονομάζονται: είναι η ταυτότητα του μηνύματος (ADR 0015)
public sealed record MemberRegistered(
    Guid MemberId,
    string FirstName,
    string LastName,
    // Ημερομηνία και όχι ηλικία: η ηλικία θα ήταν λάθος από τα επόμενα γενέθλια
    DateOnly DateOfBirth);
