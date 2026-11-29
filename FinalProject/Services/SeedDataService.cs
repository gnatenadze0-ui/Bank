namespace FinalProject.Services;

/// <summary>
/// Creates demo data the first time the app runs, so every screen has something
/// to show: clients with balances, cards, active/pending/rejected/paid loans,
/// an overdue loan with late fees, and transaction history.
/// <para>
/// The data is written to the same JSON files the app already uses
/// (Data/users.json, Data/loans.json, Data/transactions.json). After that, the app works
/// normally and the demo data can be changed or deleted like any other data.
/// </para>
/// <para>
/// Seeding is idempotent: it only runs when the demo client does not exist yet,
/// so restarting the app never creates duplicate users, loans, or transactions.
/// </para>
/// </summary>
internal static class SeedDataService
{
    /// <summary>Username of the demo client. Used to detect whether seeding already happened.</summary>
    public const string DemoUserName = "demo";

    /// <summary>Password of the demo client (at least 8 characters).</summary>
    public const string DemoPassword = "demo1234";

    /// <summary>Username of the demo admin.</summary>
    public const string AdminUserName = "admin";

    /// <summary>Password of the demo admin (at least 8 characters).</summary>
    public const string AdminPassword = "admin1234";

    private static readonly FileService _fileService = new();

