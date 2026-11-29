namespace Shared.Models;

/// <summary>
/// Các trạng thái hợp lệ trong vòng đời bài nộp.
/// </summary>
public static class SubmissionStatus
{
    public const string Submitted = "Submitted";
    public const string Grading = "Grading";
    public const string Graded = "Graded";
    public const string Failed = "Failed";
}

/// <summary>
/// Bài nộp của sinh viên và kết quả chấm tự động.
/// </summary>
public class Submission
{
    public Guid Id { get; set; }
    public Guid StudentId { get; set; }
    public Guid AssignmentId { get; set; }
    public string Content { get; set; } = string.Empty;
    public DateTimeOffset SubmittedAt { get; set; }
    public string Status { get; set; } = SubmissionStatus.Submitted;

    /// <summary>
    /// Điểm chấm (để trống trước khi hoàn tất chấm).
    /// </summary>
    public decimal? Score { get; set; }

    /// <summary>
    /// Nhận xét kết quả chấm (để trống trước khi hoàn tất chấm).
    /// </summary>
    public string? Feedback { get; set; }

    /// <summary>
    /// Thời điểm chấm xong (để trống trước khi hoàn tất chấm).
    /// </summary>
    public DateTimeOffset? GradedAt { get; set; }

    public Student? Student { get; set; }
    public Assignment? Assignment { get; set; }
}

