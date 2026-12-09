namespace EduLearning.Domain.Commerce;

public sealed class DocumentTemplate
{
    public Guid Id { get; set; }
    public string Kind { get; set; } = "";
    public string Issuer { get; set; } = "Coach Inmobiliario E-Learning";
    public bool IsActive { get; set; } = true;
    public string Paper { get; set; } = "#FFFFFF";
    public string Ink { get; set; } = "#162B41";
    public string Heading { get; set; } = "";
    public string Accent { get; set; } = "#174D81";
    public string Note { get; set; } = "";
    public int Version { get; set; } = 1;
    public Guid? LogoId { get; set; }
    public Guid? SignatureId { get; set; }
}

public sealed class IssuedDocument
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid AcademicVersionId { get; set; }
    public int AcademicVersion { get; set; }
    public string Kind { get; set; } = "";
    public string Code { get; set; } = "";
    public string Recipient { get; set; } = "";
    public string Title { get; set; } = "";
    public string Issuer { get; set; } = "";
    public Guid TemplateId { get; set; }
    public int TemplateVersion { get; set; }
    public DateTime IssuedAtUtc { get; set; }
    public decimal? Average { get; set; }
    public byte[] Pdf { get; set; } = [];
    public Guid? RevokedBy { get; set; }
    public DateTime? RevokedAtUtc { get; set; }
    public string? RevocationReason { get; set; }
}
