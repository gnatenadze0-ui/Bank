namespace FinalProject.Services;

/// <summary>
/// Handles everything about loans: the fixed interest rates, the interest math,
/// credit scores, automatic approval based on income and credit score, admin
/// approval/rejection, monthly installments, late fees, and repayment.
/// Loans are stored in Data/loans.json through <see cref="FileService"/>.
/// </summary>
internal class LoanService
{
    /// <summary>Fixed annual interest rate for Simple loans. Do not change this value.</summary>
    public const decimal SimpleLoanRate = 9m;

    /// <summary>Fixed annual interest rate for Compound loans. Do not change this value.</summary>
    public const decimal CompoundLoanRate = 15m;

    /// <summary>A late payment adds 5% of the monthly payment as a fee.</summary>
    public const decimal LateFeePercent = 5m;

    /// <summary>
    /// Minimum credit score needed for automatic approval.
    /// A client with overdue loans can fall below this and is sent to the admin.
    /// </summary>
    public const int MinimumCreditScoreForAutoApproval = 40;

    private readonly AuthService _authService;
    private readonly FileService _fileService = new();
    private readonly TransactionService _transactionService = new();

    public LoanService(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Returns the fixed yearly rate for a loan type (9 for Simple, 15 for Compound).
    /// </summary>
    public static decimal GetAnnualRate(LoanType type)
    {
        return type == LoanType.Simple ? SimpleLoanRate : CompoundLoanRate;
    }

    /// <summary>
    /// Simple interest: <c>I = P * r * t</c>, where r = 9% and t is the number of years.
    /// Example: $1000 for 2 years = 1000 * 0.09 * 2 = $180 interest.
    /// </summary>
    public static decimal CalculateSimpleInterest(decimal principal, int years)
    {
        decimal rate = SimpleLoanRate / 100m;

        return Math.Round(principal * rate * years, 2);
    }

    /// <summary>
    /// Compound interest, added once per year: <c>A = P * (1 + r)^t</c>.
    /// The interest is the final amount minus the principal (r = 15%).
    /// Example: $1000 for 2 years = 1000 * 1.15^2 = $1322.50, so $322.50 interest.
    /// </summary>
    public static decimal CalculateCompoundInterest(decimal principal, int years)
    {
        decimal rate = CompoundLoanRate / 100m;
        decimal finalAmount = principal * (decimal)Math.Pow((double)(1 + rate), years);

        return Math.Round(finalAmount - principal, 2);
    }

    /// <summary>
    /// Calculates the interest for the chosen loan type using its fixed rate.
    /// </summary>
    public static decimal CalculateInterest(LoanType type, decimal principal, int years)
    {
        if (type == LoanType.Simple)
        {
            return CalculateSimpleInterest(principal, years);
        }

        return CalculateCompoundInterest(principal, years);
    }

    /// <summary>
    /// Evaluates automatic loan approval rules based on the client's income:
    /// <list type="bullet">
    ///   <item><description>Income 1 - 500: Auto-approves loans up to $1,000.</description></item>
    ///   <item><description>Income 1000 - 2000: Auto-approves loans up to $2,500.</description></item>
    ///   <item><description>Anything else: Sends the request to the admin for review.</description></item>
    /// </list>
    /// Requests above $2,500 never match these rules, so they always go to the admin.
    /// </summary>
    public static bool IncomeAllowsAutoApproval(User user, decimal amount)
    {
        if (user.Income >= 1 && user.Income <= 500)
        {
            return amount <= 1000;
        }

        if (user.Income >= 1000 && user.Income <= 2000)
        {
            return amount <= 2500;
        }

        return false;
    }

    /// <summary>
    /// Automatic approval needs BOTH:
    /// <list type="bullet">
    ///   <item><description>The income rule above allows the requested amount.</description></item>
    ///   <item><description>The client's credit score is at least <see cref="MinimumCreditScoreForAutoApproval"/>.</description></item>
    /// </list>
    /// Otherwise the request is sent to the admin.
    /// </summary>
    public bool CanAutoApprove(User user, decimal amount)
    {
        return GetCreditScore(user) >= MinimumCreditScoreForAutoApproval
            && IncomeAllowsAutoApproval(user, amount);
    }

    /// <summary>
    /// Credit score from 0 to 100, built from income and repayment history:
    /// <list type="bullet">
    ///   <item><description>Start at 40 points.</description></item>
    ///   <item><description>Income adds up to 30 points ($1 of income = 0.01 point).</description></item>
    ///   <item><description>Every fully paid loan adds 5 points (maximum 15).</description></item>
    ///   <item><description>Every currently overdue loan removes 20 points.</description></item>
    /// </list>
    /// </summary>
    public int GetCreditScore(User user)
    {
        return CalculateCreditScore(user, GetLoansForUser(user.Id));
    }

    /// <summary>
    /// Credit score for a user ID. Used by the admin loan request screen.
    /// </summary>
    public int GetCreditScore(int userId)
    {
        User? user = _authService.GetUserById(userId);

        return user is null ? 0 : GetCreditScore(user);
    }

    /// <summary>
    /// The calculation itself, kept static so it can also be used in tests.
    /// </summary>
    public static int CalculateCreditScore(User user, List<Loan> loans)
    {
        int score = 40;

        // Income: up to +30 points.
        score += (int)Math.Min(30m, user.Income / 100m);

        // Repayment history: +5 for each fully paid loan, up to +15.
        int paidLoans = loans.Count(l => l.Status == LoanStatus.Paid);
        score += Math.Min(15, paidLoans * 5);

        // Missed payments: -20 for each loan that is overdue right now.
        int overdueLoans = loans.Count(l => l.IsOverdue);
        score -= overdueLoans * 20;

        return Math.Clamp(score, 0, 100);
    }

    /// <summary>
    /// A short readable label for a credit score.
    /// </summary>
    public static string GetCreditLabel(int score)
    {
        if (score >= 80)
        {
            return "Excellent";
        }

        if (score >= 60)
        {
            return "Good";
        }

        if (score >= 40)
        {
            return "Fair";
        }

        return "Poor";
    }

    /// <summary>
    /// Creates a loan request using the fixed rate for the chosen type.
    /// <list type="bullet">
    ///   <item><description>If <see cref="CanAutoApprove"/> is true, the loan is approved immediately and the money is added to the balance.</description></item>
    ///   <item><description>Otherwise the loan is saved as Pending and waits for an admin in the "Loan Requests" screen.</description></item>
    /// </list>
    /// The amount must be at least $1 and the duration at least 1 year.
    /// </summary>
    public (bool Success, string Message) ApplyLoan(User user, LoanType type, decimal principal, int years)
    {
        if (principal < 1)
        {
            return (false, "Loan amount must be at least $1.");
        }

        if (years <= 0)
        {
            return (false, "Loan duration must be at least 1 year.");
        }

        decimal annualRate = GetAnnualRate(type);
        decimal interest = CalculateInterest(type, principal, years);
        decimal totalRepayment = principal + interest;
        decimal monthlyPayment = Math.Round(totalRepayment / (years * 12), 2);

        bool autoApprove = CanAutoApprove(user, principal);

        var loan = new Loan
        {
            UserId = user.Id,
            UserName = user.UserName,
            Type = type,
            Principal = principal,
            AnnualRate = annualRate,
            Years = years,
            Interest = interest,
            TotalRepayment = totalRepayment,
            MonthlyPayment = monthlyPayment,
            Status = autoApprove ? LoanStatus.Approved : LoanStatus.Pending,
            StartDate = autoApprove ? DateTime.Today : default
        };

        _fileService.AddLoan(loan);

        if (!autoApprove)
        {
            return (true,
                $"Loan request #{loan.Id} was sent to the admin for approval.\n" +
                $"Interest: ${interest:F2}\n" +
                $"Total to repay if approved: ${totalRepayment:F2}\n" +
                $"Monthly payment if approved: ${monthlyPayment:F2} for {years * 12} months");
        }

        // Automatically approved loans add the money to the balance right away.
        user.Balance += principal;
        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.Loan, principal,
            $"{type} loan ({annualRate}% for {years} year(s))");

        return (true,
            $"Loan approved automatically! ${principal:F2} has been added to your balance.\n" +
            $"Interest: ${interest:F2}\n" +
            $"Total to repay: ${totalRepayment:F2}\n" +
            $"Monthly payment: ${monthlyPayment:F2} for {years * 12} months\n" +
            $"First payment due: {DateTime.Today.AddMonths(1):yyyy-MM-dd}");
    }

