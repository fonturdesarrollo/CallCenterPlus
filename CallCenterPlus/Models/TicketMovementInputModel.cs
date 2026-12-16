namespace CallCenterPlus.Models;

public class TicketMovementInputModel
{
    // Keep in sync with TicketDetail.TicketDetailRemarksByTechnician and the
    // matching TicketDetail_AddOrEdit parameter, both VARCHAR(8000).
    public const int ObservacionesMaxLength = 8000;

    public int TicketId { get; set; }
    public int AgentId { get; set; }
    public int StatusId { get; set; }
    public string? Observaciones { get; set; }
    public int? Minutos { get; set; }
    public DateTime? FechaFinalizacion { get; set; }
}
