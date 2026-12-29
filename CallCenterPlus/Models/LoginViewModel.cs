using System.ComponentModel.DataAnnotations;
using System.Globalization;

namespace CallCenterPlus.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Debes ingresar tu número de cédula.")]
    [RegularExpression(@"^[0-9]+$", ErrorMessage = "La cédula solo debe contener números, sin letras, puntos ni comas.")]
    [Display(Name = "Número de cédula")]
    public string NationalId { get; set; } = string.Empty;

    [Required(ErrorMessage = "Debes ingresar tu fecha de ingreso.")]
    [Display(Name = "Fecha de ingreso a FONTUR")]
    public string HireDate { get; set; } = string.Empty;

    // Typed by hand (dd/mm/aaaa), not bound as a date: the binding would depend
    // on the culture of the server.
    public bool TryGetHireDate(out DateOnly hireDate) =>
        DateOnly.TryParseExact(HireDate.Trim(), ["d/M/yyyy", "d-M-yyyy", "ddMMyyyy"],
            CultureInfo.InvariantCulture, DateTimeStyles.None, out hireDate);
}
