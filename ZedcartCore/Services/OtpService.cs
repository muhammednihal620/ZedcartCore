using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
using Microsoft.EntityFrameworkCore;
using ZedcartCore.Data;
using ZedcartCore.Models;

namespace ZedcartCore.Services
{
    public class OtpService
    {
        private readonly AppDbContext _context;
        private readonly EmailService _emailService;
        private readonly ILogger<OtpService> _logger;
        private readonly byte[] _secretKey;

        public const string RegistrationPurpose = "Registration";
        public const string AdminLoginPurpose = "AdminLogin";

        public const int ExpiryMinutes = 5;
        public const int MaxFailedAttempts = 5;
        public const int ResendCooldownSeconds = 60;
        public const int MaxOtpPerHour = 5;

        public OtpService(
            AppDbContext context,
            EmailService emailService,
            IConfiguration configuration,
            ILogger<OtpService> logger)
        {
            _context = context;
            _emailService = emailService;
            _logger = logger;

            string? secretKey =
                configuration["OtpSettings:SecretKey"];

            if (string.IsNullOrWhiteSpace(secretKey))
            {
                throw new InvalidOperationException(
                    "OTP Secret Key is missing.");
            }

            _secretKey = Convert.FromBase64String(secretKey);

            if (_secretKey.Length < 32)
            {
                throw new InvalidOperationException(
                    "OTP Secret Key must be at least 32 bytes.");
            }
        }

        // Generate secure 6-digit OTP
        private static string GenerateOtp()
        {
            return RandomNumberGenerator
                .GetInt32(0, 1000000)
                .ToString("D6", CultureInfo.InvariantCulture);
        }

        // Generate HMAC-SHA256 hash
        private string HashOtp(
            string userId,
            string email,
            string purpose,
            DateTime createdAt,
            string otp)
        {
            string data =
                $"{userId}|{email}|{purpose}|" +
                $"{createdAt.Ticks}|{otp}";

            byte[] dataBytes =
                Encoding.UTF8.GetBytes(data);

            byte[] hashBytes =
                HMACSHA256.HashData(
                    _secretKey,
                    dataBytes);

            return Convert.ToHexString(hashBytes);
        }

        // Generate, store and send OTP
        public async Task<(bool Success, string Message)>
            GenerateAndSendOtpAsync(
                string userId,
                string email,
                string purpose)
        {
            if (string.IsNullOrWhiteSpace(userId) ||
                string.IsNullOrWhiteSpace(email))
            {
                return (false, "Invalid user details.");
            }

            if (purpose != RegistrationPurpose &&
                purpose != AdminLoginPurpose)
            {
                return (false, "Invalid OTP purpose.");
            }

            EmailOtp otpRecord;

            string otp = GenerateOtp();

            try
            {
                await using var transaction =
                    await _context.Database
                        .BeginTransactionAsync(
                            IsolationLevel.Serializable);

                DateTime now = DateTime.UtcNow;

                // Verify user and email
                var user = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        u => u.Id == userId);

                if (user == null ||
                    !string.Equals(
                        user.Email,
                        email,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return (false, "Invalid user details.");
                }

                email = user.Email!;

                // Find latest OTP
                var latestOtp = await _context.EmailOtps
                    .Where(o =>
                        o.UserId == userId &&
                        o.Purpose == purpose)
                    .OrderByDescending(o => o.CreatedAt)
                    .ThenByDescending(o => o.EmailOtpId)
                    .FirstOrDefaultAsync();

                // Check resend cooldown
                if (latestOtp != null)
                {
                    double elapsedSeconds =
                        (now - latestOtp.CreatedAt)
                        .TotalSeconds;

                    if (elapsedSeconds <
                        ResendCooldownSeconds)
                    {
                        int remainingSeconds =
                            (int)Math.Ceiling(
                                ResendCooldownSeconds -
                                elapsedSeconds);

                        return (
                            false,
                            $"Please wait {remainingSeconds} " +
                            "seconds before requesting another OTP.");
                    }
                }

                // Maximum 5 requests per hour
                DateTime oneHourAgo = now.AddHours(-1);

                int recentOtpCount =
                    await _context.EmailOtps
                        .CountAsync(o =>
                            o.UserId == userId &&
                            o.Purpose == purpose &&
                            o.CreatedAt >= oneHourAgo);

                if (recentOtpCount >= MaxOtpPerHour)
                {
                    return (
                        false,
                        "OTP request limit reached. " +
                        "Please try again later.");
                }

                // Revoke previous unused OTPs
                var oldOtps = await _context.EmailOtps
                    .Where(o =>
                        o.UserId == userId &&
                        o.Purpose == purpose &&
                        !o.IsUsed &&
                        !o.IsRevoked)
                    .ToListAsync();

                foreach (var oldOtp in oldOtps)
                {
                    oldOtp.IsRevoked = true;
                }

                // Create new OTP record
                otpRecord = new EmailOtp
                {
                    UserId = userId,

                    Email = email,

                    Purpose = purpose,

                    OtpHash = HashOtp(
                        userId,
                        email,
                        purpose,
                        now,
                        otp),

                    CreatedAt = now,

                    ExpiresAt =
                        now.AddMinutes(ExpiryMinutes),

                    FailedAttempts = 0,

                    IsUsed = false,

                    IsRevoked = false
                };

                _context.EmailOtps.Add(otpRecord);

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    "OTP storage failed. Error type: {ErrorType}",
                    ex.GetType().Name);

                return (
                    false,
                    "Unable to generate OTP. Please try again.");
            }

