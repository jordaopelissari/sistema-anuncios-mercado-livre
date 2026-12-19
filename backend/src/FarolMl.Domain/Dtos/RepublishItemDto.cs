using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record RepublishItemDto(Guid Id, bool Republished, string Message);
