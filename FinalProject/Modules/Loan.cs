using System.Text.Json.Serialization;

/// <summary>
/// The type of loan. The type decides which fixed annual interest rate is used:
/// Simple = 9% and Compound = 15%.
/// </summary>
public enum LoanType
{
    Simple,
    Compound
}

/// <summary>
/// Where a loan request stands.
/// <list type="bullet">
///   <item><description>Approved: the money was added to the client's balance and the loan is being repaid.</description></item>
///   <item><description>Pending: waiting for an admin to accept or reject it.</description></item>
///   <item><description>Rejected: the admin refused it; no money was given and the reason is stored.</description></item>
///   <item><description>Paid: fully repaid. The record is kept as loan history.</description></item>
/// </list>
/// Approved is listed first on purpose: old loans saved before this field existed
/// have no status, and by default they become Approved.
/// </summary>
public enum LoanStatus
{
    Approved,
    Pending,
    Rejected,
    Paid
}

/// <summary>
/// One loan (or loan request), stored in Data/loans.json.
/// It keeps the borrowed amount, the fixed interest rate, the monthly payment,
/// how much has been paid, late fees, the due date, and its current <see cref="LoanStatus"/>.
/// </summary>
internal class Loan
{
    /// <summary>Unique ID of the loan.</summary>
    public int Id { get; set; }

    /// <summary>ID of the user who took the loan.</summary>
    public int UserId { get; set; }

    /// <summary>Username of the borrower, kept for easy reading in admin screens.</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>Simple or Compound (see <see cref="LoanType"/>).</summary>
    public LoanType Type { get; set; }

    /// <summary>The amount that was borrowed.</summary>
    public decimal Principal { get; set; }

    /// <summary>The fixed yearly rate in percent: 9 for Simple, 15 for Compound.</summary>
    public decimal AnnualRate { get; set; }

    /// <summary>How long the loan lasts, in years.</summary>
    public int Years { get; set; }

    /// <summary>The interest calculated when the loan was requested.</summary>
    public decimal Interest { get; set; }

    /// <summary>
    /// Principal + interest + late fees = the amount the client must pay back in total.
    /// Late fees are added here when a payment is made late.
    /// </summary>
    public decimal TotalRepayment { get; set; }

    /// <summary>Current state of the loan (see <see cref="LoanStatus"/>).</summary>
    public LoanStatus Status { get; set; }

    /// <summary>
    /// The fixed amount due each month: total repayment divided by the number of months.
    /// Set when the loan is approved and never changes afterwards.
    /// </summary>
    public decimal MonthlyPayment { get; set; }

    /// <summary>How much of <see cref="TotalRepayment"/> the client has paid so far.</summary>
    public decimal AmountPaid { get; set; }

    /// <summary>Total late fees added to this loan so far.</summary>
    public decimal LateFees { get; set; }

    /// <summary>
    /// How many overdue months have already been charged a late fee.
    /// Used so the same month is not charged twice.
    /// </summary>
    public int LateFeeMonthsCharged { get; set; }

    /// <summary>When the loan was approved and the monthly schedule started.</summary>
    public DateTime StartDate { get; set; }

    /// <summary>When the loan was fully repaid (only set when the status is Paid).</summary>
    public DateTime? PaidDate { get; set; }

    /// <summary>The admin's reason when the request was rejected. Empty for other statuses.</summary>
    public string RejectionReason { get; set; } = string.Empty;

    /// <summary>What is still owed: total repayment minus everything already paid.</summary>
    [JsonIgnore]
    public decimal Remaining => Math.Max(0, TotalRepayment - AmountPaid);

    /// <summary>
    /// The monthly payment, with a fallback for old loans that were saved before
    /// this field existed.
    /// </summary>
    [JsonIgnore]
    public decimal EffectiveMonthlyPayment =>
        MonthlyPayment > 0
            ? MonthlyPayment
            : (Years > 0 ? Math.Round(TotalRepayment / (Years * 12), 2) : 0);

    /// <summary>The schedule start date, with a fallback for old loans.</summary>
    [JsonIgnore]
    public DateTime EffectiveStartDate => StartDate == default ? DateTime.Today : StartDate;

    /// <summary>Total number of monthly installments (years x 12).</summary>
    [JsonIgnore]
    public int TotalMonths => Years * 12;

    /// <summary>How many full monthly installments have been paid.</summary>
    [JsonIgnore]
    public int InstallmentsPaid =>
        EffectiveMonthlyPayment <= 0
            ? 0
            : Math.Min(TotalMonths, (int)Math.Floor(AmountPaid / EffectiveMonthlyPayment));

    /// <summary>The date the next unpaid installment is due.</summary>
    [JsonIgnore]
    public DateTime NextDueDate => EffectiveStartDate.AddMonths(InstallmentsPaid + 1);

    /// <summary>True when an approved loan has money left and the next due date has passed.</summary>
    [JsonIgnore]
    public bool IsOverdue =>
        Status == LoanStatus.Approved && Remaining > 0 && DateTime.Today > NextDueDate;
}
