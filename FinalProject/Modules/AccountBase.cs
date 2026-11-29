/// <summary>
/// Base class for anything that holds money in this bank.
/// <para>
/// OOP pillars used here:
/// <list type="bullet">
///   <item><description><b>Abstraction:</b> the class is <c>abstract</c>, so it cannot be created directly. It only describes what every account must have.</description></item>
///   <item><description><b>Encapsulation:</b> the balance is stored in the private field <c>_balance</c> and can only be changed through the <see cref="Balance"/> property, which prevents a negative balance.</description></item>
///   <item><description><b>Inheritance:</b> <see cref="User"/> and <see cref="BankCard"/> both inherit from this class, so they get <see cref="Balance"/> and <see cref="GetSummary"/> for free.</description></item>
///   <item><description><b>Polymorphism:</b> <see cref="GetAccountKind"/> is abstract and <see cref="GetSummary"/> is virtual. Each child class provides its own version, and the correct one is chosen at runtime.</description></item>
/// </list>
/// </para>
/// </summary>
internal abstract class AccountBase
{
    // Encapsulation: only this class touches the real balance value.
    private decimal _balance;

    /// <summary>
    /// How much money this account holds.
    /// The setter clamps the value at 0, so an account can never become negative.
    /// The inherited property is still saved to Data/users.json as "Balance".
    /// </summary>
    public decimal Balance
    {
        get
        {
            return _balance;
        }
        set
        {
            _balance = Math.Max(0, value);
        }
    }

    /// <summary>
    ///  every account must say what kind of account it is.
    /// The base class does not know the answer; the child classes do.
    /// </summary>
    public abstract string GetAccountKind();

    /// <summary>
    ///  a short line with the account kind and balance.
    /// <see cref="BankCard"/> overrides this to add the expiration date.
    /// </summary>
    public virtual string GetSummary()
    {
        return $"{GetAccountKind()}: ${Balance:F2}";
    }
}
