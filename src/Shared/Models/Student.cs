namespace Shared.Models;

/// <summary>
/// Thông tin sinh viên tham gia nộp bài.
/// </summary>
public class Student
{
    public Guid Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string StudentCode { get; set; } = string.Empty;

    public ICollection<Submission> Submissions { get; set; } = new List<Submission>();
}

