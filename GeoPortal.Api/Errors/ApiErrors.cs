using GeoPortal.Application.Uploads;
using GeoPortal.Application.Options;
using GeoPortal.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;

namespace GeoPortal.Api.Errors;

internal static class ApiErrors
{
    public static IActionResult InvalidModel(ActionContext context)
    {
        var status = context.ModelState.Values.SelectMany(value => value.Errors).Any(error =>
            IsTooLarge(error.Exception))
            ? StatusCodes.Status413PayloadTooLarge
            : StatusCodes.Status400BadRequest;
        var problem = new ValidationProblemDetails(context.ModelState
            .Where(entry => entry.Value?.Errors.Count > 0)
            .ToDictionary(entry => entry.Key, _ => new[] { "A required value is missing or invalid." }))
        {
            Status = status,
            Title = status == 413 ? "Upload too large" : "Invalid request"
        };

        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    }

    public static async Task HandleAsync(HttpContext context, RequestDelegate next)
    {
        try
        {
            var uploadOptions = context.RequestServices.GetRequiredService<UploadOptions>();
            if (context.Request.ContentLength > uploadOptions.MaxRequestBytes)
            {
                await Results.Problem(statusCode: 413, detail: "The request exceeds the upload size limit.")
                    .ExecuteAsync(context);
                return;
            }

            await next(context);
        }
        catch (OperationCanceledException) when (context.RequestAborted.IsCancellationRequested)
        {
            // The client disconnected. Any essential compensation has already run.
        }
        catch (Exception exception) when (!context.Response.HasStarted)
        {
            var (status, detail) = exception switch
            {
                UploadValidationException { Reason: UploadRejection.TooLarge } upload => (413, upload.Message),
                UploadValidationException { Reason: UploadRejection.UnsupportedExtension } upload => (415, upload.Message),
                UploadValidationException upload => (400, upload.Message),
                BadHttpRequestException { StatusCode: 413 } => (413, "The request exceeds the upload size limit."),
                BadHttpRequestException => (400, "The request could not be read."),
                _ when DatabaseAvailability.IsUnavailable(exception) => (503, "The database is temporarily unavailable."),
                _ => (500, "An unexpected error occurred.")
            };

            if (status >= 500)
            {
                var log = context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger(nameof(ApiErrors));
                log.LogWarning("API request {RequestId} returned {StatusCode} ({ErrorType})",
                    context.TraceIdentifier, status, exception.GetType().Name);
            }

            context.Response.Clear();
            await Results.Problem(statusCode: status, detail: detail).ExecuteAsync(context);
        }
    }

    private static bool IsTooLarge(Exception? exception)
    {
        for (var inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is BadHttpRequestException { StatusCode: 413 })
                return true;
        }

        return false;
    }
}
