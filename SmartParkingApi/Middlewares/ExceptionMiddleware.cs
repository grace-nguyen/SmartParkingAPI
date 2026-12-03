using System.Net;
using System.Text.Json;
using SmartParkingApi.Models;
using SmartParkingApi.Exceptions;

namespace SmartParkingApi.Middlewares;

public class ExceptionMiddleware
{
  private readonly RequestDelegate _next;
  private readonly ILogger<ExceptionMiddleware> _logger;
  private readonly IHostEnvironment _env;

  public ExceptionMiddleware(RequestDelegate next, ILogger<ExceptionMiddleware> logger, IHostEnvironment env)
  {
    _next = next;
    _logger = logger;
    _env = env;
  }

  public async Task InvokeAsync(HttpContext context)

  {
    try
    {
      await _next(context);
    } 
    catch(Exception ex)
    {
      if (context.Response.HasStarted)
      {
        throw;
      }

      var statusCode = ex switch
      {
        VehicleAlreadyParkedException => 
          (int)HttpStatusCode.Conflict,
        _ => (int)HttpStatusCode.InternalServerError
      };

      var message = ex switch
      {
        VehicleAlreadyParkedException => ex.Message,
        _ => "Internal Server Error. Please try again later."
      };

      if (statusCode == (int)HttpStatusCode.InternalServerError)
      {
        _logger.LogError(ex, "An unhandled exception occurred.");
      }
      else
      {
        _logger.LogWarning("Business error: {Message}", message);
      }

      context.Response.Clear();
      context.Response.ContentType = "application/json";
      context.Response.StatusCode = statusCode;

      var errorResponse = new ErrorResponse
      {
        StatusCode = statusCode,
        Message = message,
        Details = _env.IsDevelopment()
          && statusCode == (int)HttpStatusCode.InternalServerError
            ? ex.ToString()
            : null
      };

      var options = new JsonSerializerOptions
      {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase
      };

      var json = JsonSerializer.Serialize(errorResponse, options);

      await context.Response.WriteAsync(json);
    }
  }
}