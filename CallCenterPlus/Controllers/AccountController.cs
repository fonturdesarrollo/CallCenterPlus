using CallCenterPlus.Core;
using CallCenterPlus.Extensions;
using CallCenterPlus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CallCenterPlus.Controllers;

public class AccountController : Controller
{
    private const string SessionEmployeeKey = "CurrentEmployee";
    private const string SessionPreviousLoginKey = "PreviousLogin";

    private readonly IEmployeeLogins _employeeLogins;
    private readonly ISecurity _security;
    private readonly ILogger<AccountController> _logger;
    private readonly EmployeeLoginAttempts _loginAttempts;
    private readonly IReCaptchaVerifier _reCaptcha;
    private readonly ReCaptchaOptions _reCaptchaOptions;

    public AccountController(IEmployeeLogins employeeLogins, ISecurity security, ILogger<AccountController> logger,
        EmployeeLoginAttempts loginAttempts, IReCaptchaVerifier reCaptcha, IOptions<ReCaptchaOptions> reCaptchaOptions)
    {
        _employeeLogins = employeeLogins;
        _security = security;
        _logger = logger;
        _loginAttempts = loginAttempts;
        _reCaptcha = reCaptcha;
        _reCaptchaOptions = reCaptchaOptions.Value;
    }

    [HttpGet]
    public IActionResult Login()
    {
        if (HttpContext.Session.GetObject<Employee>(SessionEmployeeKey) is not null)
        {
            return RedirectToAction("Start", "Request");
        }

        return LoginView(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return LoginView(model);
        }

        // After too many failures the captcha must be solved before the cédula and
        // the date are even checked, so it can't be used to guess them.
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

        var digitsOnly = new string(model.NationalId.Where(char.IsDigit).ToArray());
        if (!int.TryParse(digitsOnly, out var employeeIdNumber))
        {
            ModelState.AddModelError(nameof(LoginViewModel.NationalId),
                "El número de cédula ingresado no es válido.");
            return LoginView(model);
        }

        if (!model.TryGetHireDate(out var hireDate))
        {
            ModelState.AddModelError(nameof(LoginViewModel.HireDate),
                "La fecha no es válida. Escríbela como día/mes/año, por ejemplo 05/03/2012.");
            return LoginView(model);
        }

        EmployeeLoginOutcome login;
        try
        {
            login = _employeeLogins.Login(employeeIdNumber, hireDate);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al validar el ingreso de la cédula {EmployeeIdNumber} (EmployeeLogins.Login)", employeeIdNumber);
            ModelState.AddModelError(string.Empty,
                "Ocurrió un error al validar tus datos. Intenta nuevamente en unos minutos.");
            return LoginView(model);
        }

        if (login.Result != EmployeeLoginResult.Valid)
        {
            _loginAttempts.RegisterFailure(HttpContext);

            // Attempts made while already locked are not recorded, so nobody can
            // flood the logbook with them.
            if (login.Result != EmployeeLoginResult.Locked)
            {
                try
                {
                    _security.AddFailedEmployeeLoginAttempt(employeeIdNumber.ToString(), login.FailureReason!);
                }
                catch (Exception ex)
                {
                    // Logging the attempt must never block the user from seeing the message.
                    _logger.LogError(ex, "Error al registrar el intento de ingreso con la cédula {EmployeeIdNumber} (Security.AddFailedEmployeeLoginAttempt)", employeeIdNumber);
                }
            }

            ModelState.AddModelError(string.Empty, FailureMessage(login));
            return LoginView(model);
        }

        _loginAttempts.Reset(HttpContext);
        HttpContext.Session.SetObject(SessionEmployeeKey, login.Employee);

        if (login.PreviousLogin is { } previousLogin)
        {
            HttpContext.Session.SetObject(SessionPreviousLoginKey, previousLogin);
        }

        return RedirectToAction("Start", "Request");
    }

    // Except for Repeated, which requires the right date, the message is the same
    // whether or not the cédula is registered.
    private static string FailureMessage(EmployeeLoginOutcome login)
    {
        if (login.Result == EmployeeLoginResult.Repeated)
        {
            return "Tu cédula aparece más de una vez en el registro de empleados. Consulta con la Gerencia de Recursos Humanos para que lo corrijan.";
        }

        if (login.LockedUntil is not null)
        {
            return login.IsDailyLimit
                ? "Demasiados intentos fallidos con esta cédula. Podrás volver a intentarlo mañana."
                : $"Demasiados intentos fallidos con esta cédula. Espera {EmployeeLogins.LockMinutes} minutos e intenta de nuevo.";
        }

        return "La cédula o la fecha de ingreso no son correctas. Si estás seguro de tus datos, consulta con la Gerencia de Recursos Humanos. " +
            "No coloques los datos de alguien más: cada intento queda registrado y podría ser investigado.";
    }

    private IActionResult LoginView(LoginViewModel model)
    {
        if (_loginAttempts.IsCaptchaRequired(HttpContext))
        {
            ViewData["ReCaptchaSiteKey"] = _reCaptchaOptions.SiteKey;
        }

        return View("Login", model);
    }

    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        return RedirectToAction("Login");
    }
}
