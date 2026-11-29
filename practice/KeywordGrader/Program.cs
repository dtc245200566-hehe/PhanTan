using System.Text;

namespace KeywordGrader;

/// <summary>
/// Quy tắc chấm điểm dựa trên một từ khóa và số điểm tương ứng.
/// </summary>
public class KeywordRule
{
    public string Keyword { get; set; } = string.Empty;
    public int Points { get; set; }
}

/// <summary>
/// Kết quả chấm điểm cho một bài nộp.
/// </summary>
public class GradingResult
{
    public int Score { get; set; }
    public int MaxScore { get; set; }
    public bool IsEmpty { get; set; }
    public List<string> MatchedKeywords { get; set; } = new();
}

internal class Program
{
    static void Main(string[] args)
    {
        Console.InputEncoding = Encoding.UTF8;
        Console.OutputEncoding = Encoding.UTF8;

        List<KeywordRule> rules = new()
        {
            new KeywordRule { Keyword = "Submission", Points = 3 },
            new KeywordRule { Keyword = "RabbitMQ", Points = 4 },
            new KeywordRule { Keyword = "Worker", Points = 3 }
        };

        Console.WriteLine("Đề bài: Mô tả cách một bài nộp được chuyển đến Grading Worker");
        Console.Write("Nhập nội dung bài làm: ");
        string? submissionContent = Console.ReadLine();

        GradingResult result = GradeSubmission(submissionContent, rules);

        if (result.IsEmpty)
        {
            Console.WriteLine("Thông báo: Bài làm trống hoặc chỉ chứa khoảng trắng.");
        }

        Console.WriteLine($"Điểm: {result.Score}/{result.MaxScore}");
        if (result.MatchedKeywords.Count > 0)
        {
            Console.WriteLine($"Từ khóa tìm thấy: {string.Join(", ", result.MatchedKeywords)}");
        }
        else
        {
            Console.WriteLine("Từ khóa tìm thấy: Không có");
        }
    }

    /// <summary>
    /// Chấm điểm nội dung bài làm dựa trên danh sách quy tắc từ khóa.
    /// Mỗi từ khóa chỉ cộng điểm một lần khi xuất hiện (không phân biệt hoa/thường).
    /// </summary>
    static GradingResult GradeSubmission(string? submissionContent, List<KeywordRule> rules)
    {
        int maxScore = 0;
        foreach (KeywordRule rule in rules)
        {
            maxScore += rule.Points;
        }

        if (string.IsNullOrWhiteSpace(submissionContent))
        {
            return new GradingResult
            {
                Score = 0,
                MaxScore = maxScore,
                IsEmpty = true
            };
        }

        int totalScore = 0;
        List<string> matchedKeywords = new();

        foreach (KeywordRule rule in rules)
        {
            if (submissionContent.Contains(rule.Keyword, StringComparison.OrdinalIgnoreCase))
            {
                totalScore += rule.Points;
                matchedKeywords.Add(rule.Keyword);
            }
        }

        return new GradingResult
        {
            Score = totalScore,
            MaxScore = maxScore,
            IsEmpty = false,
            MatchedKeywords = matchedKeywords
        };
    }
}

