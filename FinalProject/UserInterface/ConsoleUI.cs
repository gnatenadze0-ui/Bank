using FinalProject.Services;
using Spectre.Console;

namespace FinalProject.UserInterface;

/// <summary>
/// The console screens of the ATM app, rendered with Spectre.Console.
/// <para>
/// This class only handles input, output, and screen navigation.
/// The real work (money, loans, users) is done by the services, so any screen here
/// is just: ask the user, call a service, print the message.
/// </para>
/// <para>
/// All business rules and JSON persistence live outside this file and are unchanged.
/// </para>
/// </summary>
internal class ConsoleUI
{
    #region Theme and menu labels

    // A small, consistent palette: green = success/money in, red = error/money out,
    // cyan = headings, yellow = admin/warnings, grey = secondary text.
    private static readonly Style GreenStyle = new(foreground: Color.Green);
    private static readonly Style HighlightStyle = new(foreground: Color.Black, background: Color.Cyan);
    private static readonly Style HeaderStyle = new(foreground: Color.Cyan, decoration: Decoration.Bold);
    private static readonly Style BorderStyle = new(foreground: Color.Grey);

    private const string MainLogin = "Login";
    private const string MainRegister = "Register";
    private const string MainExit = "Exit";

    private const string ActionBalance = "Check balance";
    private const string ActionDeposit = "Deposit money";
    private const string ActionWithdraw = "Withdraw money";
    private const string ActionTransfer = "Transfer money";
    private const string ActionLoans = "Loans";
    private const string ActionRepayLoan = "Pay loan (installments)";
    private const string ActionCards = "Bank cards";
    private const string ActionMyTransactions = "Transaction history";
    private const string ActionAddEmail = "Add email (verify account)";
    private const string ActionViewUsers = "View all users (admin)";
    private const string ActionDeleteUser = "Delete user (admin)";
    private const string ActionFreezeUser = "Freeze / unfreeze user (admin)";
    private const string ActionLoanRequests = "Loan requests (admin)";
    private const string ActionAllTransactions = "All transactions (admin)";
    private const string ActionMostActiveUsers = "Most active users (admin)";
    private const string ActionLogout = "Logout";

    private const string CardCreate = "Create a new card";
    private const string CardView = "View my cards";
    private const string CardLoad = "Move money: main account -> card";
    private const string CardUnload = "Move money: card -> main account";
    private const string CardTransfer = "Transfer money between cards";
    private const string CardDeposit = "Deposit money onto a card";
    private const string CardWithdraw = "Withdraw money from a card";
    private const string CardDelete = "Delete a card";
    private const string CardBack = "Back";

    private const string LoanSimple = "Simple interest loan";
    private const string LoanCompound = "Compound interest loan";
    private const string LoanHistory = "My loans & history";
    private const string LoanBack = "Back";

    private const string DecisionApprove = "Approve";
    private const string DecisionReject = "Reject";
    private const string DecisionCancel = "Cancel";
    private const string Cancel = "Cancel";

    #endregion

    #region Entry point and main menu

    /// <summary>
    /// Starts the program: creates the services once, then shows the main menu
    /// (Login / Register / Exit) until the user chooses Exit.
    /// </summary>
    public static void Start()
    {
        AuthService authService = new AuthService();
        SessionService sessionService = new SessionService();
        BankService bankService = new BankService(authService);
        LoanService loanService = new LoanService(authService);
        TransactionService transactionService = new TransactionService();

        while (true)
        {
            AnsiConsole.Clear();
            ShowWelcomeBanner();

            string choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold cyan]Main menu[/]")
                    .PageSize(5)
                    .HighlightStyle(HighlightStyle)
                    .AddChoices(MainLogin, MainRegister, MainExit));

