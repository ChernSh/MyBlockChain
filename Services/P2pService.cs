using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using MyBlockChain.Models;

namespace MyBlockChain.Services
{
    public class PeerInfo
    {
        public string Ip { get; set; } = "";
        public string Port { get; set; } = "";
    }

    public class P2pService
    {
        private readonly BlockChain _blockChain;
        private readonly TcpListener _listener;
        private readonly List<(string ip, string port)> _peers;
        private readonly SaveService? _saveService;
        private readonly string _selfIp;
        private readonly int _selfPort;
        private readonly HashSet<string> _seenBlocks = new HashSet<string>();
        private readonly HashSet<string> _seenTransactions = new HashSet<string>();

        public P2pService(BlockChain blockChain, int port, SaveService? saveService = null, string selfIp = "127.0.0.1")
        {
            _blockChain = blockChain;
            _selfPort = port;
            _selfIp = selfIp;
            _listener = new TcpListener(IPAddress.Any, port);
            _peers = new List<(string ip, string port)>();
            _saveService = saveService;
        }

        public IReadOnlyList<(string ip, string port)> Peers => _peers.AsReadOnly();

        private bool IsSelf(string ip, string port)
        {
            var normalIp = (ip == "localhost") ? "127.0.0.1" : ip.Trim();
            return port.Trim() == _selfPort.ToString() &&
                   (normalIp == _selfIp || normalIp == "127.0.0.1" || normalIp == "0.0.0.0");
        }

        public bool AddPeer(string ip, string port)
        {
            if (string.IsNullOrWhiteSpace(ip) || string.IsNullOrWhiteSpace(port))
                return false;

            var cleanIp = ip.Trim();
            var cleanPort = port.Trim();

            if (IsSelf(cleanIp, cleanPort))
                return false;

            if (_peers.Any(p => p.ip == cleanIp && p.port == cleanPort))
                return false;

            _peers.Add((cleanIp, cleanPort));
            _saveService?.SavePeers(_peers);
            return true;
        }

        public void LoadInitialPeers(IEnumerable<(string ip, string port)> peers)
        {
            foreach (var p in peers)
            {
                AddPeer(p.ip, p.port);
            }
        }

        public async Task SendBlockAsync(Block block, string ipAddress, int port)
        {
            using (var client = new TcpClient())
            {
                await client.ConnectAsync(ipAddress, port);
                using (var networkStream = client.GetStream())
                {
                    var blockData = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(block));
                    await networkStream.WriteAsync(blockData, 0, blockData.Length);
                }
            }
        }

        private async Task ListenAsync()
        {
            while (true)
            {
                using var client = await _listener.AcceptTcpClientAsync();
                var streamReader = new StreamReader(client.GetStream());
                var jsonData = await streamReader.ReadToEndAsync();
                if (jsonData != null && jsonData.Length > 0)
                {
                    var message = JsonSerializer.Deserialize<NetworkMessage>(jsonData);
                    if (message != null)
                    {
                        var res = ProcessMessage(message);
                        if (res != null)
                        {
                            var writer = new StreamWriter(client.GetStream());
                            await writer.WriteAsync(JsonSerializer.Serialize(res));
                            await writer.FlushAsync();
                        }
                    }
                }
            }
        }

        public void StartListening()
        {
            _listener.Start();
            Task.Run(() => ListenAsync());
        }

