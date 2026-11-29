using FinalProject.Services;

namespace FinalProject.UserInterface;

/// <summary>
/// The console screens of the ATM app.
/// <para>
/// This class only handles input, output, and screen navigation.
/// The real work (money, loans, users) is done by the services, so any screen here
/// is just: ask the user, call a service, print the message.
/// </para>
/// </summary>
internal class ConsoleUI
{
    #region Bankis skeletoni

    /// <summary>
    /// Starts the program: creates the services once, then shows the main menu
    /// (Login / Register / Exit) until the user chooses Exit.
    /// </summary>
    public static void Start()
    {
        // Fill the JSON files with demo users, cards, loans, and transactions
        // the first time the app runs. Later runs keep the existing data.
        SeedDataService.EnsureDemoData();

        AuthService authService = new AuthService();
        SessionService sessionService = new SessionService();
        BankService bankService = new BankService(authService);
        LoanService loanService = new LoanService(authService);
        TransactionService transactionService = new TransactionService();

        while (true)
        {
            Console.Clear();
            Console.WriteLine("=================================");
            Console.WriteLine("     ATM SIMULATION SYSTEM       ");
            Console.WriteLine("=================================");
            Console.WriteLine("Demo client: demo / demo1234");
            Console.WriteLine($"Demo admin : admin / admin1234 (code: {AuthService.AdminSecretCode})");
            Console.WriteLine("---------------------------------");
            Console.WriteLine("1. Login");
            Console.WriteLine("2. Register");
            Console.WriteLine("3. Exit");
            Console.Write("\nSelect an option (1-3): ");

            string choice = Console.ReadLine();

            switch (choice)
            {
                case "1":
                    HandleLogin(authService, sessionService, bankService, loanService, transactionService);
                    break;
                case "2":
                    HandleRegistration(authService, sessionService, bankService, loanService, transactionService);
                    break;
                case "3":
                    Console.WriteLine("\nThank you for using our Bank. Goodbye!");
                    return;
                default:
                    Console.WriteLine("\nInvalid choice. Press any key to try again.");
                    Console.ReadKey();
                    break;
            }
        }
    }

    #endregion

    #region Auth

    /// <summary>
    /// Login screen.
    /// After a correct username and password, an admin must also enter the secret code.
    /// On success the dashboard opens; on any failure it returns to the main menu.
    /// </summary>
    private static void HandleLogin(AuthService authService, SessionService sessionService, BankService bankService, LoanService loanService, TransactionService transactionService)
    {
        Console.Clear();
        Console.WriteLine("=== LOGIN ===");
        Console.Write("Enter Username: ");
        string username = Console.ReadLine();

        Console.Write("Enter Password: ");
        string password = ReadPassword();

        if (!AuthService.IsValidPassword(password))
        {
            Console.WriteLine("\nInvalid password. Password must be at least 8 characters.");
            Console.WriteLine("\nPress any key to return to the main menu...");
            Console.ReadKey();
            return;
        }

        bool success = sessionService.Login(username, password);

        if (success)
        {
            var user = sessionService.CurrentUser;


            if (user.Role == UserRole.Admin && !VerifyAdminCode(authService))
            {
                sessionService.Logout();
                Console.WriteLine("\nAdmin verification failed. Login cancelled.");
                Console.WriteLine("\nPress any key to return to the main menu...");
                Console.ReadKey();
                return;
            }

            Console.WriteLine($"\nLogin successful! Welcome back, {user.UserName}.");
            Console.WriteLine($"Role: [{user.Role}] | Balance: ${user.Balance:F2}");
            Console.WriteLine("\nPress any key to open the dashboard...");
            Console.ReadKey();

            RunDashboard(sessionService, bankService, authService, loanService, transactionService);
        }
        else
        {
            // Ask the auth service again so we can tell a frozen account apart
            // from a wrong password, without revealing anything on a wrong password.
            User? account = authService.GetUser(username, password);

            if (account is not null && account.IsFrozen)
            {
                Console.WriteLine("\nThis account is frozen. Please contact an administrator.");
            }
            else
            {
                Console.WriteLine("\nLogin failed. Incorrect username or password.");
            }
        }

        Console.WriteLine("\nPress any key to return to the main menu...");
        Console.ReadKey();
    }

