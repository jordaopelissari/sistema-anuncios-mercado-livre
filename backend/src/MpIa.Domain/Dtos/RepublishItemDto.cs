using System.Text.Json.Serialization;

namespace MpIa.Domain;

public record RepublishItemDto(int Id, bool Republished, string Message);
