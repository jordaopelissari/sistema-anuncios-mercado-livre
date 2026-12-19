using System.Text.Json.Serialization;

namespace FarolMl.Domain;

public record RepublishItemDto(int Id, bool Republished, string Message);
