using System.Text.RegularExpressions;

namespace FinalProject.Services;

/// <summary>
/// Handles user accounts: registration, login lookup, editing, deleting,
/// the password rule, and the admin secret code.
/// <para>
/// Data is kept in Data/users.json through <see cref="FileService"/>.
/// </para>
/// </summary>
internal class AuthService
{
    private List<User> users;
    private FileService fileService;

    // Password rule: at least 8 characters.
    // To make it stricter later, change this pattern, for example:
    // @"^(?=.*[A-Za-z])(?=.*\d).{8,}$"  (needs at least one letter and one number)
    private static readonly Regex PasswordPattern = new(@"^.{8,}$");

    /// <summary>
    /// Checks the password rule: it must contain at least 8 characters.
    /// Empty or null passwords are always invalid.
    /// </summary>
    public static bool IsValidPassword(string? password)
    {
        if (string.IsNullOrEmpty(password))
        {
            return false;
        }

        return PasswordPattern.IsMatch(password);
    }

    /// <summary>
    /// Creates the service and loads the current user list from Data/users.json.
    /// </summary>
    public AuthService()
    {
        fileService = new FileService();
        users = fileService.LoadUsers();
    }

    /// <summary>
    /// Registers a new user and saves it to Data/users.json.
    /// The email is optional; when it is empty the account stays unverified.
    /// </summary>
    /// <returns>
    /// <c>true</c> if the account was created.
    /// <c>false</c> if the password fails the rule or the username already exists.
    /// </returns>
    public bool Register(string userName, string password, UserRole role = UserRole.Client, int age = 0, decimal income = 0, string email = "")
    {
        if (!IsValidPassword(password))
        {
            return false;
        }

        users = fileService.LoadUsers();

        User? existingUser = users.FirstOrDefault(u => u.UserName == userName);

        if (existingUser is not null)
        {
            return false; // Username dakavebulia
        }

        User newUser = new User(userName, GetHashPassword(password), 0, role)
        {
            Id = users.Count == 0 ? 1 : users.Max(u => u.Id) + 1,
            Age = age,
            Income = income,
            Email = email
        };

        users.Add(newUser);

        fileService.UpdateUsersFile(users);

        return true;
    }

    /// <summary>
    /// Saves changes to an existing user (for example a new balance after a deposit,
    /// a transfer, or a card operation). The user is matched by <see cref="User.Id"/>.
    /// Card changes are saved too, because <see cref="User.Cards"/> is copied to disk.
    /// </summary>
    public void UpdateUser(User user)
    {
        users = fileService.LoadUsers();

        User? existingUser = users.FirstOrDefault(u => u.Id == user.Id);

        if (existingUser is null)
        {
            return;
        }

        existingUser.UserName = user.UserName;
        existingUser.PasswordHash = user.PasswordHash;
        existingUser.Balance = user.Balance;
        existingUser.Role = user.Role;
        existingUser.Age = user.Age;
        existingUser.Income = user.Income;
        existingUser.Email = user.Email;

        // Save the full card list, including each card's own balance.
        existingUser.Cards = user.Cards;

        fileService.UpdateUsersFile(users);
    }

    /// <summary>
    /// Finds a user by username and password (used for login).
    /// Returns <c>null</c> if the username is empty, the password is invalid,
    /// or the details do not match any account.
    /// </summary>
    public User? GetUser(string userName, string password)
    {

        if (string.IsNullOrEmpty(userName) || !IsValidPassword(password))
        {
            return null;
        }

        users = fileService.LoadUsers();

        return users.FirstOrDefault(u =>
            u.UserName == userName &&
            u.PasswordHash == GetHashPassword(password));
    }

    /// <summary>
    /// Returns every user. Used by the admin "View All Users" screen.
    /// </summary>
    public List<User> GetAllUsers()
    {
        users = fileService.LoadUsers();

        return users;
    }

    /// <summary>
    /// Finds one user by username. Used for transfers (recipient lookup).
    /// </summary>
    public User? GetUserByName(string userName)
    {
        users = fileService.LoadUsers();

        return users.FirstOrDefault(u => u.UserName == userName);
    }

    /// <summary>
    /// Finds one user by ID. Used when a loan is approved, to credit the right account.
    /// </summary>
    public User? GetUserById(int id)
    {
        users = fileService.LoadUsers();

        return users.FirstOrDefault(u => u.Id == id);
    }

    /// <summary>
    /// Deletes a user by ID and saves Data/users.json.
    /// Returns false if the ID does not exist.
    /// A deleted user can no longer log in.
    /// </summary>
    public bool DeleteUser(int id)
    {
        users = fileService.LoadUsers();

        User? user = users.FirstOrDefault(u => u.Id == id);

        if (user is null)
        {
            return false;
        }

        users.Remove(user);

        fileService.UpdateUsersFile(users);

        return true;
    }

    /// <summary>
    /// Freezes or unfreezes an account by ID.
    /// A frozen user cannot log in until an admin unfreezes the account.
    /// Returns false if the ID does not exist.
    /// </summary>
    public bool SetUserFrozen(int id, bool frozen)
    {
        users = fileService.LoadUsers();

        User? user = users.FirstOrDefault(u => u.Id == id);

        if (user is null)
        {
            return false;
        }

        user.IsFrozen = frozen;

        fileService.UpdateUsersFile(users);

        return true;
    }

    // Secret code needed to register or log in as an admin.
    // Public so the registration hint on the main menu always shows the real code.
    public const string AdminSecretCode = "ADMIN";

    /// <summary>
    /// Checks the admin secret code. This is the second step for admin login
    /// and is also required when registering an admin account.
    /// </summary>
    public bool VerifyAdminCode(string code)
    {
        return code == AdminSecretCode;
    }

    // Currently returns the password unchanged.
    // TODO: Aq unda davamato hashing mere (magalitad, SHA256)
    private string GetHashPassword(string pass)
    {
        return pass;
    }

}
