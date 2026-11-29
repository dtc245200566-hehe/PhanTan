# Báo cáo Giai đoạn 1.4 — Khởi tạo dự án và cơ sở dữ liệu

**Đề tài 15:** Hệ thống nộp bài và chấm bài tự động (`AutoGradingSystem`)  
**Nền tảng:** .NET 10 (`net10.0`), Entity Framework Core `10.0.15`, Npgsql `10.0.4`, PostgreSQL 17, RabbitMQ 4.4.1  
**Solution:** `AutoGradingSystem.slnx`

---

## 1. Cấu trúc Solution

Solution được khởi tạo theo cấu trúc dự án đề tài 15 tại tệp [AutoGradingSystem.slnx](../AutoGradingSystem.slnx), gồm **4 ứng dụng độc lập** và **1 thư viện dùng chung**, tất cả đều nhắm mục tiêu `net10.0`:

```text
PhanTan/
├── AutoGradingSystem.slnx
├── docker-compose.yml
├── .env.example
├── .gitignore
├── src/
│   ├── Shared/                 (Class Library: Entities, AppDbContext, Migrations, Seeder, Contracts)
│   ├── Submission.Api/         (ASP.NET Core Minimal API + EF Design host)
│   ├── Grading.Worker/         (.NET Worker Service)
│   ├── Notification.Service/   (ASP.NET Core Web + SignalR)
│   └── Student.Web/            (ASP.NET Core Web phục vụ giao diện HTML/CSS/JS)
└── docs/
    ├── bao-cao-giai-doan-1-4.md
    └── evidence/
        └── stage-1-4-verification.txt
```

### 1.1. Vai trò và tham chiếu chính của từng Project

| Project | Loại project | Vai trò trong hệ thống | Tham chiếu Project & NuGet chính |
| --- | --- | --- | --- |
| **`Shared`** | Class Library (`Microsoft.NET.Sdk`) | Chứa entity (`Student`, `Assignment`, `Submission`), hằng trạng thái (`SubmissionStatus`), message contract (`GradingRequestedMessage`, `GradingCompletedMessage`), `AppDbContext`, EF Core migrations và `DatabaseSeeder`. | `Microsoft.EntityFrameworkCore` (`10.0.15`), `Npgsql.EntityFrameworkCore.PostgreSQL` (`10.0.4`) |
| **`Submission.Api`** | ASP.NET Core Minimal API (`Microsoft.NET.Sdk.Web`) | Tiếp nhận REST API bài tập/bài nộp, lưu bài nộp với trạng thái `Submitted`, đẩy yêu cầu chấm vào RabbitMQ; đồng thời đóng vai trò startup project cho `dotnet ef` và hỗ trợ tham số `--seed`. | Tham chiếu `Shared`; `Microsoft.EntityFrameworkCore.Design` (`10.0.15`) |
| **`Grading.Worker`** | Worker Service (`Microsoft.NET.Sdk.Worker`) | Tiến trình chạy nền (`BackgroundService`) nhận thông điệp `grading.requested`, đọc `RequiredKeywords` từ DB, chấm điểm giả lập, lưu kết quả và phát sự kiện `grading.completed`. | Tham chiếu `Shared`; `Microsoft.Extensions.Hosting` (`10.0.14`) |
| **`Notification.Service`** | ASP.NET Core Web (`Microsoft.NET.Sdk.Web`) | Lắng nghe sự kiện `grading.completed` từ RabbitMQ và đẩy thông báo thời gian thực xuống trình duyệt qua SignalR (`AddSignalR()`). | Tham chiếu `Shared` |
| **`Student.Web`** | Web App (`Microsoft.NET.Sdk.Web`) | Phục vụ giao diện sinh viên (`wwwroot/index.html`, HTML/CSS/JavaScript) qua static files. | Không tham chiếu DB hay RabbitMQ |

### 1.2. Giải thích công dụng các lệnh .NET CLI đã dùng

| Lệnh | Công dụng |
| --- | --- |
| `dotnet new sln` | Tạo tệp solution mới (`AutoGradingSystem.slnx`) để gom nhóm, restore và build đồng thời nhiều project. |
| `dotnet new web` | Khởi tạo project ASP.NET Core trống (`Microsoft.NET.Sdk.Web`), dùng cho `Submission.Api` (Minimal API), `Notification.Service` (SignalR) và `Student.Web` (Static Web App). |
| `dotnet new worker` | Khởi tạo project dịch vụ chạy nền (`Microsoft.NET.Sdk.Worker` kèm `BackgroundService`), dùng cho `Grading.Worker`. |
| `dotnet new classlib` | Khởi tạo thư viện lớp dùng chung (`Shared`) để chia sẻ model, `AppDbContext`, migration và message contract giữa các service. |
| `dotnet sln add` | Đăng ký các tệp `.csproj` vào solution `AutoGradingSystem.slnx` để lệnh `dotnet build` / `dotnet restore` ở cấp solution nhận diện toàn bộ dự án. |
| `dotnet ef` | Công cụ CLI của Entity Framework Core (`dotnet-ef 10.0.14`) dùng để sinh mã migration (`dotnet ef migrations add`) từ `AppDbContext` và cập nhật schema lên PostgreSQL (`dotnet ef database update`). |

