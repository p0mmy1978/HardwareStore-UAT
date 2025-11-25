using Azure;
using Azure.Data.Tables;

namespace HardwareStore.VoiceAI.Models
{
    /// <summary>
    /// User account entity for Azure Table Storage
    /// </summary>
    public class UserAccountEntity : ITableEntity
    {
        public string PartitionKey { get; set; } = "User";
        public string RowKey { get; set; } = string.Empty; // Username
        public DateTimeOffset? Timestamp { get; set; }
        public ETag ETag { get; set; }

        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "User"; // "Admin" or "User"
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }
    }

    /// <summary>
    /// User account model for application use
    /// </summary>
    public class UserAccount
    {
        public string Username { get; set; } = string.Empty;
        public string PasswordHash { get; set; } = string.Empty;
        public string Role { get; set; } = "User";
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; }
        public DateTime? LastLoginAt { get; set; }

        public UserAccountEntity ToEntity()
        {
            return new UserAccountEntity
            {
                PartitionKey = "User",
                RowKey = Username,
                Username = Username,
                PasswordHash = PasswordHash,
                Role = Role,
                IsActive = IsActive,
                CreatedAt = CreatedAt,
                LastLoginAt = LastLoginAt
            };
        }

        public static UserAccount FromEntity(UserAccountEntity entity)
        {
            return new UserAccount
            {
                Username = entity.Username,
                PasswordHash = entity.PasswordHash,
                Role = entity.Role,
                IsActive = entity.IsActive,
                CreatedAt = entity.CreatedAt,
                LastLoginAt = entity.LastLoginAt
            };
        }
    }
}
