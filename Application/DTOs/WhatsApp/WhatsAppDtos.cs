namespace RealEstateAPI.Application.DTOs.WhatsApp;

public class WhatsAppSettingsDto
{
    public string? WhatsAppNumber { get; set; }
    public bool EnableWhatsApp { get; set; }

    /// <summary>
    /// The number visitors reach (WhatsApp number, else the account phone); null when there is none
    /// </summary>
    public string? ActiveNumber { get; set; }
}

public class UpdateWhatsAppSettingsDto
{
    public string? WhatsAppNumber { get; set; }
    public bool EnableWhatsApp { get; set; } = true;
}
