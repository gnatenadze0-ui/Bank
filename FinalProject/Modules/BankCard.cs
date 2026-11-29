/// <summary>
/// One bank card belonging to a user.
/// <para>
/// Every card has its own <see cref="AccountBase.Balance"/>, separate from the user's main account.
/// Money is moved between the main account and a card with <see cref="Services.CardService"/>.
/// Cards are saved inside the user in Data/users.json, so they are loaded again at login.
/// </para>
/// <para>
/// Inheritance: <see cref="BankCard"/> inherits from <see cref="AccountBase"/>.
/// Polymorphism: it overrides <see cref="GetAccountKind"/> and <see cref="GetSummary"/>.
/// </para>
/// </summary>
internal class BankCard : AccountBase
{
    /// <summary>A name the owner chooses, for example "Shopping" or "Savings".</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>The 16-digit card number, stored as text so leading digits are never lost.</summary>
    public string CardNumber { get; set; } = string.Empty;

    /// <summary>Name printed on the card (the owner's username).</summary>
    public string CardHolderName { get; set; } = string.Empty;

    /// <summary>When the card expires. Shown as MM/yy.</summary>
    public DateTime ExpirationDate { get; set; }

    /// <summary>The 3-digit security code, stored as text so a leading zero is kept (e.g. "042").</summary>
    public string CVV { get; set; } = string.Empty;

    /// <summary>
    /// The card number in groups of four, for easy reading: "1234 5678 9012 3456".
    /// </summary>
    public string FormattedNumber =>
        CardNumber.Length == 16
            ? $"{CardNumber[..4]} {CardNumber[4..8]} {CardNumber[8..12]} {CardNumber[12..]}"
            : CardNumber;

    /// <summary>
    /// Shows only the last four digits: "**** **** **** 3456".
    /// Used in confirmation messages.
    /// </summary>
    public string MaskedNumber =>
        CardNumber.Length >= 4
            ? $"**** **** **** {CardNumber[^4..]}"
            : CardNumber;

    /// <summary>
    /// Polymorphism: a card describes itself differently from a main account.
    /// </summary>
    public override string GetAccountKind()
    {
        return $"Bank card \"{Name}\"";
    }

    /// <summary>
    /// Polymorphism: the card version also shows the expiration date.
    /// </summary>
    public override string GetSummary()
    {
        return $"{GetAccountKind()}: ${Balance:F2} (expires {ExpirationDate:MM/yy})";
    }
}
