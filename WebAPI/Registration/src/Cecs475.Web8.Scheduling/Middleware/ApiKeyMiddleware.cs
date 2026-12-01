using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;

namespace Cecs475.Web8.Scheduling.Middleware {

	public class ApiKeyMiddleware {
		private readonly RequestDelegate _next;

		public ApiKeyMiddleware(RequestDelegate next) {
			_next = next;
		}

		public async Task InvokeAsync(HttpContext context) {
			// If this request maps to an endpoint that has the ApiKeyRequiredAttribute,
			// require the X-API-KEY header.
			var endpoint = context.GetEndpoint();
			var requiresKey = endpoint?.Metadata.GetMetadata<Cecs475.Web8.Scheduling.ApiKeyRequiredAttribute>() is not null;

			if (requiresKey) {
				if (!context.Request.Headers.TryGetValue("X-API-KEY", out var headerValue) || string.IsNullOrWhiteSpace(headerValue)) {
					context.Response.StatusCode = StatusCodes.Status401Unauthorized;
					await context.Response.WriteAsync("Missing API Key");
					return;
				}
			}

			await _next(context);
		}
	}
}