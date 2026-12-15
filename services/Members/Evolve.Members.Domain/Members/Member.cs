namespace Evolve.Members.Domain.Members;

public sealed class Member
{
    public const int NameMaxLength = 100;
    // Πιάνει λάθη πληκτρολόγησης, π.χ. 1890 αντί για 1990
    private const int MaxAge = 120;
    // Όριο συναίνεσης σε online υπηρεσία, άρθρο 21 ν. 4624/2019 (ADR 0012)
    private const int MinAgeWithoutGuardian = 15;
    // Ελάχιστη ηλικία για παιδί που γράφει κηδεμόνας (ADR 0012)
    private const int MinAge = 7;
    // Ενηλικίωση: από εδώ και πάνω γίνεται κηδεμόνας και δε γράφεται ως παιδί
    private const int AdultAge = 18;

    // Μόνο αναθέτει τιμές. Τον χρησιμοποιεί και ο EF Core για να φορτώσει
    // μέλος από τη βάση, γι' αυτό δεν ελέγχει κανόνες (ADR 0011)
    private Member(Guid id, string firstName, string lastName, DateOnly dateOfBirth, Guid? guardianId)
    {
        Id = id;
        FirstName = firstName;
        LastName = lastName;
        DateOfBirth = dateOfBirth;
        GuardianId = guardianId;
    }

    // Δημιουργεί νέο μέλος χωρίς κηδεμόνα (ADR 0012).
    // Πρώτα όλοι οι έλεγχοι, μετά ο constructor: άκυρο Member δεν υπάρχει ποτέ
    public static Member Create(string firstName, string lastName, DateOnly dateOfBirth, DateOnly today)
    {
        string validFirstName = ValidateName(
            firstName,
            fieldName: "First name",
            requiredCode: ErrorCodes.FirstNameRequired,
            tooLongCode: ErrorCodes.FirstNameTooLong);

        string validLastName = ValidateName(
            lastName,
            fieldName: "Last name",
            requiredCode: ErrorCodes.LastNameRequired,
            tooLongCode: ErrorCodes.LastNameTooLong);

        ValidateDateOfBirth(dateOfBirth, today);

        if (CalculateAge(dateOfBirth, today) < MinAgeWithoutGuardian)
        {
            throw new DomainException(
                ErrorCodes.GuardianRequired,
                $"A member under {MinAgeWithoutGuardian} must be registered by a guardian.");
        }

        return new Member(Guid.CreateVersion7(), validFirstName, validLastName, dateOfBirth, guardianId: null);
    }

    // Δημιουργεί παιδί που γράφει ο κηδεμόνας του (ADR 0012).
    // Δέχεται ολόκληρο το Member του κηδεμόνα, για να ελέγξει ο Domain ότι είναι ενήλικας
    public static Member CreateChild(
        Member guardian,
        string firstName,
        string lastName,
        DateOnly dateOfBirth,
        DateOnly today)
    {
        // null εδώ είναι bug του κώδικα που μας καλεί, όχι λάθος του χρήστη
        ArgumentNullException.ThrowIfNull(guardian);

        if (CalculateAge(guardian.DateOfBirth, today) < AdultAge)
        {
            throw new DomainException(ErrorCodes.GuardianNotAdult, $"A guardian must be at least {AdultAge} years old.");
        }

        string validFirstName = ValidateName(
            firstName,
            fieldName: "First name",
            requiredCode: ErrorCodes.FirstNameRequired,
            tooLongCode: ErrorCodes.FirstNameTooLong);

        string validLastName = ValidateName(
            lastName,
            fieldName: "Last name",
            requiredCode: ErrorCodes.LastNameRequired,
            tooLongCode: ErrorCodes.LastNameTooLong);

        ValidateDateOfBirth(dateOfBirth, today);

        int age = CalculateAge(dateOfBirth, today);

        if (age < MinAge)
        {
            throw new DomainException(ErrorCodes.ChildTooYoung, $"A child must be at least {MinAge} years old.");
        }

        if (age >= AdultAge)
        {
            throw new DomainException(ErrorCodes.ChildNotMinor, $"A child must be under {AdultAge} years old.");
        }

        return new Member(Guid.CreateVersion7(), validFirstName, validLastName, dateOfBirth, guardianId: guardian.Id);
    }
    // private set: οι τιμές αλλάζουν μόνο μέσα από το Member, ποτέ απέξω
    public Guid Id { get; private set; }
    public string FirstName { get; private set; }
    public string LastName { get; private set; }
    public DateOnly DateOfBirth { get; private set; }
    // Το Id του κηδεμόνα. Νull όταν το μέλος γράφτηκε χωρίς κηδεμόνα
    public Guid? GuardianId { get; private set; }

    // Συμπληρωμένα έτη την ημέρα today. Αν τα φετινά γενέθλια δεν έχουν έρθει, αφαιρεί ένα.
    // Γέννηση 29/2: σε μη δίσεκτο έτος τα γενέθλια μετρούν στις 28/2 (έτσι λειτουργεί το AddYears)
    private static int CalculateAge(DateOnly dateOfBirth, DateOnly today)
    {
        int age = today.Year - dateOfBirth.Year;

        if (dateOfBirth.AddYears(age) > today)
        {
            age--;
        }

        return age;
    }

    // Κοινός έλεγχος για όνομα και επώνυμο. Επιστρέφει την τιμή χωρίς κενά στις άκρες.
    // Οι κωδικοί έρχονται ως παράμετροι, ώστε το frontend να ξέρει ποιο πεδίο έχει το λάθος
    private static string ValidateName(string name, string fieldName, string requiredCode, string tooLongCode)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new DomainException(requiredCode, $"{fieldName} is required.");
        }

        string trimmedName = name.Trim();

        if (trimmedName.Length > NameMaxLength)
        {
            throw new DomainException(tooLongCode, $"{fieldName} must be at most {NameMaxLength} characters.");
        }

        return trimmedName;
    }

    // Κανόνες που ισχύουν για κάθε μέλος, με ή χωρίς κηδεμόνα.
    // Τα όρια 7, 15 και 18 ελέγχονται στο Create και στο CreateChild, γιατί εκεί διαφέρουν
    private static void ValidateDateOfBirth(DateOnly dateOfBirth, DateOnly today)
    {
        if (dateOfBirth > today)
        {
            throw new DomainException(ErrorCodes.DateOfBirthInFuture, "Date of birth cannot be in the future.");
        }

        if (dateOfBirth < today.AddYears(-MaxAge))
        {
            throw new DomainException(ErrorCodes.DateOfBirthTooOld, $"Date of birth cannot be more than {MaxAge} years ago.");
        }
    }

    public static class ErrorCodes
    {
        // Κανόνες για ονόματα και ημερομηνία γέννησης (ADR 0011)
        public const string FirstNameRequired = "Member.FirstNameRequired";
        public const string LastNameRequired = "Member.LastNameRequired";
        public const string FirstNameTooLong = "Member.FirstNameTooLong";
        public const string LastNameTooLong = "Member.LastNameTooLong";
        public const string DateOfBirthInFuture = "Member.DateOfBirthInFuture";
        public const string DateOfBirthTooOld = "Member.DateOfBirthTooOld";
        // Κανόνες ηλικίας για παιδιά και κηδεμόνες (ADR 0012)
        public const string GuardianRequired = "Member.GuardianRequired";
        public const string ChildTooYoung = "Member.ChildTooYoung";
        public const string ChildNotMinor = "Member.ChildNotMinor";
        public const string GuardianNotAdult = "Member.GuardianNotAdult";
    }
}
