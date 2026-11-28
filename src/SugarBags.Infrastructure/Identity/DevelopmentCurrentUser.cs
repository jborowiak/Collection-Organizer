using SugarBags.Application.Identity;

namespace SugarBags.Infrastructure.Identity;

/// <summary>One fixed local user, used until sign-in exists (plan step 21). Development only.</summary>
public sealed class DevelopmentCurrentUser : ICurrentUser
{
    public static readonly Guid Id = new("0190a000-0000-7000-8000-000000000001");
    public static readonly Guid CollectionId = new("0190a000-0000-7000-8000-000000000002");

    public const string ExternalId = "development-user";

    public Guid UserId => Id;
}

/// <summary>Used outside development until sign-in exists, so that no data can be reached.</summary>
public sealed class NoCurrentUser : ICurrentUser
{
    public Guid UserId => throw new InvalidOperationException("Nobody is signed in: sign-in is not implemented yet.");
}