    /// <summary>
    /// Registration screen.
    /// Collects username, password, age, income, and account type.
    /// Rules checked here: password (at least 8 characters), age (10-100),
    /// non-negative income, and the admin secret code for admin accounts.
    /// When registration succeeds the user is logged in automatically.
    /// </summary>
    private static void HandleRegistration(AuthService authService, SessionService sessionService, BankService bankService, LoanService loanService, TransactionService transactionService)
    {
        Console.Clear();
        Console.WriteLine("=== REGISTRATION ===");
        Console.Write("Choose a Username: ");
        string username = Console.ReadLine();

        Console.Write("Choose a Password: ");
        string password = ReadPassword();

        if (!AuthService.IsValidPassword(password))
        {
            Console.WriteLine("\nInvalid password. Password must be at least 8 characters.");
            Console.WriteLine("\nPress any key to return to the main menu...");
            Console.ReadKey();
            return;
        }

        int age = ReadInt("Age: ");
        if (age < 10 || age > 100)
        {
            Console.WriteLine("\nInvalid age. You must be at least 10 years old.");
            Console.WriteLine("\nPress any key to return to the main menu...");
            Console.ReadKey();
            return;
        }

        decimal income = ReadDecimal("Monthly income: $");
        if (income < 0)
        {
            Console.WriteLine("\nInvalid income. Income cannot be negative.");
            Console.WriteLine("\nPress any key to return to the main menu...");
            Console.ReadKey();
            return;
        }

        Console.WriteLine("\nAccount type:");
        Console.WriteLine("1. Client");
        Console.WriteLine("2. Admin");
        Console.Write("Select account type (1-2): ");
        string typeChoice = Console.ReadLine();

        UserRole role;

        if (typeChoice == "1")
        {
            role = UserRole.Client;
        }
        else if (typeChoice == "2")
        {

            if (!VerifyAdminCode(authService))
            {
                Console.WriteLine("\nInvalid admin code. Registration cancelled.");
                Console.WriteLine("\nPress any key to return to the main menu...");
                Console.ReadKey();
                return;
            }

            role = UserRole.Admin;
        }
        else
        {
            Console.WriteLine("\nInvalid account type. Registration cancelled. Please Press Between 1 and 2");
            Console.WriteLine("\nPress any key to return to the main menu...");
            Console.ReadKey();
            return;
        }

        bool success = authService.Register(username, password, role, age, income);

        if (!success)
        {
            Console.WriteLine("\nRegistration failed. Username might already be taken.");
            Console.WriteLine("\nPress any key to return to the main menu...");
            Console.ReadKey();
            return;
        }

        Console.WriteLine($"\nRegistration successful! You are registered as a {role}.");
        Console.WriteLine("Logging you in automatically...");
        Thread.Sleep(1200);

        sessionService.Login(username, password);

        RunDashboard(sessionService, bankService, authService, loanService, transactionService);

        Console.WriteLine("\nPress any key to return to the main menu...");
        Console.ReadKey();
    }

    #endregion 


    #region Dashboard
    /// <summary>
    /// The main screen after login. Stays open until the user logs out.
    /// <list type="bullet">
    ///   <item><description>Options 1-7: banking, loans, and bank cards, available to clients and admins.</description></item>
    ///   <item><description>Admins also get options 8-12 for user management, account freezing, loan requests, and all transactions.</description></item>
    ///   <item><description>Clients get transaction history as option 8.</description></item>
    /// </list>
    /// </summary>
    private static void RunDashboard(SessionService sessionService, BankService bankService, AuthService authService, LoanService loanService, TransactionService transactionService)
    {
        // The card service only needs AuthService, so it is created once here.
        CardService cardService = new CardService(authService);

        while (sessionService.IsLoggedIn)
        {
            Console.Clear();
            Console.WriteLine("--- DASHBOARD ---");
            var user = sessionService.CurrentUser;

            bool isAdmin = user.Role == UserRole.Admin;

           
            Console.WriteLine($"1. Check Balance (${user.Balance:F2})");
            Console.WriteLine("2. Deposit Money");
            Console.WriteLine("3. Withdraw Money");
            Console.WriteLine("4. Transfer Money");
            Console.WriteLine("5. Loans");
            Console.WriteLine("6. Pay Loan (Installments)");
            Console.WriteLine($"7. Bank Cards ({user.Cards.Count}/{CardService.MaxCardsPerUser})");

         
            if (isAdmin)
            {
                Console.WriteLine("8. View All Users (Admin)");
                Console.WriteLine("9. Delete User (Admin)");
                Console.WriteLine("10. Freeze / Unfreeze User (Admin)");
                Console.WriteLine("11. Loan Requests (Admin)");
                Console.WriteLine("12. All Transactions (Admin)");
                Console.WriteLine("13. Logout");
            }
            else
            {
                Console.WriteLine("8. Transaction History");
                Console.WriteLine("9. Logout");
            }

            Console.Write("Select option: ");
            string choice = Console.ReadLine();

            switch (choice?.ToLower())
            {
                case "1":
                    HandleCheckBalance(user, loanService);
                    break;
                case "2":
                    HandleDeposit(user, bankService);
                    break;
                case "3":
                    HandleWithdraw(user, bankService);
                    break;
                case "4":
                    HandleTransfer(user, bankService);
                    break;
                case "5":
                    HandleLoans(user, loanService);
                    break;
                case "6":
                    HandleRepayLoan(user, loanService);
                    break;
                case "7":
                    HandleBankCards(user, cardService);
                    break;
                case "8":
                    if (isAdmin)
                    {
                        HandleViewAllUsers(authService);
                    }
                    else
                    {
                        HandleMyTransactions(user, transactionService);
                    }
                    break;
                case "9":
                    if (isAdmin)
                    {
                        HandleDeleteUser(authService, user);
                    }
                    else
                    {
                        Logout(sessionService);
                    }
                    break;
                case "10":
                    if (isAdmin)
                    {
                        HandleFreezeUser(authService, user);
                    }
                    else
                    {
                        ShowInvalidChoice();
                    }
                    break;
                case "11":
                    if (isAdmin)
                    {
                        HandleLoanRequests(loanService);
                    }
                    else
                    {
                        ShowInvalidChoice();
                    }
                    break;
                case "12":
                    if (isAdmin)
                    {
                        HandleAllTransactions(transactionService);
                    }
                    else
                    {
                        ShowInvalidChoice();
                    }
                    break;
                case "13":
                    if (isAdmin)
                    {
                        Logout(sessionService);
                    }
                    else
                    {
                        ShowInvalidChoice();
                    }
                    break;
                case "logout":
                    Logout(sessionService);
                    break;
                default:
                    ShowInvalidChoice();
                    break;
            }
        }
    }

