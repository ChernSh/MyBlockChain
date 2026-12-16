using System;
using System.Security.Cryptography.X509Certificates;
using System.Text;
namespace MyBlockChain.Models
{
    public class Transaction
    {
        public string Id { get; set; }
        public string From { get; set; }
        public string To { get; set; }
        public decimal Amount { get; set; }
        public decimal Fee { get; set; }
        public DateTime Timestamp { get; set; }

        public byte[] PublicKey { get; set; }
        public byte[] Signature { get; set; }
        public bool IsCoinbase { get; set; }

        public Transaction(string from, string to, decimal amount, decimal fee, byte[] publicKey)
        {
            Id = Guid.NewGuid().ToString();
            From = from;
            To = to;
            Amount = amount;
            Fee = fee;
            PublicKey = publicKey;
            Timestamp = DateTime.UtcNow;
            IsCoinbase = false;
        }
        public Transaction() { }


        public static Transaction CreateCoinbaseTransaction(string minerAddress, decimal amount)
        {
            var tx = new Transaction("COINBASE", minerAddress, amount, 0, null);
            tx.IsCoinbase = true;
            return tx;
        }

        public string ToRawString()
        {
            return $"{Id}|{From}|{To}|{Amount}|{Fee}|{Timestamp}";
        }

        public override string ToString()
        {
            return $"Transaction ID: {Id}, From: {From}, To: {To}, Amount: {Amount}, Fee: {Fee}, Timestamp: {Timestamp}";
        }

        public byte[] GetDataToSign()
        {
            string dataToSign = $"{Id}|{From}|{To}|{Amount}|{Fee}|{Timestamp}";
            return Encoding.UTF8.GetBytes(dataToSign);
        }
    }
}
