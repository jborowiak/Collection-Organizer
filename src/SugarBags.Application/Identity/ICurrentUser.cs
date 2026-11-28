namespace SugarBags.Application.Identity;

/// <summary>The user on whose behalf data is read and written.</summary>
public interface ICurrentUser
{
    /// <summary>The id of the <c>User</c> row.</summary>
    /// <exception cref="InvalidOperationException">Nobody is signed in.</exception>
    Guid UserId { get; }
}
