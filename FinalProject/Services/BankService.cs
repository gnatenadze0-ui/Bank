namespace FinalProject.Services;

/// <summary>
/// Handles money movements on an account: deposit, withdrawal, and transfer.
/// Every operation saves the changed balance(s) and adds a transaction history entry.
/// All methods return a <c>(Success, Message)</c> pair so the UI can simply print the message.
/// </summary>
internal class BankService
{
    private readonly AuthService _authService;
    private readonly TransactionService _transactionService = new();

    public BankService(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// Adds money to the user's balance and records a Deposit transaction.
    /// The amount must be greater than zero.
    /// </summary>
    public (bool Success, string Message) Deposit(User user, decimal amount)
    {
        if (amount <= 0)
        {
            return (false, "Deposit amount must be greater than zero.");
        }

        user.Balance += amount;
        _authService.UpdateUser(user);
        _transactionService.Record(user, TransactionType.Deposit, amount, "Deposit");

        return (true, $"Deposit successful. New balance: ${user.Balance:F2}");
    }

    /// <summary>
    /// Takes money out of the user's balance and records a Withdrawal transaction.
    /// Refused if the amount is zero/negative or higher than the current balance.
    /// </summary>
    public (bool Success, string Message) Withdraw(User user, decimal amount)
    {
        if (amount <= 0)
        {
            return (false, "Withdrawal amount must be greater than zero.");
        }

        if (amount > user.Balance)
        {
            return (false, "Insufficient funds. Withdrawal cancelled.");
        }

        user.Balance -= amount;
        _authService.UpdateUser(user);
        _transactionService.Record(user, TransactionType.Withdrawal, amount, "Withdrawal");

        return (true, $"Withdrawal successful. New balance: ${user.Balance:F2}");
    }

    /// <summary>
    /// Sends money from one account to another.
    /// <para>
    /// A transfer is a withdrawal from the sender plus a deposit to the recipient:
    /// both balances are saved, and two history lines are added
    /// (TransferOut for the sender, TransferIn for the receiver).
    /// </para>
    /// Refused if the amount is invalid, the sender has too little money,
    /// the recipient does not exist, or the sender tries to send to themselves.
    /// </summary>
    public (bool Success, string Message) Transfer(User sender, string recipientUserName, decimal amount)
    {
        recipientUserName = recipientUserName.Trim();

        if (amount <= 0)
        {
            return (false, "Transfer amount must be greater than zero.");
        }

        if (amount > sender.Balance)
        {
            return (false, "Insufficient funds. Transfer cancelled.");
        }

        User? recipient = _authService.GetUserByName(recipientUserName);

        if (recipient is null)
        {
            return (false, "Recipient not found.");
        }

        if (recipient.Id == sender.Id)
        {
            return (false, "You cannot transfer money to yourself.");
        }

        sender.Balance -= amount;
        recipient.Balance += amount;

        _authService.UpdateUser(sender);
        _authService.UpdateUser(recipient);

        _transactionService.Record(sender, TransactionType.TransferOut, amount, $"Transfer to {recipient.UserName}");
        _transactionService.Record(recipient, TransactionType.TransferIn, amount, $"Transfer from {sender.UserName}");

        return (true,
            $"Transfer successful! ${amount:F2} was sent to {recipient.UserName}.\n" +
            $"Your new balance: ${sender.Balance:F2}");
    }
}
