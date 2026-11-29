using System.Text.Json;
using System.Text.Json.Serialization;

namespace FinalProject.Services
{
    /// <summary>
    /// Reads and writes the three JSON files used by the app:
    /// Data/users.json, Data/loans.json, and Data/transactions.json.
    /// All other services use this class instead of touching files directly.
    /// </summary>
    internal class FileService
    {
        // All saved data lives in the "Data" folder at the project root.
        private static readonly string _dataDirectory = FindDataDirectory();

        private readonly string _filePath = Path.Combine(_dataDirectory, "users.json");
        private readonly string _loansFilePath = Path.Combine(_dataDirectory, "loans.json");
        private readonly string _transactionsFilePath = Path.Combine(_dataDirectory, "transactions.json");

        /// <summary>
        /// Makes sure the Data folder exists before any file is read or written.
        /// </summary>
        public FileService()
        {
            Directory.CreateDirectory(_dataDirectory);
        }

        /// <summary>
        /// Finds the project root by walking up from the running program until
        /// FinalProject.csproj is found, then returns its "Data" folder.
        /// This keeps the JSON files next to the source code (not inside bin),
        /// so the saved data is easy to find and inspect.
        /// </summary>
        private static string FindDataDirectory()
        {
            DirectoryInfo? directory = new DirectoryInfo(AppContext.BaseDirectory);

            while (directory is not null)
            {
                if (File.Exists(Path.Combine(directory.FullName, "FinalProject.csproj")))
                {
                    return Path.Combine(directory.FullName, "Data");
                }

                directory = directory.Parent;
            }

            // Fallback for published builds where the project file is not nearby.
            return Path.Combine(AppContext.BaseDirectory, "Data");
        }

        // Shared JSON settings: readable output and enums stored as text (e.g. "Admin").
        private static readonly JsonSerializerOptions _jsonOptions = new()
        {
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter() }
        };

        /// <summary>
        /// Loads all users from Data/users.json.
        /// If the file does not exist yet, it creates the file with one default admin
        /// account (username "admin", password "admin1234") and returns that list.
        /// The seed service later fills this account with demo data.
        /// </summary>
        public List<User> LoadUsers()
        {
            if (!File.Exists(_filePath))
            {
                var defaultAdmin = new User("admin", "admin1234", 0, UserRole.Admin);

                SaveUsers(new List<User> { defaultAdmin });

                return new List<User> { defaultAdmin };
            }

            string json = File.ReadAllText(_filePath);

            return JsonSerializer.Deserialize<List<User>>(json, _jsonOptions) ?? new List<User>();
        }

        /// <summary>
        /// Adds one user to Data/users.json without removing existing users.
        /// </summary>
        public void SaveUser(User user)
        {
            var users = LoadUsers();
            users.Add(user);

            SaveUsers(users);
        }

        /// <summary>
        /// Replaces the whole Data/users.json file with the given list.
        /// Used after registering, editing, or deleting users.
        /// </summary>
        public void UpdateUsersFile(List<User> users)
        {
            SaveUsers(users);
        }

        // Writes the full user list to Data/users.json.
        private void SaveUsers(List<User> users)
        {
            string json = JsonSerializer.Serialize(users, _jsonOptions);

            File.WriteAllText(_filePath, json);
        }

        /// <summary>
        /// Loads all loans from Data/loans.json.
        /// If the file does not exist yet, returns an empty list.
        /// </summary>
        public List<Loan> LoadLoans()
        {
            if (!File.Exists(_loansFilePath))
            {
                return new List<Loan>();
            }

            string json = File.ReadAllText(_loansFilePath);

            return JsonSerializer.Deserialize<List<Loan>>(json, _jsonOptions) ?? new List<Loan>();
        }

        /// <summary>
        /// Adds a new loan to Data/loans.json and gives it the next free ID.
        /// </summary>
        public void AddLoan(Loan loan)
        {
            var loans = LoadLoans();

            loan.Id = loans.Count == 0 ? 1 : loans.Max(l => l.Id) + 1;
            loans.Add(loan);

            SaveLoans(loans);
        }

        /// <summary>
        /// Removes one loan from Data/loans.json (used after the client pays it off).
        /// Returns false if no loan with that ID exists.
        /// </summary>
        public bool DeleteLoan(int loanId)
        {
            var loans = LoadLoans();

            Loan? loan = loans.FirstOrDefault(l => l.Id == loanId);

            if (loan is null)
            {
                return false;
            }

            loans.Remove(loan);

            SaveLoans(loans);

            return true;
        }

        /// <summary>
        /// Replaces an existing loan with an updated copy (for example, when an admin
        /// approves or rejects a pending request). Returns false if the ID is unknown.
        /// </summary>
        public bool UpdateLoan(Loan loan)
        {
            var loans = LoadLoans();

            int index = loans.FindIndex(l => l.Id == loan.Id);

            if (index == -1)
            {
                return false;
            }

            loans[index] = loan;

            SaveLoans(loans);

            return true;
        }

        // Writes the full loan list to Data/loans.json.
        private void SaveLoans(List<Loan> loans)
        {
            string json = JsonSerializer.Serialize(loans, _jsonOptions);

            File.WriteAllText(_loansFilePath, json);
        }

        /// <summary>
        /// Loads the complete transaction history from Data/transactions.json.
        /// Returns an empty list if nothing was recorded yet.
        /// </summary>
        public List<Transaction> LoadTransactions()
        {
            if (!File.Exists(_transactionsFilePath))
            {
                return new List<Transaction>();
            }

            string json = File.ReadAllText(_transactionsFilePath);

            return JsonSerializer.Deserialize<List<Transaction>>(json, _jsonOptions) ?? new List<Transaction>();
        }

        /// <summary>
        /// Appends one transaction to Data/transactions.json and gives it the next free ID.
        /// </summary>
        public void AddTransaction(Transaction transaction)
        {
            var transactions = LoadTransactions();

            transaction.Id = transactions.Count == 0 ? 1 : transactions.Max(t => t.Id) + 1;
            transactions.Add(transaction);

            string json = JsonSerializer.Serialize(transactions, _jsonOptions);

            File.WriteAllText(_transactionsFilePath, json);
        }
    }
}
