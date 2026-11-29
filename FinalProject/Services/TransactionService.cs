namespace FinalProject.Services;

/// <summary>
/// Records and reads the transaction history (Data/transactions.json).
/// BankService and LoanService call <see cref="Record"/> whenever money moves,
/// and the dashboard screens call the Get methods to show the history.
/// </summary>
internal class TransactionService
{
    private readonly FileService _fileService = new();

    /// <summary>
    /// Adds one transaction for the given user.
    /// The current time is stored automatically.
    /// </summary>
    /// <param name="description">Short readable text, for example "Transfer to bob".</param>
    public void Record(User user, TransactionType type, decimal amount, string description)
    {
        var transaction = new Transaction
        {
            UserId = user.Id,
            UserName = user.UserName,
            Type = type,
            Amount = amount,
            Description = description,
            Date = DateTime.Now
        };

        _fileService.AddTransaction(transaction);
    }

    /// <summary>
    /// Returns only one user's transactions, newest first.
    /// Used by the client "Transaction History" screen.
    /// </summary>
    public List<Transaction> GetTransactionsForUser(int userId)
    {
        return _fileService.LoadTransactions()
            .Where(t => t.UserId == userId)
            .OrderByDescending(t => t.Date)
            .ToList();
    }

    /// <summary>
    /// Returns every transaction from every user, newest first.
    /// Used by the admin "All Transactions" screen.
    /// </summary>
    public List<Transaction> GetAllTransactions()
    {
        return _fileService.LoadTransactions()
            .OrderByDescending(t => t.Date)
            .ToList();
    }
}
