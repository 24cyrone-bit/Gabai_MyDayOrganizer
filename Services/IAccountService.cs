using PersonalManagement.Models;

namespace PersonalManagement.Services
{
    public interface IAccountService
    {
        bool Create(string username, string password);
        User? VerifyCredentials(string username, string password);
    }
}
