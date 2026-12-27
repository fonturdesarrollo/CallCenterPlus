using Microsoft.Extensions.Options;

namespace CallCenterPlus.Core;

// Settings bound from the "Maintenance" section of appsettings.json.
// Changes are picked up without restarting the app (IOptionsMonitor).
public class MaintenanceOptions
{
	public const string SectionName = "Maintenance";

	// Master switch: while true, nobody (administrators included) can use the system.
	public bool IsActive { get; set; }

	// Text shown to the user; the view has a default when this is empty.
	public string Message { get; set; } = string.Empty;
}

// Must run before UseRouting (it rewrites the path) and before UseSession, so
// the periodic status check of open pages never extends an idle session.
public class MaintenanceMiddleware
{
	public const string StatusPath = "/maintenance/status";

	// HttpContext.Items key: set when the blocked request was not a GET, so its
	// URL may not be safe to open again once maintenance ends.
	public const string BlockedSubmitKey = "MaintenanceBlockedSubmit";

	// What the maintenance view itself needs to render.
	private static readonly PathString[] AllowedPaths =
		["/css", "/js", "/lib", "/images", "/favicon.ico", "/favicon.svg"];

	private readonly RequestDelegate _next;
	private readonly IOptionsMonitor<MaintenanceOptions> _options;

	public MaintenanceMiddleware(RequestDelegate next, IOptionsMonitor<MaintenanceOptions> options)
	{
		_next = next;
		_options = options;
	}

	public async Task InvokeAsync(HttpContext context)
	{
		var request = context.Request;
		var isActive = _options.CurrentValue.IsActive;

		if (request.Path.Equals(StatusPath, StringComparison.OrdinalIgnoreCase))
		{
			context.Response.Headers.CacheControl = "no-store";
			await context.Response.WriteAsJsonAsync(new { active = isActive });
			return;
		}

		if (isActive && !AllowedPaths.Any(path => request.Path.StartsWithSegments(path)))
		{
			if (!HttpMethods.IsGet(request.Method) && !HttpMethods.IsHead(request.Method))
			{
				context.Items[BlockedSubmitKey] = true;
				request.Method = HttpMethods.Get;
				request.ContentType = null; // Never parse the blocked form.
			}

			request.Path = "/Maintenance/Index";
		}

		await _next(context);
	}
}
