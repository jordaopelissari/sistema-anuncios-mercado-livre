namespace FarolMl.Domain;

public record AdCounts(
    long Photos, long Registration, long Review, long Published,
    long Paused, long Finished, long Total, long Filtered);