---

## 2. Thiết kế cơ sở dữ liệu và hạ tầng phát triển

### 2.1. Hạ tầng Docker Compose (PostgreSQL & RabbitMQ)

Tệp [docker-compose.yml](../docker-compose.yml) khởi chạy 2 container hạ tầng trên bridge network `autograding-net`, ánh xạ cổng ra `localhost` để các ứng dụng .NET chạy trực tiếp trên Windows kết nối được:

- **`postgres` (`autograding-postgres`, image `postgres:17-alpine`):** cổng `5432:5432`, volume bền vững `postgres_data`, healthcheck `pg_isready`.
- **`rabbitmq` (`autograding-rabbitmq`, image `rabbitmq:4-management-alpine`):** cổng AMQP `5672:5672` và Management UI `15672:15672`, volume bền vững `rabbitmq_data`, healthcheck `rabbitmq-diagnostics -q ping`.
- **Tách cấu hình khỏi mã nguồn:** Thông số mẫu đặt tại [.env.example](../.env.example); các project đọc `ConnectionStrings:DefaultConnection` và `RabbitMQ:*` từ `IConfiguration` / biến môi trường (`.env` được bỏ qua trong [.gitignore](../.gitignore)).

### 2.2. Mô hình dữ liệu dùng chung và Migration

- `Submission.Api` và `Grading.Worker` dùng chung một `AppDbContext` (`src/Shared/Data/AppDbContext.cs`) và một bộ migration duy nhất (`src/Shared/Data/Migrations/20261129174702_InitialCreate.cs`).
- Hai quan hệ **1–N** từ `Students` và `Assignments` tới `Submissions` dùng `DeleteBehavior.Restrict` để tránh xóa dây chuyền ngoài ý muốn.
- Cột `Status` mặc định là `"Submitted"`; các cột kết quả (`Score`, `Feedback`, `GradedAt`) cho phép `NULL` khi bài nộp chưa được chấm.
- Cơ chế seed mẫu (`DatabaseSeeder.SeedAsync` trong `src/Shared/Data/DatabaseSeeder.cs`) kiểm tra tồn tại theo `Id` (và `StudentCode` đối với `Students`) trước khi chèn nên chạy lặp lại (`dotnet run --project src/Submission.Api/Submission.Api.csproj -- --seed`) vẫn bảo toàn dữ liệu hiện có và chỉ giữ 1 bản ghi cho mỗi mẫu.

---

## 3. Từ điển dữ liệu

### 3.1. Bảng `Students`

| Cột | Kiểu PostgreSQL | Kiểu C# | Khóa / Ràng buộc | Cho phép NULL | Ý nghĩa |
| --- | --- | --- | --- | --- | --- |
| `Id` | `uuid` | `Guid` | `PK` | Không (`NOT NULL`) | Định danh duy nhất của sinh viên. |
| `Name` | `character varying(150)` | `string` | — | Không (`NOT NULL`) | Họ và tên sinh viên. |
| `StudentCode` | `character varying(50)` | `string` | `UNIQUE` (`IX_Students_StudentCode`) | Không (`NOT NULL`) | Mã số sinh viên, không trùng lặp. |

### 3.2. Bảng `Assignments`

| Cột | Kiểu PostgreSQL | Kiểu C# | Khóa / Ràng buộc | Cho phép NULL | Ý nghĩa |
| --- | --- | --- | --- | --- | --- |
| `Id` | `uuid` | `Guid` | `PK` | Không (`NOT NULL`) | Định danh duy nhất của bài tập. |
| `Title` | `character varying(200)` | `string` | — | Không (`NOT NULL`) | Tiêu đề bài tập. |
| `Description` | `text` | `string` | — | Không (`NOT NULL`) | Mô tả chi tiết yêu cầu đề bài. |
| `RequiredKeywords` | `jsonb` | `string` | — | Không (`NOT NULL`) | Danh sách từ khóa và trọng số điểm dạng mảng JSON, ví dụ `[{"keyword":"Submission","points":3},...]`. |

### 3.3. Bảng `Submissions`

