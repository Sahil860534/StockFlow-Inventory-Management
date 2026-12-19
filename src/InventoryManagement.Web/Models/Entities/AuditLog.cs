using System.ComponentModel.DataAnnotations;

namespace InventoryManagement.Web.Models.Entities;

public class AuditLog
{
    public int Id { get; set; }

    [Required, MaxLength(64)]
    public string CorrelationId { get; set; } = string.Empty;

    public int? UserId { get; set; }

    [MaxLength(180)]
    public string? UserEmail { get; set; }

    [MaxLength(40)]
    public string? UserRole { get; set; }

    [Required, MaxLength(12)]
    public string HttpMethod { get; set; } = string.Empty;

    [Required, MaxLength(260)]
    public string Path { get; set; } = string.Empty;

    public int StatusCode { get; set; }

    public long DurationMs { get; set; }

    [MaxLength(64)]
    public string? IpAddress { get; set; }

    [MaxLength(400)]
    public string? Summary { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
