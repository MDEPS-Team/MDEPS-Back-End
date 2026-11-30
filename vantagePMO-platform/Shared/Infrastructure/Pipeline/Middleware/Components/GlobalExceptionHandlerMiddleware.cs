using System.Text.Json;
using System.Text.Json.Serialization;
using vantagePMO_platform.Shared.Resources.Errors;
using vantagePMO_platform.Shared.Resources;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Localization;

namespace vantagePMO_platform.Shared.Infrastructure.Pipeline.Middleware.Components;

/// <summary>
///     Global Exception Handling Middleware
/// </summary>
/// <remarks>
///     This middleware catches all unhandled exceptions and returns a Problem Details response.
/// </remarks>
public class GlobalExceptionHandlerMiddleware(
    RequestDelegate next,
    ILogger<GlobalExceptionHandlerMiddleware> logger,
    IStringLocalizer<ErrorMessages> errorLocalizer, // Inject IStringLocalizer for error messages
    IStringLocalizer<CommonMessages> // Corrected to Commons
        commonLocalizer) // Inject IStringLocalizer for common messages like "Internal Server Error"
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly IStringLocalizer<CommonMessages> _commonLocalizer = commonLocalizer; 
    private readonly IStringLocalizer<ErrorMessages> _errorLocalizer = errorLocalizer;

    /**
     * <summary>
     *     Invoke the middleware
     * </summary>
     * <param name="context">The http context</param>
     * <returns>A task</returns>
     */
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (OperationCanceledException ex)
        {
            logger.LogWarning(ex, "Request was cancelled: {Message}", ex.Message);
            await HandleOperationCanceledExceptionAsync(context, ex);
        }
        catch (UnauthorizedAccessException ex)
        {
            logger.LogWarning(ex, "Unauthorized request: {Message}", ex.Message);
            await HandleUnauthorizedExceptionAsync(context, ex);
        }
        catch (KeyNotFoundException ex)
        {
            logger.LogWarning(ex, "Resource was not found: {Message}", ex.Message);
            await WriteProblemDetailsAsync(
                context,
                StatusCodes.Status404NotFound,
                "Resource not found",
                ex.Message);
        }
        catch (ArgumentException ex)
        {
            logger.LogWarning(ex, "Request validation failed: {Message}", ex.Message);
            await WriteProblemDetailsAsync(
                context,
                StatusCodes.Status400BadRequest,
                "Invalid request",
                ex.Message);
        }
        catch (InvalidOperationException ex)
        {
            logger.LogWarning(ex, "Invalid operation: {Message}", ex.Message);
            await WriteProblemDetailsAsync(
                context,
                StatusCodes.Status400BadRequest,
                "Invalid operation",
                ex.Message);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "An unhandled exception occurred: {Message}", ex.Message);
            await HandleGenericExceptionAsync(context, ex);
        }
    }

    /**
     * <summary>
     *     Handle the OperationCanceledException
     * </summary>
     * <param name="context">The http context</param>
     * <param name="exception">The exception</param>
     * <returns>A task</returns>
     */
    private async Task HandleUnauthorizedExceptionAsync(HttpContext context, UnauthorizedAccessException exception)
    {
        await WriteProblemDetailsAsync(
            context,
            StatusCodes.Status401Unauthorized,
            _errorLocalizer["IamError.InvalidCredentials"],
            exception.Message);
    }

    private async Task HandleOperationCanceledExceptionAsync(HttpContext context, OperationCanceledException exception)
    {
        await WriteProblemDetailsAsync(
            context,
            StatusCodes.Status409Conflict,
            _errorLocalizer["OperationCancelled"],
            _errorLocalizer["OperationCancelled"]);
    }

    /**
     * <summary>
     *     Handle a generic exception
     * </summary>
     * <param name="context">The http context</param>
     * <param name="exception">The exception</param>
     * <returns>A task</returns>
     */
    private async Task HandleGenericExceptionAsync(HttpContext context, Exception exception)
    {
        await WriteProblemDetailsAsync(
            context,
            StatusCodes.Status500InternalServerError,
            _commonLocalizer["InternalServerError"],
            _errorLocalizer["GenericError"]);
    }

    private static async Task WriteProblemDetailsAsync(
        HttpContext context,
        int statusCode,
        string title,
        string detail)
    {
        context.Response.ContentType = "application/problem+json";
        context.Response.StatusCode = statusCode;

        var problemDetails = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = context.Request.Path
        };
        problemDetails.Extensions["traceId"] = context.TraceIdentifier;

        var result = JsonSerializer.Serialize(problemDetails, JsonOptions);
        await context.Response.WriteAsync(result);
    }
}
