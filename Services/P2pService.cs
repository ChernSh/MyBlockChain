using System;
using MyBlockChain.Models;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Text;
namespace MyBlockChain.Services
{
	public class P2pService
	{
		private readonly BlockChain _blockChain;
		private readonly TcpListener _listener;
        private readonly List<(string ip, string port)> _peers;

        public P2pService(BlockChain blockChain, int port)
		{
			_blockChain = blockChain;
			_listener = new TcpListener(IPAddress.Any, port);
            _peers = new List<(string ip, string port)>();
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
			while(true)
			{
				var client = await _listener.AcceptTcpClientAsync();
                var streamReader = new StreamReader(client.GetStream());
				var jsonData = await streamReader.ReadToEndAsync();
				if(jsonData != null && jsonData.Length > 0)
				{
					var message = JsonSerializer.Deserialize<NetworkMessage>(jsonData);
					if(message != null)
                    {
                         ProcessMessage(message);
                    }
				}
            }
		}

		public void StartListening()
        {
            _listener.Start();
            Task.Run(() => ListenAsync());
        }

        private void ProcessMessage(NetworkMessage networkMessage)
        {
            switch (networkMessage.Type)
            {
                case "Block":
                    HandleBlock(networkMessage.Data);
                    break;
                case "Transaction":
                    HandleTransaction(networkMessage.Data);
                    break; 
                default:
                    Console.WriteLine($"Unknown message type: {networkMessage.Type}");
                    break;
            }
        }

        private void HandleBlock(JsonElement jsonElement)
        {
            var block = jsonElement.Deserialize<Block>();
            if (block != null)
            {
                lock (_blockChain)
                {
                    _blockChain.TryAddBlock(block);
                }
            }
        }

        private void HandleTransaction(JsonElement jsonElement)
        {
            var tx = jsonElement.Deserialize<Transaction>();
            if (tx != null)
            {
                lock (_blockChain)
                {
                    var result = _blockChain._mempool.AddTransaction(tx, _blockChain.Chain);
                    if (result.isValid)
                    {
                        Console.WriteLine($"Transaction {tx.Id} received and added to mempool.");
                    }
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
                await client.ConnectAsync(ipAddress, port);
                using (var networkStream = client.GetStream())
                {
                    await networkStream.WriteAsync(bytesToSend, 0, bytesToSend.Length);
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
    }
}
