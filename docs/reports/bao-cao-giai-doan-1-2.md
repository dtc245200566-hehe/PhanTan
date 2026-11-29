# Báo cáo Giai đoạn 1.2 — Học C# và .NET ở mức đủ dùng

**Đề tài 15:** Hệ thống nộp bài và chấm bài tự động (`AutoGradingSystem`)  
**Thành phần thực hành:** Console App `KeywordGrader` (mô phỏng logic tính điểm của `Grading Worker`)  
**Nền tảng:** C# / .NET 10 (`net10.0`)

---

## 1. Giới thiệu C#, .NET và lý do lựa chọn công nghệ

### 1.1. Phân biệt C#, .NET, .NET SDK và ASP.NET Core

| Thành phần | Vai trò và bản chất | Ví dụ / Ý nghĩa trong thực tế |
| --- | --- | --- |
| **C#** | Là **ngôn ngữ lập trình** hướng đối tượng, kiểu tĩnh (strongly-typed), cú pháp hiện đại do Microsoft phát triển. | Dùng để viết logic nghiệp vụ như class `KeywordRule`, method `GradeSubmission`, API endpoint, Worker. |
| **.NET** | Là **nền tảng phát triển và môi trường thực thi (runtime + thư viện chuẩn BCL)** để chạy ứng dụng đa nền tảng (Windows, Linux, macOS). | Cung cấp CLR (quản lý bộ nhớ, Garbage Collection), kiểu dữ liệu cơ bản (`string`, `List<T>`), `System.Text.Json`, `async/await`. |
| **.NET SDK** | Là **bộ công cụ phát triển phần mềm (Software Development Kit)** gồm compiler, CLI (`dotnet`), thư viện tham chiếu và runtime để viết, build và chạy ứng dụng .NET. | Trên máy hiện tại đang cài .NET SDK `10.0.401` và `10.0.403`, cung cấp các lệnh `dotnet build`, `dotnet run`. |
| **ASP.NET Core** | Là **web framework** chạy trên nền tảng .NET, chuyên dùng để xây dựng Web API, Web App và ứng dụng thời gian thực (SignalR). | Dùng để xây dựng `Submission API` (nhận bài nộp qua REST) và `Notification Service` (đẩy thông báo qua SignalR) trong đề tài 15. |

### 1.2. Lý do lựa chọn .NET 10 và Minimal API cho đề tài 15

- **Phù hợp yêu cầu kỹ thuật của học phần:** Tài liệu hướng dẫn chung quy định sử dụng ngôn ngữ C#, nền tảng `.NET 10` và `ASP.NET Core Minimal API` cho các service độc lập đóng gói bằng Docker.
- **Tối ưu cho kiến trúc hướng dịch vụ phân tán:**
  - **Minimal API** giảm bớt boilerplate code so với mô hình Controller truyền thống, giúp định nghĩa trực tiếp và gọn nhẹ các endpoint tối thiểu của đề tài (`GET /assignments`, `POST /assignments/{id}/submissions`, `GET /submissions/{id}`, `GET /students/{studentId}/submissions`).
  - **.NET 10** hỗ trợ tốt hiệu năng cao, xử lý bất đồng bộ (`async/await`) mượt mà cho các tác vụ I/O (nhận request HTTP, publish/consume message qua RabbitMQ, truy vấn PostgreSQL), đồng thời tích hợp sẵn `BackgroundService` để triển khai `Grading Worker` chạy độc lập.
  - **Đa nền tảng và dễ container hóa:** Ứng dụng `.NET 10` build và chạy nhất quán trong các Linux container thông qua Dockerfile và `docker-compose.yml`.

---

## 2. Quy tắc chấm điểm dự kiến

### 2.1. Bài tập mẫu và bảng điểm

Bài tập mẫu được dùng để mô phỏng trong giai đoạn này: **Mô tả cách một bài nộp được chuyển đến Grading Worker**.

| STT | Từ khóa | Điểm |
| --- | --- | ---: |
| 1 | `Submission` | 3 |
| 2 | `RabbitMQ` | 4 |
| 3 | `Worker` | 3 |
| **Tổng** | | **10** |

