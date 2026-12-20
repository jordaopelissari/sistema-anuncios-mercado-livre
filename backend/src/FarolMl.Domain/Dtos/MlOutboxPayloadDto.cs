namespace FarolMl.Domain;

public sealed record PublishAdCommandPayload(AdDto Ad);

public sealed record PauseAdCommandPayload(Guid AdId, string MlId, DateTime RequestedAt);

public sealed record UpdateAdPriceCommandPayload(AdDto Ad, decimal Price);

public sealed record AnswerQuestionCommandPayload(
    Guid AnswerId,
    Guid QuestionId,
    string MlQuestionId,
    string AnswerText,
    string AnsweredBy,
    string Source);
