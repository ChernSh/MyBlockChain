using System;
using System.Text.Json;
namespace MyBlockChain.Models
{
    public class NetworkMessage
    {
        public string Type { get; set; }
        public JsonElement Data { get; set; }
    }
}