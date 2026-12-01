using System.Text.Json;

namespace Cecs475.Web8.Scheduling.Middleware {
	public class RateLimitService {
		// Struct used to store per-client request records
		private struct RateLimitRecord {
			public int Count { get; set; }
			public DateTime ResetTime { get; set; }
		}

		// Struct returned from CheckLimit with named properties
		public struct RateLimitResult {
			public bool Allowed { get; set; }
			public int Remaining { get; set; }
			public DateTime ResetTime { get; set; }
		}

		private readonly Dictionary<string, RateLimitRecord> _requests = new();
		private readonly int _maxRequests;
		private readonly TimeSpan _window;

		public RateLimitService(int maxRequests = 10, int windowSeconds = 60) {
			_maxRequests = maxRequests;
			_window = TimeSpan.FromSeconds(windowSeconds);
		}

		public RateLimitResult CheckLimit(string clientId) {
			var now = DateTime.UtcNow;
			var key = clientId.ToLower();

			if (!_requests.TryGetValue(key, out var record) || now > record.ResetTime) {
				// Reset or new entry
				var newReset = now.Add(_window);
				_requests[key] = new RateLimitRecord { Count = 1, ResetTime = newReset };
				return new RateLimitResult { Allowed = true, Remaining = _maxRequests - 1, ResetTime = newReset };
			}

			if (record.Count >= _maxRequests) {
				return new RateLimitResult { Allowed = false, Remaining = 0, ResetTime = record.ResetTime };
			}

			_requests[key] = new RateLimitRecord { Count = record.Count + 1, ResetTime = record.ResetTime };
			return new RateLimitResult { Allowed = true, Remaining = _maxRequests - record.Count - 1, ResetTime = record.ResetTime };
		}
	}

	// Rate limiting middleware
	public class RateLimitMiddleware {
		private readonly RequestDelegate _next;
		private readonly RateLimitService _rateLimitService;

		public RateLimitMiddleware(RequestDelegate next, RateLimitService rateLimitService) {
			_next = next;
			_rateLimitService = rateLimitService;
		}

		public async Task InvokeAsync(HttpContext context) {
			Console.WriteLine("Checking rate limit");
			// Only rate limit API endpoints
			if (context.Request.Path.StartsWithSegments("/api")) {
				var clientId = context.Connection.RemoteIpAddress?.ToString()
					?? context.Request.Headers["X-Forwarded-For"].FirstOrDefault()
					?? "unknown";

				var result = _rateLimitService.CheckLimit(clientId);

				context.Response.Headers["X-RateLimit-Limit"] = "10";
				context.Response.Headers["X-RateLimit-Remaining"] = result.Remaining.ToString();
				context.Response.Headers["X-RateLimit-Reset"] = new DateTimeOffset(result.ResetTime).ToUnixTimeSeconds().ToString();

				if (!result.Allowed) {
					context.Response.StatusCode = 429;
					context.Response.ContentType = "application/json";
					await context.Response.WriteAsync(
						JsonSerializer.Serialize(new {
							error = "Too Many Requests",
							message = "Rate limit exceeded. Please try again later.",
							retryAfter = (int)(result.ResetTime - DateTime.UtcNow).TotalSeconds
						}));
					return;
				}
			}

			await _next(context);
		}
	}
}
