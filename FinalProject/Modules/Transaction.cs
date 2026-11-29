/// <summary>
/// The kind of money movement that was recorded in the transaction history.
/// Transfers create two entries: TransferOut for the sender and TransferIn for the receiver.
/// Card operations use CardLoad, CardUnload, CardDeposit, CardWithdraw, and CardTransfer.
/// </summary>
public enum TransactionType
{
    Deposit,
    Withdrawal,
    TransferOut,
    TransferIn,
    Loan,
    LoanRepayment,
    CardLoad,      // Money moved from the main account onto a card.
    CardUnload,    // Money moved from a card back to the main account.
    CardDeposit,   // Cash added directly onto a card.
    CardWithdraw,  // Cash taken directly from a card.
    CardTransfer   // Money moved from one card to another card.
}

/// <summary>
/// One line in the transaction history, stored in Data/transactions.json.
/// Every deposit, withdrawal, transfer, loan, and loan repayment creates one.
/// The history is never edited, only appended to.
/// </summary>
internal class Transaction
{
    /// <summary>Unique ID of the transaction.</summary>
    public int Id { get; set; }

    /// <summary>ID of the user this transaction belongs to.</summary>
    public int UserId { get; set; }

    /// <summary>Username at the time of the transaction (kept even if the user is deleted).</summary>
    public string UserName { get; set; } = string.Empty;

    /// <summary>What kind of money movement this was.</summary>
    public TransactionType Type { get; set; }

    /// <summary>The amount of money involved.</summary>
    public decimal Amount { get; set; }

    /// <summary>Human-readable details, for example "Transfer to bob" or "Paid off loan #3".</summary>
    public string Description { get; set; } = string.Empty;

    /// <summary>When the transaction happened. Newest transactions are shown first.</summary>
    public DateTime Date { get; set; } = DateTime.Now;
}
