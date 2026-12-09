using Microsoft.AspNetCore.Identity;
using PersonalManagement.Models;

namespace PersonalManagement.Services
{
    public class AccountService(PersonalManagementDbContext context) : IAccountService
    {
        private const string HashPrefix = "hash:v1:";
        private readonly PasswordHasher<User> _hasher = new();

        public bool Create(string username, string password)
        {
            var name = username.Trim();
            if (name.Equals(DemoClock.Username, StringComparison.OrdinalIgnoreCase) || context.Users.Any(user => user.Username == name))
                return false;

            var account = new User { Username = name };
            account.Password = HashPrefix + _hasher.HashPassword(account, password);
            context.Users.Add(account);
            context.SaveChanges();
            return true;
        }

        public User? VerifyCredentials(string username, string password)
        {
            var name = username.Trim();
            var account = context.Users.FirstOrDefault(user => user.Username == name);
            if (account is null)
                return null;

            if (account.Password.StartsWith(HashPrefix, StringComparison.Ordinal))
            {
                var hash = account.Password[HashPrefix.Length..];
                var result = _hasher.VerifyHashedPassword(account, hash, password);
                if (result == PasswordVerificationResult.Failed)
                    return null;

                if (result == PasswordVerificationResult.Success)
                    return account;
            }
            else if (!string.Equals(account.Password, password, StringComparison.Ordinal))
            {
                return null;
            }

            account.Password = HashPrefix + _hasher.HashPassword(account, password);
            context.SaveChanges();
            return account;
        }
    }
}
