using CallCenterPlus.Core;
using CallCenterPlus.Extensions;
using CallCenterPlus.Models;
using Microsoft.AspNetCore.Mvc;

namespace CallCenterPlus.Controllers;

public class AccountController : Controller
{
    private const string SessionEmployeeKey = "CurrentEmployee";

    private readonly IEmployees _employees;
    private readonly ISecurity _security;
    private readonly ILogger<AccountController> _logger;

    public AccountController(IEmployees employees, ISecurity security, ILogger<AccountController> logger)
    {
        _employees = employees;
        _security = security;
        _logger = logger;
    }

    [HttpGet]
    public IActionResult Login()
    {
        if (HttpContext.Session.GetObject<Employee>(SessionEmployeeKey) is not null)
        {
            return RedirectToAction("Start", "Request");
        }

        return View(new LoginViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Login(LoginViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var digitsOnly = new string(model.NationalId.Where(char.IsDigit).ToArray());
        if (!int.TryParse(digitsOnly, out var employeeIdNumber))
        {
            ModelState.AddModelError(nameof(LoginViewModel.NationalId),
                "El número de cédula ingresado no es válido.");
            return View(model);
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
            return View(model);
        }

        if (employee is null || employee.EmployeeId == 0)
        {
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
            return View(model);
        }

        HttpContext.Session.SetObject(SessionEmployeeKey, employee);

        return RedirectToAction("Start", "Request");
    }

    public IActionResult Logout()
    {
        HttpContext.Session.Clear();
        return RedirectToAction("Login");
    }
}
