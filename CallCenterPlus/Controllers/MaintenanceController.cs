using CallCenterPlus.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CallCenterPlus.Controllers;

// MaintenanceMiddleware sends every request here while maintenance is active.
public class MaintenanceController : Controller
{
	private readonly IOptionsMonitor<MaintenanceOptions> _options;

	public MaintenanceController(IOptionsMonitor<MaintenanceOptions> options)
	{
		_options = options;
	}

	[AcceptVerbs("GET", "HEAD")]
	public IActionResult Index()
	{
		var options = _options.CurrentValue;
		if (!options.IsActive)
		{
			return RedirectToAction("Login", "Account");
		}

		Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
		Response.Headers.RetryAfter = "60";
		Response.Headers.CacheControl = "no-store";

		ViewData["MaintenanceMessage"] = options.Message;
		return View();
	}
}