        private NetworkMessage? ProcessMessage(NetworkMessage networkMessage)
        {
            switch (networkMessage.Type)
            {
                case "Block":
                    HandleBlock(networkMessage.Data);
                    break;
                case "Transaction":
                    HandleTransaction(networkMessage.Data);
                    break;
                case "GET_CHAIN":
                    return new NetworkMessage()
                    {
                        Type = "CHAIN",
                        Data = JsonSerializer.SerializeToElement(_blockChain.Chain)
                    };
                case "CHAIN":
                    var newChain = networkMessage.Data.Deserialize<List<Block>>();
                    if (newChain != null)
                    {
                        bool replaced = false;
                        lock (_blockChain)
                        {
                            replaced = _blockChain.TryReplaceChain(newChain);
                            if (replaced)
                            {
                                foreach (var b in _blockChain.Chain)
                                    if (!string.IsNullOrEmpty(b.Hash)) _seenBlocks.Add(b.Hash);
                            }
                        }
                        if (replaced)
                        {
                            _saveService?.SaveChain(_blockChain.Chain);
                            _saveService?.SaveMempool(_blockChain._mempool.Pending.ToList());
                        }
                    }
                    break;
                case "GET_PEERS":
                    var peerList = _peers
                        .Where(p => !IsSelf(p.ip, p.port))
                        .Select(p => new PeerInfo { Ip = p.ip, Port = p.port })
                        .ToList();
                    peerList.Add(new PeerInfo { Ip = _selfIp, Port = _selfPort.ToString() });

                    return new NetworkMessage
                    {
                        Type = "PEERS",
                        Data = JsonSerializer.SerializeToElement(peerList)
                    };
                case "PEERS":
                    var receivedPeers = networkMessage.Data.Deserialize<List<PeerInfo>>();
                    if (receivedPeers != null)
                    {
                        bool anyAdded = false;
                        foreach (var p in receivedPeers)
                        {
                            if (AddPeer(p.Ip, p.Port))
                                anyAdded = true;
                        }
                        if (anyAdded)
                        {
                            _saveService?.SavePeers(_peers);
                        }
                    }
                    break;
                case "NEW_PEER":
                    var newPeer = networkMessage.Data.Deserialize<PeerInfo>();
                    if (newPeer != null && AddPeer(newPeer.Ip, newPeer.Port))
                    {
                        _saveService?.SavePeers(_peers);
                        Console.WriteLine($"Discovered new peer: {newPeer.Ip}:{newPeer.Port}");
                    }
                    break;
                case "GET_MEMPOOL":
                    return new NetworkMessage
                    {
                        Type = "MEMPOOL",
                        Data = JsonSerializer.SerializeToElement(_blockChain._mempool.Pending.ToList())
                    };
                case "MEMPOOL":
                    var pendingList = networkMessage.Data.Deserialize<List<Transaction>>();
                    if (pendingList != null)
                    {
                        bool anyAdded = false;
                        lock (_blockChain)
                        {
                            foreach (var tx in pendingList)
                            {
                                if (tx == null || _seenTransactions.Contains(tx.Id)) continue;
                                var res = _blockChain._mempool.AddTransaction(tx, _blockChain.Chain);
                                if (res.isValid)
                                {
                                    _seenTransactions.Add(tx.Id);
                                    anyAdded = true;
                                }
                            }
                        }
                        if (anyAdded)
                        {
                            _saveService?.SaveMempool(_blockChain._mempool.Pending.ToList());
                        }
                    }
                    break;
                case "GET_MERKLE_PROOF":
                    var reqTxId = networkMessage.Data.Deserialize<string>() ?? "";
                    var proofData = _blockChain.BuildMerkleProofForTransaction(reqTxId);
                    return new NetworkMessage
                    {
                        Type = "MERKLE_PROOF",
                        Data = JsonSerializer.SerializeToElement(proofData)
                    };
                case "MERKLE_PROOF":
                    var receivedProof = networkMessage.Data.Deserialize<MerkleProofData>();
                    if (receivedProof != null)
                    {
                        var check = _blockChain.VerifyRemoteMerkleProof(receivedProof);
                        Console.WriteLine($"[Merkle Proof for {receivedProof.TransactionId}] Status: {receivedProof.Status} | {check.message}");
                    }
                    break;
                default:
                    Console.WriteLine($"Unknown message type: {networkMessage.Type}");
                    break;
            }
            return null;
        }

