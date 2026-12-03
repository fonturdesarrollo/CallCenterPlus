using System.ComponentModel.DataAnnotations;

namespace CallCenterPlus.Models;

public class LoginViewModel
{
    [Required(ErrorMessage = "Debes ingresar tu número de cédula.")]
    [RegularExpression(@"^[0-9]+$", ErrorMessage = "La cédula solo debe contener números, sin letras, puntos ni comas.")]
    [Display(Name = "Número de cédula")]
    public string NationalId { get; set; } = string.Empty;
}