            switch (choice)
            {
                case MainLogin:
                    HandleLogin(authService, sessionService, bankService, loanService, transactionService);
                    break;
                case MainRegister:
                    HandleRegistration(authService, sessionService, bankService, loanService, transactionService);
                    break;
                case MainExit:
                    AnsiConsole.Write(new Rule("[grey]Thank you for using our bank. Goodbye![/]")
                        .RuleStyle(BorderStyle));
                    return;
            }
        }
    }

    private static void ShowWelcomeBanner()
    {
        var hint = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        hint.AddRow("[cyan]New here?[/]", "[white]Choose Register to create an account.[/]");
        hint.AddRow(
            "[cyan]Admin registration[/]",
            $"[grey]Use code[/] [yellow]{Markup.Escape(AuthService.AdminSecretCode)}[/]");

        AnsiConsole.Write(new Panel(hint)
        {
            Header = new PanelHeader("[bold cyan]ATM Simulation System[/]", Justify.Center),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(foreground: Color.Cyan),
            Padding = new Padding(2, 1, 2, 1),
            Expand = true
        });

        AnsiConsole.MarkupLine("[grey]Use the arrow keys and press Enter to choose an option.[/]");
    }

    #endregion

    #region Authentication

    /// <summary>
    /// Login screen.
    /// After a correct username and password, an admin must also enter the secret code.
    /// On success the dashboard opens; on any failure it returns to the main menu.
    /// </summary>
    private static void HandleLogin(
        AuthService authService,
        SessionService sessionService,
        BankService bankService,
        LoanService loanService,
        TransactionService transactionService)
    {
        AnsiConsole.Clear();
        WriteHeader("Login");

        string username = ReadText("[green]Username:[/]");
        string password = ReadPassword("[green]Password:[/]");

        if (!AuthService.IsValidPassword(password))
        {
            ShowError("Invalid password. Password must be at least 8 characters.");
            Pause();
            return;
        }

        bool success = sessionService.Login(username, password);

        if (success)
        {
            User? user = sessionService.CurrentUser;

            if (user is null)
            {
                ShowError("Login failed. Please try again.");
                Pause();
                return;
            }

            if (user.Role == UserRole.Admin && !VerifyAdminCode(authService))
            {
                sessionService.Logout();
                ShowError("Admin verification failed. Login cancelled.");
                Pause();
                return;
            }

            ShowSuccess($"Login successful! Welcome back, {user.UserName}.");
            AnsiConsole.MarkupLine($"Role: {RoleMarkup(user.Role)} | Balance: [green]${user.Balance:F2}[/]");

            Pause();
            RunDashboard(sessionService, bankService, authService, loanService, transactionService);
        }
        else
        {
            // Ask the auth service again so we can tell a frozen account apart
            // from a wrong password, without revealing anything on a wrong password.
            User? account = authService.GetUser(username, password);

            if (account is not null && account.IsFrozen)
            {
                ShowError("This account is frozen. Please contact an administrator.");
            }
            else
            {
                ShowError("Login failed. Incorrect username or password.");
            }

            Pause();
        }
    }

    /// <summary>
    /// Registration screen.
    /// Collects username, password, age, income, optional email, and account type.
    /// Rules checked here: password (at least 8 characters), age (10-100),
    /// non-negative income, a valid email if one is entered, and the admin secret
    /// code for admin accounts.
    /// When registration succeeds the user is logged in automatically.
    /// </summary>
    private static void HandleRegistration(
        AuthService authService,
        SessionService sessionService,
        BankService bankService,
        LoanService loanService,
        TransactionService transactionService)
    {
        AnsiConsole.Clear();
        WriteHeader("Registration");

        string username = ReadText("[green]Choose a username:[/]");
        string password = ReadPassword("[green]Choose a password:[/]");

        if (!AuthService.IsValidPassword(password))
        {
            ShowError("Invalid password. Password must be at least 8 characters.");
            Pause();
            return;
        }

        int age = ReadInt("[green]Age:[/]");

        if (age < 10 || age > 100)
        {
            ShowError("Invalid age. Age must be between 10 and 100.");
            Pause();
            return;
        }

        decimal income = ReadDecimal("[green]Monthly income:[/] $");

        if (income < 0)
        {
            ShowError("Invalid income. Income cannot be negative.");
            Pause();
            return;
        }

        string email = ReadOptionalEmail();

        UserRole role = AnsiConsole.Prompt(
            new SelectionPrompt<UserRole>()
                .Title("[bold cyan]Account type[/]")
                .HighlightStyle(HighlightStyle)
                .UseConverter(value => value == UserRole.Admin ? "Admin" : "Client")
                .AddChoices(UserRole.Client, UserRole.Admin));

        if (role == UserRole.Admin && !VerifyAdminCode(authService))
        {
            ShowError("Invalid admin code. Registration cancelled.");
            Pause();
            return;
        }

        bool success = authService.Register(username, password, role, age, income, email);

        if (!success)
        {
            ShowError("Registration failed. Username might already be taken.");
            Pause();
            return;
        }

        ShowSuccess($"Registration successful! You are registered as a {role}.");

        if (string.IsNullOrWhiteSpace(email))
        {
            ShowWarning("No email provided - this account is not verified.");
        }
        else
        {
            ShowSuccess($"Email {email} saved - this account is verified.");
        }

        AnsiConsole.MarkupLine("[grey]Logging you in automatically...[/]");
        Pause();

        sessionService.Login(username, password);
        RunDashboard(sessionService, bankService, authService, loanService, transactionService);
    }

    /// <summary>
    /// Asks for the admin secret code (hidden while typing) and checks it
    /// with <see cref="AuthService.VerifyAdminCode"/>.
    /// Returns true only for the correct code.
    /// </summary>
    private static bool VerifyAdminCode(AuthService authService)
    {
        string code = ReadPassword("[yellow]Admin security code:[/]");

        return authService.VerifyAdminCode(code);
    }

    #endregion

    #region Dashboard

    /// <summary>
    /// The main screen after login. Stays open until the user logs out.
    /// Clients get banking, loans, cards, and transaction history.
    /// Admins also get user management, freezing, loan requests, and all transactions.
    /// </summary>
    private static void RunDashboard(
        SessionService sessionService,
        BankService bankService,
        AuthService authService,
        LoanService loanService,
        TransactionService transactionService)
    {
        // The card service only needs AuthService, so it is created once here.
        CardService cardService = new CardService(authService);

        while (sessionService.IsLoggedIn)
        {
            AnsiConsole.Clear();

            User? user = sessionService.CurrentUser;

            if (user is null)
            {
                break;
            }

            bool isAdmin = user.Role == UserRole.Admin;

            ShowDashboardHeader(user, isAdmin);

            List<string> choices = new()
            {
                ActionBalance,
                ActionDeposit,
                ActionWithdraw,
                ActionTransfer,
                ActionLoans,
                ActionRepayLoan,
                ActionCards
            };

            if (isAdmin)
            {
                choices.AddRange(new[]
                {
                    ActionViewUsers,
                    ActionDeleteUser,
                    ActionFreezeUser,
                    ActionLoanRequests,
                    ActionAllTransactions,
                    ActionMostActiveUsers
                });
            }
            else
            {
                choices.Add(ActionMyTransactions);
            }

            if (!user.IsEmailVerified)
            {
                choices.Add(ActionAddEmail);
            }

            choices.Add(ActionLogout);

            string choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold cyan]What would you like to do?[/]")
                    .PageSize(15)
                    .HighlightStyle(HighlightStyle)
                    .AddChoices(choices));

            switch (choice)
            {
                case ActionBalance:
                    HandleCheckBalance(user, loanService);
                    break;
                case ActionDeposit:
                    HandleDeposit(user, bankService);
                    break;
                case ActionWithdraw:
                    HandleWithdraw(user, bankService);
                    break;
                case ActionTransfer:
                    HandleTransfer(user, bankService);
                    break;
                case ActionLoans:
                    HandleLoans(user, loanService);
                    break;
                case ActionRepayLoan:
                    HandleRepayLoan(user, loanService);
                    break;
                case ActionCards:
                    HandleBankCards(user, cardService);
                    break;
                case ActionMyTransactions:
                    HandleMyTransactions(user, transactionService);
                    break;
                case ActionAddEmail:
                    HandleAddEmail(user, authService);
                    break;
                case ActionViewUsers:
                    HandleViewAllUsers(authService);
                    break;
                case ActionDeleteUser:
                    HandleDeleteUser(authService, user);
                    break;
                case ActionFreezeUser:
                    HandleFreezeUser(authService, user);
                    break;
                case ActionLoanRequests:
                    HandleLoanRequests(loanService);
                    break;
                case ActionAllTransactions:
                    HandleAllTransactions(transactionService);
                    break;
                case ActionMostActiveUsers:
                    HandleMostActiveUsers(authService, transactionService);
                    break;
                case ActionLogout:
                    Logout(sessionService);
                    break;
            }
        }
    }

    private static void ShowDashboardHeader(User user, bool isAdmin)
    {
        var details = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        details.AddRow("[grey]Account holder[/]", $"[white]{Markup.Escape(user.UserName)}[/]");
        details.AddRow("[grey]Role[/]", RoleMarkup(user.Role));
        details.AddRow("[grey]Main balance[/]", $"[green]${user.Balance:F2}[/]");
        details.AddRow(
            "[grey]Bank cards[/]",
            $"{user.Cards.Count} of {CardService.MaxCardsPerUser} [grey](money on cards: ${user.Cards.Sum(c => c.Balance):F2})[/]");
        details.AddRow(
            "[grey]Email[/]",
            string.IsNullOrWhiteSpace(user.Email) ? "[grey]not provided[/]" : Markup.Escape(user.Email));
        details.AddRow(
            "[grey]Email status[/]",
            user.IsEmailVerified ? "[green]Verified[/]" : "[yellow]Not verified[/]");

        AnsiConsole.Write(new Panel(details)
        {
            Header = new PanelHeader(
                isAdmin ? "[bold yellow]Admin Panel[/]" : "[bold cyan]Client Dashboard[/]",
                Justify.Left),
            Border = BoxBorder.Rounded,
            BorderStyle = isAdmin
                ? new Style(foreground: Color.Yellow)
                : new Style(foreground: Color.Cyan),
            Padding = new Padding(1, 0, 1, 0),
            Expand = true
        });
    }

    /// <summary>
    /// Ends the session. The dashboard loop then stops and the main menu is shown again.
    /// </summary>
    private static void Logout(SessionService sessionService)
    {
        sessionService.Logout();
        ShowSuccess("Logged out successfully.");
        Pause();
    }

    #endregion

    #region Email verification

    /// <summary>
    /// Lets a logged-in user add an email address to verify the account.
    /// No email is actually sent: having an email is what marks the account verified.
    /// </summary>
    private static void HandleAddEmail(User user, AuthService authService)
    {
        AnsiConsole.Clear();
        WriteHeader("Add email");

        if (user.IsEmailVerified)
        {
            ShowInfo("Your account already has a verified email.");
            Pause();
            return;
        }

        AnsiConsole.MarkupLine("[grey]Adding an email verifies your account. No email is actually sent.[/]");

        string email = ReadOptionalEmail("[green]Email address (press Enter to cancel):[/]");

        if (string.IsNullOrWhiteSpace(email))
        {
            ShowInfo("No email added. Your account is still not verified.");
            Pause();
            return;
        }

        user.Email = email;
        authService.UpdateUser(user);

        ShowSuccess($"Email {email} saved. Your account is now verified.");
        Pause();
    }

    #endregion

    #region Balance, deposit, withdraw, transfer

    /// <summary>
    /// Shows the account details (name, age, income, balance, credit score)
    /// and every loan of the user: active, pending, rejected, and paid history.
    /// </summary>
    private static void HandleCheckBalance(User user, LoanService loanService)
    {
        AnsiConsole.Clear();
        WriteHeader("Balance");

        List<Loan> loans = loanService.GetLoansForUser(user.Id);
        int score = loanService.GetCreditScore(user);
        decimal totalRemaining = loans.Where(l => l.Status == LoanStatus.Approved).Sum(l => l.Remaining);

        var summary = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        summary.AddRow("[grey]Account holder[/]", $"[white]{Markup.Escape(user.UserName)}[/]");
        summary.AddRow("[grey]Age[/]", user.Age.ToString());
        summary.AddRow("[grey]Monthly income[/]", $"${user.Income:F2}");
        summary.AddRow("[grey]Current balance[/]", $"[green]${user.Balance:F2}[/]");
        summary.AddRow(
            "[grey]Bank cards[/]",
            $"{user.Cards.Count} of {CardService.MaxCardsPerUser} [grey](money on cards: ${user.Cards.Sum(c => c.Balance):F2})[/]");
        summary.AddRow(
            "[grey]Email[/]",
            string.IsNullOrWhiteSpace(user.Email) ? "[grey]not provided[/]" : Markup.Escape(user.Email));
        summary.AddRow(
            "[grey]Email status[/]",
            user.IsEmailVerified ? "[green]Verified[/]" : "[yellow]Not verified[/]");
        summary.AddRow("[grey]Credit score[/]", ScoreMarkup(score));
        summary.AddRow("[grey]Total loan balance[/]", totalRemaining > 0 ? $"[yellow]${totalRemaining:F2}[/]" : "[green]$0.00[/]");

        AnsiConsole.Write(new Panel(summary)
        {
            Header = new PanelHeader("[bold cyan]Account overview[/]", Justify.Left),
            Border = BoxBorder.Rounded,
            BorderStyle = BorderStyle,
            Padding = new Padding(1, 0, 1, 0),
            Expand = true
        });

        // Polymorphism: one list of the base type holds the user and every card.
        // Each object runs its own GetSummary() version (User uses the base one,
        // BankCard uses the override that also shows the expiration date).
        List<AccountBase> accounts = new() { user };
        accounts.AddRange(user.Cards);

        AnsiConsole.WriteLine();
        WriteHeader("Accounts", centered: false);

        var accountsTable = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(BorderStyle)
            .Expand();

        accountsTable.AddColumn(new TableColumn("[cyan]Account[/]"));
        accountsTable.AddColumn(new TableColumn("[cyan]Summary[/]"));

        foreach (AccountBase account in accounts)
        {
            accountsTable.AddRow(
                Markup.Escape(account.GetAccountKind()),
                Markup.Escape(account.GetSummary()));
        }

        AnsiConsole.Write(accountsTable);

        AnsiConsole.WriteLine();
        WriteHeader("Your loans", centered: false);
        PrintLoans(loans);

        Pause();
    }

    /// <summary>
    /// Pay Loan screen for monthly installments and partial payments.
    /// Lists approved loans, shows the monthly payment, due date, and remaining amount,
    /// then lets <see cref="LoanService.RepayLoan"/> apply the payment (and any late fee).
    /// </summary>
    private static void HandleRepayLoan(User user, LoanService loanService)
    {
        AnsiConsole.Clear();
        WriteHeader("Pay loan");

        List<Loan> loans = loanService.GetLoansForUser(user.Id)
            .Where(l => l.Status == LoanStatus.Approved)
            .ToList();

        AnsiConsole.MarkupLine($"Your balance: [green]${user.Balance:F2}[/]");

        AnsiConsole.WriteLine();
        PrintLoans(loans);

        if (loans.Count == 0)
        {
            Pause();
            return;
        }

        Loan? loan = SelectFrom(
            "[bold cyan]Select the loan to pay[/]",
            loans,
            value => $"Loan #{value.Id} - {value.Type} - ${value.Remaining:F2} remaining");

        if (loan is null)
        {
            ShowInfo("Payment cancelled.");
            Pause();
            return;
        }

        ShowLoanPaymentDetails(loan);

        decimal amount = ReadDecimal("[green]Payment amount (0 to cancel):[/] $");

        if (amount <= 0)
        {
            ShowInfo("Payment cancelled.");
            Pause();
            return;
        }

        bool confirmed = AnsiConsole.Confirm(
            $"[yellow]Pay ${amount:F2} on loan #{loan.Id}?[/]",
            false);

        if (!confirmed)
        {
            ShowInfo("Payment cancelled.");
            Pause();
            return;
        }

        ShowResult(loanService.RepayLoan(user, loan.Id, amount));
        Pause();
    }

    private static void ShowLoanPaymentDetails(Loan loan)
    {
        var details = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        details.AddRow("[grey]Monthly payment[/]", $"${loan.EffectiveMonthlyPayment:F2}");
        details.AddRow("[grey]Paid so far[/]", $"[green]${loan.AmountPaid:F2}[/] of ${loan.TotalRepayment:F2}");
        details.AddRow("[grey]Remaining[/]", $"[yellow]${loan.Remaining:F2}[/]");
        details.AddRow("[grey]Next payment due[/]", loan.NextDueDate.ToString("yyyy-MM-dd"));
        details.AddRow("[grey]Late fees so far[/]", $"${loan.LateFees:F2}");

        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Panel(details)
        {
            Header = new PanelHeader($"[bold cyan]Loan #{loan.Id} ({Markup.Escape(loan.Type.ToString())})[/]", Justify.Left),
            Border = BoxBorder.Rounded,
            BorderStyle = BorderStyle,
            Padding = new Padding(1, 0, 1, 0),
            Expand = true
        });

        if (loan.IsOverdue)
        {
            ShowWarning("This loan is overdue. A 5% late fee per overdue month will be added.");
        }
    }

    /// <summary>
    /// Deposit screen: reads an amount, then <see cref="BankService.Deposit"/>
    /// adds it to the balance and records the transaction.
    /// </summary>
    private static void HandleDeposit(User user, BankService bankService)
    {
        AnsiConsole.Clear();
        WriteHeader("Deposit");

        decimal amount = ReadDecimal("[green]Amount to deposit:[/] $");

        if (amount <= 0)
        {
            ShowError("Invalid amount. Please enter a number greater than zero.");
            Pause();
            return;
        }

        ShowResult(bankService.Deposit(user, amount));
        Pause();
    }

    /// <summary>
    /// Withdraw screen: reads an amount, then <see cref="BankService.Withdraw"/>
    /// checks the balance and takes the money out.
    /// </summary>
    private static void HandleWithdraw(User user, BankService bankService)
    {
        AnsiConsole.Clear();
        WriteHeader("Withdraw");

        decimal amount = ReadDecimal("[green]Amount to withdraw:[/] $");

        if (amount <= 0)
        {
            ShowError("Invalid amount. Please enter a number greater than zero.");
            Pause();
            return;
        }

        ShowResult(bankService.Withdraw(user, amount));
        Pause();
    }

    /// <summary>
    /// Transfer screen: asks for the recipient's username, the amount, and a confirmation.
    /// <see cref="BankService.Transfer"/> then moves the money and records both sides.
    /// </summary>
    private static void HandleTransfer(User user, BankService bankService)
    {
        AnsiConsole.Clear();
        WriteHeader("Transfer money");

        AnsiConsole.MarkupLine($"Your balance: [green]${user.Balance:F2}[/]");

        string recipientUserName = ReadText("[green]Recipient username:[/]").Trim();
        decimal amount = ReadDecimal("[green]Amount to transfer:[/] $");

        if (amount <= 0)
        {
            ShowError("Invalid amount. Please enter a number greater than zero.");
            Pause();
            return;
        }

        bool confirmed = AnsiConsole.Confirm(
            $"[yellow]Send ${amount:F2} to '{Markup.Escape(recipientUserName)}'?[/]",
            false);

        if (!confirmed)
        {
            ShowInfo("Transfer cancelled.");
            Pause();
            return;
        }

        ShowResult(bankService.Transfer(user, recipientUserName, amount));
        Pause();
    }

    #endregion

    #region Bank cards

    /// <summary>
    /// Bank Card menu, shared by clients and admins.
    /// Every user can own up to 3 cards, each with its own name and balance.
    /// </summary>
    private static void HandleBankCards(User user, CardService cardService)
    {
        while (true)
        {
            AnsiConsole.Clear();
            WriteHeader("Bank cards");

            var summary = new Grid()
                .AddColumn(new GridColumn().NoWrap())
                .AddColumn();

            summary.AddRow("[grey]Cards[/]", $"{user.Cards.Count} of {CardService.MaxCardsPerUser}");
            summary.AddRow("[grey]Main balance[/]", $"[green]${user.Balance:F2}[/]");
            summary.AddRow("[grey]Money on cards[/]", $"[green]${user.Cards.Sum(c => c.Balance):F2}[/]");

            AnsiConsole.Write(new Panel(summary)
            {
                Header = new PanelHeader("[bold cyan]Card overview[/]", Justify.Left),
                Border = BoxBorder.Rounded,
                BorderStyle = BorderStyle,
                Padding = new Padding(1, 0, 1, 0),
                Expand = true
            });

            string choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold cyan]Card menu[/]")
                    .PageSize(10)
                    .HighlightStyle(HighlightStyle)
                    .AddChoices(
                        CardCreate,
                        CardView,
                        CardLoad,
                        CardUnload,
                        CardTransfer,
                        CardDeposit,
                        CardWithdraw,
                        CardDelete,
                        CardBack));

            switch (choice)
            {
                case CardCreate:
                    HandleCreateCard(user, cardService);
                    break;
                case CardView:
                    HandleViewCards(user);
                    break;
                case CardLoad:
                    HandleLoadCard(user, cardService);
                    break;
                case CardUnload:
                    HandleUnloadCard(user, cardService);
                    break;
                case CardTransfer:
                    HandleCardTransfer(user, cardService);
                    break;
                case CardDeposit:
                    HandleCardDeposit(user, cardService);
                    break;
                case CardWithdraw:
                    HandleCardWithdraw(user, cardService);
                    break;
                case CardDelete:
                    HandleDeleteCard(user, cardService);
                    break;
                case CardBack:
                    return;
            }
        }
    }

    /// <summary>
    /// Creates a card with a name chosen by the user.
    /// <see cref="CardService.CreateCard"/> refuses when the limit of 3 cards is reached
    /// and returns the message that is printed here.
    /// </summary>
    private static void HandleCreateCard(User user, CardService cardService)
    {
        AnsiConsole.Clear();
        WriteHeader("Create a bank card");
        AnsiConsole.MarkupLine($"You have {user.Cards.Count} of {CardService.MaxCardsPerUser} cards.");

        if (!CardService.CanCreateCard(user))
        {
            ShowError($"Card limit reached. You can only have {CardService.MaxCardsPerUser} cards.");
            AnsiConsole.MarkupLine("[grey]Delete a card first if you want to create a new one.[/]");
            Pause();
            return;
        }

        string cardName = ReadText("[green]Card name (for example Shopping or Savings):[/]").Trim();

        ShowResult(cardService.CreateCard(user, cardName));
        Pause();
    }

    /// <summary>
    /// Shows all cards of the user with the card number, holder, expiry, CVV,
    /// and each card's own balance, plus the main account balance for comparison.
    /// </summary>
    private static void HandleViewCards(User user)
    {
        AnsiConsole.Clear();
        WriteHeader("My cards");
        AnsiConsole.MarkupLine($"Main account balance: [green]${user.Balance:F2}[/]");

        AnsiConsole.WriteLine();
        PrintCards(user.Cards);

        if (user.Cards.Count > 0)
        {
            AnsiConsole.MarkupLine($"\nTotal money on cards: [green]${user.Cards.Sum(c => c.Balance):F2}[/]");
        }

        Pause();
    }

    /// <summary>
    /// Moves money from the main account onto the selected card.
    /// </summary>
    private static void HandleLoadCard(User user, CardService cardService)
    {
        AnsiConsole.Clear();
        WriteHeader("Main account -> card");
        AnsiConsole.MarkupLine($"Main account balance: [green]${user.Balance:F2}[/]\n");

        BankCard? card = SelectCard(user);

        if (card is null)
        {
            Pause();
            return;
        }

        decimal amount = ReadDecimal("[green]Amount to move:[/] $");

        ShowResult(cardService.LoadCard(user, card, amount));
        Pause();
    }

    /// <summary>
    /// Moves money from the selected card back to the main account.
    /// </summary>
    private static void HandleUnloadCard(User user, CardService cardService)
    {
        AnsiConsole.Clear();
        WriteHeader("Card -> main account");
        AnsiConsole.MarkupLine($"Main account balance: [green]${user.Balance:F2}[/]\n");

        BankCard? card = SelectCard(user);

        if (card is null)
        {
            Pause();
            return;
        }

        decimal amount = ReadDecimal("[green]Amount to move:[/] $");

        ShowResult(cardService.UnloadCard(user, card, amount));
        Pause();
    }

    /// <summary>
    /// Adds money directly onto the selected card, without touching the main account.
    /// </summary>
    private static void HandleCardDeposit(User user, CardService cardService)
    {
        AnsiConsole.Clear();
        WriteHeader("Deposit onto a card");

        BankCard? card = SelectCard(user);

        if (card is null)
        {
            Pause();
            return;
        }

        decimal amount = ReadDecimal("[green]Deposit amount:[/] $");

        ShowResult(cardService.DepositToCard(user, card, amount));
        Pause();
    }

    /// <summary>
    /// Takes money directly from the selected card, without touching the main account.
    /// </summary>
    private static void HandleCardWithdraw(User user, CardService cardService)
    {
        AnsiConsole.Clear();
        WriteHeader("Withdraw from a card");

        BankCard? card = SelectCard(user);

        if (card is null)
        {
            Pause();
            return;
        }

        decimal amount = ReadDecimal("[green]Withdrawal amount:[/] $");

        ShowResult(cardService.WithdrawFromCard(user, card, amount));
        Pause();
    }

    /// <summary>
    /// Moves money from one of the user's cards to another one of their cards.
    /// The user picks the source card, then the destination card, then the amount.
    /// </summary>
    private static void HandleCardTransfer(User user, CardService cardService)
    {
        AnsiConsole.Clear();
        WriteHeader("Card -> card");

        if (user.Cards.Count < 2)
        {
            ShowError("You need at least 2 cards to transfer between cards.");
            Pause();
            return;
        }

        AnsiConsole.MarkupLine("[cyan]From which card?[/]");
        BankCard? fromCard = SelectCard(user);

        if (fromCard is null)
        {
            Pause();
            return;
        }

        AnsiConsole.MarkupLine("\n[cyan]To which card?[/]");
        BankCard? toCard = SelectCard(user);

        if (toCard is null)
        {
            Pause();
            return;
        }

        decimal amount = ReadDecimal("[green]Amount to transfer:[/] $");

        ShowResult(cardService.TransferBetweenCards(user, fromCard, toCard, amount));
        Pause();
    }

    /// <summary>
    /// Deletes a card after asking for confirmation.
    /// A card with money on it cannot be deleted until its balance is moved.
    /// </summary>
    private static void HandleDeleteCard(User user, CardService cardService)
    {
        AnsiConsole.Clear();
        WriteHeader("Delete a card");

        BankCard? card = SelectCard(user);

        if (card is null)
        {
            Pause();
            return;
        }

        var details = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        details.AddRow("[grey]Card[/]", $"[white]{Markup.Escape(card.Name)}[/]");
        details.AddRow("[grey]Number[/]", Markup.Escape(card.MaskedNumber));
        details.AddRow("[grey]Balance[/]", $"[green]${card.Balance:F2}[/]");

        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Panel(details)
        {
            Header = new PanelHeader("[bold red]Delete card[/]", Justify.Left),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(foreground: Color.Red),
            Padding = new Padding(1, 0, 1, 0),
            Expand = true
        });

        bool confirmed = AnsiConsole.Confirm(
            "[yellow]Are you sure you want to delete this card?[/]",
            false);

        if (!confirmed)
        {
            ShowInfo("Deletion cancelled.");
            Pause();
            return;
        }

        ShowResult(cardService.DeleteCard(user, card));
        Pause();
    }

    #endregion

    #region Transactions

    /// <summary>
    /// Shows the logged-in user's own transactions, newest first.
    /// </summary>
    private static void HandleMyTransactions(User user, TransactionService transactionService)
    {
        AnsiConsole.Clear();
        WriteHeader("Transaction history");

        List<Transaction> transactions = transactionService.GetTransactionsForUser(user.Id);
        PrintTransactions(transactions);

        Pause();
    }

    /// <summary>
    /// Admin-only screen: shows the transactions of every user, newest first.
    /// </summary>
    private static void HandleAllTransactions(TransactionService transactionService)
    {
        AnsiConsole.Clear();
        WriteHeader("All transactions (admin)");

        List<Transaction> transactions = transactionService.GetAllTransactions();
        PrintTransactions(transactions);

        Pause();
    }

    #endregion

    #region Loans

    /// <summary>
    /// Loan menu: apply for a Simple or Compound loan, view loan history, or go back.
    /// </summary>
    private static void HandleLoans(User user, LoanService loanService)
    {
        while (true)
        {
            AnsiConsole.Clear();
            WriteHeader("Loans");

            int score = loanService.GetCreditScore(user);
            decimal activeBalance = loanService.GetLoansForUser(user.Id)
                .Where(l => l.Status == LoanStatus.Approved)
                .Sum(l => l.Remaining);

            var summary = new Grid()
                .AddColumn(new GridColumn().NoWrap())
                .AddColumn();

            summary.AddRow("[grey]Credit score[/]", ScoreMarkup(score));
            summary.AddRow("[grey]Active loan balance[/]", activeBalance > 0 ? $"[yellow]${activeBalance:F2}[/]" : "[green]$0.00[/]");

            AnsiConsole.Write(new Panel(summary)
            {
                Header = new PanelHeader("[bold cyan]Loan overview[/]", Justify.Left),
                Border = BoxBorder.Rounded,
                BorderStyle = BorderStyle,
                Padding = new Padding(1, 0, 1, 0),
                Expand = true
            });

            string choice = AnsiConsole.Prompt(
                new SelectionPrompt<string>()
                    .Title("[bold cyan]Loan menu[/]")
                    .PageSize(6)
                    .HighlightStyle(HighlightStyle)
                    .AddChoices(LoanSimple, LoanCompound, LoanHistory, LoanBack));

            switch (choice)
            {
                case LoanSimple:
                    HandleLoanApplication(user, loanService, LoanType.Simple);
                    break;
                case LoanCompound:
                    HandleLoanApplication(user, loanService, LoanType.Compound);
                    break;
                case LoanHistory:
                    HandleMyLoans(user, loanService);
                    break;
                case LoanBack:
                    return;
            }
        }
    }

    /// <summary>
    /// Shows every loan of the user: active, pending, rejected (with the admin's reason),
    /// and fully paid loans from the history, plus the current credit score.
    /// </summary>
    private static void HandleMyLoans(User user, LoanService loanService)
    {
        AnsiConsole.Clear();
        WriteHeader("My loans & history");

        List<Loan> loans = loanService.GetLoansForUser(user.Id);
        int score = loanService.GetCreditScore(user);
        decimal activeBalance = loans.Where(l => l.Status == LoanStatus.Approved).Sum(l => l.Remaining);

        var summary = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        summary.AddRow("[grey]Credit score[/]", ScoreMarkup(score));
        summary.AddRow("[grey]Active loan balance[/]", activeBalance > 0 ? $"[yellow]${activeBalance:F2}[/]" : "[green]$0.00[/]");

        AnsiConsole.Write(new Panel(summary)
        {
            Header = new PanelHeader("[bold cyan]Loan summary[/]", Justify.Left),
            Border = BoxBorder.Rounded,
            BorderStyle = BorderStyle,
            Padding = new Padding(1, 0, 1, 0),
            Expand = true
        });

        AnsiConsole.WriteLine();
        PrintLoans(loans);

        List<Loan> paidLoans = loans.Where(l => l.Status == LoanStatus.Paid).ToList();

        if (paidLoans.Count > 0)
        {
            AnsiConsole.WriteLine();
            WriteHeader("Fully paid loans", centered: false);

            var paidTable = new Table()
                .Border(TableBorder.Rounded)
                .BorderStyle(BorderStyle)
                .Expand();

            paidTable.AddColumn(new TableColumn("[cyan]Loan[/]") { Alignment = Justify.Right });
            paidTable.AddColumn(new TableColumn("[cyan]Amount paid[/]") { Alignment = Justify.Right });
            paidTable.AddColumn(new TableColumn("[cyan]Paid on[/]"));

            foreach (Loan loan in paidLoans)
            {
                string paidDate = loan.PaidDate?.ToString("yyyy-MM-dd") ?? "-";

                paidTable.AddRow(
                    $"#{loan.Id}",
                    $"[green]${loan.AmountPaid:F2}[/]",
                    $"[grey]{paidDate}[/]");
            }

            AnsiConsole.Write(paidTable);
        }

        Pause();
    }

    /// <summary>
    /// One loan application for the chosen type.
    /// The rate is fixed (9% Simple, 15% Compound), so the user only enters the amount
    /// and duration. Before accepting, the screen shows the full summary, the monthly
    /// payment, and the credit score, then explains whether the loan is auto-approved
    /// or sent to an admin.
    /// </summary>
    private static void HandleLoanApplication(User user, LoanService loanService, LoanType type)
    {
        AnsiConsole.Clear();
        WriteHeader($"{type} loan");

        decimal principal = ReadDecimal("[green]Loan amount:[/] $");

        if (principal < 1)
        {
            ShowError("Invalid loan amount. The minimum is $1.");
            Pause();
            return;
        }

        int years = ReadInt("[green]Loan duration (years):[/]");

        if (years <= 0)
        {
            ShowError("Invalid duration. Duration must be at least 1 year.");
            Pause();
            return;
        }

        decimal annualRate = LoanService.GetAnnualRate(type);
        decimal interest = LoanService.CalculateInterest(type, principal, years);
        decimal total = principal + interest;
        decimal monthlyPayment = Math.Round(total / (years * 12), 2);
        int score = loanService.GetCreditScore(user);

        var summary = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        summary.AddRow("[grey]Loan type[/]", $"{type} interest");
        summary.AddRow("[grey]Annual rate[/]", $"{annualRate}% (fixed)");
        summary.AddRow("[grey]Principal[/]", $"${principal:F2}");
        summary.AddRow("[grey]Duration[/]", $"{years} year(s)");
        summary.AddRow("[grey]Interest[/]", $"${interest:F2}");
        summary.AddRow("[grey]Total to repay[/]", $"[yellow]${total:F2}[/]");
        summary.AddRow("[grey]Monthly payment[/]", $"[yellow]${monthlyPayment:F2}[/] for {years * 12} months");
        summary.AddRow("[grey]Your credit score[/]", ScoreMarkup(score));

        AnsiConsole.WriteLine();
        AnsiConsole.Write(new Panel(summary)
        {
            Header = new PanelHeader("[bold cyan]Loan summary[/]", Justify.Left),
            Border = BoxBorder.Rounded,
            BorderStyle = BorderStyle,
            Padding = new Padding(1, 0, 1, 0),
            Expand = true
        });

        if (loanService.CanAutoApprove(user, principal))
        {
            ShowSuccess("Your income and credit score qualify for automatic approval.");
        }
        else if (LoanService.IncomeAllowsAutoApproval(user, principal))
        {
            ShowWarning("Your credit score is too low for automatic approval.");
            AnsiConsole.MarkupLine("[grey]This request will be sent to the admin for review.[/]");
        }
        else
        {
            ShowInfo("This request will be sent to the admin for approval.");
        }

        bool confirmed = AnsiConsole.Confirm("[yellow]Accept this loan?[/]", false);

        if (!confirmed)
        {
            ShowInfo("Loan cancelled.");
            Pause();
            return;
        }

        ShowResult(loanService.ApplyLoan(user, type, principal, years));
        Pause();
    }

    #endregion

    #region Admin

    /// <summary>
    /// Admin-only screen: lists all loan requests waiting for a decision.
    /// The table also shows each client's credit score.
    /// The admin picks a request and approves or rejects it.
    /// </summary>
    private static void HandleLoanRequests(LoanService loanService)
    {
        AnsiConsole.Clear();
        WriteHeader("Loan requests (admin)");

        List<Loan> requests = loanService.GetPendingLoans();

        if (requests.Count == 0)
        {
            ShowInfo("There are no pending loan requests.");
            Pause();
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(BorderStyle)
            .Expand();

        table.AddColumn(new TableColumn("[cyan]ID[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]User[/]"));
        table.AddColumn(new TableColumn("[cyan]Type[/]"));
        table.AddColumn(new TableColumn("[cyan]Principal[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Rate[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Years[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Total[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Score[/]") { Alignment = Justify.Right });

        foreach (Loan loan in requests)
        {
            int score = loanService.GetCreditScore(loan.UserId);

            table.AddRow(
                $"#{loan.Id}",
                Markup.Escape(loan.UserName),
                Markup.Escape(loan.Type.ToString()),
                $"${loan.Principal:F2}",
                $"{loan.AnnualRate}%",
                loan.Years.ToString(),
                $"${loan.TotalRepayment:F2}",
                ScoreMarkup(score));
        }

        AnsiConsole.Write(table);

        Loan? request = SelectFrom(
            "[bold cyan]Select a loan request to review[/]",
            requests,
            value => $"Loan #{value.Id} - {Markup.Escape(value.UserName)} - ${value.Principal:F2}");

        if (request is null)
        {
            ShowInfo("Review cancelled.");
            Pause();
            return;
        }

        string decision = AnsiConsole.Prompt(
            new SelectionPrompt<string>()
                .Title($"[bold cyan]Loan #{request.Id} decision[/]")
                .HighlightStyle(HighlightStyle)
                .AddChoices(DecisionApprove, DecisionReject, DecisionCancel));

        if (decision == DecisionApprove)
        {
            ShowResult(loanService.ApproveLoan(request.Id));
        }
        else if (decision == DecisionReject)
        {
            string reason = ReadText("[green]Reason for rejection:[/]");
            ShowResult(loanService.RejectLoan(request.Id, reason));
        }
        else
        {
            ShowInfo("No changes were made.");
        }

        Pause();
    }

    /// <summary>
    /// Admin-only screen: shows every registered user with age, income, role, and balance.
    /// </summary>
    private static void HandleViewAllUsers(AuthService authService)
    {
        AnsiConsole.Clear();
        WriteHeader("All users (admin)");

        List<User> users = authService.GetAllUsers();
        PrintUsers(users);

        Pause();
    }

    /// <summary>
    /// Admin-only screen: ranks the current users by how many transactions they have,
    /// from the most active user to the least active. Also shows the total
    /// amount moved and the last activity date for each user.
    /// </summary>
    private static void HandleMostActiveUsers(AuthService authService, TransactionService transactionService)
    {
        AnsiConsole.Clear();
        WriteHeader("Most active users (admin)");

        List<User> users = authService.GetAllUsers();
        List<Transaction> transactions = transactionService.GetAllTransactions();

        if (users.Count == 0)
        {
            ShowInfo("No users found.");
            Pause();
            return;
        }

        var activityByUser = transactions
            .GroupBy(transaction => transaction.UserId)
            .ToDictionary(
                group => group.Key,
                group => new
                {
                    Count = group.Count(),
                    Total = group.Sum(transaction => transaction.Amount),
                    Last = group.Max(transaction => transaction.Date)
                });

        // One row per current user, sorted by transaction count (highest first).
        // Users with no transactions are left out, because this screen is about usage.
        var ranking = users
            .Select(user =>
            {
                activityByUser.TryGetValue(user.Id, out var activity);

                return new
                {
                    User = user,
                    Count = activity?.Count ?? 0,
                    Total = activity?.Total ?? 0m,
                    Last = activity?.Last
                };
            })
            .Where(item => item.Count > 0)
            .OrderByDescending(item => item.Count)
            .ThenByDescending(item => item.Total)
            .ThenBy(item => item.User.UserName)
            .ToList();

        if (ranking.Count == 0)
        {
            ShowInfo("No transactions found for current users.");
            Pause();
            return;
        }

        var top = ranking[0];

        var summary = new Grid()
            .AddColumn(new GridColumn().NoWrap())
            .AddColumn();

        summary.AddRow("[grey]Most active user[/]", $"[green]{Markup.Escape(top.User.UserName)}[/]");
        summary.AddRow("[grey]Transactions[/]", top.Count.ToString());
        summary.AddRow("[grey]Total moved[/]", $"${top.Total:F2}");
        summary.AddRow("[grey]Last activity[/]", $"[grey]{top.Last:yyyy-MM-dd HH:mm}[/]");

        AnsiConsole.Write(new Panel(summary)
        {
            Header = new PanelHeader("[bold yellow]Top activity[/]", Justify.Left),
            Border = BoxBorder.Rounded,
            BorderStyle = new Style(foreground: Color.Yellow),
            Padding = new Padding(1, 0, 1, 0),
            Expand = true
        });

        AnsiConsole.WriteLine();

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(BorderStyle)
            .Expand();

        table.AddColumn(new TableColumn("[cyan]Rank[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]User[/]"));
        table.AddColumn(new TableColumn("[cyan]Role[/]"));
        table.AddColumn(new TableColumn("[cyan]Transactions[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Total moved[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Last activity[/]"));

        for (int index = 0; index < ranking.Count; index++)
        {
            var item = ranking[index];

            table.AddRow(
                $"#{index + 1}",
                Markup.Escape(item.User.UserName),
                RoleMarkup(item.User.Role),
                item.Count.ToString(),
                $"${item.Total:F2}",
                $"[grey]{item.Last:yyyy-MM-dd HH:mm}[/]");
        }

        AnsiConsole.Write(table);

        Pause();
    }

    /// <summary>
    /// Admin-only screen: deletes a user after asking for confirmation.
    /// The admin cannot delete their own account, and the deleted user can no longer log in.
    /// </summary>
    private static void HandleDeleteUser(AuthService authService, User admin)
    {
        AnsiConsole.Clear();
        WriteHeader("Delete user (admin)");

        List<User> users = authService.GetAllUsers();
        PrintUsers(users);

        User? target = SelectFrom(
            "[bold cyan]Select the user to delete[/]",
            users,
            value => $"{Markup.Escape(value.UserName)} (ID {value.Id}, {value.Role})");

        if (target is null)
        {
            ShowInfo("Deletion cancelled.");
            Pause();
            return;
        }

        if (target.Id == admin.Id)
        {
            ShowError("You cannot delete your own account.");
            Pause();
            return;
        }

        bool confirmed = AnsiConsole.Confirm(
            $"[yellow]Are you sure you want to delete '{Markup.Escape(target.UserName)}'?[/]",
            false);

        if (!confirmed)
        {
            ShowInfo("Deletion cancelled.");
            Pause();
            return;
        }

        if (authService.DeleteUser(target.Id))
        {
            ShowSuccess($"User '{target.UserName}' was deleted. They can no longer log in.");
        }
        else
        {
            ShowError("Failed to delete the user.");
        }

        Pause();
    }

    /// <summary>
    /// Admin-only screen: freezes or unfreezes a user account.
    /// A frozen user cannot log in until the account is unfrozen.
    /// The admin cannot freeze their own account.
    /// </summary>
    private static void HandleFreezeUser(AuthService authService, User admin)
    {
        AnsiConsole.Clear();
        WriteHeader("Freeze / unfreeze user (admin)");

        List<User> users = authService.GetAllUsers();
        PrintUsers(users);

        User? target = SelectFrom(
            "[bold cyan]Select the user to freeze or unfreeze[/]",
            users,
            value => $"{Markup.Escape(value.UserName)} (ID {value.Id}, {value.Role})");

        if (target is null)
        {
            ShowInfo("Cancelled.");
            Pause();
            return;
        }

        if (target.Id == admin.Id)
        {
            ShowError("You cannot freeze your own account.");
            Pause();
            return;
        }

        string action = target.IsFrozen ? "unfreeze" : "freeze";

        bool confirmed = AnsiConsole.Confirm(
            $"[yellow]Are you sure you want to {action} '{Markup.Escape(target.UserName)}'?[/]",
            false);

        if (!confirmed)
        {
            ShowInfo("Cancelled.");
            Pause();
            return;
        }

        bool newState = !target.IsFrozen;

        if (authService.SetUserFrozen(target.Id, newState))
        {
            if (newState)
            {
                ShowSuccess($"User '{target.UserName}' is now frozen and cannot log in.");
            }
            else
            {
                ShowSuccess($"User '{target.UserName}' was unfrozen and can log in again.");
            }
        }
        else
        {
            ShowError("Failed to update the account.");
        }

        Pause();
    }

    #endregion

    #region Rendering helpers

    /// <summary>
    /// Writes a clean rule-style heading. Used at the top of every screen.
    /// </summary>
    private static void WriteHeader(string title, bool centered = true)
    {
        Rule rule = new($"[bold cyan]{Markup.Escape(title)}[/]")
        {
            Style = BorderStyle
        };

        if (centered)
        {
            rule.Justification = Justify.Center;
        }

        AnsiConsole.Write(rule);
    }

    /// <summary>
    /// Prints the loan table: ID, type, status, principal, total, paid, remaining,
    /// and next due date. Overdue loans show "Overdue" instead of "Approved".
    /// Rejection reasons are printed below the table.
    /// </summary>
    private static void PrintLoans(List<Loan> loans)
    {
        if (loans.Count == 0)
        {
            ShowInfo("You have no loans.");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(BorderStyle)
            .Expand();

        table.AddColumn(new TableColumn("[cyan]ID[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Type[/]"));
        table.AddColumn(new TableColumn("[cyan]Status[/]"));
        table.AddColumn(new TableColumn("[cyan]Principal[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Total[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Paid[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Remaining[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Next due[/]"));

        foreach (Loan loan in loans)
        {
            string dueDate = loan.Status == LoanStatus.Approved
                ? loan.NextDueDate.ToString("yyyy-MM-dd")
                : "-";

            table.AddRow(
                $"#{loan.Id}",
                Markup.Escape(loan.Type.ToString()),
                LoanStatusMarkup(loan),
                $"${loan.Principal:F2}",
                $"${loan.TotalRepayment:F2}",
                $"[green]${loan.AmountPaid:F2}[/]",
                $"[yellow]${loan.Remaining:F2}[/]",
                $"[grey]{dueDate}[/]");
        }

        AnsiConsole.Write(table);

        foreach (Loan loan in loans.Where(l => l.Status == LoanStatus.Rejected && l.RejectionReason.Length > 0))
        {
            AnsiConsole.MarkupLine(
                $"[red]Loan #{loan.Id} was rejected.[/] [grey]Reason: {Markup.Escape(loan.RejectionReason)}[/]");
        }
    }

    /// <summary>
    /// Prints the user's cards as a numbered table (1-3) so the user can pick one.
    /// </summary>
    private static void PrintCards(List<BankCard> cards)
    {
        if (cards.Count == 0)
        {
            ShowInfo("You have no cards yet. Create one first.");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(BorderStyle)
            .Expand();

        table.AddColumn(new TableColumn("[cyan]#[/]") { Alignment = Justify.Center });
        table.AddColumn(new TableColumn("[cyan]Name[/]"));
        table.AddColumn(new TableColumn("[cyan]Card number[/]"));
        table.AddColumn(new TableColumn("[cyan]Holder[/]"));
        table.AddColumn(new TableColumn("[cyan]Expires[/]"));
        table.AddColumn(new TableColumn("[cyan]CVV[/]"));
        table.AddColumn(new TableColumn("[cyan]Balance[/]") { Alignment = Justify.Right });

        for (int i = 0; i < cards.Count; i++)
        {
            BankCard card = cards[i];

            table.AddRow(
                $"[grey]{i + 1}[/]",
                Markup.Escape(card.Name),
                Markup.Escape(card.FormattedNumber),
                Markup.Escape(card.CardHolderName),
                $"[grey]{card.ExpirationDate:MM/yy}[/]",
                $"[grey]{Markup.Escape(card.CVV)}[/]",
                $"[green]${card.Balance:F2}[/]");
        }

        AnsiConsole.Write(table);
    }

    /// <summary>
    /// Prints a table of transactions: ID, date, user, type, amount, and description.
    /// Prints "No transactions found." when there is nothing to show.
    /// </summary>
    private static void PrintTransactions(List<Transaction> transactions)
    {
        if (transactions.Count == 0)
        {
            ShowInfo("No transactions found.");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(BorderStyle)
            .Expand();

        table.AddColumn(new TableColumn("[cyan]ID[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Date[/]"));
        table.AddColumn(new TableColumn("[cyan]User[/]"));
        table.AddColumn(new TableColumn("[cyan]Type[/]"));
        table.AddColumn(new TableColumn("[cyan]Amount[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Description[/]"));

        foreach (Transaction transaction in transactions)
        {
            table.AddRow(
                $"#{transaction.Id}",
                $"[grey]{transaction.Date:yyyy-MM-dd HH:mm}[/]",
                Markup.Escape(transaction.UserName),
                Markup.Escape(transaction.Type.ToString()),
                TransactionAmountMarkup(transaction),
                Markup.Escape(transaction.Description));
        }

        AnsiConsole.Write(table);
    }

    /// <summary>
    /// Prints a table of users: ID, username, email, verification, age, income,
    /// role, card count, status, and balance.
    /// </summary>
    private static void PrintUsers(List<User> users)
    {
        if (users.Count == 0)
        {
            ShowInfo("No users found.");
            return;
        }

        var table = new Table()
            .Border(TableBorder.Rounded)
            .BorderStyle(BorderStyle)
            .Expand();

        table.AddColumn(new TableColumn("[cyan]ID[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Username[/]"));
        table.AddColumn(new TableColumn("[cyan]Email[/]"));
        table.AddColumn(new TableColumn("[cyan]Verified[/]"));
        table.AddColumn(new TableColumn("[cyan]Age[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Income[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Role[/]"));
        table.AddColumn(new TableColumn("[cyan]Cards[/]") { Alignment = Justify.Right });
        table.AddColumn(new TableColumn("[cyan]Status[/]"));
        table.AddColumn(new TableColumn("[cyan]Balance[/]") { Alignment = Justify.Right });

        foreach (User user in users)
        {
            table.AddRow(
                $"#{user.Id}",
                Markup.Escape(user.UserName),
                string.IsNullOrWhiteSpace(user.Email) ? "[grey]-[/]" : Markup.Escape(user.Email),
                user.IsEmailVerified ? "[green]Yes[/]" : "[yellow]No[/]",
                user.Age.ToString(),
                $"${user.Income:F2}",
                RoleMarkup(user.Role),
                user.Cards.Count.ToString(),
                user.IsFrozen ? "[red]Frozen[/]" : "[green]Active[/]",
                $"[green]${user.Balance:F2}[/]");
        }

        AnsiConsole.Write(table);
    }

    #endregion

    #region Input and feedback helpers

    /// <summary>
    /// Reads a text value with a green prompt. Empty input is allowed so the
    /// services can apply their own validation, exactly like before.
    /// </summary>
    private static string ReadText(string prompt)
    {
        return AnsiConsole.Prompt(
            new TextPrompt<string>(prompt)
                .PromptStyle(GreenStyle)
                .AllowEmpty());
    }

    /// <summary>
    /// Reads a password without showing it.
    /// </summary>
    private static string ReadPassword(string prompt)
    {
        return AnsiConsole.Prompt(
            new TextPrompt<string>(prompt)
                .PromptStyle(GreenStyle)
                .Secret()
                .AllowEmpty());
    }

    /// <summary>
    /// Reads a decimal number. Invalid text is re-prompted by Spectre.Console;
    /// range checks (for example "greater than zero") stay in the screens above.
    /// </summary>
    private static decimal ReadDecimal(string prompt)
    {
        return AnsiConsole.Prompt(
            new TextPrompt<decimal>(prompt)
                .PromptStyle(GreenStyle));
    }

    /// <summary>
    /// Reads a whole number. Invalid text is re-prompted by Spectre.Console;
    /// range checks stay in the screens above.
    /// </summary>
    private static int ReadInt(string prompt)
    {
        return AnsiConsole.Prompt(
            new TextPrompt<int>(prompt)
                .PromptStyle(GreenStyle));
    }

    /// <summary>
    /// Reads an optional email address. Pressing Enter skips it.
    /// Invalid text is re-prompted until it is valid or empty.
    /// </summary>
    private static string ReadOptionalEmail(string prompt = "[green]Email (optional, press Enter to skip):[/]")
    {
        while (true)
        {
            string email = ReadText(prompt).Trim();

            if (email.Length == 0 || IsValidEmail(email))
            {
                return email;
            }

            ShowError("Invalid email address. Try again or press Enter to skip.");
        }
    }

    /// <summary>
    /// Simple email check using the built-in .NET mail address parser.
    /// </summary>
    private static bool IsValidEmail(string email)
    {
        try
        {
            var address = new System.Net.Mail.MailAddress(email);

            return string.Equals(address.Address, email, StringComparison.OrdinalIgnoreCase);
        }
        catch (FormatException)
        {
            return false;
        }
    }

    /// <summary>
    /// Waits for Enter so the user can read the current screen.
    /// </summary>
    private static void Pause()
    {
        AnsiConsole.Prompt(
            new TextPrompt<string>("[grey]Press [yellow]Enter[/] to continue...[/]")
                .AllowEmpty());
    }

    private static void ShowSuccess(string message)
    {
        AnsiConsole.MarkupLine($"[green]✔ {Markup.Escape(message)}[/]");
    }

    private static void ShowError(string message)
    {
        AnsiConsole.MarkupLine($"[red]✖ {Markup.Escape(message)}[/]");
    }

    private static void ShowWarning(string message)
    {
        AnsiConsole.MarkupLine($"[yellow]! {Markup.Escape(message)}[/]");
    }

    private static void ShowInfo(string message)
    {
        AnsiConsole.MarkupLine($"[grey]{Markup.Escape(message)}[/]");
    }

    private static void ShowResult((bool Success, string Message) result)
    {
        if (result.Success)
        {
            ShowSuccess(result.Message);
        }
        else
        {
            ShowError(result.Message);
        }
    }

    private static string RoleMarkup(UserRole role)
    {
        return role == UserRole.Admin ? "[yellow]Admin[/]" : "[cyan]Client[/]";
    }

    private static string ScoreMarkup(int score)
    {
        string color = score >= 60 ? "green" : score >= 40 ? "yellow" : "red";

        return $"[{color}]{score}/100 ({Markup.Escape(LoanService.GetCreditLabel(score))})[/]";
    }

    private static string LoanStatusMarkup(Loan loan)
    {
        if (loan.IsOverdue)
        {
            return "[red]Overdue[/]";
        }

        return loan.Status switch
        {
            LoanStatus.Approved => "[green]Approved[/]",
            LoanStatus.Pending => "[yellow]Pending[/]",
            LoanStatus.Rejected => "[red]Rejected[/]",
            LoanStatus.Paid => "[grey]Paid[/]",
            _ => Markup.Escape(loan.Status.ToString())
        };
    }

    private static string TransactionAmountMarkup(Transaction transaction)
    {
        bool incoming = transaction.Type is
            TransactionType.Deposit or
            TransactionType.TransferIn or
            TransactionType.Loan or
            TransactionType.CardDeposit or
            TransactionType.CardUnload;

        string color = incoming ? "green" : "red";
        string sign = incoming ? "+" : "-";

        return $"[{color}]{sign}${transaction.Amount:F2}[/]";
    }

    #endregion

    #region Selection helpers

    /// <summary>
    /// A selectable item with a display label. A null value means "Cancel".
    /// </summary>
    private sealed record MenuChoice<T>(T? Value, string Label) where T : class;

    /// <summary>
    /// Shows an arrow-key selection list with a Cancel option.
    /// Returns null when the user cancels.
    /// </summary>
    private static T? SelectFrom<T>(string title, IEnumerable<T> items, Func<T, string> label)
        where T : class
    {
        List<T> list = items.ToList();

        if (list.Count == 0)
        {
            return null;
        }

        List<MenuChoice<T>> choices = list
            .Select(item => new MenuChoice<T>(item, label(item)))
            .Append(new MenuChoice<T>(null, Cancel))
            .ToList();

        MenuChoice<T> selected = AnsiConsole.Prompt(
            new SelectionPrompt<MenuChoice<T>>()
                .Title(title)
                .PageSize(10)
                .HighlightStyle(HighlightStyle)
                .UseConverter(choice => choice.Label)
                .AddChoices(choices));

        return selected.Value;
    }

    /// <summary>
    /// Shows the card list and asks which card to use.
    /// Returns <c>null</c> when the user has no cards or cancels.
    /// </summary>
    private static BankCard? SelectCard(User user)
    {
        if (user.Cards.Count == 0)
        {
            ShowWarning("You have no cards yet. Create one from the Bank Cards menu first.");
            return null;
        }

        return SelectFrom(
            "[bold cyan]Select a card[/]",
            user.Cards,
            card => $"{Markup.Escape(card.Name)} - {Markup.Escape(card.MaskedNumber)} - ${card.Balance:F2}");
    }

    #endregion
}
