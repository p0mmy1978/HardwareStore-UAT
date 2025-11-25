using Azure.Data.Tables;
using HardwareStore.VoiceAI.Models;
using System.Security.Cryptography;
using System.Text;

namespace HardwareStore.VoiceAI.Services.Auth
{
    public interface IUserAuthenticationService
    {
        Task<bool> ValidateCredentialsAsync(string username, string password);
        Task<UserAccount?> GetUserAsync(string username);
        Task<bool> CreateUserAsync(string username, string password, string role = "User");
        Task UpdateLastLoginAsync(string username);
        Task InitializeDefaultUsersAsync();
    }

    public class UserAuthenticationService : IUserAuthenticationService
    {
        private readonly TableClient _tableClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<UserAuthenticationService> _logger;

        public UserAuthenticationService(IConfiguration configuration, ILogger<UserAuthenticationService> logger)
        {
            _configuration = configuration;
            _logger = logger;

            var storageUri = configuration["StorageUri"];
            var accountName = configuration["StorageAccountName"];
            var accountKey = configuration["StorageAccountKey"];
            var tableName = configuration["UserAccountsTableName"] ?? "UserAccounts";

            if (string.IsNullOrEmpty(storageUri) || string.IsNullOrEmpty(accountName) || string.IsNullOrEmpty(accountKey))
            {
                throw new InvalidOperationException("Azure Storage configuration is missing for Authentication service");
            }

            var tableServiceClient = new TableServiceClient(new Uri(storageUri), new TableSharedKeyCredential(accountName, accountKey));
            _tableClient = tableServiceClient.GetTableClient(tableName);

            // Create table if it doesn't exist
            try
            {
                _tableClient.CreateIfNotExists();
                _logger.LogInformation($"UserAccounts table '{tableName}' ready");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to create UserAccounts table '{tableName}'");
                throw;
            }
        }

        public async Task<bool> ValidateCredentialsAsync(string username, string password)
        {
            try
            {
                // First check configuration for simple auth (fallback)
                var configUsername = _configuration["WebAuth:Username"];
                var configPassword = _configuration["WebAuth:Password"];

                if (!string.IsNullOrEmpty(configUsername) && !string.IsNullOrEmpty(configPassword))
                {
                    if (username == configUsername && password == configPassword)
                    {
                        _logger.LogInformation($"User '{username}' authenticated via configuration");
                        return true;
                    }
                }

                // Check Azure Table Storage
                var user = await GetUserAsync(username);
                if (user == null || !user.IsActive)
                {
                    _logger.LogWarning($"User '{username}' not found or inactive");
                    return false;
                }

                var passwordHash = HashPassword(password);
                var isValid = user.PasswordHash == passwordHash;

                if (isValid)
                {
                    _logger.LogInformation($"User '{username}' authenticated successfully");
                    await UpdateLastLoginAsync(username);
                }
                else
                {
                    _logger.LogWarning($"Invalid password for user '{username}'");
                }

                return isValid;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Error validating credentials for user '{username}'");
                return false;
            }
        }

        public async Task<UserAccount?> GetUserAsync(string username)
        {
            try
            {
                var response = await _tableClient.GetEntityAsync<UserAccountEntity>("User", username);
                return UserAccount.FromEntity(response.Value);
            }
            catch (Azure.RequestFailedException ex) when (ex.Status == 404)
            {
                return null;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to get user '{username}'");
                return null;
            }
        }

        public async Task<bool> CreateUserAsync(string username, string password, string role = "User")
        {
            try
            {
                var user = new UserAccount
                {
                    Username = username,
                    PasswordHash = HashPassword(password),
                    Role = role,
                    IsActive = true,
                    CreatedAt = DateTime.UtcNow
                };

                var entity = user.ToEntity();
                await _tableClient.AddEntityAsync(entity);
                _logger.LogInformation($"User '{username}' created with role '{role}'");
                return true;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, $"Failed to create user '{username}'");
                return false;
            }
        }

        public async Task UpdateLastLoginAsync(string username)
        {
            try
            {
                var user = await GetUserAsync(username);
                if (user != null)
                {
                    user.LastLoginAt = DateTime.UtcNow;
                    var entity = user.ToEntity();
                    await _tableClient.UpdateEntityAsync(entity, Azure.ETag.All, TableUpdateMode.Replace);
                    _logger.LogDebug($"Updated last login for user '{username}'");
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, $"Failed to update last login for user '{username}'");
            }
        }

        public async Task InitializeDefaultUsersAsync()
        {
            try
            {
                // Check if admin user exists
                var adminUser = await GetUserAsync("admin");
                if (adminUser == null)
                {
                    // Create default admin user with password from config or default
                    var defaultPassword = _configuration["WebAuth:DefaultAdminPassword"] ?? "admin123";
                    await CreateUserAsync("admin", defaultPassword, "Admin");
                    _logger.LogInformation("Default admin user created");
                }

                // Check configuration for additional users
                var configUsername = _configuration["WebAuth:Username"];
                var configPassword = _configuration["WebAuth:Password"];

                if (!string.IsNullOrEmpty(configUsername) && !string.IsNullOrEmpty(configPassword))
                {
                    var configUser = await GetUserAsync(configUsername);
                    if (configUser == null)
                    {
                        await CreateUserAsync(configUsername, configPassword, "Admin");
                        _logger.LogInformation($"User '{configUsername}' created from configuration");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to initialize default users");
            }
        }

        private static string HashPassword(string password)
        {
            using var sha256 = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(password);
            var hash = sha256.ComputeHash(bytes);
            return Convert.ToBase64String(hash);
        }
    }
}
