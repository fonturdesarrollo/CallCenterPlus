using System.Security.Cryptography;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.CookiePolicy;
using Microsoft.AspNetCore.Diagnostics;
using CallCenterPlus.Extensions;
using CallCenterPlus.Models;

namespace CallCenterPlus.Core;

// Protections that apply to every response.
public static class WebSecurity
{
	// HTTPS is mandatory outside development. "RequireHttps": false in
	// appsettings.json is only for a test server without a certificate: passwords
	// and sessions would travel unencrypted.
	public static bool IsHttpsRequired(IConfiguration configuration, IHostEnvironment environment) =>
		configuration.GetValue("RequireHttps", !environment.IsDevelopment());

	public static void UseWebSecurity(this WebApplication app)
	{
		app.Use((context, next) =>
		{
			// When the response starts, because the exception handler clears the
			// headers already set.
			context.Response.OnStarting(() =>
			{
				var headers = context.Response.Headers;

				headers.XContentTypeOptions = "nosniff";
				headers.XFrameOptions = "DENY";
				headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
				headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";

				// Does not limit the scripts: the views have inline ones.
				headers.ContentSecurityPolicy = "frame-ancestors 'none'; object-src 'none'; base-uri 'self'; form-action 'self'";

				return Task.CompletedTask;
			});

			return next(context);
		});

		// In development ASP.NET Core shows its own page with the details.
		if (!app.Environment.IsDevelopment())
		{
			app.UseExceptionHandler(new ExceptionHandlerOptions { ExceptionHandler = HandleErrorAsync });
		}

		if (IsHttpsRequired(app.Configuration, app.Environment))
		{
			// The browser remembers for 30 days that this site only uses HTTPS. It
			// ignores it for IP addresses.
			app.UseHsts();
			app.UseHttpsRedirection();
			app.UseCookiePolicy(new CookiePolicyOptions { Secure = CookieSecurePolicy.Always });
		}
	}

	// The hubs are for the support panel: without an agent session nobody can
	// connect to them. Must run after UseSession.
	public static void UseAgentSessionForHubs(this WebApplication app)
	{
		app.Use((context, next) =>
		{
			if (context.Request.Path.StartsWithSegments("/hubs")
				&& context.Session.GetObject<AgentUser>("CurrentAgent") is null)
			{
				context.Response.StatusCode = StatusCodes.Status401Unauthorized;
				return Task.CompletedTask;
			}

			return next(context);
		});
	}

	// Exceptions that no controller handled. The user only sees a code; the
	// details go to the log next to that same code.
	private static async Task HandleErrorAsync(HttpContext context)
	{
		var error = context.Features.Get<IExceptionHandlerFeature>()?.Error;
		var code = RandomNumberGenerator.GetHexString(8);

		context.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("CallCenterPlus.Errors")
			.LogError(error, "Error {ErrorCode} en {Method} {Path}", code, context.Request.Method, context.Request.Path);

		var message = $"Ocurrió un error inesperado. Si se repite, indica este código a Soporte Técnico: {code}";

		if (!context.Request.Headers.Accept.ToString().Contains("text/html", StringComparison.OrdinalIgnoreCase))
		{
			await context.Response.WriteAsJsonAsync(new { success = false, message });
			return;
		}

		// Without the session or the views, which may be what failed.
		context.Response.ContentType = "text/html; charset=utf-8";
		await context.Response.WriteAsync($"""
			<!DOCTYPE html>
			<html lang="es">
			<head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>Error · CallCenterPlus</title></head>
			<body style="font-family:'Segoe UI',sans-serif;background:#f5f5f7;text-align:center;padding:15vh 20px">
			<h1>No se pudo completar la operación</h1><p>{message}</p><p><a href="{HtmlEncoder.Default.Encode(context.Request.PathBase)}/">Volver al inicio</a></p>
			</body>
			</html>
			""");
	}
}