    /// <summary>
    /// Adds the demo users, cards, loans, and transactions if they are not there yet.
    /// Called once when the program starts, before the first menu is shown.
    /// </summary>
    public static void EnsureDemoData()
    {
        List<User> users = _fileService.LoadUsers();

        // If the demo client already exists, the seed data was added on an earlier run.
        if (users.Any(u => u.UserName.Equals(DemoUserName, StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        int nextUserId = users.Count == 0 ? 1 : users.Max(u => u.Id) + 1;

        // ---------------------------------------------------------------
        // 1. Demo users and their bank cards.
        // ---------------------------------------------------------------

        // Add a working admin only if the username is still free.
        User? admin = users.FirstOrDefault(
            u => u.UserName.Equals(AdminUserName, StringComparison.OrdinalIgnoreCase));

        if (admin is null)
        {
            admin = CreateUser(nextUserId++, AdminUserName, AdminPassword, UserRole.Admin, 35, 5000m, 12500m);

            users.Add(admin);
        }
        else if (admin.Age == 0 && admin.Income == 0 && admin.Balance == 0)
        {
            // FileService creates a default "admin" account when Data/users.json is missing.
            // Fill that empty account with the demo values so the login details on the
            // main menu work and the admin screens have data to show.
            admin.Age = 35;
            admin.Income = 5000m;
            admin.Balance = 12500m;
            admin.PasswordHash = AdminPassword;
        }

        // Give the admin one card too, so card data is complete for every account.
        if (admin.Cards.Count == 0)
        {
            admin.Cards.Add(CreateCard("Bank Operations", "4556737586899855", admin.UserName, "985", 2500m));
        }

        // Demo client: good income and a clean repayment history.
        // Income 1500 means loans up to $2500 can be auto-approved.
        User demo = CreateUser(nextUserId++, DemoUserName, DemoPassword, UserRole.Client, 28, 1500m, 2450.50m);

        demo.Cards.Add(CreateCard("Everyday", "4532015112830366", demo.UserName, "482", 1000m));
        demo.Cards.Add(CreateCard("Savings", "4539876543210012", demo.UserName, "735", 550m));
        demo.Cards.Add(CreateCard("Travel", "4716123456789010", demo.UserName, "219", 0m));

        users.Add(demo);

        // Second client: low income and an overdue loan, so the admin has
        // a low-credit-score client to review and the app shows late fees.
        User nino = CreateUser(nextUserId++, "nino", "nino1234", UserRole.Client, 24, 400m, 730.25m);

        nino.Cards.Add(CreateCard("Student", "4485275742308327", nino.UserName, "604", 250m));

        users.Add(nino);

        // Third client: frozen account, so the admin screen shows the Frozen status
        // and the login screen can demonstrate the frozen-account message.
        User frozen = CreateUser(nextUserId++, "frozen", "frozen1234", UserRole.Client, 30, 1200m, 300m);

        frozen.IsFrozen = true;
        frozen.Cards.Add(CreateCard("Old Card", "4024007198765432", frozen.UserName, "158", 50m));

        users.Add(frozen);

        _fileService.UpdateUsersFile(users);

        // ---------------------------------------------------------------
        // 2. Loans in every state: active, pending, rejected, and paid.
        // ---------------------------------------------------------------

        // Active loan for demo: 2 installments already paid, next one is due in the future.
        Loan demoActive = CreateLoan(demo, LoanType.Simple, 2000m, 2, LoanStatus.Approved,
            startMonthsAgo: 2, paidInstallments: 2, paidMonthsAgo: 0);
        _fileService.AddLoan(demoActive);

        // Pending loan for demo: the admin can approve or reject it from the admin menu.
        Loan demoPending = CreateLoan(demo, LoanType.Compound, 3000m, 3, LoanStatus.Pending,
            startMonthsAgo: 0, paidInstallments: 0, paidMonthsAgo: 0);
        _fileService.AddLoan(demoPending);

        // Rejected loan for demo: shows the stored rejection reason.
        Loan demoRejected = CreateLoan(demo, LoanType.Simple, 5000m, 1, LoanStatus.Rejected,
            startMonthsAgo: 0, paidInstallments: 0, paidMonthsAgo: 0,
            rejectionReason: "Requested amount is too high for your income.");
        _fileService.AddLoan(demoRejected);

        // Two fully paid loans for demo: kept as loan history and they raise the credit score.
        Loan demoPaidOne = CreateLoan(demo, LoanType.Simple, 500m, 1, LoanStatus.Paid,
            startMonthsAgo: 14, paidInstallments: 12, paidMonthsAgo: 2);
        _fileService.AddLoan(demoPaidOne);

        Loan demoPaidTwo = CreateLoan(demo, LoanType.Simple, 1000m, 1, LoanStatus.Paid,
            startMonthsAgo: 18, paidInstallments: 12, paidMonthsAgo: 6);
        _fileService.AddLoan(demoPaidTwo);

        // Overdue loan for nino: 1 of 12 installments paid, 3 months behind.
        // The late fee is 5% of the monthly payment for each overdue month.
        Loan ninoOverdue = CreateLoan(nino, LoanType.Compound, 900m, 1, LoanStatus.Approved,
            startMonthsAgo: 4, paidInstallments: 1, paidMonthsAgo: 0);

        decimal ninoMonthlyFee = Math.Round(ninoOverdue.MonthlyPayment * LoanService.LateFeePercent / 100m, 2);
        ninoOverdue.LateFees = ninoMonthlyFee * 3;
        ninoOverdue.TotalRepayment += ninoOverdue.LateFees;
        ninoOverdue.LateFeeMonthsCharged = 3;

        _fileService.AddLoan(ninoOverdue);

        // Second pending request, so the admin loan screen has more than one row.
        Loan ninoPending = CreateLoan(nino, LoanType.Compound, 1500m, 2, LoanStatus.Pending,
            startMonthsAgo: 0, paidInstallments: 0, paidMonthsAgo: 0);
        _fileService.AddLoan(ninoPending);

        // Active loan for the frozen client, so admin data is complete.
        Loan frozenActive = CreateLoan(frozen, LoanType.Simple, 1000m, 1, LoanStatus.Approved,
            startMonthsAgo: 1, paidInstallments: 0, paidMonthsAgo: 0);
        _fileService.AddLoan(frozenActive);

        // ---------------------------------------------------------------
        // 3. Transactions for every client, so history screens are not empty.
        // Dates are spread over the last few months to look realistic.
        // ---------------------------------------------------------------

        AddTransaction(admin!, TransactionType.Deposit, 15000m,
            "Initial bank funding", DateTime.Now.AddDays(-45));
        AddTransaction(admin!, TransactionType.CardLoad, 2500m,
            $"Main account -> card {admin!.Cards[0].MaskedNumber}", DateTime.Now.AddDays(-40));

        AddTransaction(demo, TransactionType.Deposit, 3000m,
            "Salary deposit", DateTime.Now.AddDays(-60));
        AddTransaction(demo, TransactionType.Loan, demoActive.Principal,
            $"Simple loan ({demoActive.AnnualRate}% for {demoActive.Years} year(s))",
            DateTime.Now.AddMonths(-2));
        AddTransaction(demo, TransactionType.CardLoad, 1200m,
            $"Main account -> card {demo.Cards[0].MaskedNumber}", DateTime.Now.AddDays(-55));
        AddTransaction(demo, TransactionType.CardDeposit, 500m,
            $"Deposit to card {demo.Cards[1].MaskedNumber}", DateTime.Now.AddDays(-50));
        AddTransaction(demo, TransactionType.TransferOut, 500m,
            "Transfer to nino", DateTime.Now.AddDays(-45));
        AddTransaction(demo, TransactionType.LoanRepayment, demoActive.EffectiveMonthlyPayment,
            $"Loan #{demoActive.Id} installment payment", DateTime.Now.AddDays(-40));
        AddTransaction(demo, TransactionType.LoanRepayment, demoActive.EffectiveMonthlyPayment,
            $"Loan #{demoActive.Id} installment payment", DateTime.Now.AddDays(-10));
        AddTransaction(demo, TransactionType.Loan, demoPaidOne.Principal,
            $"Simple loan ({demoPaidOne.AnnualRate}% for {demoPaidOne.Years} year(s))",
            DateTime.Now.AddMonths(-14));
        AddTransaction(demo, TransactionType.LoanRepayment, demoPaidOne.TotalRepayment,
            $"Paid off loan #{demoPaidOne.Id}", DateTime.Now.AddMonths(-2));
        AddTransaction(demo, TransactionType.Loan, demoPaidTwo.Principal,
            $"Simple loan ({demoPaidTwo.AnnualRate}% for {demoPaidTwo.Years} year(s))",
            DateTime.Now.AddMonths(-18));
        AddTransaction(demo, TransactionType.LoanRepayment, demoPaidTwo.TotalRepayment,
            $"Paid off loan #{demoPaidTwo.Id}", DateTime.Now.AddMonths(-6));
        AddTransaction(demo, TransactionType.Withdrawal, 200m,
            "ATM withdrawal", DateTime.Now.AddDays(-5));
        AddTransaction(demo, TransactionType.CardWithdraw, 100m,
            $"Withdrawal from card {demo.Cards[0].MaskedNumber}", DateTime.Now.AddDays(-3));
        AddTransaction(demo, TransactionType.CardUnload, 50m,
            $"Card {demo.Cards[1].MaskedNumber} -> main account", DateTime.Now.AddDays(-2));
        AddTransaction(demo, TransactionType.CardTransfer, 100m,
            $"Card \"{demo.Cards[0].Name}\" -> card \"{demo.Cards[1].Name}\"", DateTime.Now.AddDays(-1));

        AddTransaction(nino, TransactionType.Deposit, 1200m,
            "Salary deposit", DateTime.Now.AddDays(-50));
        AddTransaction(nino, TransactionType.TransferIn, 500m,
            "Transfer from demo", DateTime.Now.AddDays(-45));
        AddTransaction(nino, TransactionType.Loan, ninoOverdue.Principal,
            $"Compound loan ({ninoOverdue.AnnualRate}% for {ninoOverdue.Years} year(s))",
            DateTime.Now.AddMonths(-4));
        AddTransaction(nino, TransactionType.LoanRepayment, ninoOverdue.EffectiveMonthlyPayment,
            $"Loan #{ninoOverdue.Id} installment payment", DateTime.Now.AddDays(-20));
        AddTransaction(nino, TransactionType.CardLoad, 300m,
            $"Main account -> card {nino.Cards[0].MaskedNumber}", DateTime.Now.AddDays(-30));
        AddTransaction(nino, TransactionType.CardWithdraw, 50m,
            $"Withdrawal from card {nino.Cards[0].MaskedNumber}", DateTime.Now.AddDays(-15));

        AddTransaction(frozen, TransactionType.Deposit, 300m,
            "Initial deposit", DateTime.Now.AddDays(-90));
    }

    /// <summary>
    /// Builds one user with an explicit ID, age, and income.
    /// The ID is passed in so seeded users never collide with existing users.
    /// </summary>
    private static User CreateUser(int id, string userName, string password, UserRole role,
        int age, decimal income, decimal balance)
    {
        return new User(userName, password, balance, role)
        {
            Id = id,
            Age = age,
            Income = income
        };
    }

    /// <summary>
    /// Builds one bank card with its own balance. The expiration date is three years
    /// from today, the same rule used by <see cref="CardService.CreateCard"/>.
    /// </summary>
    private static BankCard CreateCard(string name, string number, string holder, string cvv, decimal balance)
    {
        return new BankCard
        {
            Name = name,
            CardNumber = number,
            CardHolderName = holder,
            ExpirationDate = DateTime.Today.AddYears(3),
            CVV = cvv,
            Balance = balance
        };
    }

    /// <summary>
    /// Builds one loan with the fixed rate for its type and a consistent repayment schedule.
    /// <para>
    /// <c>paidInstallments</c> is used for active loans, while a Paid loan always stores
    /// the full total as paid. Pending and rejected loans have no start date because
    /// their schedule has not begun.
    /// </para>
    /// </summary>
    private static Loan CreateLoan(User user, LoanType type, decimal principal, int years,
        LoanStatus status, int startMonthsAgo, int paidInstallments, int paidMonthsAgo,
        string rejectionReason = "")
    {
        decimal interest = LoanService.CalculateInterest(type, principal, years);
        decimal totalRepayment = principal + interest;
        decimal monthlyPayment = Math.Round(totalRepayment / (years * 12), 2);

        var loan = new Loan
        {
            UserId = user.Id,
            UserName = user.UserName,
            Type = type,
            Principal = principal,
            AnnualRate = LoanService.GetAnnualRate(type),
            Years = years,
            Interest = interest,
            TotalRepayment = totalRepayment,
            MonthlyPayment = monthlyPayment,
            Status = status,
            StartDate = startMonthsAgo > 0 ? DateTime.Today.AddMonths(-startMonthsAgo) : default,
            AmountPaid = status == LoanStatus.Paid ? totalRepayment : monthlyPayment * paidInstallments,
            RejectionReason = rejectionReason
        };

        if (status == LoanStatus.Paid)
        {
            loan.PaidDate = DateTime.Today.AddMonths(-paidMonthsAgo);
        }

        return loan;
    }

    /// <summary>
    /// Adds one transaction with a chosen date, so the demo history looks realistic.
    /// The ID is assigned automatically by <see cref="FileService.AddTransaction"/>.
    /// </summary>
    private static void AddTransaction(User user, TransactionType type, decimal amount,
        string description, DateTime date)
    {
        _fileService.AddTransaction(new Transaction
        {
            UserId = user.Id,
            UserName = user.UserName,
            Type = type,
            Amount = amount,
            Description = description,
            Date = date
        });
    }
}
