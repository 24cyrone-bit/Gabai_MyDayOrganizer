using MongoDB.Bson;
using MongoDB.EntityFrameworkCore;

namespace PersonalManagement.Models
{
    [Collection("users")]
    public class User
    {
        public ObjectId Id { get; set; }
        public string Username { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
    }
}