    /// <summary>
    /// Returns all loans of one user, including pending, rejected, active, and paid ones,
    /// so the client can see their status and loan history.
    /// </summary>
    public List<Loan> GetLoansForUser(int userId)
    {
        return _fileService.LoadLoans().Where(l => l.UserId == userId).ToList();
    }

    /// <summary>
    /// Returns the loan requests that are waiting for an admin decision.
    /// </summary>
    public List<Loan> GetPendingLoans()
    {
        return _fileService.LoadLoans().Where(l => l.Status == LoanStatus.Pending).ToList();
    }

    /// <summary>
    /// Approves a pending loan request: marks it Approved, starts the monthly schedule
    /// today, adds the borrowed money to the client's balance, and records a Loan transaction.
    /// Fails if the loan is missing, already reviewed, or the client no longer exists.
    /// </summary>
    public (bool Success, string Message) ApproveLoan(int loanId)
    {
        Loan? loan = _fileService.LoadLoans().FirstOrDefault(l => l.Id == loanId);

        if (loan is null)
        {
            return (false, "Loan request not found.");
        }

        if (loan.Status != LoanStatus.Pending)
        {
            return (false, "This loan request has already been reviewed.");
        }

        User? user = _authService.GetUserById(loan.UserId);

        if (user is null)
        {
            return (false, "The client for this loan no longer exists.");
        }

        loan.Status = LoanStatus.Approved;
        loan.StartDate = DateTime.Today;
        loan.MonthlyPayment = Math.Round(loan.TotalRepayment / (loan.Years * 12), 2);
        loan.AmountPaid = 0;
        loan.LateFees = 0;
        loan.LateFeeMonthsCharged = 0;
        loan.RejectionReason = string.Empty;

        _fileService.UpdateLoan(loan);

        user.Balance += loan.Principal;
        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.Loan, loan.Principal,
            $"{loan.Type} loan ({loan.AnnualRate}% for {loan.Years} year(s))");

