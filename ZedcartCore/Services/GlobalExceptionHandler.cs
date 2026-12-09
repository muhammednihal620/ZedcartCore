using Microsoft.AspNetCore.Diagnostics;
using Microsoft.Data.SqlClient;

namespace ZedcartCore.Services
{
    public class GlobalExceptionHandler
        : IExceptionHandler
    {
        private readonly ILogger<GlobalExceptionHandler>
            _logger;

        public GlobalExceptionHandler(
            ILogger<GlobalExceptionHandler> logger)
        {
            _logger = logger;
        }

        public async ValueTask<bool> TryHandleAsync(
            HttpContext httpContext,
            Exception exception,
            CancellationToken cancellationToken)
        {
            bool isSqlTimeout = IsSqlTimeout(exception);

            string requestId =
                httpContext.TraceIdentifier;

            if (isSqlTimeout)
            {
                _logger.LogError(
                    exception,
                    "SQL Timeout. Request ID: {RequestId}",
                    requestId);
            }
            else
            {
                _logger.LogError(
                    exception,
                    "Application Error. Request ID: {RequestId}",
                    requestId);
            }

            int statusCode = isSqlTimeout
                ? StatusCodes.Status503ServiceUnavailable
                : StatusCodes.Status500InternalServerError;

            httpContext.Response.StatusCode = statusCode;

            httpContext.Response.ContentType =
                "text/html; charset=utf-8";

            httpContext.Response.Headers["Cache-Control"] =
                "no-store";

            string title = isSqlTimeout
                ? "Temporary Service Issue"
                : "Something Went Wrong";

            string message = isSqlTimeout
                ? "Our service is temporarily busy. Please try again shortly."
                : "We could not complete your request. Please try again later.";

            string safeRequestId =
                System.Net.WebUtility.HtmlEncode(requestId);

            string html = $$"""
                <!DOCTYPE html>
                <html lang="en">
                <head>
                    <meta charset="utf-8">
                    <meta name="viewport"
                          content="width=device-width, initial-scale=1">
                    <title>{{title}} - ZEDCART</title>
                    <style>
                        * {
                            box-sizing: border-box;
                        }

                        body {
                            margin: 0;
                            font-family: Arial, sans-serif;
                            background: #f4f7fb;
                            min-height: 100vh;
                            display: flex;
                            align-items: center;
                            justify-content: center;
                            padding: 20px;
                        }

                        .error-card {
                            background: white;
                            width: 100%;
                            max-width: 480px;
                            padding: 40px 25px;
                            border-radius: 15px;
                            text-align: center;
                            box-shadow: 0 5px 25px #00000015;
                        }

                        .brand {
                            color: #0b3d91;
                            font-size: 30px;
                            font-weight: bold;
                        }

                        .status {
                            color: #0b3d91;
                            font-size: 65px;
                            font-weight: bold;
                            margin: 25px 0 10px;
                        }

                        h2 {
                            color: #222;
                        }

                        p {
                            color: #666;
                            line-height: 1.6;
                        }

                        .home-button {
                            display: inline-block;
                            background: #0b3d91;
                            color: white;
                            text-decoration: none;
                            padding: 13px 25px;
                            border-radius: 7px;
                            margin-top: 15px;
                        }

                        .request-id {
                            font-size: 11px;
                            color: #888;
                            overflow-wrap: anywhere;
                        }
                    </style>
                </head>
                <body>
                    <main class="error-card">
                        <div class="brand">ZEDCART</div>

                        <div class="status">{{statusCode}}</div>

                        <h2>{{title}}</h2>

                        <p>{{message}}</p>

                        <p>
                            If you were placing an order,
                            check My Orders before trying again.
                        </p>

                        <a href="/" class="home-button">
                            Back to Home
                        </a>

                        <p class="request-id">
                            Reference ID: {{safeRequestId}}
                        </p>
                    </main>
                </body>
                </html>
                """;

            await httpContext.Response.WriteAsync(
                html,
                cancellationToken);

            return true;
        }

        private static bool IsSqlTimeout(
            Exception exception)
        {
            Exception? currentException = exception;

            while (currentException != null)
            {
                if (currentException is SqlException sqlException &&
                    sqlException.Number == -2)
                {
                    return true;
                }

                currentException =
                    currentException.InnerException;
            }

            return false;
        }
    }
}