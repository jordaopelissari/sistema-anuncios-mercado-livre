namespace FarolMl.Api.Responses;

public sealed record HealthResponse(bool Ok, string Mode, string Build);