    /// <summary>
    /// Ends the session. The dashboard loop then stops and the main menu is shown again.
    /// </summary>
    private static void Logout(SessionService sessionService)
    {
        sessionService.Logout();
        Console.WriteLine("Logged out successfully.");
    }

    /// <summary>
    /// Small helper for an unknown dashboard/menu option: explains the problem and waits.
    /// </summary>
    private static void ShowInvalidChoice()
    {
        Console.WriteLine("Invalid choice. Press any key to try again.");
        Console.ReadKey();
    }

    #endregion


    #region Balance,Deposit,Withdraw
    /// <summary>
    /// Shows the account details (name, age, income, balance, credit score)
    /// and every loan of the user: active, pending, rejected, and paid history.
    /// </summary>
    private static void HandleCheckBalance(User user, LoanService loanService)
    {
        Console.Clear();
        var loans = loanService.GetLoansForUser(user.Id);
        int score = loanService.GetCreditScore(user);
        decimal totalRemaining = loans.Where(l => l.Status == LoanStatus.Approved).Sum(l => l.Remaining);

        Console.WriteLine("--- BALANCE ---");
        Console.WriteLine($"Account holder: {user.UserName}");
        Console.WriteLine($"Age: {user.Age} | Monthly income: ${user.Income:F2}");
        Console.WriteLine($"Current balance: ${user.Balance:F2}");
        Console.WriteLine($"Bank cards: {user.Cards.Count} of {CardService.MaxCardsPerUser} | Money on cards: ${user.Cards.Sum(c => c.Balance):F2}");
        Console.WriteLine($"Credit score: {score}/100 ({LoanService.GetCreditLabel(score)})");
        Console.WriteLine($"Total loan balance: ${totalRemaining:F2}");

        // Polymorphism: one list of the base type holds the user and every card.
        // Each object runs its own GetSummary() version (User uses the base one,
        // BankCard uses the override that also shows the expiration date).
        var accounts = new List<AccountBase> { user };
        accounts.AddRange(user.Cards);

        Console.WriteLine("\nAccounts:");
        foreach (var account in accounts)
        {
            Console.WriteLine($"  {account.GetSummary()}");
        }

        Console.WriteLine("\nYour loans:");
        PrintLoans(loans);

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Pay Loan screen for monthly installments and partial payments.
    /// Lists approved loans, shows the monthly payment, due date, and remaining amount,
    /// then lets <see cref="LoanService.RepayLoan"/> apply the payment (and any late fee).
    /// </summary>
    private static void HandleRepayLoan(User user, LoanService loanService)
    {
        Console.Clear();

        // Only approved loans can receive payments.
        var loans = loanService.GetLoansForUser(user.Id)
            .Where(l => l.Status == LoanStatus.Approved)
            .ToList();

        Console.WriteLine("--- PAY LOAN ---");
        Console.WriteLine($"Your balance: ${user.Balance:F2}");
        Console.WriteLine("\nYour active loans:");
        PrintLoans(loans);

        if (loans.Count == 0)
        {
            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey();
            return;
        }

        int loanId = ReadInt("\nEnter the ID of the loan to pay (0 to cancel): ");

        if (loanId == 0)
        {
            Console.WriteLine("Payment cancelled.");
            Console.ReadKey();
            return;
        }

        Loan? loan = loans.FirstOrDefault(l => l.Id == loanId);

        if (loan is null)
        {
            Console.WriteLine("There is no active loan with that ID.");
            Console.ReadKey();
            return;
        }

        Console.WriteLine($"\n--- LOAN #{loan.Id} ({loan.Type}) ---");
        Console.WriteLine($"Monthly payment: ${loan.EffectiveMonthlyPayment:F2}");
        Console.WriteLine($"Paid so far: ${loan.AmountPaid:F2} of ${loan.TotalRepayment:F2}");
        Console.WriteLine($"Remaining: ${loan.Remaining:F2}");
        Console.WriteLine($"Next payment due: {loan.NextDueDate:yyyy-MM-dd}");
        Console.WriteLine($"Late fees so far: ${loan.LateFees:F2}");

        if (loan.IsOverdue)
        {
            Console.WriteLine("This loan is overdue. A 5% late fee per overdue month will be added.");
        }

        decimal amount = ReadDecimal("\nPayment amount (0 to cancel): $");

        if (amount <= 0)
        {
            Console.WriteLine("Payment cancelled.");
            Console.ReadKey();
            return;
        }

        Console.Write($"Pay ${amount:F2} on loan #{loan.Id}? (y/n): ");
        string confirm = Console.ReadLine() ?? string.Empty;

        if (confirm.ToLower() != "y")
        {
            Console.WriteLine("Payment cancelled.");
            Console.ReadKey();
            return;
        }

        var result = loanService.RepayLoan(user, loanId, amount);
        Console.WriteLine($"\n{result.Message}");

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Prints a table of loans: ID, type, status, principal, total, paid, remaining,
    /// and next due date. Overdue loans show "OVERDUE" instead of "Approved".
    /// Rejection reasons are printed below the table.
    /// </summary>
    private static void PrintLoans(List<Loan> loans)
    {
        if (loans.Count == 0)
        {
            Console.WriteLine("You have no loans.");
            return;
        }

        Console.WriteLine($"{"ID",-4} {"Type",-9} {"Status",-9} {"Principal",11} {"Total",11} {"Paid",11} {"Remaining",11} {"Next Due",-10}");
        Console.WriteLine(new string('-', 82));

        foreach (var loan in loans)
        {
            string status = loan.IsOverdue ? "OVERDUE" : loan.Status.ToString();
            string dueDate = loan.Status == LoanStatus.Approved ? loan.NextDueDate.ToString("yyyy-MM-dd") : "-";

            Console.WriteLine($"{loan.Id,-4} {loan.Type,-9} {status,-9} {loan.Principal,11:F2} {loan.TotalRepayment,11:F2} {loan.AmountPaid,11:F2} {loan.Remaining,11:F2} {dueDate,-10}");
        }

        foreach (var loan in loans.Where(l => l.Status == LoanStatus.Rejected && l.RejectionReason.Length > 0))
        {
            Console.WriteLine($"\nLoan #{loan.Id} was rejected. Reason: {loan.RejectionReason}");
        }
    }

    /// <summary>
    /// Deposit screen: reads an amount, then <see cref="BankService.Deposit"/>
    /// adds it to the balance and records the transaction.
    /// </summary>
    private static void HandleDeposit(User user, BankService bankService)
    {
        Console.Clear();
        Console.WriteLine("--- DEPOSIT ---");

        decimal amount = ReadAmount();
        if (amount <= 0)
        {
            Console.WriteLine("Invalid amount. Please enter a number greater than zero.");
            Console.ReadKey();
            return;
        }

        var result = bankService.Deposit(user, amount);
        Console.WriteLine(result.Message);

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Withdraw screen: reads an amount, then <see cref="BankService.Withdraw"/>
    /// checks the balance and takes the money out.
    /// </summary>
    private static void HandleWithdraw(User user, BankService bankService)
    {
        Console.Clear();
        Console.WriteLine("--- WITHDRAW ---");

        decimal amount = ReadAmount();
        if (amount <= 0)
        {
            Console.WriteLine("Invalid amount. Please enter a number greater than zero.");
            Console.ReadKey();
            return;
        }

        var result = bankService.Withdraw(user, amount);
        Console.WriteLine(result.Message);

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Transfer screen: asks for the recipient's username, the amount, and a confirmation.
    /// <see cref="BankService.Transfer"/> then moves the money and records both sides.
    /// </summary>
    private static void HandleTransfer(User user, BankService bankService)
    {
        Console.Clear();
        Console.WriteLine("--- TRANSFER MONEY ---");
        Console.WriteLine($"Your balance: ${user.Balance:F2}");

        Console.Write("Recipient username: ");
        string recipientUserName = (Console.ReadLine() ?? string.Empty).Trim();

        decimal amount = ReadDecimal("Amount to transfer: $");
        if (amount <= 0)
        {
            Console.WriteLine("Invalid amount. Please enter a number greater than zero.");
            Console.ReadKey();
            return;
        }

        Console.Write($"Send ${amount:F2} to '{recipientUserName}'? (y/n): ");
        string confirm = Console.ReadLine() ?? string.Empty;

        if (confirm.ToLower() != "y")
        {
            Console.WriteLine("Transfer cancelled.");
            Console.ReadKey();
            return;
        }

        var result = bankService.Transfer(user, recipientUserName, amount);
        Console.WriteLine($"\n{result.Message}");

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    #endregion


    #region Bank Cards

    /// <summary>
    /// Bank Card menu, shared by clients and admins.
    /// Every user can own up to 3 cards, each with its own name and balance.
    /// </summary>
    private static void HandleBankCards(User user, CardService cardService)
    {
        while (true)
        {
            Console.Clear();
            Console.WriteLine("--- BANK CARDS ---");
            Console.WriteLine($"Cards: {user.Cards.Count} of {CardService.MaxCardsPerUser} | Main balance: ${user.Balance:F2}");
            Console.WriteLine("1. Create a new card");
            Console.WriteLine("2. View my cards");
            Console.WriteLine("3. Move money: main account -> card");
            Console.WriteLine("4. Move money: card -> main account");
            Console.WriteLine("5. Transfer money between cards");
            Console.WriteLine("6. Deposit money onto a card");
            Console.WriteLine("7. Withdraw money from a card");
            Console.WriteLine("8. Delete a card");
            Console.WriteLine("9. Back");
            Console.Write("Select option: ");

            string choice = (Console.ReadLine() ?? string.Empty).ToLower();

            switch (choice)
            {
                case "1":
                    HandleCreateCard(user, cardService);
                    break;
                case "2":
                    HandleViewCards(user);
                    break;
                case "3":
                    HandleLoadCard(user, cardService);
                    break;
                case "4":
                    HandleUnloadCard(user, cardService);
                    break;
                case "5":
                    HandleCardTransfer(user, cardService);
                    break;
                case "6":
                    HandleCardDeposit(user, cardService);
                    break;
                case "7":
                    HandleCardWithdraw(user, cardService);
                    break;
                case "8":
                    HandleDeleteCard(user, cardService);
                    break;
                case "9":
                case "back":
                    return;
                default:
                    Console.WriteLine("Invalid choice. Press any key to try again.");
                    Console.ReadKey();
                    break;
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
        Console.Clear();
        Console.WriteLine("--- CREATE A BANK CARD ---");
        Console.WriteLine($"You have {user.Cards.Count} of {CardService.MaxCardsPerUser} cards.");

        if (!CardService.CanCreateCard(user))
        {
            Console.WriteLine($"\nCard limit reached. You can only have {CardService.MaxCardsPerUser} cards.");
            Console.WriteLine("Delete a card first if you want to create a new one.");
            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey();
            return;
        }

        Console.Write("\nCard name (for example Shopping or Savings): ");
        string cardName = (Console.ReadLine() ?? string.Empty).Trim();

        var result = cardService.CreateCard(user, cardName);
        Console.WriteLine($"\n{result.Message}");

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Shows all cards of the user with the card number, holder, expiry, CVV,
    /// and each card's own balance, plus the main account balance for comparison.
    /// </summary>
    private static void HandleViewCards(User user)
    {
        Console.Clear();
        Console.WriteLine("--- MY CARDS ---");
        Console.WriteLine($"Main account balance: ${user.Balance:F2}");
        Console.WriteLine();

        PrintCards(user.Cards);

        if (user.Cards.Count > 0)
        {
            Console.WriteLine($"\nTotal money on cards: ${user.Cards.Sum(c => c.Balance):F2}");
        }

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Moves money from the main account onto the selected card.
    /// </summary>
    private static void HandleLoadCard(User user, CardService cardService)
    {
        Console.Clear();
        Console.WriteLine("--- MAIN ACCOUNT -> CARD ---");
        Console.WriteLine($"Main account balance: ${user.Balance:F2}\n");

        BankCard? card = SelectCard(user);
        if (card is null)
        {
            Console.ReadKey();
            return;
        }

        decimal amount = ReadDecimal("Amount to move: $");
        var result = cardService.LoadCard(user, card, amount);

        Console.WriteLine($"\n{result.Message}");
        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Moves money from the selected card back to the main account.
    /// </summary>
    private static void HandleUnloadCard(User user, CardService cardService)
    {
        Console.Clear();
        Console.WriteLine("--- CARD -> MAIN ACCOUNT ---");
        Console.WriteLine($"Main account balance: ${user.Balance:F2}\n");

        BankCard? card = SelectCard(user);
        if (card is null)
        {
            Console.ReadKey();
            return;
        }

        decimal amount = ReadDecimal("Amount to move: $");
        var result = cardService.UnloadCard(user, card, amount);

        Console.WriteLine($"\n{result.Message}");
        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Adds money directly onto the selected card, without touching the main account.
    /// </summary>
    private static void HandleCardDeposit(User user, CardService cardService)
    {
        Console.Clear();
        Console.WriteLine("--- DEPOSIT ONTO A CARD ---\n");

        BankCard? card = SelectCard(user);
        if (card is null)
        {
            Console.ReadKey();
            return;
        }

        decimal amount = ReadDecimal("Deposit amount: $");
        var result = cardService.DepositToCard(user, card, amount);

        Console.WriteLine($"\n{result.Message}");
        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Takes money directly from the selected card, without touching the main account.
    /// </summary>
    private static void HandleCardWithdraw(User user, CardService cardService)
    {
        Console.Clear();
        Console.WriteLine("--- WITHDRAW FROM A CARD ---\n");

        BankCard? card = SelectCard(user);
        if (card is null)
        {
            Console.ReadKey();
            return;
        }

        decimal amount = ReadDecimal("Withdrawal amount: $");
        var result = cardService.WithdrawFromCard(user, card, amount);

        Console.WriteLine($"\n{result.Message}");
        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Moves money from one of the user's cards to another one of their cards.
    /// The user picks the source card, then the destination card, then the amount.
    /// </summary>
    private static void HandleCardTransfer(User user, CardService cardService)
    {
        Console.Clear();
        Console.WriteLine("--- CARD -> CARD ---");

        if (user.Cards.Count < 2)
        {
            Console.WriteLine("\nYou need at least 2 cards to transfer between cards.");
            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey();
            return;
        }

        Console.WriteLine("\nFrom which card?");
        BankCard? fromCard = SelectCard(user);
        if (fromCard is null)
        {
            Console.ReadKey();
            return;
        }

        Console.WriteLine("\nTo which card?");
        BankCard? toCard = SelectCard(user);
        if (toCard is null)
        {
            Console.ReadKey();
            return;
        }

        decimal amount = ReadDecimal("Amount to transfer: $");
        var result = cardService.TransferBetweenCards(user, fromCard, toCard, amount);

        Console.WriteLine($"\n{result.Message}");
        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Deletes a card after asking for confirmation.
    /// A card with money on it cannot be deleted until its balance is moved.
    /// </summary>
    private static void HandleDeleteCard(User user, CardService cardService)
    {
        Console.Clear();
        Console.WriteLine("--- DELETE A CARD ---");

        BankCard? card = SelectCard(user);
        if (card is null)
        {
            Console.ReadKey();
            return;
        }

        Console.WriteLine($"\nCard: \"{card.Name}\" ({card.MaskedNumber})");
        Console.WriteLine($"Balance on card: ${card.Balance:F2}");

        Console.Write("Are you sure you want to delete this card? (y/n): ");
        string confirm = (Console.ReadLine() ?? string.Empty).ToLower();

        if (confirm != "y")
        {
            Console.WriteLine("Deletion cancelled.");
            Console.ReadKey();
            return;
        }

        var result = cardService.DeleteCard(user, card);
        Console.WriteLine($"\n{result.Message}");

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Prints the user's cards as a numbered table (1-3) so the user can pick one.
    /// </summary>
    private static void PrintCards(List<BankCard> cards)
    {
        if (cards.Count == 0)
        {
            Console.WriteLine("You have no cards yet. Create one first.");
            return;
        }

        Console.WriteLine($"{"#",-3} {"Name",-14} {"Card Number",-21} {"Holder",-12} {"Expires",-8} {"CVV",-4} {"Balance",12}");
        Console.WriteLine(new string('-', 80));

        for (int i = 0; i < cards.Count; i++)
        {
            BankCard card = cards[i];

            Console.WriteLine($"{i + 1,-3} {card.Name,-14} {card.FormattedNumber,-21} {card.CardHolderName,-12} {card.ExpirationDate:MM/yy,-8} {card.CVV,-4} {card.Balance,12:F2}");
        }
    }

    /// <summary>
    /// Shows the card list and asks which card to use.
    /// Returns <c>null</c> when the user has no cards or cancels by entering 0.
    /// </summary>
    private static BankCard? SelectCard(User user)
    {
        if (!user.Cards.Any())
        {
            Console.WriteLine("You have no cards yet. Create one from the Bank Cards menu first.");
            return null;
        }

        PrintCards(user.Cards);

        int number = ReadInt("\nEnter the card number from the list (0 to cancel): ");

        if (number == 0)
        {
            Console.WriteLine("Cancelled.");
            return null;
        }

        if (number < 1 || number > user.Cards.Count)
        {
            Console.WriteLine("There is no card with that number.");
            return null;
        }

        return user.Cards[number - 1];
    }

    #endregion


    #region Transactions
    /// <summary>
    /// Shows the logged-in user's own transactions, newest first.
    /// </summary>
    private static void HandleMyTransactions(User user, TransactionService transactionService)
    {
        Console.Clear();
        var transactions = transactionService.GetTransactionsForUser(user.Id);

        Console.WriteLine("--- TRANSACTION HISTORY ---");
        PrintTransactions(transactions);

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Admin-only screen: shows the transactions of every user, newest first.
    /// </summary>
    private static void HandleAllTransactions(TransactionService transactionService)
    {
        Console.Clear();
        var transactions = transactionService.GetAllTransactions();

        Console.WriteLine("--- ALL TRANSACTIONS (ADMIN) ---");
        PrintTransactions(transactions);

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Prints a table of transactions: ID, date, user, type, amount, and description.
    /// Prints "No transactions found." when there is nothing to show.
    /// </summary>
    private static void PrintTransactions(List<Transaction> transactions)
    {
        if (transactions.Count == 0)
        {
            Console.WriteLine("No transactions found.");
            return;
        }

        Console.WriteLine($"{"ID",-4} {"Date",-16} {"User",-15} {"Type",-14} {"Amount",10} Description");
        Console.WriteLine(new string('-', 80));

        foreach (var t in transactions)
        {
            Console.WriteLine($"{t.Id,-4} {t.Date.ToString("yyyy-MM-dd HH:mm"),-16} {t.UserName,-15} {t.Type,-14} {t.Amount,10:F2} {t.Description}");
        }
    }
    #endregion


    #region Admin



    /// <summary>
    /// Admin-only screen: lists all loan requests waiting for a decision.
    /// The admin picks an ID and presses 'a' to approve (money is added to the client)
    /// or 'r' to reject (no money is given).
    /// </summary>
    /// <summary>
    /// Admin-only screen: lists all loan requests waiting for a decision.
    /// The table also shows each client's credit score.
    /// The admin picks an ID and presses 'a' to approve (money is added to the client)
    /// or 'r' to reject (no money is given, and the reason is stored for the client).
    /// </summary>
    private static void HandleLoanRequests(LoanService loanService)
    {
        Console.Clear();

        var requests = loanService.GetPendingLoans();

        Console.WriteLine("--- LOAN REQUESTS (ADMIN) ---");

        if (requests.Count == 0)
        {
            Console.WriteLine("There are no pending loan requests.");
            Console.WriteLine("\nPress any key to continue...");
            Console.ReadKey();
            return;
        }

        Console.WriteLine($"{"ID",-4} {"User",-14} {"Type",-9} {"Principal",10} {"Rate",5} {"Years",5} {"Total",10} {"Score",5}");
        Console.WriteLine(new string('-', 69));

        foreach (var loan in requests)
        {
            int score = loanService.GetCreditScore(loan.UserId);

            Console.WriteLine($"{loan.Id,-4} {loan.UserName,-14} {loan.Type,-9} {loan.Principal,10:F2} {loan.AnnualRate,4}% {loan.Years,5} {loan.TotalRepayment,10:F2} {score,5}");
        }

        int loanId = ReadInt("\nEnter the ID of the loan request to review (0 to cancel): ");

        if (loanId == 0)
        {
            Console.WriteLine("Review cancelled.");
            Console.ReadKey();
            return;
        }

        Console.Write("Approve (a) or reject (r) this loan request? ");
        string decision = (Console.ReadLine() ?? string.Empty).ToLower();

        if (decision == "a")
        {
            var result = loanService.ApproveLoan(loanId);
            Console.WriteLine($"\n{result.Message}");
        }
        else if (decision == "r")
        {
            Console.Write("Reason for rejection: ");
            string reason = Console.ReadLine() ?? string.Empty;

            var result = loanService.RejectLoan(loanId, reason);
            Console.WriteLine($"\n{result.Message}");
        }
        else
        {
            Console.WriteLine("\nInvalid choice. No changes were made.");
        }

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Admin-only screen: shows every registered user with age, income, role, and balance.
    /// </summary>
    private static void HandleViewAllUsers(AuthService authService)
    {
        Console.Clear();
        var users = authService.GetAllUsers();

        Console.WriteLine("--- ALL USERS ---");
        PrintUsers(users);

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }

    /// <summary>
    /// Admin-only screen: deletes a user after asking for confirmation.
    /// The admin cannot delete their own account, and the deleted user can no longer log in.
    /// </summary>
    private static void HandleDeleteUser(AuthService authService, User admin)
    {
        Console.Clear();
        var users = authService.GetAllUsers();

        Console.WriteLine("--- DELETE USER ---");
        PrintUsers(users);

        Console.Write("\nEnter the ID of the user to delete (0 to cancel): ");
        string input = Console.ReadLine() ?? string.Empty;

        if (!int.TryParse(input, out int id) || id == 0)
        {
            Console.WriteLine("Deletion cancelled.");
            Console.ReadKey();
            return;
        }

        if (id == admin.Id)
        {
            Console.WriteLine("You cannot delete your own account.");
            Console.ReadKey();
            return;
        }

        User? target = users.FirstOrDefault(u => u.Id == id);

        if (target is null)
        {
            Console.WriteLine("User not found.");
            Console.ReadKey();
            return;
        }

        Console.Write($"Are you sure you want to delete '{target.UserName}'? (y/n): ");
        string confirm = Console.ReadLine() ?? string.Empty;

        if (confirm.ToLower() != "y")
        {
            Console.WriteLine("Deletion cancelled.");
            Console.ReadKey();
            return;
        }

        if (authService.DeleteUser(id))
        {
            Console.WriteLine($"User '{target.UserName}' was deleted. They can no longer log in.");
        }
        else
        {
            Console.WriteLine("Failed to delete the user.");
        }

        Console.ReadKey();
    }

    /// <summary>
    /// Admin-only screen: freezes or unfreezes a user account.
    /// A frozen user cannot log in until the account is unfrozen.
    /// The admin cannot freeze their own account.
    /// </summary>
    private static void HandleFreezeUser(AuthService authService, User admin)
    {
        Console.Clear();
        var users = authService.GetAllUsers();

        Console.WriteLine("--- FREEZE / UNFREEZE USER ---");
        PrintUsers(users);

        int id = ReadInt("\nEnter the ID of the user to freeze/unfreeze (0 to cancel): ");

        if (id == 0)
        {
            Console.WriteLine("Cancelled.");
            Console.ReadKey();
            return;
        }

        if (id == admin.Id)
        {
            Console.WriteLine("You cannot freeze your own account.");
            Console.ReadKey();
            return;
        }

        User? target = users.FirstOrDefault(u => u.Id == id);

        if (target is null)
        {
            Console.WriteLine("User not found.");
            Console.ReadKey();
            return;
        }

        string action = target.IsFrozen ? "unfreeze" : "freeze";

        Console.Write($"Are you sure you want to {action} '{target.UserName}'? (y/n): ");
        string confirm = Console.ReadLine() ?? string.Empty;

        if (confirm.ToLower() != "y")
        {
            Console.WriteLine("Cancelled.");
            Console.ReadKey();
            return;
        }

        bool newState = !target.IsFrozen;

        if (authService.SetUserFrozen(id, newState))
        {
            string result = newState
                ? $"User '{target.UserName}' is now frozen and cannot log in."
                : $"User '{target.UserName}' was unfrozen and can log in again.";

            Console.WriteLine(result);
        }
        else
        {
            Console.WriteLine("Failed to update the account.");
        }

        Console.ReadKey();
    }

    /// <summary>
    /// Prints a table of users: ID, username, age, income, role, card count, status, and balance.
    /// </summary>
    private static void PrintUsers(List<User> users)
    {
        if (users.Count == 0)
        {
            Console.WriteLine("No users found.");
            return;
        }

        Console.WriteLine($"{"ID",-4} {"Username",-15} {"Age",4} {"Income",10} {"Role",-8} {"Cards",6} {"Status",-8} {"Balance",10}");
        Console.WriteLine(new string('-', 77));

        foreach (var u in users)
        {
            string status = u.IsFrozen ? "Frozen" : "Active";

            Console.WriteLine($"{u.Id,-4} {u.UserName,-15} {u.Age,4} {u.Income,10:F2} {u.Role,-8} {u.Cards.Count,6} {status,-8} {u.Balance,10:F2}");
        }
    }

    /// <summary>
    /// Reads a password without showing it: each typed character is printed as '*'.
    /// Backspace removes the last character, and Enter ends the input.
    /// Used for passwords and for the admin security code.
    /// </summary>
    private static string ReadPassword()
    {
        string password = string.Empty;

        while (true)
        {
            ConsoleKeyInfo key = Console.ReadKey(intercept: true);

            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return password;
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (password.Length > 0)
                {
                    password = password.Substring(0, password.Length - 1);
                    Console.Write("\b \b");
                }

                continue;
            }

            if (!char.IsControl(key.KeyChar))
            {
                password += key.KeyChar;
                Console.Write("*");
            }
        }
    }

    /// <summary>
    /// Asks for a money amount using the default "Enter amount" prompt.
    /// </summary>
    private static decimal ReadAmount()
    {
        return ReadDecimal("Enter amount: ");
    }

    /// <summary>
    /// Reads a decimal number from the console.
    /// Returns -1 when the input is not a valid number, so callers can treat
    /// "invalid" and "too small" the same way.
    /// </summary>
    private static decimal ReadDecimal(string prompt)
    {
        Console.Write(prompt);
        string input = Console.ReadLine() ?? string.Empty;

        if (decimal.TryParse(input, out decimal value))
        {
            return value;
        }

        return -1;
    }

    /// <summary>
    /// Reads a whole number from the console (for age, loan years, and IDs).
    /// Returns -1 when the input is not a valid number.
    /// </summary>
    private static int ReadInt(string prompt)
    {
        Console.Write(prompt);
        string input = Console.ReadLine() ?? string.Empty;

        if (int.TryParse(input, out int value))
        {
            return value;
        }

        return -1;
    }

    /// <summary>
    /// Asks for the admin secret code (hidden while typing) and checks it
    /// with <see cref="AuthService.VerifyAdminCode"/>.
    /// Returns true only for the correct code.
    /// </summary>
    private static bool VerifyAdminCode(AuthService authService)
    {
        Console.Write("Enter Admin Security Code: ");
        string code = ReadPassword();

        return authService.VerifyAdminCode(code);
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
            Console.Clear();
            Console.WriteLine("--- LOANS ---");
            Console.WriteLine("1. Simple Interest Loan");
            Console.WriteLine("2. Compound Interest Loan");
            Console.WriteLine("3. My Loans & History");
            Console.WriteLine("4. Back");
            Console.Write("Select option: ");

            string choice = Console.ReadLine() ?? string.Empty;

            switch (choice?.ToLower())
            {
                case "1":
                    HandleLoanApplication(user, loanService, LoanType.Simple);
                    break;
                case "2":
                    HandleLoanApplication(user, loanService, LoanType.Compound);
                    break;
                case "3":
                    HandleMyLoans(user, loanService);
                    break;
                case "4":
                case "back":
                    return;
                default:
                    Console.WriteLine("Invalid choice. Press any key to try again.");
                    Console.ReadKey();
                    break;
            }
        }
    }

    /// <summary>
    /// Shows every loan of the user: active, pending, rejected (with the admin's reason),
    /// and fully paid loans from the history, plus the current credit score.
    /// </summary>
    private static void HandleMyLoans(User user, LoanService loanService)
    {
        Console.Clear();

        var loans = loanService.GetLoansForUser(user.Id);
        int score = loanService.GetCreditScore(user);
        decimal activeBalance = loans.Where(l => l.Status == LoanStatus.Approved).Sum(l => l.Remaining);

        Console.WriteLine("--- MY LOANS & HISTORY ---");
        Console.WriteLine($"Credit score: {score}/100 ({LoanService.GetCreditLabel(score)})");
        Console.WriteLine($"Active loan balance: ${activeBalance:F2}");
        Console.WriteLine();

        PrintLoans(loans);

        var paidLoans = loans.Where(l => l.Status == LoanStatus.Paid).ToList();

        if (paidLoans.Count > 0)
        {
            Console.WriteLine($"\nFully paid loans: {paidLoans.Count}");

            foreach (var loan in paidLoans)
            {
                string paidDate = loan.PaidDate?.ToString("yyyy-MM-dd") ?? "-";
                Console.WriteLine($"  Loan #{loan.Id}: ${loan.AmountPaid:F2} paid on {paidDate}");
            }
        }

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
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
        Console.Clear();
        Console.WriteLine($"--- {type} LOAN ---");

        decimal principal = ReadDecimal("Loan amount: $");
        if (principal < 1)
        {
            Console.WriteLine("Invalid loan amount. The minimum is $1. Press any key...");
            Console.ReadKey();
            return;
        }

        int years = ReadInt("Loan duration (years): ");
        if (years <= 0)
        {
            Console.WriteLine("Invalid duration. Press any key...");
            Console.ReadKey();
            return;
        }

        decimal annualRate = LoanService.GetAnnualRate(type);
        decimal interest = LoanService.CalculateInterest(type, principal, years);
        decimal total = principal + interest;
        decimal monthlyPayment = Math.Round(total / (years * 12), 2);
        int score = loanService.GetCreditScore(user);

        Console.WriteLine("\n--- LOAN SUMMARY ---");
        Console.WriteLine($"Loan type: {type} interest");
        Console.WriteLine($"Annual rate: {annualRate}% (fixed)");
        Console.WriteLine($"Principal: ${principal:F2}");
        Console.WriteLine($"Duration: {years} year(s)");
        Console.WriteLine($"Interest: ${interest:F2}");
        Console.WriteLine($"Total to repay: ${total:F2}");
        Console.WriteLine($"Monthly payment: ${monthlyPayment:F2} for {years * 12} months");
        Console.WriteLine($"Your credit score: {score}/100 ({LoanService.GetCreditLabel(score)})");

        if (loanService.CanAutoApprove(user, principal))
        {
            Console.WriteLine("\nYour income and credit score qualify for automatic approval.");
        }
        else if (LoanService.IncomeAllowsAutoApproval(user, principal))
        {
            Console.WriteLine("\nYour credit score is too low for automatic approval.");
            Console.WriteLine("This request will be sent to the admin for review.");
        }
        else
        {
            Console.WriteLine("\nThis request will be sent to the admin for approval.");
        }

        Console.Write("\nAccept this loan? (y/n): ");
        string confirm = Console.ReadLine() ?? string.Empty;

        if (confirm.ToLower() != "y")
        {
            Console.WriteLine("Loan cancelled.");
            Console.ReadKey();
            return;
        }

        var result = loanService.ApplyLoan(user, type, principal, years);
        Console.WriteLine($"\n{result.Message}");

        Console.WriteLine("\nPress any key to continue...");
        Console.ReadKey();
    }
    #endregion

}

