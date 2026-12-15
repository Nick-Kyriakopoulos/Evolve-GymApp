namespace Evolve.Members.Application.Members.GetMember;

// Τι βλέπει ο client. Χωριστό από το Member, ώστε μια νέα στήλη
// να μη βγαίνει προς τα έξω χωρίς να το αποφασίσουμε
public sealed record MemberResponse(
    Guid Id,
    string FirstName,
    string LastName,
    DateOnly DateOfBirth,
    Guid? GuardianId);
