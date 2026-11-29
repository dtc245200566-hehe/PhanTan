namespace Shared.Models;

/// <summary>
/// Thông tin bài tập và bộ từ khóa dùng để chấm tự động.
/// </summary>
public class Assignment
{
    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;

    /// <summary>
    /// Chuỗi JSON chứa danh sách từ khóa và trọng số điểm (cột jsonb).
    /// </summary>
    public string RequiredKeywords { get; set; } = "[]";

    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}

