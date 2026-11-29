using Microsoft.EntityFrameworkCore;
using Shared.Models;

namespace Shared.Data;

/// <summary>
/// Khởi tạo dữ liệu mẫu idempotent cho Students, Assignments và Submissions.
/// Có thể chạy lặp lại nhiều lần mà vẫn bảo toàn dữ liệu hiện có và chỉ giữ 1 bản ghi cho mỗi mẫu.
/// </summary>
public static class DatabaseSeeder
{
    public static readonly Guid Student1Id = Guid.Parse("11111111-1111-1111-1111-111111111101");
    public static readonly Guid Student2Id = Guid.Parse("11111111-1111-1111-1111-111111111102");

    public static readonly Guid Assignment1Id = Guid.Parse("22222222-2222-2222-2222-222222222201");
    public static readonly Guid Assignment2Id = Guid.Parse("22222222-2222-2222-2222-222222222202");

    public static readonly Guid Submission1Id = Guid.Parse("33333333-3333-3333-3333-333333333301");
    public static readonly Guid Submission2Id = Guid.Parse("33333333-3333-3333-3333-333333333302");

    public static async Task SeedAsync(AppDbContext db, CancellationToken cancellationToken = default)
    {
        var sampleStudents = new[]
        {
            new Student
            {
                Id = Student1Id,
                Name = "Nguyễn Văn An",
                StudentCode = "SV2452001"
            },
            new Student
            {
                Id = Student2Id,
                Name = "Trần Thị Bình",
                StudentCode = "SV2452002"
            }
        };

        foreach (var student in sampleStudents)
        {
            bool exists = await db.Students.AnyAsync(
                s => s.Id == student.Id || s.StudentCode == student.StudentCode,
                cancellationToken);
            if (!exists)
            {
                await db.Students.AddAsync(student, cancellationToken);
            }
        }

        var sampleAssignments = new[]
        {
            new Assignment
            {
                Id = Assignment1Id,
                Title = "Mô tả cách một bài nộp được chuyển đến Grading Worker",
                Description = "Trình bày luồng xử lý từ Submission API đưa yêu cầu qua RabbitMQ để Grading Worker tiếp nhận và chấm điểm.",
                RequiredKeywords = "[{\"keyword\":\"Submission\",\"points\":3},{\"keyword\":\"RabbitMQ\",\"points\":4},{\"keyword\":\"Worker\",\"points\":3}]"
            },
            new Assignment
            {
                Id = Assignment2Id,
                Title = "Giải thích vai trò của Notification Service và SignalR",
                Description = "Nêu cách Notification Service nhận sự kiện từ RabbitMQ và đẩy thông báo thời gian thực qua SignalR cho sinh viên.",
                RequiredKeywords = "[{\"keyword\":\"Notification\",\"points\":4},{\"keyword\":\"SignalR\",\"points\":3},{\"keyword\":\"RabbitMQ\",\"points\":3}]"
            }
        };

        foreach (var assignment in sampleAssignments)
        {
            bool exists = await db.Assignments.AnyAsync(a => a.Id == assignment.Id, cancellationToken);
            if (!exists)
            {
                await db.Assignments.AddAsync(assignment, cancellationToken);
            }
        }

        await db.SaveChangesAsync(cancellationToken);

        var sampleSubmissions = new[]
        {
            new Submission
            {
                Id = Submission1Id,
                StudentId = Student1Id,
                AssignmentId = Assignment1Id,
                Content = "Bài nộp đang chờ xử lý qua hàng đợi RabbitMQ.",
                SubmittedAt = new DateTimeOffset(2026, 11, 30, 0, 0, 0, TimeSpan.Zero),
                Status = SubmissionStatus.Submitted,
                Score = null,
                Feedback = null,
                GradedAt = null
            },
            new Submission
            {
                Id = Submission2Id,
                StudentId = Student2Id,
                AssignmentId = Assignment1Id,
                Content = "Submission API gửi yêu cầu qua RabbitMQ để Grading Worker nhận.",
                SubmittedAt = new DateTimeOffset(2026, 11, 30, 0, 5, 0, TimeSpan.Zero),
                Status = SubmissionStatus.Graded,
                Score = 10m,
                Feedback = "Tìm thấy 3/3 từ khóa: Submission, RabbitMQ, Worker.",
                GradedAt = new DateTimeOffset(2026, 11, 30, 0, 5, 2, TimeSpan.Zero)
            }
        };

        foreach (var submission in sampleSubmissions)
        {
            bool exists = await db.Submissions.AnyAsync(sub => sub.Id == submission.Id, cancellationToken);
            if (!exists)
            {
                await db.Submissions.AddAsync(submission, cancellationToken);
            }
        }

        await db.SaveChangesAsync(cancellationToken);
    }
}

