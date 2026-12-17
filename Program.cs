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
var saveService = new SaveService(port);
var p2pService = new P2pService(blockChainService, port);
p2pService.StartListening();
var peers = new List<(string ip, string port)>();
var peerItem = ("127.0.0.1", otherPort.ToString());
peers.Add(peerItem);
p2pService.AddPeer(peerItem.Item1, peerItem.Item2);

var bobWallet = walletService.CreateWallet("Bob");
var aliceWallet = walletService.CreateWallet("Alice");
var charlieWallet = walletService.CreateWallet("Charlie");
var wallets = new List<Wallet> { bobWallet, aliceWallet, charlieWallet };
Wallet? activeWallet = bobWallet;
saveService.LoadAll(blockChainService, transactionService, wallets, ref activeWallet, peers);

foreach (var p in peers)
{
    if (p.port != otherPort.ToString())
    {
        p2pService.AddPeer(p.ip, p.port);
    }
}
saveService.SavePeers(peers);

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
    Console.WriteLine("16. Select Active Wallet");
    Console.WriteLine("17. Save State");
    Console.WriteLine("18. Load State");
    Console.WriteLine("0. Exit");

    var enter = Console.ReadLine();
    switch (enter)
    {
        case "1":
            var senderForMine = activeWallet ?? bobWallet;
            var newBlock = await blockChainService.MineBlockParallelAsync(senderForMine.Address);
            Console.WriteLine($"New block mined: Index {newBlock.Index}, Hash {newBlock.Hash}");
            await p2pService.SendBroadcastAsync("Block", newBlock);
            Console.WriteLine($"Block broadcasted to peers.");
            saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
            break;
        case "2":
            Console.WriteLine("Enter wallet name:");
            var walletName = Console.ReadLine();
            var createdWallet = walletService.CreateWallet(walletName);
            wallets.Add(createdWallet);
            Console.WriteLine($"Wallet created: {createdWallet.Name}, Address: {createdWallet.Address}");
            saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
            break;
        case "3":
            try
            {
                if (activeWallet == null)
                {
                    Console.WriteLine("No active wallet selected.");
                    break;
                }

                Console.WriteLine("Enter recipient address:");
                var toAddress = Console.ReadLine()?.Trim() ?? "";

                Console.WriteLine("Enter amount:");
                if (!decimal.TryParse(Console.ReadLine(), out var amount) || amount <= 0)
                {
                    Console.WriteLine("Invalid amount.");
                    break;
                }

                Console.WriteLine("Enter fee:");
                if (!decimal.TryParse(Console.ReadLine(), out var fee) || fee < 0)
                {
                    Console.WriteLine("Invalid fee.");
                    break;
                }
                var confirmed = balanceService.GetBalance(activeWallet.Address, blockChainService.Chain);
                var reserved = balanceService.GetReservedBalance(activeWallet.Address, blockChainService._mempool.Pending);
                var available = confirmed - reserved;
                if (amount + fee > available)
                {
                    Console.WriteLine($"Insufficient available balance. Available: {available}, Required (amount + fee): {amount + fee}");
                    break;
                }
                var tx = transactionService.CreateTransaction(activeWallet.Address, toAddress, amount, fee, activeWallet);
                var (isAdded, error) = blockChainService._mempool.AddTransaction(tx, blockChainService.Chain);
                if (isAdded)
                {
                    await p2pService.SendBroadcastAsync("Transaction", tx);
                    Console.WriteLine($"Transaction {tx.Id} broadcasted to peers.");
                    saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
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
            var batchMiner = activeWallet?.Address ?? bobWallet.Address;
            for (int i = 0; i < 20; i++)
            {
                await blockChainService.MineBlockParallelAsync(batchMiner, 4);
            }
            saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
            break;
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
            Console.WriteLine($"Active wallet: {(activeWallet != null ? $"{activeWallet.Name} ({activeWallet.Address})" : "None")}");
            Console.WriteLine("Wallets:");
            foreach (var w in wallets)
            {
                var confirmed = balanceService.GetBalance(w.Address, blockChainService.Chain);
                var reserved = balanceService.GetReservedBalance(w.Address, blockChainService._mempool.Pending);
                var available = confirmed - reserved;
                var activeMark = (activeWallet != null && w.Address == activeWallet.Address) ? " (active)" : "";

                Console.WriteLine($"  - {w.Name}{activeMark}");
                Console.WriteLine($"    Address:   {w.Address}");
                Console.WriteLine($"    Confirmed: {confirmed}");
                Console.WriteLine($"    Reserved:  {reserved}");
                Console.WriteLine($"    Available: {available}");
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
            saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
            break;
        case "13":
            var totalMinedCoins = blockChainService.Chain.Select(block => block.Transactions.Where(tx => tx.IsCoinbase).Sum(tx => (tx.Amount - tx.Fee))).Sum();
            Console.WriteLine($"Total Mined Coins: {totalMinedCoins}");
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
            saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
            break;
        case "16":
            for (int i = 0; i < wallets.Count; i++)
            {
                Console.WriteLine($"{i + 1}. {wallets[i].Name} ({wallets[i].Address})");
            }
            Console.WriteLine("Choose wallet number:");
            if (int.TryParse(Console.ReadLine(), out var idx) && idx >= 1 && idx <= wallets.Count)
            {
                activeWallet = wallets[idx - 1];
                saveService.SaveCurrentWallet(activeWallet);
                Console.WriteLine($"Active wallet: {activeWallet.Name}");
            }
            else
            {
                Console.WriteLine("Invalid choice.");
            }
            break;
        case "17":
            saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
            Console.WriteLine("State saved.");
            break;
        case "18":
            saveService.LoadAll(blockChainService, transactionService, wallets, ref activeWallet, peers);
            Console.WriteLine("State reloaded.");
            break;
        case "0":
            saveService.SaveAll(blockChainService, wallets, activeWallet, peers);
            return;
        default:
            Console.WriteLine("Invalid option.");
            break;
    }

    Console.WriteLine("\nPress any key to continue...");
    Console.ReadKey();
}