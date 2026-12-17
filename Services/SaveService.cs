using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using MyBlockChain.Models;

namespace MyBlockChain.Services
{
    public class SaveService
    {
        private readonly string _folder;

        public SaveService(int port)
        {
            _folder = $"data_{port}";
            Directory.CreateDirectory(_folder);
        }

        private class WalletData
        {
            public string Name { get; set; } = "";
            public string Address { get; set; } = "";
            public byte[] PublicKey { get; set; } = Array.Empty<byte>();
        }

        private class PeerData
        {
            public string Ip { get; set; } = "";
            public string Port { get; set; } = "";
        }

        public void SaveChain(List<Block> chain)
        {
            try
            {
                var json = JsonSerializer.Serialize(chain);
                File.WriteAllText(Path.Combine(_folder, "chain.json"), json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Save chain error: {ex.Message}");
            }
        }

        public void SaveMempool(List<Transaction> pending)
        {
            try
            {
                var json = JsonSerializer.Serialize(pending);
                File.WriteAllText(Path.Combine(_folder, "mempool.json"), json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Save mempool error: {ex.Message}");
            }
        }


        public void SaveWallets(List<Wallet> wallets)
        {
            try
            {
                var list = wallets.Select(w => new WalletData
                {
                    Name = w.Name,
                    Address = w.Address,
                    PublicKey = w.PublicKey
                }).ToList();

                var json = JsonSerializer.Serialize(list);
                File.WriteAllText(Path.Combine(_folder, "wallets.json"), json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Save wallets error: {ex.Message}");
            }
        }

        public void SaveCurrentWallet(Wallet? wallet)
        {
            try
            {
                if (wallet == null) return;
                var data = new WalletData
                {
                    Name = wallet.Name,
                    Address = wallet.Address,
                    PublicKey = wallet.PublicKey
                };
                var json = JsonSerializer.Serialize(data);
                File.WriteAllText(Path.Combine(_folder, "current_wallet.json"), json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Save current wallet error: {ex.Message}");
            }
        }

        public void SavePeers(List<(string ip, string port)> peers)
        {
            try
            {
                var list = peers.Select(p => new PeerData { Ip = p.ip, Port = p.port }).ToList();
                var json = JsonSerializer.Serialize(list);
                File.WriteAllText(Path.Combine(_folder, "peers.json"), json);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Save peers error: {ex.Message}");
            }
        }

        public void SaveAll(BlockChain chainService, List<Wallet> wallets, Wallet? currentWallet, List<(string ip, string port)> peers)
        {
            SaveChain(chainService.Chain);
            SaveMempool(chainService._mempool.Pending.ToList());
            SaveWallets(wallets);
            SaveCurrentWallet(currentWallet);
            SavePeers(peers);
        }

        private void LoadChain(BlockChain chainService)
        {
            var path = Path.Combine(_folder, "chain.json");
            if (!File.Exists(path)) return;

            try
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<List<Block>>(json);
                if (loaded == null || loaded.Count == 0) return;

                var oldChain = chainService.Chain;
                chainService.Chain = loaded;
                if (!chainService.IsChainValid())
                {
                    Console.WriteLine("Saved chain is invalid. Old chain kept.");
                    chainService.Chain = oldChain;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Load chain error: {ex.Message}");
            }
        }

        private void LoadMempool(BlockChain chainService, TransactionService txService)
        {
            var path = Path.Combine(_folder, "mempool.json");
            if (!File.Exists(path)) return;

            try
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<List<Transaction>>(json);
                if (loaded == null) return;

                var existingPending = chainService._mempool.Pending.ToList();
                if (existingPending.Count > 0)
                {
                    chainService._mempool.RemoveTransaction(existingPending);
                }

                var chainTxIds = chainService.Chain
                    .SelectMany(b => b.Transactions)
                    .Select(t => t.Id)
                    .ToHashSet();

                foreach (var tx in loaded)
                {
                    if (tx == null || chainTxIds.Contains(tx.Id)) continue;
                    chainService._mempool.AddTransaction(tx, chainService.Chain);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Load mempool error: {ex.Message}");
            }
        }

        private void LoadWallets(List<Wallet> wallets, ref Wallet? currentWallet)
        {
            var existingByAddress = wallets.ToDictionary(w => w.Address, w => w);
            var walletsPath = Path.Combine(_folder, "wallets.json");
            if (File.Exists(walletsPath))
            {
                try
                {
                    var json = File.ReadAllText(walletsPath);
                    var loaded = JsonSerializer.Deserialize<List<WalletData>>(json);
                    if (loaded != null && loaded.Count > 0)
                    {
                        wallets.Clear();
                        foreach (var item in loaded)
                        {
                            if (existingByAddress.TryGetValue(item.Address, out var knownWallet))
                            {
                                wallets.Add(knownWallet);
                            }
                            else
                            {
                                wallets.Add(new Wallet(item.Name, item.Address, item.PublicKey, Array.Empty<byte>()));
                            }
                        }
                        currentWallet = wallets.FirstOrDefault();
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Load wallets error: {ex.Message}");
                }
            }

            var activePath = Path.Combine(_folder, "current_wallet.json");
            if (File.Exists(activePath))
            {
                try
                {
                    var json = File.ReadAllText(activePath);
                    var loadedActive = JsonSerializer.Deserialize<WalletData>(json);
                    if (loadedActive != null && !string.IsNullOrEmpty(loadedActive.Address))
                    {
                        var found = wallets.FirstOrDefault(w => w.Address == loadedActive.Address);
                        if (found != null)
                        {
                            currentWallet = found;
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Load current wallet error: {ex.Message}");
                }
            }
        }

        private void LoadPeers(List<(string ip, string port)> peers)
        {
            var path = Path.Combine(_folder, "peers.json");
            if (!File.Exists(path)) return;

            try
            {
                var json = File.ReadAllText(path);
                var loaded = JsonSerializer.Deserialize<List<PeerData>>(json);
                if (loaded == null) return;

                foreach (var p in loaded)
                {
                    if (!string.IsNullOrWhiteSpace(p.Ip) && !string.IsNullOrWhiteSpace(p.Port))
                    {
                        var item = (p.Ip, p.Port);
                        if (!peers.Contains(item))
                        {
                            peers.Add(item);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Load peers error: {ex.Message}");
            }
        }

        public void LoadAll(
            BlockChain chainService, TransactionService txService, List<Wallet> wallets, ref Wallet? currentWallet, List<(string ip, string port)> peers)
        {
            LoadChain(chainService);
            LoadWallets(wallets, ref currentWallet);
            LoadPeers(peers);
            LoadMempool(chainService, txService);
        }
    }
}