### 2.2. Cách so khớp và xử lý

1. **Kiểm tra bài làm trống:** Nếu nội dung nhập vào rỗng (`null`, `""`) hoặc chỉ chứa khoảng trắng (dấu cách, tab) qua `string.IsNullOrWhiteSpace`, chương trình trả về `0/10` kèm thông báo bài làm trống.
2. **So khớp chuỗi con không phân biệt hoa/thường:** Chương trình dùng `submissionContent.Contains(rule.Keyword, StringComparison.OrdinalIgnoreCase)`. Nhờ đó `rabbitmq`, `RABBITMQ` và `RabbitMQ` đều được tính hợp lệ như nhau.
3. **Cộng điểm tối đa một lần cho mỗi từ khóa:** Do chương trình duyệt từng phần tử trong danh sách quy tắc `List<KeywordRule>`, dù một từ khóa xuất hiện nhiều lần trong bài làm (ví dụ `rabbitmq RABBITMQ`), quy tắc tương ứng chỉ cộng điểm đúng **1 lần**.

### 2.3. Giới hạn của cách chấm theo từ khóa

- **Không hiểu ngữ nghĩa và ngữ cảnh:** Sinh viên có thể viết câu sai bản chất (ví dụ: *"Hệ thống không dùng RabbitMQ và không có Worker"*) nhưng vẫn đạt điểm vì bài làm có chứa đủ từ khóa.
- **Khớp nhầm chuỗi con (substring matching):** Vì dùng `Contains`, một từ khóa ngắn có thể vô tình khớp bên trong một từ khác không liên quan.
- **Không xử lý lỗi chính tả và từ đồng nghĩa:** Nếu viết sai chính tả (ví dụ `RabittMQ`) hoặc dùng thuật ngữ tương đương (ví dụ *"hàng đợi thông điệp"*, *"tiến trình nền"*), hệ thống không ghi nhận điểm.
- **Không đánh giá được chất lượng lập luận hoặc mã nguồn thực thi:** Chỉ phù hợp để mô phỏng quy trình chấm tự động giả lập ở quy mô bài tập phân tán, chưa thay thế được bộ test đơn vị (unit test) hoặc chấm ngữ nghĩa thực tế.

---

## 3. Giải thích cách chương trình sử dụng các khái niệm C#/.NET

Mã nguồn chính nằm tại `PhanTan/practice/KeywordGrader/Program.cs` (target framework `net10.0`):

- **Biến (Variable):** Dùng để lưu giữ giá trị tạm thời trong bộ nhớ khi chương trình chạy, ví dụ `rules`, `submissionContent`, `result`, `maxScore`, `totalScore`, `matchedKeywords`.
- **Kiểu dữ liệu (Data Type):** Xác định loại giá trị và phép toán hợp lệ của biến, gồm `string` (chuỗi văn bản), `string?` (chuỗi có thể `null` từ `Console.ReadLine()`), `int` (số nguyên lưu điểm), `bool` (trạng thái `IsEmpty`), và các kiểu tham chiếu như `List<KeywordRule>`, `List<string>`, `GradingResult`.
- **Điều kiện (`if` / `else`):** Rẽ nhánh luồng thực thi dựa trên biểu thức đúng/sai. Ví dụ trong `GradeSubmission`:
  - `if (string.IsNullOrWhiteSpace(submissionContent))` để xử lý bài làm trống và trả kết quả `0/10` sớm.
  - `if (submissionContent.Contains(rule.Keyword, StringComparison.OrdinalIgnoreCase))` để quyết định cộng điểm và thêm từ khóa vào danh sách tìm thấy.
- **Vòng lặp (`foreach`):** Lặp qua từng quy tắc trong `List<KeywordRule>` để tính tổng điểm tối đa (`maxScore`) và kiểm tra sự xuất hiện của từng từ khóa trong bài làm.
- **`class`:** Bản thiết kế định nghĩa cấu trúc dữ liệu và hành vi của đối tượng. Chương trình định nghĩa:
  - `KeywordRule`: mô tả một quy tắc chấm gồm từ khóa và số điểm.
  - `GradingResult`: đóng gói kết quả chấm gồm điểm đạt được, điểm tối đa, cờ bài làm trống và danh sách từ khóa khớp.
  - `Program`: chứa điểm vào `Main` và logic chấm `GradeSubmission`.
