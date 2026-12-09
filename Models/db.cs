namespace PersonalManagement.Models
{
    // Bound from the "MongoDb" section of appsettings.json
    public class db
    {
        public string ConnectionString { get; set; } = "mongodb://localhost:27017";
        public string DatabaseName { get; set; } = "PersonalManagement";
    }
}