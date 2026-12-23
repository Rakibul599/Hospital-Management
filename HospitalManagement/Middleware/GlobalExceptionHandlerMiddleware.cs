using System.Net;
using System.Text.Json;
using HospitalManagement.Exceptions;
using HospitalManagement.Models;

namespace HospitalManagement.Middleware
{
    /// <summary>
    /// Catches every unhandled exception in the pipeline.
    /// - /api/* and AJAX/JSON requests get a JSON ApiResponse with the right status code.
    /// - Page requests are redirected to the error page.
    /// </summary>
    public class GlobalExceptionHandlerMiddleware
    {
        private static readonly JsonSerializerOptions JsonOptions = new()
        {
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DictionaryKeyPolicy = JsonNamingPolicy.CamelCase
        };

        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionHandlerMiddleware> _logger;
        private readonly IHostEnvironment _environment;

        public GlobalExceptionHandlerMiddleware(
            RequestDelegate next,
            ILogger<GlobalExceptionHandlerMiddleware> logger,
            IHostEnvironment environment)
        {
            _next = next;
            _logger = logger;
            _environment = environment;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception exception)
        {
            var (statusCode, message, errors) = exception switch
            {
                AppValidationException ve => (HttpStatusCode.BadRequest, ve.Message, ve.Errors),
                NotFoundException nf => (HttpStatusCode.NotFound, nf.Message, null),
                _ => (HttpStatusCode.InternalServerError,
                      _environment.IsDevelopment()
                          ? exception.Message
                          : "An unexpected error occurred. Please try again later.",
                      (Dictionary<string, string[]>?)null)
            };

            if (statusCode == HttpStatusCode.InternalServerError)
                _logger.LogError(exception, "Unhandled exception on {Method} {Path}", context.Request.Method, context.Request.Path);
            else
                _logger.LogWarning("{ExceptionType} on {Path}: {Message}", exception.GetType().Name, context.Request.Path, exception.Message);

            if (context.Response.HasStarted)
            {
                _logger.LogWarning("Response already started, cannot write error response.");
                return;
            }

            if (WantsJson(context.Request) == false)
            {
                context.Response.Redirect("/Home/Error");
                return;
            }

            context.Response.Clear();
            context.Response.StatusCode = (int)statusCode;
            context.Response.ContentType = "application/json";

            var response = new ApiResponse<object>
            {
                Success = false,
                Message = message,
                Errors = errors?.ToDictionary(e => JsonNamingPolicy.CamelCase.ConvertName(e.Key), e => e.Value)
            };

            await context.Response.WriteAsync(JsonSerializer.Serialize(response, JsonOptions));
        }

        /// <summary>
        /// JSON for /api/*, jQuery AJAX calls (X-Requested-With) and requests that
        /// send or accept JSON (e.g. POST /Patient/Create). Normal page loads get the error page.
        /// </summary>
        private static bool WantsJson(HttpRequest request)
        {
            if (request.Path.StartsWithSegments("/api"))
                return true;

            if (string.Equals(request.Headers.XRequestedWith, "XMLHttpRequest", StringComparison.OrdinalIgnoreCase))
                return true;

            var accept = request.Headers.Accept.ToString();
            var contentType = request.ContentType ?? string.Empty;
            return accept.Contains("application/json", StringComparison.OrdinalIgnoreCase)
                || contentType.Contains("application/json", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static class GlobalExceptionHandlerMiddlewareExtensions
    {
        public static IApplicationBuilder UseGlobalExceptionHandler(this IApplicationBuilder app) =>
            app.UseMiddleware<GlobalExceptionHandlerMiddleware>();
    }
}
