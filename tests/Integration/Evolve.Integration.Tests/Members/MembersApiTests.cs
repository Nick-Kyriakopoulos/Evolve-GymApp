using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

using Xunit;

namespace Evolve.Integration.Tests.Members;

// Τα tests μοιράζονται την ίδια βάση, άρα κανένα δεν βασίζεται στο πόσα μέλη υπάρχουν.
// Διαβάζουμε σκέτο JSON και όχι τις κλάσεις του Api: αν αλλάξει όνομα πεδίου, θέλουμε αποτυχία
public sealed class MembersApiTests(EvolveAppFixture app)
{
    private static readonly Uri MembersUri = new("/members", UriKind.Relative);

    [Fact]
    public async Task RegisterMember_ValidMember_CanBeReadBack()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using HttpClient client = app.CreateMembersClient();
        var request = new { firstName = "Νίκος", lastName = "Παπαδόπουλος", dateOfBirth = "1995-03-10" };

        // Act: εγγραφή, και μετά ανάγνωση από τη διεύθυνση που έδωσε το ίδιο το Api
        using HttpResponseMessage created = await client.PostAsJsonAsync(MembersUri, request, cancellationToken);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);

        using HttpResponseMessage found = await client.GetAsync(created.Headers.Location, cancellationToken);
        Assert.Equal(HttpStatusCode.OK, found.StatusCode);

        // Assert
        JsonElement member = await found.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("Νίκος", member.GetProperty("firstName").GetString());
        Assert.Equal("Παπαδόπουλος", member.GetProperty("lastName").GetString());
        Assert.Equal("1995-03-10", member.GetProperty("dateOfBirth").GetString());
        Assert.Equal(JsonValueKind.Null, member.GetProperty("guardianId").ValueKind);
    }

    [Theory]
    // Το πιάνει ο Domain και το μετατρέπει ο DomainExceptionHandler
    [InlineData(null, "1995-03-10", "Member.FirstNameRequired")]
    // Το πιάνει το endpoint, πριν από τον Domain
    [InlineData("Νίκος", null, "Member.DateOfBirthRequired")]
    public async Task RegisterMember_RequiredFieldMissing_ReturnsBadRequestWithCode(
        string? firstName,
        string? dateOfBirth,
        string expectedCode)
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using HttpClient client = app.CreateMembersClient();
        var request = new { firstName, lastName = "Παπαδόπουλος", dateOfBirth };

        // Act
        using HttpResponseMessage response = await client.PostAsJsonAsync(MembersUri, request, cancellationToken);

        // Assert
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal(expectedCode, problem.GetProperty("code").GetString());
    }

    [Fact]
    public async Task GetMember_UnknownId_ReturnsNotFoundWithCode()
    {
        // Arrange
        CancellationToken cancellationToken = TestContext.Current.CancellationToken;
        using HttpClient client = app.CreateMembersClient();
        Uri unknownMember = new($"/members/{Guid.CreateVersion7()}", UriKind.Relative);

        // Act
        using HttpResponseMessage response = await client.GetAsync(unknownMember, cancellationToken);

        // Assert: ο κωδικός αποδεικνύει ότι απάντησε ο δικός μας κώδικας και όχι ένα URL που δεν υπάρχει
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        JsonElement problem = await response.Content.ReadFromJsonAsync<JsonElement>(cancellationToken);
        Assert.Equal("Member.NotFound", problem.GetProperty("code").GetString());
    }
}
