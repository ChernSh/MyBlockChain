using System;
using System.Collections.Generic;
using MyBlockChain;
using MyBlockChain.Models;
using MyBlockChain.Services;

var displayService = new DisplayService();
var blockChainService = new BlockChain();
//var tempListTransactions = new List<Transaction>();
var transactionService = new TransactionService();
var walletService = new WalletService();
var balanceService = new BalanceService();

Console.WriteLine("Enter your port:");
var port = int.Parse(Console.ReadLine());
Console.WriteLine("Enter the port of another node:");
var otherPort = int.Parse(Console.ReadLine());
var p2pService = new P2pService(blockChainService, port);
p2pService.StartListening();
p2pService.AddPeer("127.0.0.1", otherPort.ToString());

var bobWallet = walletService.CreateWallet("Bob");
var aliceWallet = walletService.CreateWallet("Alice");
var charlieWallet = walletService.CreateWallet("Charlie");
var wallets = new List<Wallet> { bobWallet, aliceWallet, charlieWallet };

//blockChainService.AddBlock(new List<Transaction>
//{
//    new Transaction("Alice", "Bob", 10),
//    new Transaction("Bob", "Charlie", 20),
//    new Transaction("Charlie", "Alice", 5)
//});

//blockChainService.AddBlock(new List<Transaction>
//{
//    new Transaction("Alice", "David", 15),
//    new Transaction("David", "Bob", 25),
//    new Transaction("Bob", "Emma", 30)
//});

//blockChainService.AddBlock(new List<Transaction>
//{
//    new Transaction("Emma", "Alice", 50),
//    new Transaction("Charlie", "David", 12),
//    new Transaction("David", "Alice", 8)
//});

//blockChainService.AddBlock(new List<Transaction>
//{
//    new Transaction("Bob", "Charlie", 40),
//    new Transaction("Emma", "Bob", 15),
//    new Transaction("Alice", "Emma", 22)
//});

