using System;
using MyBlockChain.Services;

namespace MyBlockChain.Models
{
    public class Mempool
    {
        private List<Transaction> _transactions;
        private readonly TransactionService _transactionService;
        private readonly Dictionary<string, DateTime> _addedAt = new Dictionary<string, DateTime>();
        public Mempool(TransactionService transactionService)
        {
            _transactions = new List<Transaction>();
            _transactionService = transactionService;
        }
        public int Count => _transactions.Count;

        public IReadOnlyList<Transaction> Pending => _transactions.AsReadOnly();

        public int RemoveExpiredTransactions(int maxSeconds = 60)
        {
            var now = DateTime.UtcNow;
            var expired = Pending
                .Where(tx => _addedAt.TryGetValue(tx.Id, out var addedTime) && (now - addedTime).TotalSeconds > maxSeconds)
                .ToList();

            if (expired.Count == 0)
            {
                return 0;
            }

            foreach (var tx in expired)
            {
                _transactions.Remove(tx);
                _addedAt.Remove(tx.Id);
            }

            Console.WriteLine($"Removed {expired.Count} expired transactions from mempool (> {maxSeconds}s)");
            return expired.Count;
        }

        public (bool isValid, string errorMessage) AddTransaction(Transaction transaction, List<Block> chain)
        {
            RemoveExpiredTransactions(60);
            var isValid = _transactionService.ValidateTransaction(transaction);
            if (!isValid.isValid)
            {
                return (false, $"Invalid transaction: {isValid.errorMessage}");
            }
            if(_transactions.Any(t => t.Id == transaction.Id))
            {
                return (false, "Transaction already exists in the mempool.");
            }
            var balanceCheck = _transactionService.ValidateTransactionBalance(transaction, chain, _transactions);
            if (!balanceCheck.isValid)
            {
                return (false, $"error: {balanceCheck.errorMessage}");
            }
            _transactions.Add(transaction);
            _addedAt[transaction.Id] = DateTime.UtcNow;
            return (true, string.Empty);
        }

        public double GetWaitingSeconds(string transactionId)
        {
            if (_addedAt.TryGetValue(transactionId, out var addedTime))
            {
                return Math.Max(0, (DateTime.UtcNow - addedTime).TotalSeconds);
            }
            return 0;
        }

        public List<Transaction> PeekTransaction(int max)
        {
            return _transactions.OrderByDescending(order => order.Fee).Take(max).ToList();
        }

        public void RemoveTransaction(List<Transaction> transactions)
        {
            var idsToRemove = new HashSet<string>(transactions.Select(t => t.Id));
            _transactions.RemoveAll(t => idsToRemove.Contains(t.Id));
        }
    }
}
