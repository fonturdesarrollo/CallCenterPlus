using CallCenterPlus.Core;
using CallCenterPlus.Extensions;
using CallCenterPlus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CallCenterPlus.Controllers;

public class AccountController : Controller
{
    private readonly IEmployees _employees;
    private readonly ISecurity _security;
    private readonly ILogger<AccountController> _logger;
    private readonly EmployeeLoginAttempts _loginAttempts;
    private readonly IReCaptchaVerifier _reCaptcha;
    private readonly ReCaptchaOptions _reCaptchaOptions;

    public AccountController(IEmployees employees, ISecurity security, ILogger<AccountController> logger,
        EmployeeLoginAttempts loginAttempts, IReCaptchaVerifier reCaptcha, IOptions<ReCaptchaOptions> reCaptchaOptions)
    {
        _employees = employees;
        _security = security;
        _logger = logger;
        _loginAttempts = loginAttempts;
        _reCaptcha = reCaptcha;
        _reCaptchaOptions = reCaptchaOptions.Value;
    }

    [HttpGet]
    public IActionResult Login(bool expired = false)
    {
        if (HttpContext.Session.GetActiveEmployee(out var closedNow) is not null)
        {
            return RedirectToAction("Start", "Request");
        }

        ViewData["SessionExpired"] = expired || closedNow;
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

        // After too many wrong cédulas the captcha must be solved before the
        // cédula is even looked up, so it can't be used to probe for valid ones.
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

        Employee? employee;
        try
        {
            employee = _employees.GetByEmployeeIdNumber(employeeIdNumber);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al validar la cédula {EmployeeIdNumber} (Employees.GetByEmployeeIdNumber)", employeeIdNumber);
            ModelState.AddModelError(string.Empty,
                "Ocurrió un error al validar tu cédula. Intenta nuevamente en unos minutos.");
            return LoginView(model);
        }

        if (employee is null || employee.EmployeeId == 0)
        {
            _loginAttempts.RegisterFailure(HttpContext);

            try
            {
                _security.AddFailedEmployeeLoginAttempt(employeeIdNumber.ToString());
            }
            catch (Exception ex)
            {
                // Logging the attempt must never block the user from seeing the message.
                _logger.LogError(ex, "Error al registrar el intento de ingreso con la cédula {EmployeeIdNumber} (Security.AddFailedEmployeeLoginAttempt)", employeeIdNumber);
            }

            ModelState.AddModelError(nameof(LoginViewModel.NationalId),
                "Este número de cédula no está registrado a un empleado de FONTUR. Si aún no tiene carnet o no es empleado, " +
                "por favor diríjase a la Gerencia de Recursos Humanos para aclarar su estatus. No coloque el número de cédula " +
                "de alguien más; cualquier movimiento quedará registrado y podría ser susceptible a investigación.");
            return LoginView(model);
        }

        _loginAttempts.Reset(HttpContext);
        HttpContext.Session.SignInEmployee(employee);

        try
        {
            _security.AddEmployeeLogin(employee);
        }
        catch (Exception ex)
        {
            // A logbook failure must never keep the employee out.
            _logger.LogError(ex, "Error al registrar el ingreso del empleado {EmployeeId} (Security.AddEmployeeLogin)", employee.EmployeeId);
        }

        return RedirectToAction("Start", "Request");
    }

    private IActionResult LoginView(LoginViewModel model)
    {
        if (_loginAttempts.IsCaptchaRequired(HttpContext))
        {
            ViewData["ReCaptchaSiteKey"] = _reCaptchaOptions.SiteKey;
        }

        return View("Login", model);
    }

    // expired: the page closed itself after being idle, so the login explains why.
    public IActionResult Logout(bool expired = false)
    {
        HttpContext.Session.SignOutEmployee();
        return RedirectToAction("Login", expired ? new { expired = true } : null);
    }
}
