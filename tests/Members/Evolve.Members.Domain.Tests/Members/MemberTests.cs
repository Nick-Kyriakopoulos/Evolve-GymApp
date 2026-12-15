using Evolve.Members.Domain.Members;

using Xunit;

namespace Evolve.Members.Domain.Tests.Members;

public class MemberTests
{
    // Σταθερό «σήμερα», ώστε τα tests να δίνουν ίδιο αποτέλεσμα όποια μέρα και αν τρέξουν
    private static readonly DateOnly Today = new(2026, 12, 15);

    // Κηδεμόνας που κλείνει τα 18 σήμερα: ο νεότερος που επιτρέπεται
    private static Member CreateGuardian() =>
        Member.Create("Ελένη", "Παπαδοπούλου", new DateOnly(2008, 12, 15), Today);

    [Fact]
    public void Create_AgeIs14_ThrowsGuardianRequired()
    {
        // Arrange: κλείνει τα 15 αύριο
        DateOnly dateOfBirth = new(2011, 12, 16);

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.Create("Νίκος", "Παπαδόπουλος", dateOfBirth, Today));

        // Assert: ελέγχουμε τον κωδικό και όχι το μήνυμα, που μπορεί να αλλάξει
        Assert.Equal(Member.ErrorCodes.GuardianRequired, exception.Code);
    }

    [Fact]
    public void Create_AgeIs15_ReturnsMemberWithoutGuardian()
    {
        // Arrange: κλείνει τα 15 σήμερα
        DateOnly dateOfBirth = new(2011, 12, 15);

        // Act: κενά στις άκρες, για να φανεί ότι το trim έγινε
        Member member = Member.Create("  Νίκος ", " Παπαδόπουλος  ", dateOfBirth, Today);

        // Assert
        Assert.NotEqual(Guid.Empty, member.Id);
        Assert.Equal("Νίκος", member.FirstName);
        Assert.Equal("Παπαδόπουλος", member.LastName);
        Assert.Equal(dateOfBirth, member.DateOfBirth);
        Assert.Null(member.GuardianId);
    }

    [Theory]
    [InlineData(null, "Παπαδόπουλος", Member.ErrorCodes.FirstNameRequired)]
    [InlineData("   ", "Παπαδόπουλος", Member.ErrorCodes.FirstNameRequired)]
    [InlineData("Νίκος", "", Member.ErrorCodes.LastNameRequired)]
    [InlineData("Νίκος", "   ", Member.ErrorCodes.LastNameRequired)]
    public void Create_NameIsMissing_ThrowsRequiredCodeOfThatField(
        string? firstName,
        string? lastName,
        string expectedCode)
    {
        // Arrange: έγκυρη ηλικία, ώστε το μόνο λάθος να είναι το όνομα
        DateOnly dateOfBirth = new(1990, 5, 20);

        // Act: το ! Επιτρέπει να περάσουμε επίτηδες null, όπως θα έκανε ένα JSON χωρίς το πεδίο
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.Create(firstName!, lastName!, dateOfBirth, Today));

        // Assert
        Assert.Equal(expectedCode, exception.Code);
    }

    [Theory]
    [InlineData(Member.NameMaxLength + 1, 1, Member.ErrorCodes.FirstNameTooLong)]
    [InlineData(1, Member.NameMaxLength + 1, Member.ErrorCodes.LastNameTooLong)]
    public void Create_NameExceedsMaxLength_ThrowsTooLongCodeOfThatField(
        int firstNameLength,
        int lastNameLength,
        string expectedCode)
    {
        // Arrange: ονόματα με ακριβώς τόσα γράμματα
        string firstName = new('Α', firstNameLength);
        string lastName = new('Α', lastNameLength);
        DateOnly dateOfBirth = new(1990, 5, 20);

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.Create(firstName, lastName, dateOfBirth, Today));

        // Assert
        Assert.Equal(expectedCode, exception.Code);
    }

    [Fact]
    public void Create_NameIsMaxLengthAfterTrim_ReturnsMember()
    {
        // Arrange: ακριβώς στο όριο. Με τα κενά στις άκρες το ξεπερνά
        string name = new('Α', Member.NameMaxLength);
        DateOnly dateOfBirth = new(1990, 5, 20);

        // Act
        Member member = Member.Create($"  {name}  ", $"  {name}  ", dateOfBirth, Today);

        // Assert
        Assert.Equal(name, member.FirstName);
        Assert.Equal(name, member.LastName);
    }

    [Fact]
    public void Create_DateOfBirthIsTomorrow_ThrowsDateOfBirthInFuture()
    {
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.Create("Νίκος", "Παπαδόπουλος", Today.AddDays(1), Today));

        // Όχι GuardianRequired: ο χρήστης πρέπει να δει ότι η ημερομηνία είναι λάθος
        Assert.Equal(Member.ErrorCodes.DateOfBirthInFuture, exception.Code);
    }

    [Fact]
    public void Create_DateOfBirthIsOver120YearsAgo_ThrowsDateOfBirthTooOld()
    {
        // Arrange: μία μέρα πέρα από το όριο
        DateOnly dateOfBirth = new(1906, 12, 14);

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.Create("Νίκος", "Παπαδόπουλος", dateOfBirth, Today));

        // Assert
        Assert.Equal(Member.ErrorCodes.DateOfBirthTooOld, exception.Code);
    }

    [Fact]
    public void Create_DateOfBirthIsExactly120YearsAgo_ReturnsMember()
    {
        // Arrange: ακριβώς στο όριο
        DateOnly dateOfBirth = new(1906, 12, 15);

        // Act
        Member member = Member.Create("Νίκος", "Παπαδόπουλος", dateOfBirth, Today);

        // Assert
        Assert.Equal(dateOfBirth, member.DateOfBirth);
    }

    [Fact]
    public void Create_BornOnLeapDay_Turns15OnFebruary28()
    {
        // Arrange: το 2027 δεν έχει 29/2, άρα τα 15 κλείνουν στις 28/2 (ADR 0012)
        DateOnly dateOfBirth = new(2012, 2, 29);
        DateOnly february28 = new(2027, 2, 28);

        // Act
        Member member = Member.Create("Νίκος", "Παπαδόπουλος", dateOfBirth, february28);

        // Assert
        Assert.Equal(dateOfBirth, member.DateOfBirth);
    }

    [Fact]
    public void CreateChild_GuardianIs17_ThrowsGuardianNotAdult()
    {
        // Arrange: έγκυρο μέλος, αλλά κλείνει τα 18 αύριο
        Member guardian = Member.Create("Ελένη", "Παπαδοπούλου", new DateOnly(2008, 12, 16), Today);

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.CreateChild(guardian, "Νίκος", "Παπαδόπουλος", new DateOnly(2016, 5, 20), Today));

        // Assert
        Assert.Equal(Member.ErrorCodes.GuardianNotAdult, exception.Code);
    }

    [Fact]
    public void CreateChild_AgeIs6_ThrowsChildTooYoung()
    {
        // Arrange: κλείνει τα 7 αύριο
        Member guardian = CreateGuardian();
        DateOnly dateOfBirth = new(2019, 12, 16);

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.CreateChild(guardian, "Νίκος", "Παπαδόπουλος", dateOfBirth, Today));

        // Assert
        Assert.Equal(Member.ErrorCodes.ChildTooYoung, exception.Code);
    }

    [Fact]
    public void CreateChild_AgeIs7_ReturnsMemberWithGuardian()
    {
        // Arrange: κλείνει τα 7 σήμερα
        Member guardian = CreateGuardian();
        DateOnly dateOfBirth = new(2019, 12, 15);

        // Act
        Member child = Member.CreateChild(guardian, " Νίκος ", " Παπαδόπουλος ", dateOfBirth, Today);

        // Assert
        Assert.Equal(guardian.Id, child.GuardianId);
        Assert.NotEqual(guardian.Id, child.Id);
        Assert.Equal("Νίκος", child.FirstName);
        Assert.Equal("Παπαδόπουλος", child.LastName);
        Assert.Equal(dateOfBirth, child.DateOfBirth);
    }

    [Fact]
    public void CreateChild_AgeIs17_ReturnsMemberWithGuardian()
    {
        // Arrange: κλείνει τα 18 αύριο
        Member guardian = CreateGuardian();

        // Act
        Member child = Member.CreateChild(guardian, "Νίκος", "Παπαδόπουλος", new DateOnly(2008, 12, 16), Today);

        // Assert
        Assert.Equal(guardian.Id, child.GuardianId);
    }

    [Fact]
    public void CreateChild_AgeIs18_ThrowsChildNotMinor()
    {
        // Arrange: κλείνει τα 18 σήμερα
        Member guardian = CreateGuardian();
        DateOnly dateOfBirth = new(2008, 12, 15);

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.CreateChild(guardian, "Νίκος", "Παπαδόπουλος", dateOfBirth, Today));

        // Assert
        Assert.Equal(Member.ErrorCodes.ChildNotMinor, exception.Code);
    }
    [Fact]
    public void CreateChild_GuardianWasRegisteredAsChild_ReturnsMember()
    {
        // Arrange: η Μαρία γράφεται στα 10 από τον πατέρα της, το 2001
        DateOnly registrationDay = new(2001, 12, 15);
        Member father = Member.Create("Γιώργος", "Νικολάου", new DateOnly(1965, 3, 10), registrationDay);
        Member maria = Member.CreateChild(father, "Μαρία", "Νικολάου", new DateOnly(1991, 5, 20), registrationDay);

        // Act: στα 35 γράφει το δικό της παιδί
        Member child = Member.CreateChild(maria, "Νίκος", "Παπαδόπουλος", new DateOnly(2016, 5, 20), Today);

        // Assert: το παλιό της GuardianId δεν την εμποδίζει (ADR 0012)
        Assert.Equal(father.Id, maria.GuardianId);
        Assert.Equal(maria.Id, child.GuardianId);
    }

    [Theory]
    [InlineData(0, 1, Member.ErrorCodes.FirstNameRequired)]
    [InlineData(Member.NameMaxLength + 1, 1, Member.ErrorCodes.FirstNameTooLong)]
    [InlineData(1, 0, Member.ErrorCodes.LastNameRequired)]
    [InlineData(1, Member.NameMaxLength + 1, Member.ErrorCodes.LastNameTooLong)]
    public void CreateChild_NameLengthIsInvalid_ThrowsCodeOfThatField(
        int firstNameLength,
        int lastNameLength,
        string expectedCode)
    {
        // Arrange: μήκος 0 σημαίνει κενό όνομα
        Member guardian = CreateGuardian();
        string firstName = new('Α', firstNameLength);
        string lastName = new('Α', lastNameLength);

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.CreateChild(guardian, firstName, lastName, new DateOnly(2016, 5, 20), Today));

        // Assert
        Assert.Equal(expectedCode, exception.Code);
    }

    [Fact]
    public void CreateChild_DateOfBirthIsTomorrow_ThrowsDateOfBirthInFuture()
    {
        // Arrange
        Member guardian = CreateGuardian();

        // Act
        DomainException exception = Assert.Throws<DomainException>(
            () => Member.CreateChild(guardian, "Νίκος", "Παπαδόπουλος", Today.AddDays(1), Today));

        // Assert: όχι ChildTooYoung, η ημερομηνία είναι λάθος
        Assert.Equal(Member.ErrorCodes.DateOfBirthInFuture, exception.Code);
    }

    [Fact]
    public void CreateChild_GuardianIsNull_ThrowsArgumentNullException()
    {
        // Όχι DomainException: είναι bug του κώδικα που καλεί, άρα 500 και όχι 400
        Assert.Throws<ArgumentNullException>(
            () => Member.CreateChild(null!, "Νίκος", "Παπαδόπουλος", new DateOnly(2016, 5, 20), Today));
    }
}
