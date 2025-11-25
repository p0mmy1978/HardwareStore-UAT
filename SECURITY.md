# Security Policy

## Reporting Security Vulnerabilities

If you discover a security vulnerability in this project, please report it responsibly:

1. **DO NOT** open a public GitHub issue
2. Email security concerns to the repository maintainer
3. Provide detailed information about the vulnerability
4. Allow reasonable time for a fix before public disclosure

## Secure Configuration

This application requires Azure service credentials. **NEVER commit sensitive information to version control.**

### Files That Should NEVER Be Committed

- `appsettings.json` - Contains production secrets
- `appsettings.Development.json` - Contains development secrets
- `appsettings.Production.json` - Contains production secrets
- `.env` files - Environment variables with secrets
- `*_keys.txt` - Any files containing API keys or credentials

These files are already listed in `.gitignore` and will be excluded from commits.

## Configuration Management Best Practices

### Local Development

Use one of these secure methods:

#### Option 1: User Secrets (Recommended for Local Dev)

```bash
# Initialize user secrets
dotnet user-secrets init

# Set individual secrets
dotnet user-secrets set "AcsConnectionString" "your-connection-string"
dotnet user-secrets set "AzureVoiceLiveApiKey" "your-api-key"
dotnet user-secrets set "StorageAccountKey" "your-storage-key"
```

User secrets are stored outside the project directory and never committed to git.

#### Option 2: appsettings.json (Not Recommended)

If you must use `appsettings.json` locally:
1. Copy `appsettings.example.json` to `appsettings.json`
2. Fill in your actual credentials
3. **VERIFY** it's in `.gitignore` before committing anything
4. Run `git status` to confirm it's not tracked

### Production Deployment

#### Option 1: Azure Key Vault (Recommended)

```csharp
// Add to Program.cs
var keyVaultEndpoint = new Uri(Environment.GetEnvironmentVariable("VaultUri"));
builder.Configuration.AddAzureKeyVault(keyVaultEndpoint, new DefaultAzureCredential());
```

Store all secrets in Azure Key Vault and reference them by name.

#### Option 2: App Service Configuration

Set secrets as Application Settings in Azure App Service:

```bash
az webapp config appsettings set \
  --name your-app-name \
  --resource-group your-rg \
  --settings \
    AcsConnectionString="..." \
    AzureVoiceLiveApiKey="..." \
    StorageAccountKey="..."
```

#### Option 3: Environment Variables

Set environment variables at the system level:

```bash
export AcsConnectionString="your-connection-string"
export AzureVoiceLiveApiKey="your-api-key"
# ... etc
```

## Security Checklist for Contributors

Before submitting a pull request:

- [ ] No secrets in code or config files
- [ ] No hardcoded API keys, passwords, or connection strings
- [ ] No commented-out credentials
- [ ] `appsettings.json` not committed (only `appsettings.example.json`)
- [ ] All new config values added to `appsettings.example.json` with placeholder values
- [ ] No personal information (emails, phone numbers) in commits
- [ ] Run `git log -p` to verify no secrets in commit history

## Azure Service Security

### Azure Communication Services

- Rotate access keys quarterly
- Use separate keys for development and production
- Monitor usage in Azure Portal for anomalies

### Azure AI Services (Voice Live)

- Protect API keys with same care as passwords
- Enable Azure Monitor alerts for unusual API usage
- Use managed identity when possible

### Azure Storage

- Use Managed Identity instead of storage keys when possible
- If using keys, rotate them regularly
- Use SAS tokens for blob access with short expiration times
- Enable Azure Storage Analytics logging

## Authentication Security

### Web Portal

- **Change default admin password immediately** after first deployment
- Use strong passwords (minimum 12 characters, mixed case, numbers, symbols)
- Current implementation uses SHA256 hashing - consider upgrading to bcrypt or Argon2 for production
- Enable HTTPS-only (already configured in production)
- Session cookies are HttpOnly and SameSite for CSRF protection

### Recommended: Implement Rate Limiting

Add rate limiting to prevent brute force attacks:

```csharp
// Consider adding to Program.cs
builder.Services.AddRateLimiter(options => { /* config */ });
```

## CORS Policy

For production, restrict CORS to specific domains:

```csharp
// In Program.cs, update CORS policy
builder.Services.AddCors(options =>
{
    options.AddPolicy("Production", policy =>
    {
        policy.WithOrigins("https://yourdomain.com")
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});
```

## Monitoring and Incident Response

### Enable Azure Application Insights

Monitor for:
- Failed authentication attempts
- Unusual API call patterns
- Geographic anomalies
- Error rate spikes

### Logging Security

- Application logs are stored in `./logs/` directory
- Logs do NOT contain sensitive data (connection strings, API keys)
- Review logs regularly via the `/Logs` portal endpoint
- Set up log retention policies to comply with data regulations

## Known Security Considerations

1. **Password Hashing**: Current implementation uses SHA256. For production, consider:
   - BCrypt (recommended)
   - Argon2 (most secure)
   - PBKDF2 (widely supported)

2. **Call Recordings**: Stored in Azure Blob Storage with SAS token access
   - SAS tokens expire after 1 hour
   - Recordings contain customer conversations - handle per privacy regulations
   - Consider encryption at rest for sensitive data

3. **CDR Data**: Call Detail Records contain phone numbers and conversation summaries
   - Implement data retention policies
   - Comply with GDPR/CCPA if applicable
   - Restrict access to authorized personnel only

## Security Update Policy

- Dependencies are managed via NuGet
- Check for security updates regularly: `dotnet list package --vulnerable`
- Update packages promptly when vulnerabilities are discovered
- Review release notes before updating major versions

## Compliance Considerations

If deploying in production with customer data:

- **GDPR**: Implement data deletion requests, consent management
- **CCPA**: Provide data access and deletion capabilities
- **PCI DSS**: If processing payments, follow PCI compliance requirements
- **HIPAA**: If handling health data, implement required safeguards
- **SOC 2**: Document security controls and monitoring

## Security Resources

- [Azure Security Best Practices](https://docs.microsoft.com/azure/security/fundamentals/best-practices-and-patterns)
- [OWASP Top 10](https://owasp.org/www-project-top-ten/)
- [.NET Security Guidelines](https://docs.microsoft.com/dotnet/standard/security/)
- [Azure Key Vault Documentation](https://docs.microsoft.com/azure/key-vault/)

## Contact

For security concerns or questions about this policy:
- Open a GitHub issue (for non-sensitive questions)
- Email: [Your security contact email]

---

**Last Updated**: 2025-11-25
**Policy Version**: 1.0
