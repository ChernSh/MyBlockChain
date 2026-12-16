using System;
using MyBlockChain.Services;

namespace MyBlockChain.Models
{
    public class Mempool
    {
        private readonly List<Transaction> _transactions;
        private readonly TransactionService _transactionService;
        public Mempool(TransactionService transactionService)
        {
            _transactions = new List<Transaction>();
            _transactionService = transactionService;
        }
        public int Count => _transactions.Count;

        public IReadOnlyList<Transaction> Pending => _transactions.AsReadOnly();

        public (bool isValid, string errorMessage) AddTransaction(Transaction transaction)
        {
            var isValid = _transactionService.ValidateTransaction(transaction);
            if (!isValid.isValid)
            {
                return (false, $"Invalid transaction: {isValid.errorMessage}");
            }
            if(_transactions.Any(t => t.Id == transaction.Id))
            {
                return (false, "Transaction already exists in the mempool.");
            }
            _transactions.Add(transaction);
            return (true, string.Empty);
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