        return (true,
            $"Loan #{loan.Id} approved. ${loan.Principal:F2} was added to {user.UserName}'s balance.\n" +
            $"Monthly payment: ${loan.MonthlyPayment:F2} | First payment due: {loan.NextDueDate:yyyy-MM-dd}");
    }

    /// <summary>
    /// Rejects a pending loan request and stores the admin's reason.
    /// No money is given to the client. Fails if the loan is missing or was already reviewed.
    /// </summary>
    public (bool Success, string Message) RejectLoan(int loanId, string reason)
    {
        Loan? loan = _fileService.LoadLoans().FirstOrDefault(l => l.Id == loanId);

        if (loan is null)
        {
            return (false, "Loan request not found.");
        }

        if (loan.Status != LoanStatus.Pending)
        {
            return (false, "This loan request has already been reviewed.");
        }

        reason = reason.Trim();

        if (reason.Length == 0)
        {
            reason = "No reason given.";
        }

        loan.Status = LoanStatus.Rejected;
        loan.RejectionReason = reason;

        _fileService.UpdateLoan(loan);

        return (true, $"Loan #{loan.Id} rejected. Reason: {reason}");
    }

    /// <summary>
    /// Makes a payment on one of the user's approved loans.
    /// <para>
    /// The payment can be any amount (monthly installment or partial payment),
    /// as long as it is not more than what is still owed and the main balance is enough.
    /// If the loan is overdue, a 5% late fee is added for each overdue month before
    /// the payment is applied.
    /// </para>
    /// When the loan is fully paid it becomes <see cref="LoanStatus.Paid"/> and stays
    /// in Data/loans.json as history; it is no longer deleted.
    /// </summary>
    public (bool Success, string Message) RepayLoan(User user, int loanId, decimal amount)
    {
        var loans = _fileService.LoadLoans();

        Loan? loan = loans.FirstOrDefault(l => l.Id == loanId && l.UserId == user.Id);

        if (loan is null)
        {
            return (false, "Loan not found.");
        }

        if (loan.Status == LoanStatus.Paid)
        {
            return (false, "This loan is already fully paid.");
        }

        if (loan.Status != LoanStatus.Approved)
        {
            return (false, "Only approved loans can receive payments.");
        }

        if (amount <= 0)
        {
            return (false, "Payment amount must be greater than zero.");
        }

        EnsureInstallmentData(loan);

        decimal feesBefore = loan.LateFees;
        ApplyLateFees(loan);
        decimal feeAdded = loan.LateFees - feesBefore;

        if (amount > loan.Remaining)
        {
            return (false,
                $"You only owe ${loan.Remaining:F2} on this loan. " +
                $"Please enter that amount or less.");
        }

        if (user.Balance < amount)
        {
            return (false,
                $"Not enough balance. Payment: ${amount:F2}, " +
                $"your balance: ${user.Balance:F2}.");
        }

        user.Balance -= amount;
        loan.AmountPaid += amount;

        bool paidOff = loan.Remaining <= 0.01m;

        if (paidOff)
        {
            loan.AmountPaid = loan.TotalRepayment;
            loan.Status = LoanStatus.Paid;
            loan.PaidDate = DateTime.Now;
        }

        _fileService.UpdateLoan(loan);
        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.LoanRepayment, amount,
            paidOff ? $"Paid off loan #{loan.Id}" : $"Loan #{loan.Id} installment payment");

        string feeText = feeAdded > 0
            ? $"\nLate fee added: ${feeAdded:F2} (total late fees: ${loan.LateFees:F2})"
            : string.Empty;

        if (paidOff)
        {
            return (true,
                $"Loan #{loan.Id} is fully paid off! Status: Paid.{feeText}\n" +
                $"Total paid: ${loan.AmountPaid:F2}\n" +
                $"New main balance: ${user.Balance:F2}");
        }

        return (true,
            $"Payment of ${amount:F2} accepted.{feeText}\n" +
            $"Remaining: ${loan.Remaining:F2}\n" +
            $"Next payment due: {loan.NextDueDate:yyyy-MM-dd}\n" +
            $"New main balance: ${user.Balance:F2}");
    }

    /// <summary>
    /// Fills in the monthly payment and start date for old loans that were saved
    /// before installments existed. New loans already have both values.
    /// </summary>
    private static void EnsureInstallmentData(Loan loan)
    {
        if (loan.StartDate == default)
        {
            loan.StartDate = DateTime.Today;
        }

        if (loan.MonthlyPayment <= 0 && loan.Years > 0)
        {
            loan.MonthlyPayment = Math.Round(loan.TotalRepayment / (loan.Years * 12), 2);
        }
    }

    /// <summary>
    /// Adds a late fee for every overdue month that has not been charged yet.
    /// The fee is 5% of the monthly payment and is added to the loan total.
    /// </summary>
    private static void ApplyLateFees(Loan loan)
    {
        decimal monthlyPayment = loan.EffectiveMonthlyPayment;

        if (monthlyPayment <= 0)
        {
            return;
        }

        int monthsElapsed = MonthsBetween(loan.EffectiveStartDate, DateTime.Today);
        decimal shouldHavePaid = Math.Min(loan.TotalRepayment, monthlyPayment * monthsElapsed);
        decimal overdueAmount = shouldHavePaid - loan.AmountPaid;

        if (overdueAmount <= 0)
        {
            return;
        }

        int overdueMonths = (int)Math.Ceiling(overdueAmount / monthlyPayment);
        int newLateMonths = overdueMonths - loan.LateFeeMonthsCharged;

        if (newLateMonths <= 0)
        {
            return;
        }

        decimal fee = Math.Round(monthlyPayment * LateFeePercent / 100m, 2) * newLateMonths;

        loan.LateFees += fee;
        loan.TotalRepayment += fee;
        loan.LateFeeMonthsCharged = overdueMonths;
    }

    /// <summary>
    /// Counts whole months between two dates, for example 2026-01-15 to 2026-03-20 = 2.
    /// </summary>
    private static int MonthsBetween(DateTime start, DateTime end)
    {
        int months = (end.Year - start.Year) * 12 + end.Month - start.Month;

        if (end.Day < start.Day)
        {
            months--;
        }

        return Math.Max(0, months);
    }
}
