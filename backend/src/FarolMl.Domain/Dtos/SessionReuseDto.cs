namespace FarolMl.Domain;

public record SessionReuseDto(
    string Username,
    long RevokedAtUnix,
    string Kind);
