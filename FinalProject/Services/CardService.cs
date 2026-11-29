namespace FinalProject.Services;

/// <summary>
/// Handles bank cards: creating them (maximum 3 per user), moving money between
/// the main account and a card, transferring between two cards, depositing/withdrawing
/// directly on a card, and deleting cards.
/// <para>
/// Card balances are completely separate from the main <see cref="User.Balance"/>.
/// Every change is saved through <see cref="AuthService.UpdateUser"/>, so cards are
/// stored inside the user in Data/users.json.
/// </para>
/// </summary>
internal class CardService
{
    /// <summary>Maximum number of cards one user may own.</summary>
    public const int MaxCardsPerUser = 3;

    private readonly AuthService _authService;
    private readonly TransactionService _transactionService = new();

    public CardService(AuthService authService)
    {
        _authService = authService;
    }

    /// <summary>
    /// True when the user still has room for another card
    /// (fewer than <see cref="MaxCardsPerUser"/> cards).
    /// </summary>
    public static bool CanCreateCard(User user)
    {
        return user.Cards.Count < MaxCardsPerUser;
    }

    /// <summary>
    /// Creates a new card for the user with the chosen name, a unique 16-digit number,
    /// a random 3-digit CVV, an expiration date 3 years from today, and a balance of $0.
    /// Refused when the user already has 3 cards, the name is empty, or the name is
    /// already used by one of the user's other cards.
    /// </summary>
    public (bool Success, string Message) CreateCard(User user, string cardName)
    {
        if (!CanCreateCard(user))
        {
            return (false,
                $"Card limit reached. You already have {MaxCardsPerUser} cards " +
                $"and cannot create more.");
        }

        cardName = cardName.Trim();

        if (cardName.Length == 0)
        {
            return (false, "Card name cannot be empty.");
        }

        if (user.Cards.Any(c => c.Name.Equals(cardName, StringComparison.OrdinalIgnoreCase)))
        {
            return (false, $"You already have a card named \"{cardName}\". Choose another name.");
        }

        var card = new BankCard
        {
            Name = cardName,
            CardNumber = GenerateUniqueCardNumber(),
            CardHolderName = user.UserName,
            ExpirationDate = DateTime.Today.AddYears(3),
            CVV = Random.Shared.Next(0, 1000).ToString("D3"),
            Balance = 0
        };

        user.Cards.Add(card);

        _authService.UpdateUser(user);

        return (true,
            $"Card \"{card.Name}\" created successfully!\n" +
            $"Number: {card.FormattedNumber}\n" +
            $"Holder: {card.CardHolderName}\n" +
            $"Expires: {card.ExpirationDate:MM/yy} | CVV: {card.CVV}\n" +
            $"Card balance: ${card.Balance:F2}\n" +
            $"You now have {user.Cards.Count} of {MaxCardsPerUser} cards.");
    }

    /// <summary>
    /// Moves money from the user's main account onto one of their cards.
    /// Refused if the amount is not positive or the main account does not have enough money.
    /// </summary>
    public (bool Success, string Message) LoadCard(User user, BankCard card, decimal amount)
    {
        if (!OwnsCard(user, card))
        {
            return (false, "This card does not belong to you.");
        }

        if (amount <= 0)
        {
            return (false, "Amount must be greater than zero.");
        }

        if (amount > user.Balance)
        {
            return (false,
                $"Not enough money in your main account. Balance: ${user.Balance:F2}.");
        }

        user.Balance -= amount;
        card.Balance += amount;

        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.CardLoad, amount,
            $"Main account -> card {card.MaskedNumber}");