while (true)
{
    Console.WriteLine("Select an option:");
    Console.WriteLine("1. Mine Block");
    Console.WriteLine("2. Create Wallet");
    Console.WriteLine("3. Add Transaction");
    Console.WriteLine("4. Display Chain");
    Console.WriteLine("5. Display Transactions");
    Console.WriteLine("6. Validate Chain");
    Console.WriteLine("7. Add 20 Blocks");
    Console.WriteLine("8. Print Difficulty History");
    Console.WriteLine("9. Find Transaction by ID");
    Console.WriteLine("10. Find Transactions by User");
    Console.WriteLine("11. Display Balance");
    Console.WriteLine("12. Add 3 transactions");
    Console.WriteLine("13. Economy Audit");
    Console.WriteLine("14. Verify Transaction in Chain");
    Console.WriteLine("15. Sync Chain");
    Console.WriteLine("0. Exit");

    var enter = Console.ReadLine();
    switch (enter)
    {
        case "1":
            //try
            //{
            //    Console.WriteLine("Enter your wallet address:");
            //    var minerAddress = Console.ReadLine();
            //    Console.WriteLine($"Mine parallel? (y/n)");
            //    var parallel = Console.ReadLine()?.ToLower() == "y";
            //    if (parallel)
            //    {
            //        Console.WriteLine("Enter thread count:");
            //        if (int.TryParse(Console.ReadLine(), out var threadCount))
            //        {
            //            var newBlock = await blockChainService.MineBlockParallelAsync(minerAddress, threadCount);
            //            await p2pService.SendBroadcastAsync("Block", newBlock);
            //        }
            //        else
            //        {
            //            Console.WriteLine("Invalid thread count.");
            //        }
            //    }
            //    else
            //    {
            //        blockChainService.MineBlockParallelAsync(minerAddress, 1);
            //    }
            //}
            //catch (Exception ex)
            //{
            //    Console.WriteLine($"Error: {ex.Message}");
            //}
            var newBlock = await blockChainService.MineBlockParallelAsync(bobWallet.Address);
            Console.WriteLine($"New block mined: Index {newBlock.Index}, Hash {newBlock.Hash}");
            await p2pService.SendBroadcastAsync("Block", newBlock);
            Console.WriteLine($"Block broadcasted to peers.");
            //tempListTransactions.Clear();
            break;
        case "2":
            Console.WriteLine("Enter wallet name:");
            var walletName = Console.ReadLine();
            var createdWallet = walletService.CreateWallet(walletName);
            wallets.Add(createdWallet);
            Console.WriteLine($"Wallet created: {createdWallet.Name}, Address: {createdWallet.Address}");
            break;
        case "3":
            //Console.WriteLine("Enter your wallet address:");
            //var walletAddress = Console.ReadLine();
            //var wallet = wallets.FirstOrDefault(w => w.Address == walletAddress);
            //if (wallet == null)
            //{
            //    Console.WriteLine("Wallet not found.");
            //    break;
            //}

            //Console.WriteLine("Enter receiver address:");
            //var receiver = Console.ReadLine();
            //Console.WriteLine("Enter amount:");
            //if (!decimal.TryParse(Console.ReadLine(), out var amount))
            //{
            //    Console.WriteLine("Invalid amount.");
            //    break;
            //}
            //Console.WriteLine("Enter transaction fee:");
            //if (!decimal.TryParse(Console.ReadLine(), out var fee))
            //{
            //    Console.WriteLine("Invalid fee.");
            //    break;
            //}

            //try
            //{
            //    var tx = transactionService.CreateTransaction(wallet.Address, receiver, amount, fee, wallet);
            //    blockChainService._mempool.AddTransaction(tx);
            //    Console.WriteLine("Transaction added.");
            //}
            //catch (Exception ex)
            //{
            //    Console.WriteLine($"Error: {ex.Message}");
            //}
            try
            {
                var tx = transactionService.CreateTransaction(bobWallet.Address, aliceWallet.Address, 10, 0, bobWallet);
                var (isAdded, error) = blockChainService._mempool.AddTransaction(tx, blockChainService.Chain);
                if (isAdded)
                {
                    await p2pService.SendBroadcastAsync("Transaction", tx);
                    Console.WriteLine($"Transaction {tx.Id} broadcasted to peers.");
                }
                else
                {
                    Console.WriteLine($"Failed to add transaction: {error}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error: {ex.Message}");
            }
            break;
        case "4":
            displayService.DisplayChain(blockChainService);
            break;
        case "5":
            displayService.DisplayMempool(blockChainService._mempool);
            break;
        case "6":
            var isValid = blockChainService.IsChainValid();
            Console.WriteLine($"Is blockchain valid? {isValid}");
            break;
        case "7":
            for (int i = 0; i < 20; i++)
            {
                blockChainService.MineBlockParallelAsync(wallets[i % wallets.Count].Address, 4);
            }
            break;
        case "8":
            displayService.PrintDifficultyHistory(blockChainService);
            break;
        case "9":
            Console.WriteLine("Enter transaction ID:");
            var txId = Console.ReadLine();
            blockChainService.FindTransactionById(txId);
            break;
        case "10":
            Console.WriteLine("Enter username:");
            var username = Console.ReadLine();
            Console.WriteLine("Filter (all, sent, received):");
            var filter = Console.ReadLine();
            blockChainService.FindTransactionsByUser(username, string.IsNullOrWhiteSpace(filter) ? "all" : filter);
            break;
        case "11":
            Console.WriteLine("Balances:");
            foreach (var w in wallets)
            {
                var balance = balanceService.GetBalance(w.Address, blockChainService.Chain);
                Console.WriteLine($"  - {w.Name} ({w.Address}): {balance}");
            }
            break;
        case "12":
            var transfers = new[]
            {
                (From: bobWallet, To: aliceWallet, Amount: 10, Fee: 1),
                (From: bobWallet, To: aliceWallet, Amount: 10, Fee: 1),
                (From: aliceWallet, To: charlieWallet, Amount: 10, Fee: 1),
                (From: aliceWallet, To: charlieWallet, Amount: 10, Fee: 1),
                (From: charlieWallet, To: bobWallet, Amount: 10, Fee: 1)
            };

            foreach (var item in transfers)
            {
                try
                {
                    var transaction = transactionService.CreateTransaction(item.From.Address, item.To.Address, item.Amount, item.Fee, item.From);
                    var (isValidTx, errorMessage) = blockChainService._mempool.AddTransaction(transaction, blockChainService.Chain);
                    if (isValidTx)
                    {
                        await p2pService.SendBroadcastAsync("Transaction", transaction);
                        Console.WriteLine($"Added ({item.From.Name} to {item.To.Name}): {item.Amount}");
                    }
                 
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error ({item.From.Name} to {item.To.Name}): {ex.Message}");
                }
            }
            break;
        case "13":
            //Console.WriteLine("Users balances:");
            //var totalBalance = 0m;
            //foreach (var w in wallets)
            //{
            //    var balance = balanceService.GetBalance(w.Address, blockChainService.Chain);
            //    Console.WriteLine($"  - {w.Name} ({w.Address}): {balance}");
            //    totalBalance += balance;
            //}
            //Console.WriteLine($"Total Balance: {totalBalance}");
            //var totalFees = blockChainService.Chain.SelectMany(block => block.Transactions).Sum(tx => tx.Fee);
            //Console.WriteLine($"Total Fees: {totalFees}");
            var totalMinedCoins = blockChainService.Chain.Select(block => block.Transactions.Where(tx => tx.IsCoinbase).Sum(tx => (tx.Amount - tx.Fee))).Sum();
            Console.WriteLine($"Total Mined Coins: {totalMinedCoins}");
            //hw:
            //Console.WriteLine("Audit before changing Amount:");
            //blockChainService.AuditBlockchain(wallets);

            //var block = blockChainService.Chain.FirstOrDefault(b => b.Index > 0 && b.Transactions.Any(t => !t.IsCoinbase));
            //if (block != null)
            //{
            //    var tx = block.Transactions.First(t => !t.IsCoinbase);
            //    tx.Amount += 100m;
            //    Console.WriteLine($"\nChanged Amount in Block #{block.Index}, Transaction {tx.Id} to {tx.Amount}");
            //}

            //Console.WriteLine("Audit after changing Amount:");
            //blockChainService.AuditBlockchain(wallets);
            break;
        case "14":
            var target = blockChainService.Chain
                .FirstOrDefault(b => b.Index > 0 && b.Transactions.Any(t => !t.IsCoinbase));

            if (target == null)
            {
                Console.WriteLine("Add a transaction and mine a block first.");
                break;
            }

            var targetTx = target.Transactions.First(t => !t.IsCoinbase);

            bool beforeChange = blockChainService.VerifyTransactionInChain(targetTx.Id);
            Console.WriteLine($"Tx '{targetTx.Id}' in Block #{target.Index} before change: {beforeChange}");

            targetTx.Amount += 10m;
            Console.WriteLine($"Changed Amount -> {targetTx.Amount}");

            bool afterChange = blockChainService.VerifyTransactionInChain(targetTx.Id);
            Console.WriteLine($"Tx '{targetTx.Id}' in Block #{target.Index} after change: {afterChange}");
            break;
        case "15":
            await p2pService.SyncChainAsync();
            break;
        case "0":
            return;
        default:
            Console.WriteLine("Invalid option.");
            break;
    }

    Console.WriteLine("\nPress any key to continue...");
    Console.ReadKey();
}