namespace FinalProject.Services;

/// <summary>
/// Keeps track of the user who is currently logged in.
/// The dashboard stays open while <see cref="IsLoggedIn"/> is true,
/// and closes as soon as <see cref="Logout"/> is called.
/// </summary>
internal class SessionService
{
    private User? currentUser = null;
    private AuthService authService;

    /// <summary>
    /// True when someone is logged in, false after logout.
    /// </summary>
    public bool IsLoggedIn
    {
        get
        {
            if (currentUser is not null)
            {
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// The logged-in user, or <c>null</c> when nobody is logged in.
    /// The dashboard uses this to read the name, role, and balance.
    /// </summary>
    public User? CurrentUser => currentUser;

    public SessionService()
    {
        authService = new AuthService();
    }

    /// <summary>
    /// Tries to log in with the given details.
    /// On success the user becomes <see cref="CurrentUser"/> and the method returns true.
    /// A frozen account cannot log in.
    /// </summary>
    public bool Login(string username, string password)
    {
        User? user = authService.GetUser(username, password);

        if (user is not null && !user.IsFrozen)
        {
            currentUser = user;
            return true;

        }
        return false;
    }

    /// <summary>
    /// Logs out the current user. Returns false if nobody was logged in.
    /// </summary>
    public bool Logout()
    {
        if (IsLoggedIn)
        {
            currentUser = null;
            return true;

        }
        return false;

    }

}