- **`property`:** Thuộc tính có `get; set;` của một class giúp đọc/ghi dữ liệu có kiểm soát, chẳng hạn `Keyword` (`string`) và `Points` (`int`) trong `KeywordRule`; `Score`, `MaxScore`, `IsEmpty`, `MatchedKeywords` trong `GradingResult`.
- **`method`:** Khối lệnh đặt tên thực hiện một nhiệm vụ cụ thể:
  - `Main(string[] args)`: thiết lập bảng quy tắc, đọc dữ liệu đầu vào từ Console, gọi `GradeSubmission` và in kết quả ra màn hình.
  - `GradeSubmission(string? submissionContent, List<KeywordRule> rules)`: nhận nội dung bài làm cùng danh sách quy tắc, trả về đối tượng `GradingResult`.
- **`object`:** Thực thể cụ thể được tạo ra từ `class` bằng từ khóa `new`, ví dụ `new KeywordRule { Keyword = "RabbitMQ", Points = 4 }` hay `new GradingResult { Score = totalScore, ... }`.
- **`List` (`List<T>`):** Tập hợp động (generic collection) cho phép lưu nhiều phần tử cùng kiểu và dễ duyệt bằng `foreach`. Chương trình dùng `List<KeywordRule>` để chứa bộ tiêu chí chấm và `List<string>` để thu thập các từ khóa tìm thấy.

---

## 4. Minh họa JSON và giải thích `async/await`

### 4.1. Minh họa JSON cho một kết quả chấm

Khi chuyển sang kiến trúc phân tán (từ `Grading Worker` phát sự kiện qua RabbitMQ hoặc lưu vào PostgreSQL / trả về qua `Submission API`), kết quả chấm của `KeywordGrader` có thể được tuần tự hóa thành JSON như sau:

```json
{
  "score": 7,
  "maxScore": 10,
  "isEmpty": false,
  "matchedKeywords": [
    "RabbitMQ",
    "Worker"
  ]
}
```

Trong hệ thống hoàn chỉnh của đề tài 15, payload JSON gắn với một bài nộp cụ thể sẽ mở rộng thêm thông tin định danh và trạng thái chấm:

```json
{
  "submissionId": "sub-20261129-001",
  "assignmentTitle": "Mô tả cách một bài nộp được chuyển đến Grading Worker",
  "status": "Graded",
  "score": 7,
  "maxScore": 10,
  "matchedKeywords": [
    "RabbitMQ",
    "Worker"
  ],
  "feedback": "Tìm thấy 2 từ khóa: RabbitMQ, Worker."
}
```

### 4.2. Giải thích `async/await` qua ví dụ đọc tệp / gọi API

Trong ứng dụng phân tán, nhiều thao tác như **đọc tệp cấu hình/bài làm** hoặc **gọi HTTP API / gửi message RabbitMQ** là tác vụ I/O tốn thời gian chờ phản hồi từ ổ đĩa hoặc mạng. Nếu chạy đồng bộ, luồng (thread) hiện tại sẽ bị chặn (block) không làm được việc khác.

Cơ chế `async/await` cho phép hàm tạm nhả luồng trong lúc chờ I/O hoàn tất và tiếp tục thực thi phần còn lại ngay khi có kết quả:

```csharp
using System.Net.Http.Json;

// Ví dụ 1: Đọc nội dung bài làm từ tệp văn bản bất đồng bộ
async Task<string> ReadSubmissionFileAsync(string filePath)
{
    string content = await File.ReadAllTextAsync(filePath);
    return content;
}

// Ví dụ 2: Gọi Submission API để lấy thông tin bài nộp bất đồng bộ
async Task<string> FetchSubmissionAsync(HttpClient httpClient, string submissionId)
{
    HttpResponseMessage response = await httpClient.GetAsync($"/submissions/{submissionId}");
    response.EnsureSuccessStatusCode();

    string jsonBody = await response.Content.ReadAsStringAsync();
    return jsonBody;
}
```

