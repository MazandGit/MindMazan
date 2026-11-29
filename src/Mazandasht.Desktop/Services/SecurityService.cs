using System;
using System.Security.Cryptography;

namespace Mazandasht.Desktop.Services
{
    public static class SecurityService
    {
        public const int DefaultIterations = 180000;
        public static byte[] NewSalt()
        {
            var salt = new byte[16];
            using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(salt);
            return salt;
        }

        public static byte[] HashPassword(string password, byte[] salt, int iterations)
        {
            if (string.IsNullOrWhiteSpace(password)) throw new ArgumentException("گذرواژه الزامی است.");
            using (var derive = new Rfc2898DeriveBytes(password, salt, iterations))
                return derive.GetBytes(32);
        }

        public static bool VerifyPassword(string password, byte[] salt, byte[] expectedHash, int iterations)
        {
            if (string.IsNullOrEmpty(password) || salt == null || expectedHash == null) return false;
            var actual = HashPassword(password, salt, iterations);
            if (actual.Length != expectedHash.Length) return false;
            int diff = 0;
            for (int i = 0; i < actual.Length; i++) diff |= actual[i] ^ expectedHash[i];
            return diff == 0;
        }
    }
}
