using System.Text.Json;
using System.Text.RegularExpressions;

namespace HardwareStore.VoiceAI.Helpers
{
    public static class InputValidationHelper
    {
        private const int MAX_SEARCH_TERM_LENGTH = 200;
        private const int MAX_STRING_LENGTH = 500;

        /// <summary>
        /// Validates and sanitizes a search term
        /// </summary>
        public static ValidationResult ValidateSearchTerm(string? searchTerm)
        {
            if (string.IsNullOrWhiteSpace(searchTerm))
            {
                return ValidationResult.Fail("Search term cannot be empty");
            }

            if (searchTerm.Length > MAX_SEARCH_TERM_LENGTH)
            {
                return ValidationResult.Fail($"Search term cannot exceed {MAX_SEARCH_TERM_LENGTH} characters");
            }

            // Sanitize: Remove potentially dangerous characters
            var sanitized = SanitizeInput(searchTerm);

            return ValidationResult.Success(sanitized);
        }

        /// <summary>
        /// Validates a product SKU
        /// </summary>
        public static ValidationResult ValidateSku(string? sku)
        {
            if (string.IsNullOrWhiteSpace(sku))
            {
                return ValidationResult.Fail("SKU cannot be empty");
            }

            // SKUs should be alphanumeric with optional hyphens/underscores
            if (!Regex.IsMatch(sku, @"^[a-zA-Z0-9_-]+$"))
            {
                return ValidationResult.Fail("SKU contains invalid characters");
            }

            if (sku.Length > 50)
            {
                return ValidationResult.Fail("SKU is too long");
            }

            return ValidationResult.Success(sku);
        }

        /// <summary>
        /// Validates JSON string
        /// </summary>
        public static ValidationResult ValidateJson(string? json)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                return ValidationResult.Fail("JSON cannot be empty");
            }

            try
            {
                JsonDocument.Parse(json);
                return ValidationResult.Success(json);
            }
            catch (JsonException)
            {
                return ValidationResult.Fail("Invalid JSON format");
            }
        }

        /// <summary>
        /// Validates a function name (for function call processor)
        /// </summary>
        public static ValidationResult ValidateFunctionName(string? functionName)
        {
            if (string.IsNullOrWhiteSpace(functionName))
            {
                return ValidationResult.Fail("Function name cannot be empty");
            }

            // Function names should be snake_case alphanumeric
            if (!Regex.IsMatch(functionName, @"^[a-z][a-z0-9_]*$"))
            {
                return ValidationResult.Fail("Function name contains invalid characters");
            }

            if (functionName.Length > 100)
            {
                return ValidationResult.Fail("Function name is too long");
            }

            return ValidationResult.Success(functionName);
        }

        /// <summary>
        /// Validates a category name
        /// </summary>
        public static ValidationResult ValidateCategory(string? category)
        {
            if (string.IsNullOrWhiteSpace(category))
            {
                return ValidationResult.Fail("Category cannot be empty");
            }

            if (category.Length > 100)
            {
                return ValidationResult.Fail("Category name is too long");
            }

            var sanitized = SanitizeInput(category);
            return ValidationResult.Success(sanitized);
        }

        /// <summary>
        /// Validates a generic string input
        /// </summary>
        public static ValidationResult ValidateString(string? input, string fieldName, int maxLength = MAX_STRING_LENGTH, bool required = true)
        {
            if (string.IsNullOrWhiteSpace(input))
            {
                return required
                    ? ValidationResult.Fail($"{fieldName} cannot be empty")
                    : ValidationResult.Success(string.Empty);
            }

            if (input.Length > maxLength)
            {
                return ValidationResult.Fail($"{fieldName} cannot exceed {maxLength} characters");
            }

            var sanitized = SanitizeInput(input);
            return ValidationResult.Success(sanitized);
        }

        /// <summary>
        /// Validates a numeric range
        /// </summary>
        public static ValidationResult<int> ValidateIntegerRange(int value, int min, int max, string fieldName)
        {
            if (value < min || value > max)
            {
                return ValidationResult<int>.Fail($"{fieldName} must be between {min} and {max}");
            }

            return ValidationResult<int>.Success(value);
        }

        /// <summary>
        /// Validates a decimal range
        /// </summary>
        public static ValidationResult<decimal> ValidateDecimalRange(decimal value, decimal min, decimal max, string fieldName)
        {
            if (value < min || value > max)
            {
                return ValidationResult<decimal>.Fail($"{fieldName} must be between {min} and {max}");
            }

            return ValidationResult<decimal>.Success(value);
        }

        /// <summary>
        /// Sanitizes input by removing potentially dangerous characters
        /// </summary>
        private static string SanitizeInput(string input)
        {
            if (string.IsNullOrEmpty(input))
                return input;

            // Remove control characters except newline, carriage return, and tab
            var sanitized = Regex.Replace(input, @"[\x00-\x08\x0B\x0C\x0E-\x1F\x7F]", string.Empty);

            // Remove any potential SQL injection patterns (though we're using NoSQL)
            sanitized = Regex.Replace(sanitized, @"[';\""|<>]", string.Empty);

            return sanitized.Trim();
        }

        /// <summary>
        /// Validates environment variable configuration
        /// </summary>
        public static ValidationResult ValidateRequiredEnvironmentVariable(string? value, string variableName)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return ValidationResult.Fail($"Required environment variable '{variableName}' is not set or is empty");
            }

            return ValidationResult.Success(value);
        }

        /// <summary>
        /// Validates a connection string format
        /// </summary>
        public static ValidationResult ValidateConnectionString(string? connectionString, string name)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                return ValidationResult.Fail($"{name} connection string cannot be empty");
            }

            // Basic connection string validation (contains key-value pairs)
            if (!connectionString.Contains('=') || !connectionString.Contains(';'))
            {
                return ValidationResult.Fail($"{name} connection string format is invalid");
            }

            return ValidationResult.Success(connectionString);
        }

        /// <summary>
        /// Validates a URL format
        /// </summary>
        public static ValidationResult ValidateUrl(string? url, string name, bool requireHttps = true)
        {
            if (string.IsNullOrWhiteSpace(url))
            {
                return ValidationResult.Fail($"{name} URL cannot be empty");
            }

            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                return ValidationResult.Fail($"{name} is not a valid URL");
            }

            if (requireHttps && uri.Scheme != "https" && uri.Scheme != "wss")
            {
                return ValidationResult.Fail($"{name} must use HTTPS or WSS protocol");
            }

            return ValidationResult.Success(url);
        }
    }

    /// <summary>
    /// Represents the result of a validation operation
    /// </summary>
    public class ValidationResult
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public string? SanitizedValue { get; set; }

        public static ValidationResult Success(string sanitizedValue)
        {
            return new ValidationResult
            {
                IsValid = true,
                SanitizedValue = sanitizedValue
            };
        }

        public static ValidationResult Fail(string errorMessage)
        {
            return new ValidationResult
            {
                IsValid = false,
                ErrorMessage = errorMessage
            };
        }
    }

    /// <summary>
    /// Generic validation result with typed value
    /// </summary>
    public class ValidationResult<T>
    {
        public bool IsValid { get; set; }
        public string? ErrorMessage { get; set; }
        public T? Value { get; set; }

        public static ValidationResult<T> Success(T value)
        {
            return new ValidationResult<T>
            {
                IsValid = true,
                Value = value
            };
        }

        public static ValidationResult<T> Fail(string errorMessage)
        {
            return new ValidationResult<T>
            {
                IsValid = false,
                ErrorMessage = errorMessage
            };
        }
    }
}