- Từ khóa **`async`** đánh dấu phương thức có thể thực hiện thao tác bất đồng bộ và trả về `Task` hoặc `Task<T>`.
- Từ khóa **`await`** tạm dừng phương thức tại điểm chờ I/O (như `File.ReadAllTextAsync` hoặc `httpClient.GetAsync`) mà **không khóa thread**, giúp server (`Submission API`) hoặc worker (`Grading Worker`) phục vụ được đồng thời nhiều yêu cầu hơn.

---

## 5. Kết quả build và kiểm thử thực tế

### 5.1. Thông tin project và trạng thái build

- **Đường dẫn project:** `PhanTan/practice/KeywordGrader` (`KeywordGrader.csproj`, `Program.cs`)
- **Đường dẫn báo cáo:** `PhanTan/docs/reports/bao-cao-giai-doan-1-2.md`
- **Target framework:** `net10.0` (kiểm chứng với .NET SDK `10.0.403`)
- **Trạng thái build (`dotnet build`):** Thành công (`Build succeeded. 0 Warning(s), 0 Error(s)`).

### 5.2. Bảng đối chiếu kết quả kiểm thử

| Ca | Nội dung nhập | Điểm mong đợi | Điểm thực tế | Từ khóa tìm thấy | Trạng thái |
| --- | --- | ---: | ---: | --- | --- |
| 1 | `Submission API gửi yêu cầu qua RabbitMQ để Grading Worker nhận.` | 10/10 | 10/10 | `Submission, RabbitMQ, Worker` | Đạt |
| 2 | `rabbitmq RABBITMQ worker` | 7/10 | 7/10 | `RabbitMQ, Worker` | Đạt |
| 3 | `Sinh viên nộp bài.` | 0/10 | 0/10 | `Không có` | Đạt |
| 4a | Dòng trống (`""`) | 0/10 | 0/10 (kèm thông báo bài làm trống) | `Không có` | Đạt |
| 4b | Dòng chỉ chứa dấu cách (`"     "`) | 0/10 | 0/10 (kèm thông báo bài làm trống) | `Không có` | Đạt |

### 5.3. Đoạn đầu ra Console thực tế

```text
=== CASE 1 ===
Đề bài: Mô tả cách một bài nộp được chuyển đến Grading Worker
Nhập nội dung bài làm: Điểm: 10/10
Từ khóa tìm thấy: Submission, RabbitMQ, Worker

=== CASE 2 ===
Đề bài: Mô tả cách một bài nộp được chuyển đến Grading Worker
Nhập nội dung bài làm: Điểm: 7/10
Từ khóa tìm thấy: RabbitMQ, Worker

=== CASE 3 ===
Đề bài: Mô tả cách một bài nộp được chuyển đến Grading Worker
Nhập nội dung bài làm: Điểm: 0/10
Từ khóa tìm thấy: Không có

=== CASE 4a (Empty) ===
Đề bài: Mô tả cách một bài nộp được chuyển đến Grading Worker
Nhập nội dung bài làm: Thông báo: Bài làm trống hoặc chỉ chứa khoảng trắng.
Điểm: 0/10
Từ khóa tìm thấy: Không có

=== CASE 4b (Spaces) ===
Đề bài: Mô tả cách một bài nộp được chuyển đến Grading Worker
Nhập nội dung bài làm: Thông báo: Bài làm trống hoặc chỉ chứa khoảng trắng.
Điểm: 0/10
Từ khóa tìm thấy: Không có
```

### 5.4. Lệnh chạy lại bản đã build để tự nhập thử

Chạy tại thư mục gốc của workspace (`d:\Projects\AutoGradingSystem`) hoặc bên trong thư mục repo `PhanTan`:

```powershell
dotnet run --project PhanTan\practice\KeywordGrader\KeywordGrader.csproj --no-build
```