| Cột | Kiểu PostgreSQL | Kiểu C# | Khóa / Ràng buộc | Cho phép NULL | Ý nghĩa |
| --- | --- | --- | --- | --- | --- |
| `Id` | `uuid` | `Guid` | `PK` | Không (`NOT NULL`) | Định danh duy nhất của bài nộp. |
| `StudentId` | `uuid` | `Guid` | `FK -> Students(Id)` (`RESTRICT`) | Không (`NOT NULL`) | Mã sinh viên đã nộp bài. |
| `AssignmentId` | `uuid` | `Guid` | `FK -> Assignments(Id)` (`RESTRICT`) | Không (`NOT NULL`) | Mã bài tập tương ứng với bài nộp. |
| `Content` | `text` | `string` | — | Không (`NOT NULL`) | Nội dung bài làm sinh viên gửi lên. |
| `SubmittedAt` | `timestamp with time zone` | `DateTimeOffset` | — | Không (`NOT NULL`) | Thời điểm `Submission.Api` tiếp nhận bài nộp (UTC). |
| `Status` | `character varying(30)` | `string` | Default `'Submitted'` | Không (`NOT NULL`) | Trạng thái xử lý: `Submitted`, `Grading`, `Graded`, `Failed`. |
| `Score` | `numeric(5,2)` | `decimal?` | — | Có (`NULL`) | Điểm số chấm được (để trống trước khi chấm xong). |
| `Feedback` | `text` | `string?` | — | Có (`NULL`) | Nhận xét hoặc danh sách từ khóa tìm thấy / lý do lỗi. |
| `GradedAt` | `timestamp with time zone` | `DateTimeOffset?` | — | Có (`NULL`) | Thời điểm `Grading.Worker` hoàn tất chấm (để trống trước khi chấm). |

---

## 4. Kết quả kiểm chứng và minh chứng thực tế

### 4.1. Kết quả build Solution
Lệnh `dotnet build AutoGradingSystem.slnx --no-restore` thành công cho cả 5 project (`Shared`, `Student.Web`, `Grading.Worker`, `Notification.Service`, `Submission.Api`) với **0 Warning(s), 0 Error(s)**.

### 4.2. Trạng thái container (`docker compose ps`) và RabbitMQ

```text
NAME                   IMAGE                          COMMAND                  SERVICE    CREATED         STATUS                   PORTS
autograding-postgres   postgres:17-alpine             "docker-entrypoint.s…"   postgres   6 minutes ago   Up 5 minutes (healthy)   0.0.0.0:5432->5432/tcp, [::]:5432->5432/tcp
autograding-rabbitmq   rabbitmq:4-management-alpine   "docker-entrypoint.s…"   rabbitmq   6 minutes ago   Up 5 minutes (healthy)   0.0.0.0:5672->5672/tcp, [::]:5672->5672/tcp, 0.0.0.0:15672->15672/tcp, [::]:15672->15672/tcp
```

- RabbitMQ kiểm tra qua `rabbitmq-diagnostics -q ping` trả về **`Ping succeeded`**, Management API `http://localhost:15672/api/overview` xác nhận **RabbitMQ Version `4.4.1`**.

### 4.3. Kiểm chứng PostgreSQL và dữ liệu mẫu (sau khi seed idempotent 2 lần)

| Bảng | Số bản ghi mẫu | Ghi chú kiểm chứng |
| --- | ---: | --- |
| `Students` | 2 | `SV2452001` (Nguyễn Văn An), `SV2452002` (Trần Thị Bình) |
| `Assignments` | 2 | Đề 1 (quy tắc từ khóa Giai đoạn 1.2) và Đề 2 (Notification Service & SignalR) |
| `Submissions` | 2 | 1 bản ghi trạng thái `Submitted` (`Score`, `Feedback`, `GradedAt` đều `NULL`); 1 bản ghi trạng thái `Graded` (`Score = 10.00`) |

Nhật ký đầu ra lệnh kiểm chứng thực tế đầy đủ được lưu tại: [stage-1-4-verification.txt](evidence/stage-1-4-verification.txt).

### 4.4. Tình trạng ảnh minh chứng

Môi trường dòng lệnh hiện tại **thiếu công cụ chụp ảnh màn hình GUI**, nên không tạo được tệp ảnh chụp trực tiếp. Toàn bộ kết quả thật từ `dotnet build`, `docker compose ps`, `psql` và RabbitMQ đã được lưu trong [stage-1-4-verification.txt](evidence/stage-1-4-verification.txt). Hai ảnh cần bổ sung thủ công nếu nộp kèm ảnh chụp màn hình:
1. **Ảnh 1 (còn thiếu):** Ảnh chụp `docker compose ps` hoặc Docker Desktop hiển thị `autograding-postgres` và `autograding-rabbitmq` đang ở trạng thái `healthy`.
2. **Ảnh 2 (còn thiếu):** Ảnh chụp kết quả truy vấn `Students`, `Assignments`, `Submissions` trong `psql` hoặc công cụ quản lý PostgreSQL (pgAdmin/DBeaver).
