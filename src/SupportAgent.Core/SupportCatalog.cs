using System.ComponentModel;

namespace SupportAgent.Core;

public static class SupportCatalog
{
    [Description("Get the status of a fictional support ticket.")]
    public static string GetTicketStatus(
        [Description("Ticket ID, such as NS-1042.")]
        string ticketId)
    {
        if(string.IsNullOrWhiteSpace(ticketId))
        {
            return "A Ticket ID is required.";
        }
        
        return ticketId.Trim().ToUpperInvariant() switch
        {
            "NS-1042" => "NS-1042: Awaiting laptop replacement approval.",
            "NS-1043" => "NS-1043: Password reset completed.",
            _ => $"Ticket {ticketId} not found in the sample catalog."
        };
    }
}