        public async Task RequestMerkleProofAsync(string txId, string ip, int port)
        {
            await SendMessageAsync("GET_MERKLE_PROOF", txId, ip, port);
        }

        private void HandleBlock(JsonElement jsonElement)
        {
            var block = jsonElement.Deserialize<Block>();
            if (block == null || string.IsNullOrEmpty(block.Hash))
                return;
            bool shouldForward = false;
            lock (_blockChain)
            {
                if (_seenBlocks.Contains(block.Hash))
                    return;

                _seenBlocks.Add(block.Hash);
                if (_blockChain.TryAddBlock(block))
                {
                    shouldForward = true;
                }
            }
            if (shouldForward)
            {
                _saveService?.SaveChain(_blockChain.Chain);
                _saveService?.SaveMempool(_blockChain._mempool.Pending.ToList());
                _ = SendBroadcastAsync("Block", block);
            }
        }

        private void HandleTransaction(JsonElement jsonElement)
        {
            var tx = jsonElement.Deserialize<Transaction>();
            if (tx == null || string.IsNullOrEmpty(tx.Id))
                return;
            bool shouldForward = false;
            lock (_blockChain)
            {
                if (_seenTransactions.Contains(tx.Id))
                    return;
                _seenTransactions.Add(tx.Id);
                var result = _blockChain._mempool.AddTransaction(tx, _blockChain.Chain);
                if (result.isValid)
                {
                    shouldForward = true;
                    Console.WriteLine($"Transaction {tx.Id} received and added to mempool.");
                }
            }
            if (shouldForward)
            {
                _saveService?.SaveMempool(_blockChain._mempool.Pending.ToList());
                _ = SendBroadcastAsync("Transaction", tx);
            }
        }

        public async Task SendMessageAsync<T>(string type, T data, string ipAddress, int port)
        {
            if (IsSelf(ipAddress, port.ToString()))
                return;
            var message = new NetworkMessage
            {
                Type = type,
                Data = JsonSerializer.SerializeToElement(data)
            };

            var jsonData = JsonSerializer.Serialize(message);
            var bytesToSend = Encoding.UTF8.GetBytes(jsonData);
            using (var client = new TcpClient())
            {
                try
                {
                    await client.ConnectAsync(ipAddress, port);
                    var stream = client.GetStream();
                    await stream.WriteAsync(bytesToSend, 0, bytesToSend.Length);
                    client.Client.Shutdown(SocketShutdown.Send);
                    using (var networkReader = new StreamReader(stream))
                    {
                        var responseJson = await networkReader.ReadToEndAsync();
                        if (!string.IsNullOrEmpty(responseJson))
                        {
                            var responseMessage = JsonSerializer.Deserialize<NetworkMessage>(responseJson);
                            if (responseMessage != null)
                            {
                                ProcessMessage(responseMessage);
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Error sending message to {ipAddress}:{port} - {ex.Message}");
                }
            }
        }

        public async Task SendBroadcastAsync<T>(string type, T data)
        {
            foreach (var peer in _peers.ToList())
            {
                await SendMessageAsync(type, data, peer.ip, int.Parse(peer.port));
            }
        }

        public async Task DiscoverAndSyncAsync(string ip, int port)
        {
            if (port > 0 && !IsSelf(ip, port.ToString()))
            {
                AddPeer(ip, port.ToString());
                await SendMessageAsync("GET_PEERS", string.Empty, ip, port);
            }

            var selfInfo = new PeerInfo { Ip = _selfIp, Port = _selfPort.ToString() };
            await SendBroadcastAsync("NEW_PEER", selfInfo);

            await SyncChainAsync();
            await SyncMempoolAsync();
        }

        public async Task SyncChainAsync()
        {
            await SendBroadcastAsync("GET_CHAIN", string.Empty);
        }

        public async Task SyncMempoolAsync()
        {
            await SendBroadcastAsync("GET_MEMPOOL", string.Empty);
        }
    }
}
