using Microsoft.OpenApi.Models;
using Swashbuckle.AspNetCore.SwaggerGen;
using System;
using System.Text.Json;
using Cecs475.Web8.Scheduling.Middleware;

namespace Cecs475.Web8.Scheduling {
	[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
	public class ApiKeyRequiredAttribute : Attribute { }

	public class ApiKeyHeaderFilter : IOperationFilter {	
		public void Apply(OpenApiOperation operation, OperationFilterContext context) {
			// Check if the Controller OR the specific Action has the [ApiKeyRequired] attribute
			var hasAttribute = context.MethodInfo.DeclaringType.GetCustomAttributes(true).OfType<ApiKeyRequiredAttribute>().Any() ||
							   context.MethodInfo.GetCustomAttributes(true).OfType<ApiKeyRequiredAttribute>().Any();

			if (hasAttribute) {
				operation.Parameters ??= new List<OpenApiParameter>();

				operation.Parameters.Add(new OpenApiParameter {
					Name = "X-API-KEY",
					In = ParameterLocation.Header,
					Required = false,
					Schema = new OpenApiSchema { Type = "string" }
				});
			}
		}
	}

	public static class ApplicationSettings {
		public static string ConnectionString { get; set; } = string.Empty;
	}

	public class Program {
		public static void Main(string[] args) {
			ApplicationSettings.ConnectionString = @"data source=(localdb)\MSSqlLocalDb; initial catalog=CsulbCatalog";

			var builder = WebApplication.CreateBuilder(args);

			// Add services to the container.
			builder.Services.AddControllers();
			builder.Services.AddEndpointsApiExplorer(); // Automatically generates OpenAPI metadata describing the API.
			builder.Services.AddSwaggerGen(options =>
			{
				// Configure Swagger to let the tester provide "X-API-KEY" only for endpoints marked with
				// [ApiKeyRequired].
				options.OperationFilter<ApiKeyHeaderFilter>();
			});

			// Register rate limiting service (10 requests per minute per client).
			builder.Services.AddSingleton(new RateLimitService(maxRequests: 10, windowSeconds: 60));

			var app = builder.Build();

			// Configure the HTTP request pipeline.
			if (app.Environment.IsDevelopment()) {
				app.UseSwagger(); // Automatically generates a "Swagger" webpage for testing the API.
				app.UseSwaggerUI();
			}

			app.UseAuthorization();

			// Add a simple logging middleware.
			app.Use(async (context, next) =>
			{
				// Prior to "next()", we can inspect the Request and decide what to do.
				Console.WriteLine($"Handling {context.Request.Method} {context.Request.Path}");

				await next(); // Pass to next middleware, which will eventually pass to the Controller.

				// After "next()", we can inspect the Response and decide what to do.
				Console.WriteLine($"Responding with {context.Response.StatusCode}");
			});

			// Extracted API key enforcement into middleware that only runs for endpoints
			// decorated with [ApiKeyRequired].
			app.UseMiddleware<ApiKeyMiddleware>();

			// The RateLimitMiddleware constructor requires a RateLimitService. 
			// Earlier, we "registered" a singleton RateLimitService with builder.Services.AddSingleton.
			// ASP.NET will pass this singleton to the RateLimitMiddleware constructor automatically.
			app.UseMiddleware<RateLimitMiddleware>();

			app.MapControllers();

			app.Run();
		}
	}
}
