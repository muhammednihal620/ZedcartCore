
using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;

namespace ZedcartCore.Services
{
    public class EmailService
    {
        private readonly HttpClient _httpClient;
        private readonly IConfiguration _configuration;
        private readonly ILogger<EmailService> _logger;

        public EmailService(
            HttpClient httpClient,
            IConfiguration configuration,
            ILogger<EmailService> logger)
        {
            _httpClient = httpClient;
            _configuration = configuration;
            _logger = logger;
        }

        // ========================================
        // 1. SEND EMAIL
        // ========================================

        public async Task<bool> SendEmailAsync(
            string toEmail,
            string subject,
            string htmlContent)
        {
            // Read secure configuration

            string? apiKey =
                _configuration["BrevoSettings:ApiKey"];

            string? senderEmail =
                _configuration["BrevoSettings:SenderEmail"];

            string senderName =
                _configuration["BrevoSettings:SenderName"]
                ?? "ZEDCART";

            // Validate configuration

            if (string.IsNullOrWhiteSpace(apiKey) ||
                string.IsNullOrWhiteSpace(senderEmail))
            {
                _logger.LogError(
                    "Brevo email configuration is missing.");

                return false;
            }

            // Validate email addresses

            if (!IsValidEmail(senderEmail))
            {
                _logger.LogError(
                    "Invalid Brevo sender configuration.");

                return false;
            }

            if (!IsValidEmail(toEmail))
            {
                _logger.LogWarning(
                    "Invalid recipient email address.");

                return false;
            }

            // Validate email content

            if (string.IsNullOrWhiteSpace(subject) ||
                string.IsNullOrWhiteSpace(htmlContent))
            {
                _logger.LogWarning(
                    "Email subject or content is missing.");

                return false;
            }

            try
            {
                var emailData = new
                {
                    sender = new
                    {
                        name = senderName,
                        email = senderEmail
                    },

                    to = new[]
                    {
                        new
                        {
                            email = toEmail
                        }
                    },

                    subject = subject,

                    htmlContent = htmlContent
                };

                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    "https://api.brevo.com/v3/smtp/email");

                request.Headers.Add(
                    "api-key",
                    apiKey);

                request.Headers.Accept.ParseAdd(
                    "application/json");

                request.Content =
                    JsonContent.Create(emailData);

                // Send request to Brevo

                using var response =
                    await _httpClient.SendAsync(
                        request,
                        HttpCompletionOption.ResponseHeadersRead);

                if (response.IsSuccessStatusCode)
                {
                    _logger.LogInformation(
                        "Email accepted by Brevo.");

                    return true;
                }

                // Secure logging - status code only

                _logger.LogWarning(
                    "Brevo email request failed. HTTP status: {StatusCode}",
                    (int)response.StatusCode);

                return false;
            }

            // Handle request timeout

            catch (OperationCanceledException)
            {
                _logger.LogWarning(
                    "Brevo email request timed out or was cancelled.");

                return false;
            }

            // Handle network errors

            catch (HttpRequestException ex)
            {
                _logger.LogWarning(
                    "Brevo network request failed. Error type: {ErrorType}",
                    ex.GetType().Name);

                return false;
            }

            // Handle unexpected errors

            catch (Exception ex)
            {
                _logger.LogError(
                    "Email sending failed. Error type: {ErrorType}",
                    ex.GetType().Name);

                return false;
            }
        }

        // ========================================
        // 2. SEND OTP EMAIL
        // ========================================

        public async Task<bool> SendOtpAsync(
            string toEmail,
            string otp)
        {
            // Validate OTP format

            if (string.IsNullOrWhiteSpace(otp) ||
                otp.Length != 6 ||
                otp.Any(c => c < '0' || c > '9'))
            {
                _logger.LogWarning(
                    "Invalid OTP format supplied to EmailService.");

                return false;
            }

            // Prevent HTML injection

            string safeOtp =
                WebUtility.HtmlEncode(otp);

            string subject =
                "ZEDCART - Email Verification Code";

            string htmlContent = $"""
                <!DOCTYPE html>
                <html>
                <body style="font-family:Arial,sans-serif;
                             background-color:#f4f6f9;
                             padding:20px;">

                    <div style="max-width:500px;
                                margin:auto;
                                background-color:white;
                                border-radius:12px;
                                overflow:hidden;">

                        <div style="background-color:#0b3d91;
                                    color:#ffcf00;
                                    padding:25px;
                                    text-align:center;">

                            <h1>ZEDCART</h1>

                        </div>

                        <div style="padding:30px;
                                    text-align:center;">

                            <h2>Verify Your Email</h2>

                            <p>
                                Use the following verification
                                code to continue.
                            </p>

                            <div style="font-size:36px;
                                        font-weight:bold;
                                        letter-spacing:8px;
                                        color:#0b3d91;
                                        background-color:#eaf2ff;
                                        padding:20px;
                                        border-radius:8px;">

                                {safeOtp}

                            </div>

                            <p>
                                This code is valid for 5 minutes.
                            </p>

                            <p style="color:#dc3545;">
                                Do not share this code with anyone.
                            </p>

                            <p>
                                If you did not request this code,
                                please ignore this email.
                            </p>

                        </div>

                        <div style="background-color:#0b3d91;
                                    color:white;
                                    text-align:center;
                                    padding:15px;">

                            ZEDCART | Your Online Shopping Destination

                        </div>

                    </div>

                </body>
                </html>
                """;

            return await SendEmailAsync(
                toEmail,
                subject,
                htmlContent);
        }

        // ========================================
        // 3. EMAIL ADDRESS VALIDATION
        // ========================================

        private static bool IsValidEmail(string? email)
        {
            if (string.IsNullOrWhiteSpace(email))
            {
                return false;
            }

            return MailAddress.TryCreate(
                email,
                out var address)
                && string.Equals(
                    address.Address,
                    email,
                    StringComparison.OrdinalIgnoreCase);
        }
    }
}