        return (true,
            $"${amount:F2} moved from your main account to card {card.MaskedNumber}.\n" +
            $"Main balance: ${user.Balance:F2} | Card balance: ${card.Balance:F2}");
    }

    /// <summary>
    /// Moves money from one of the user's cards back to their main account.
    /// Refused if the amount is not positive or the card does not have enough money.
    /// </summary>
    public (bool Success, string Message) UnloadCard(User user, BankCard card, decimal amount)
    {
        if (!OwnsCard(user, card))
        {
            return (false, "This card does not belong to you.");
        }

        if (amount <= 0)
        {
            return (false, "Amount must be greater than zero.");
        }

        if (amount > card.Balance)
        {
            return (false,
                $"Not enough money on this card. Card balance: ${card.Balance:F2}.");
        }

        card.Balance -= amount;
        user.Balance += amount;

        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.CardUnload, amount,
            $"Card {card.MaskedNumber} -> main account");

        return (true,
            $"${amount:F2} moved from card {card.MaskedNumber} to your main account.\n" +
            $"Main balance: ${user.Balance:F2} | Card balance: ${card.Balance:F2}");
    }

    /// <summary>
    /// Adds money directly onto a card (like putting cash into that card).
    /// The main account balance is not changed.
    /// </summary>
    public (bool Success, string Message) DepositToCard(User user, BankCard card, decimal amount)
    {
        if (!OwnsCard(user, card))
        {
            return (false, "This card does not belong to you.");
        }

        if (amount <= 0)
        {
            return (false, "Amount must be greater than zero.");
        }

        card.Balance += amount;

        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.CardDeposit, amount,
            $"Deposit to card {card.MaskedNumber}");

        return (true,
            $"${amount:F2} deposited to card {card.MaskedNumber}.\n" +
            $"Card balance: ${card.Balance:F2}");
    }

    /// <summary>
    /// Takes money directly from a card (like withdrawing cash with that card).
    /// The main account balance is not changed.
    /// </summary>
    public (bool Success, string Message) WithdrawFromCard(User user, BankCard card, decimal amount)
    {
        if (!OwnsCard(user, card))
        {
            return (false, "This card does not belong to you.");
        }

        if (amount <= 0)
        {
            return (false, "Amount must be greater than zero.");
        }

        if (amount > card.Balance)
        {
            return (false,
                $"Not enough money on this card. Card balance: ${card.Balance:F2}.");
        }

        card.Balance -= amount;

        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.CardWithdraw, amount,
            $"Withdrawal from card {card.MaskedNumber}");

        return (true,
            $"${amount:F2} withdrawn from card {card.MaskedNumber}.\n" +
            $"Card balance: ${card.Balance:F2}");
    }

    /// <summary>
    /// Moves money from one of the user's cards to another one of their cards.
    /// Both cards keep their own balance; the main account is not involved.
    /// Refused if a card is not owned by the user, both cards are the same,
    /// the amount is not positive, or the source card does not have enough money.
    /// </summary>
    public (bool Success, string Message) TransferBetweenCards(User user, BankCard fromCard, BankCard toCard, decimal amount)
    {
        if (!OwnsCard(user, fromCard) || !OwnsCard(user, toCard))
        {
            return (false, "Both cards must belong to you.");
        }

        if (fromCard.CardNumber == toCard.CardNumber)
        {
            return (false, "Choose two different cards.");
        }

        if (amount <= 0)
        {
            return (false, "Amount must be greater than zero.");
        }

        if (amount > fromCard.Balance)
        {
            return (false,
                $"Not enough money on card \"{fromCard.Name}\". " +
                $"Card balance: ${fromCard.Balance:F2}.");
        }

        fromCard.Balance -= amount;
        toCard.Balance += amount;

        _authService.UpdateUser(user);

        _transactionService.Record(user, TransactionType.CardTransfer, amount,
            $"Card \"{fromCard.Name}\" -> card \"{toCard.Name}\"");

        return (true,
            $"${amount:F2} moved from card \"{fromCard.Name}\" to card \"{toCard.Name}\".\n" +
            $"\"{fromCard.Name}\" balance: ${fromCard.Balance:F2}\n" +
            $"\"{toCard.Name}\" balance: ${toCard.Balance:F2}");
    }

    /// <summary>
    /// Deletes one of the user's cards.
    /// A card can only be deleted when its balance is $0, so money is never lost;
    /// the user must first move the money to the main account (or another card).
    /// </summary>
    public (bool Success, string Message) DeleteCard(User user, BankCard card)
    {
        if (!OwnsCard(user, card))
        {
            return (false, "This card does not belong to you.");
        }

        if (card.Balance > 0)
        {
            return (false,
                $"Card \"{card.Name}\" still has ${card.Balance:F2} on it. " +
                $"Move the money to your main account or another card first, then delete it.");
        }

        user.Cards.Remove(card);

        _authService.UpdateUser(user);

        return (true,
            $"Card \"{card.Name}\" ({card.MaskedNumber}) was deleted.\n" +
            $"You now have {user.Cards.Count} of {MaxCardsPerUser} cards.");
    }

    /// <summary>
    /// Checks that the card is really inside this user's card list,
    /// so nobody can pass another user's card to these methods.
    /// </summary>
    private static bool OwnsCard(User user, BankCard card)
    {
        return card is not null && user.Cards.Contains(card);
    }

    /// <summary>
    /// Creates a new 16-digit card number (starting with 4) that no other user has.
    /// </summary>
    private string GenerateUniqueCardNumber()
    {
        var existingNumbers = _authService.GetAllUsers()
            .SelectMany(u => u.Cards)
            .Select(c => c.CardNumber)
            .ToHashSet();

        while (true)
        {
            string number = "4" + string.Concat(
                Enumerable.Range(0, 15).Select(_ => Random.Shared.Next(0, 10)));

            if (!existingNumbers.Contains(number))
            {
                return number;
            }
        }
    }
}
