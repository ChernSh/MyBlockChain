using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using MyBlockChain.Models;
namespace MyBlockChain.Services
{
    public class P2pService
    {
        private readonly BlockChain _blockChain;
        private readonly TcpListener _listener;
        private readonly List<(string ip, string port)> _peers;
        private readonly SaveService? _saveService;

        public P2pService(BlockChain blockChain, int port, SaveService? saveService = null)
        {
            _blockChain = blockChain;
            _listener = new TcpListener(IPAddress.Any, port);
            _peers = new List<(string ip, string port)>();
            _saveService = saveService;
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

        public void AddPeer(string ip, string port)
        {
            _peers.Add((ip, port));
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
                        }
                        if (replaced)
                        {
                            _saveService?.SaveChain(_blockChain.Chain);
                            _saveService?.SaveMempool(_blockChain._mempool.Pending.ToList());
                        }
                    }
                    break;
                default:
                    Console.WriteLine($"Unknown message type: {networkMessage.Type}");
                    break;
            }
            return null;
        }

        private void HandleBlock(JsonElement jsonElement)
        {
            var block = jsonElement.Deserialize<Block>();
            if (block != null)
            {
                bool added = false;
                lock (_blockChain)
                {
                    added = _blockChain.TryAddBlock(block);
                }
                if (added)
                {
                    _saveService?.SaveChain(_blockChain.Chain);
                }
            }
        }

        private void HandleTransaction(JsonElement jsonElement)
        {
            var tx = jsonElement.Deserialize<Transaction>();
            if (tx != null)
            {
                bool added = false;
                lock (_blockChain)
                {
                    var result = _blockChain._mempool.AddTransaction(tx, _blockChain.Chain);
                    if (result.isValid)
                    {
                        added = true;
                        Console.WriteLine($"Transaction {tx.Id} received and added to mempool.");
                    }
                }
                if (added)
                {
                    _saveService?.SaveMempool(_blockChain._mempool.Pending.ToList());
                }
            }
        }

        public async Task SendMessageAsync<T>(string type, T data, string ipAddress, int port)
        {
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
            foreach (var peer in _peers)
            {
                await SendMessageAsync(type, data, peer.ip, int.Parse(peer.port));
            }
        }

        public async Task SyncChainAsync()
        {
            await SendBroadcastAsync("GET_CHAIN", string.Empty);
        }
    }
}
