namespace Shared.Contracts;

/// <summary>
/// Quy tắc từ khóa và số điểm tương ứng lưu trong RequiredKeywords.
/// </summary>
public record KeywordRuleDto(string Keyword, decimal Points);

/// <summary>
/// Thông điệp yêu cầu chấm bài gửi từ Submission.Api sang Grading.Worker qua RabbitMQ.
/// </summary>
public record GradingRequestedMessage(
    Guid SubmissionId,
    Guid AssignmentId,
    Guid StudentId,
    string Content,
    DateTimeOffset SubmittedAt);

/// <summary>
/// Sự kiện hoàn thành chấm bài gửi từ Grading.Worker sang Notification.Service qua RabbitMQ.
/// </summary>
public record GradingCompletedMessage(
    Guid SubmissionId,
    Guid AssignmentId,
    Guid StudentId,
    string Status,
    decimal? Score,
    string? Feedback,
    DateTimeOffset GradedAt);

