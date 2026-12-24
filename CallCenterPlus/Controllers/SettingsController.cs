using CallCenterPlus.Authorization;
using CallCenterPlus.Core;
using CallCenterPlus.Extensions;
using CallCenterPlus.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace CallCenterPlus.Controllers;

// General settings under Ajustes. Admins always have access; other groups
// need the "Horario laboral" SecurityModule, matched by name because its id
// differs between databases.
[RequireModule(WorkScheduleModuleName)]
public class SettingsController : Controller
{
    public const string WorkScheduleModuleName = "Horario laboral";

    private const string SessionAgentKey = "CurrentAgent";
    private const string TempDataSuccessKey = "SettingsSuccessMessage";

    private readonly IWorkSchedules _workSchedules;
    private readonly ISecurity _security;
    private readonly ILogger<SettingsController> _logger;

    public SettingsController(IWorkSchedules workSchedules, ISecurity security, ILogger<SettingsController> logger)
    {
        _workSchedules = workSchedules;
        _security = security;
        _logger = logger;
    }

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var agent = HttpContext.Session.GetObject<AgentUser>(SessionAgentKey);
        if (agent is null)
        {
            context.Result = RedirectToAction("Login", "AgentAccount");
            return;
        }

        if (!ModuleAccessControl.HasAccess(context, agent, _security))
        {
            context.Result = RedirectToAction("AccessDenied", "Agent");
            return;
        }

        ViewBag.CurrentAgent = agent;

        base.OnActionExecuting(context);
    }

    [HttpGet]
    public IActionResult WorkSchedule()
    {
        WorkSchedule schedule;
        try
        {
            schedule = _workSchedules.Get() ?? Models.WorkSchedule.Default;
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al obtener el horario laboral (WorkSchedules.Get)");
            schedule = Models.WorkSchedule.Default;
            ViewBag.SubmitError = "No pudimos cargar el horario guardado; se muestra el horario predeterminado. Verifica que el script sql/002_WorkSchedule.sql se haya ejecutado en la base de datos.";
        }

        if (TempData[TempDataSuccessKey] is string successMessage)
        {
            ViewBag.SuccessMessage = successMessage;
        }

        return View(schedule);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult WorkSchedule(WorkSchedule model)
    {
        model.WorkingDays = model.WorkingDays.Distinct().ToList();

        if (model.StartTime >= model.EndTime)
        {
            ModelState.AddModelError(nameof(model.EndTime), "La hora de fin debe ser posterior a la hora de inicio.");
        }

        if (model.WorkingDays.Count == 0)
        {
            ModelState.AddModelError(nameof(model.WorkingDays), "Selecciona al menos un día laborable.");
        }

        if (!ModelState.IsValid)
        {
            return View(model);
        }

        try
        {
            _workSchedules.Save(model);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al guardar el horario laboral (WorkSchedules.Save)");
            ViewBag.SubmitError = "No pudimos guardar el horario laboral. Intenta nuevamente en unos minutos.";
            return View(model);
        }

        try
        {
            _security.AddLogbook(1, false, $"horario laboral: {model.Describe()}");
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error al registrar en la bitácora el cambio de horario laboral");
        }

        TempData[TempDataSuccessKey] = "Horario laboral actualizado correctamente.";
        return RedirectToAction("WorkSchedule");
    }
}
