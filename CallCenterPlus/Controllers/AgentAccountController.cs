using CallCenterPlus.Core;
using CallCenterPlus.Extensions;
using CallCenterPlus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CallCenterPlus.Controllers;

public class AgentAccountController : Controller
{
    private const string SessionAgentKey = "CurrentAgent";
    private const string TempDataSuccessKey = "ChangePasswordSuccess";

    private readonly ISecurity _security;
    private readonly ILogger<AgentAccountController> _logger;
    private readonly AgentLoginAttempts _loginAttempts;
    private readonly IReCaptchaVerifier _reCaptcha;
    private readonly ReCaptchaOptions _reCaptchaOptions;

    public AgentAccountController(ISecurity security, ILogger<AgentAccountController> logger,
        AgentLoginAttempts loginAttempts, IReCaptchaVerifier reCaptcha, IOptions<ReCaptchaOptions> reCaptchaOptions)
    {
        _security = security;
        _logger = logger;
        _loginAttempts = loginAttempts;
        _reCaptcha = reCaptcha;
        _reCaptchaOptions = reCaptchaOptions.Value;
    }

    [HttpGet]
    public IActionResult Login()
    {
        if (HttpContext.Session.GetObject<AgentUser>(SessionAgentKey) is not null)
        {
            return RedirectToAction("Requests", "Agent");
        }

        return LoginView(new AgentLoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(AgentLoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return LoginView(model);
        }

        // After too many failures the captcha must be solved before the password
        // is even checked.
        if (_loginAttempts.IsCaptchaRequired(HttpContext))
        {
            var token = Request.Form["g-recaptcha-response"].ToString();
            var remoteIp = HttpContext.Connection.RemoteIpAddress?.ToString();
            if (!await _reCaptcha.VerifyAsync(token, remoteIp, HttpContext.RequestAborted))
            {
                ModelState.AddModelError(string.Empty,
                    "Por seguridad, confirma que no eres un robot marcando la casilla de verificación.");
                return LoginView(model);
            }
        }

        var userName = model.Username.Trim();

        // Attempts made while paused are not recorded, so nobody can flood the
        // logbook with them.
        if (_loginAttempts.TryBegin(userName) is not { } attempt)
        {
            ModelState.AddModelError(string.Empty, PausedMessage);
            return LoginView(model);
        }

        SecurityUserViewModel validUser;
        try
        {
            validUser = _security.GetValidUser(userName, model.Password);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al validar el usuario {UserName} (Security.GetValidUser)", userName);
            ModelState.AddModelError(string.Empty, "Ocurrió un error al iniciar sesión. Intenta nuevamente en unos minutos.");
            return LoginView(model);
        }

        if (validUser.SecurityUserId <= 0)
        {
            var paused = attempt >= AgentLoginAttempts.MaxAttempts;
            _loginAttempts.RegisterFailure(HttpContext);
            LogFailedLogin(userName, paused
                ? $"contraseña incorrecta, usuario en pausa por {AgentLoginAttempts.PauseMinutes} minutos"
                : "contraseña incorrecta");

            ModelState.AddModelError(string.Empty, paused ? PausedMessage : "Usuario o contraseña incorrectos.");
            return LoginView(model);
        }

        _loginAttempts.Clear(userName);

        // Only told to someone who knows the password.
        if (validUser.SecurityStatusId != SecurityUserViewModel.ActiveStatusId)
        {
            LogFailedLogin(userName, "usuario inactivo o bloqueado");
            ModelState.AddModelError(string.Empty, "Tu usuario está inactivo o bloqueado. Consulta con el administrador del sistema.");
            return LoginView(model);
        }

        _loginAttempts.Reset(HttpContext);

        var agent = new AgentUser
        {
            SecurityUserId = validUser.SecurityUserId,
            SecurityGroupId = validUser.SecurityGroupId,
            UserName = validUser.UserName ?? userName,
            FullName = validUser.FullName ?? userName,
            Role = validUser.SecurityGroupName ?? "Agente de Soporte",
            StateName = validUser.StateName ?? string.Empty,
        };
        HttpContext.Session.SetObject(SessionAgentKey, agent);

        try
        {
            _security.AddAgentLogin(agent);
        }
        catch (Exception ex)
        {
            // A logbook failure must never keep the agent out.
            _logger.LogError(ex, "Error al registrar el ingreso del usuario {UserName} (Security.AddAgentLogin)", agent.UserName);
        }

        return RedirectToAction("Requests", "Agent");
    }

    private static string PausedMessage =>
        $"Demasiados intentos fallidos con este usuario. Espera {AgentLoginAttempts.PauseMinutes} minutos e intenta de nuevo.";

    private void LogFailedLogin(string userName, string reason)
    {
        try
        {
            _security.AddFailedAgentLogin(userName, reason);
        }
        catch (Exception ex)
        {
            // Logging the attempt must never block the user from seeing the message.
            _logger.LogError(ex, "Error al registrar el intento de ingreso al panel (Security.AddFailedAgentLogin)");
        }
    }

    private IActionResult LoginView(AgentLoginViewModel model)
    {
        ViewData["AgentAuthPage"] = true;

        if (_loginAttempts.IsCaptchaRequired(HttpContext))
        {
            ViewData["ReCaptchaSiteKey"] = _reCaptchaOptions.SiteKey;
        }

        return View("Login", model);
    }

    public IActionResult Logout()
    {
        HttpContext.Session.Remove(SessionAgentKey);
        return RedirectToAction("Login");
    }

    // Available to every agent regardless of group — not gated by
    // ModuleAccessControl like the Security/Agent controllers are.
    [HttpGet]
    public IActionResult ChangePassword()
    {
        var agent = HttpContext.Session.GetObject<AgentUser>(SessionAgentKey);
        if (agent is null)
        {
            return RedirectToAction("Login");
        }

        ViewBag.CurrentAgent = agent;

        if (TempData[TempDataSuccessKey] is string successMessage)
        {
            ViewBag.SuccessMessage = successMessage;
        }

        return View(new ChangePasswordViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult ChangePassword(ChangePasswordViewModel model)
    {
        var agent = HttpContext.Session.GetObject<AgentUser>(SessionAgentKey);
        if (agent is null)
        {
            return RedirectToAction("Login");
        }

        ViewBag.CurrentAgent = agent;

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        if (!string.Equals(model.NewPassword, model.ConfirmPassword, StringComparison.Ordinal))
        {
            ModelState.AddModelError(nameof(model.ConfirmPassword), "Las contraseñas no coinciden.");
            return View(model);
        }

        SecurityUserViewModel validUser;
        try
        {
            validUser = _security.GetValidUser(agent.UserName, model.CurrentPassword);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al validar la contraseña actual del usuario {UserName} (Security.GetValidUser)", agent.UserName);
            ModelState.AddModelError(string.Empty, "Ocurrió un error al cambiar tu contraseña. Intenta nuevamente en unos minutos.");
            return View(model);
        }

        if (validUser.SecurityUserId <= 0)
        {
            ModelState.AddModelError(nameof(model.CurrentPassword), "La contraseña actual no es correcta.");
            return View(model);
        }

        try
        {
            validUser.Password = _security.Encrypt(model.NewPassword);
            _security.AddOrEditUser(validUser);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al actualizar la contraseña del usuario {UserName} (Security.AddOrEditUser)", agent.UserName);
            ModelState.AddModelError(string.Empty, "No pudimos actualizar tu contraseña. Intenta nuevamente en unos minutos.");
            return View(model);
        }

        TempData[TempDataSuccessKey] = "Tu contraseña se actualizó correctamente.";
        return RedirectToAction("ChangePassword");
    }
}
