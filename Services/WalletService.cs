using System;
using System.Security.Cryptography;
using MyBlockChain.Models;
namespace MyBlockChain.Services
{
	public class WalletService
	{
		public Wallet CreateWallet(string name)
        {
            using var ecdsa = ECDsa.Create();
            var privateKey = ecdsa.ExportECPrivateKey();
            var publicKey = ecdsa.ExportSubjectPublicKeyInfo();
            var address = GetAddress(publicKey);
            return new Wallet(name, address, publicKey, privateKey);
        }
        public string GetAddress(byte[] publicKey)
        {
            byte[] hash = SHA256.Create().ComputeHash(publicKey);
            return Convert.ToHexString(hash).ToLower()[..40];
        }

        public bool VerifySignature( byte[] data, byte[] signature, byte[] publicKey)
        {
            using var ecdsa = ECDsa.Create();
            ecdsa.ImportSubjectPublicKeyInfo(publicKey, out _);
            return ecdsa.VerifyData(data, signature, HashAlgorithmName.SHA256);
        }

        public static bool IsValidAddress(string address)
        {
            if (address.Length != 40)
                return false;
            foreach (char c in address)
            {
                if (!Uri.IsHexDigit(c))
                    return false;
            }
            return true;
        }
    }
}
