using SugarBags.Application.Identity;

namespace SugarBags.Infrastructure.Identity;

/// <summary>
/// One fixed local user instead of sign-in. Only used when the host asks for it, which the API
/// allows in development only.
/// </summary>
public sealed class DevelopmentCurrentUser : ICurrentUser
{
    public static readonly Guid Id = new("0190a000-0000-7000-8000-000000000001");
    public static readonly Guid CollectionId = new("0190a000-0000-7000-8000-000000000002");

    public const string ExternalId = "development-user";

    public Guid UserId => Id;
}

/// <summary>
/// The signed-in user of one request. The host sets it after checking the token; until then, and in
/// background work, no data that belongs to a user can be reached.
/// </summary>
public sealed class SignedInUser : ICurrentUser
{
    private Guid? _userId;

    public Guid UserId => _userId ?? throw new InvalidOperationException("Nobody is signed in.");

    public void SignIn(Guid userId) => _userId = userId;
}
