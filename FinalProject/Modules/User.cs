using System.Text.Json.Serialization;

/// <summary>
/// The kind of account a user has.
/// <list type="bullet">
///   <item><description>Client: can use the normal banking features (deposit, withdraw, transfer, loans).</description></item>
///   <item><description>Admin: has all client features plus user management, loan approvals, and all transactions.</description></item>
/// </list>
/// </summary>
public enum UserRole
{
    Client,
    Admin
}

/// <summary>
/// Represents one bank account. Every user (client or admin) is stored as
/// one <see cref="User"/> object inside Data/users.json.
/// <para>
/// Inheritance: <see cref="User"/> inherits from <see cref="AccountBase"/>,
/// so it gets the shared <see cref="AccountBase.Balance"/> property.
/// </para>
/// </summary>
internal class User : AccountBase
{
    private static int idCounter = 1;

    /// <summary>Unique ID of the user. New users get the next free ID.</summary>
    public int Id { get; set; } = idCounter++;

    /// <summary>The name used to log in. Must be unique.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>
    /// The stored password. Currently the plain password; if hashing is added later,
    /// this will hold the hash instead.
    /// </summary>
    public string PasswordHash { get; set; } = string.Empty;

    /// <summary>Client or Admin (see <see cref="UserRole"/>).</summary>
    public UserRole Role { get; set; }

    /// <summary>
    /// The user's age, entered during registration.
    /// Used now for the 10-100 registration rule; planned for future age-based features.
    /// </summary>
    public int Age { get; set; }

    /// <summary>
    /// The user's monthly income, entered during registration.
    /// Used by the automatic loan approval rules in <c>LoanService.CanAutoApprove</c>.
    /// </summary>
    public decimal Income { get; set; }

    /// <summary>
    /// Optional email address entered during registration.
    /// An empty value means the account is not verified.
    /// </summary>
    public string Email { get; set; } = string.Empty;

    /// <summary>
    /// Simple simulated email verification: an account is considered verified
    /// when it has an email address. No email is actually sent.
    /// This value is calculated from <see cref="Email"/>, so it is not saved to JSON.
    /// </summary>
    [JsonIgnore]
    public bool IsEmailVerified => !string.IsNullOrWhiteSpace(Email);

    /// <summary>
    /// When true, an admin has frozen this account and it cannot log in.
    /// The admin can unfreeze it from the "Freeze / Unfreeze User" screen.
    /// </summary>
    public bool IsFrozen { get; set; }

    /// <summary>
    /// The bank cards owned by this user. A user can have at most 3 (see
    /// <c>CardService.MaxCardsPerUser</c>). Every card keeps its own balance.
    /// Saved inside Data/users.json together with the user.
    /// </summary>
    public List<BankCard> Cards { get; set; } = new();

    /// <summary>
    /// Empty constructor needed for loading users from JSON.
    /// </summary>
    public User() { }

    /// <summary>
    /// Creates a user with the given login details.
    /// Balance starts at 0; Age and Income are filled in separately when registering.
    /// </summary>
    public User(string userName, string passwordHash, decimal balance = 0, UserRole role = UserRole.Client)
    {
        UserName = userName;
        PasswordHash = passwordHash;
        Balance = balance;
        Role = role;
    }

    /// <summary>
    /// Polymorphism: the user decides whether this is a client or an admin account.
    /// Called through <see cref="AccountBase"/> references in the UI.
    /// </summary>
    public override string GetAccountKind()
    {
        return Role == UserRole.Admin ? "Admin main account" : "Client main account";
    }
}