            // Send OTP through Brevo
            bool emailSent;

            try
            {
                emailSent =
                    await _emailService.SendOtpAsync(
                        email,
                        otp);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    "OTP email failed. Error type: {ErrorType}",
                    ex.GetType().Name);

                emailSent = false;
            }

            // Revoke OTP if email sending fails
            if (!emailSent)
            {
                try
                {
                    await _context.EmailOtps
                        .Where(o =>
                            o.EmailOtpId ==
                                otpRecord.EmailOtpId &&
                            !o.IsUsed)
                        .ExecuteUpdateAsync(setters =>
                            setters.SetProperty(
                                o => o.IsRevoked,
                                true));
                }
                catch (Exception ex)
                {
                    _logger.LogError(
                        "OTP revocation failed. " +
                        "Error type: {ErrorType}",
                        ex.GetType().Name);
                }

                return (
                    false,
                    "Unable to send OTP email. Please try again.");
            }

            return (
                true,
                "OTP sent successfully. Check your email.");
        }

        // ========================================
        // NEW: VERIFY OTP
        // ========================================

        public async Task<(bool Success, string Message)>
            VerifyOtpAsync(
                string userId,
                string email,
                string purpose,
                string otp)
        {
            // Validate user details
            if (string.IsNullOrWhiteSpace(userId) ||
                string.IsNullOrWhiteSpace(email))
            {
                return (false, "Invalid user details.");
            }

            // Validate OTP purpose
            if (purpose != RegistrationPurpose &&
                purpose != AdminLoginPurpose)
            {
                return (false, "Invalid OTP purpose.");
            }

            // Validate OTP format
            if (string.IsNullOrWhiteSpace(otp) ||
                otp.Length != 6 ||
                otp.Any(c => c < '0' || c > '9'))
            {
                return (
                    false,
                    "Please enter a valid 6-digit OTP.");
            }

            try
            {
                await using var transaction =
                    await _context.Database
                        .BeginTransactionAsync(
                            IsolationLevel.Serializable);

                // Verify current user details
                var user = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(
                        u => u.Id == userId);

                if (user == null ||
                    !string.Equals(
                        user.Email,
                        email,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return (false, "Invalid user details.");
                }

                // Find latest OTP record
                var otpRecord = await _context.EmailOtps
                    .Where(o =>
                        o.UserId == userId &&
                        o.Purpose == purpose)
                    .OrderByDescending(o => o.CreatedAt)
                    .ThenByDescending(o => o.EmailOtpId)
                    .FirstOrDefaultAsync();

                if (otpRecord == null)
                {
                    return (
                        false,
                        "OTP not found. Please request a new OTP.");
                }

                // Check OTP email
                if (!string.Equals(
                    otpRecord.Email,
                    user.Email,
                    StringComparison.OrdinalIgnoreCase))
                {
                    return (
                        false,
                        "Invalid OTP request. Request a new OTP.");
                }

                // Check whether OTP is already used
                if (otpRecord.IsUsed)
                {
                    return (
                        false,
                        "This OTP has already been used.");
                }

                // Check maximum failed attempts
                if (otpRecord.FailedAttempts >=
                    MaxFailedAttempts)
                {
                    return (
                        false,
                        "Maximum OTP attempts reached. " +
                        "Please request a new OTP.");
                }

                // Check revoked OTP
                if (otpRecord.IsRevoked)
                {
                    return (
                        false,
                        "This OTP is no longer valid. " +
                        "Please request a new OTP.");
                }

                // Check OTP expiry
                DateTime now = DateTime.UtcNow;

                if (now >= otpRecord.ExpiresAt)
                {
                    otpRecord.IsRevoked = true;

                    await _context.SaveChangesAsync();

                    await transaction.CommitAsync();

                    return (
                        false,
                        "OTP expired. Please request a new OTP.");
                }

                // Generate hash of entered OTP
                string enteredOtpHash = HashOtp(
                    otpRecord.UserId,
                    otpRecord.Email,
                    otpRecord.Purpose,
                    otpRecord.CreatedAt,
                    otp);

                // Convert both hashes to bytes
                byte[] storedHashBytes =
                    Convert.FromHexString(
                        otpRecord.OtpHash);

                byte[] enteredHashBytes =
                    Convert.FromHexString(
                        enteredOtpHash);

                // Secure hash comparison
                bool isValid =
                    CryptographicOperations.FixedTimeEquals(
                        storedHashBytes,
                        enteredHashBytes);

                // Wrong OTP
                if (!isValid)
                {
                    otpRecord.FailedAttempts++;

                    int remainingAttempts =
                        MaxFailedAttempts -
                        otpRecord.FailedAttempts;

                    if (remainingAttempts <= 0)
                    {
                        otpRecord.IsRevoked = true;
                    }

                    await _context.SaveChangesAsync();

                    await transaction.CommitAsync();

                    if (remainingAttempts <= 0)
                    {
                        return (
                            false,
                            "Maximum OTP attempts reached. " +
                            "Please request a new OTP.");
                    }

                    return (
                        false,
                        $"Invalid OTP. {remainingAttempts} " +
                        "attempt(s) remaining.");
                }

                // Correct OTP
                otpRecord.IsUsed = true;

                otpRecord.UsedAt = DateTime.UtcNow;

                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return (
                    true,
                    "OTP verified successfully.");
            }
            catch (DbUpdateConcurrencyException)
            {
                _context.ChangeTracker.Clear();

                return (
                    false,
                    "OTP status has changed. Please try again.");
            }
            catch (Exception ex)
            {
                _context.ChangeTracker.Clear();

                _logger.LogError(
                    "OTP verification failed. " +
                    "Error type: {ErrorType}",
                    ex.GetType().Name);

                return (
                    false,
                    "Unable to verify OTP. Please try again.");
            }
        }

        // Calculate remaining resend cooldown from database
        public async Task<int> GetResendRemainingSecondsAsync(
            string userId,
            string purpose)
        {
            var latestOtp = await _context.EmailOtps
                .AsNoTracking()
                .Where(o => o.UserId == userId && o.Purpose == purpose)
                .OrderByDescending(o => o.CreatedAt)
                .ThenByDescending(o => o.EmailOtpId)
                .FirstOrDefaultAsync();

            if (latestOtp == null)
            {
                return 0;
            }

            double elapsedSeconds =
                (DateTime.UtcNow - latestOtp.CreatedAt).TotalSeconds;

            int remainingSeconds = (int)Math.Ceiling(
                ResendCooldownSeconds - elapsedSeconds);

            return Math.Clamp(remainingSeconds, 0, ResendCooldownSeconds);
        }
    }
}
