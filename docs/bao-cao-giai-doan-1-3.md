# Báo cáo Giai đoạn 1.3 — Phân tích yêu cầu và thiết kế hệ thống

**Đề tài 15:** Hệ thống nộp bài và chấm bài tự động (`AutoGradingSystem`)  
**Học phần:** Phát triển ứng dụng phân tán  
**Công nghệ cốt lõi:** C#, .NET 10, ASP.NET Core Minimal API, RabbitMQ, PostgreSQL, SignalR, Docker Compose

---

## Chương 1 – Giới thiệu đề tài

### 1.1. Bối cảnh và bài toán

Trong các hệ thống học tập và thực hành lập trình trực tuyến, sinh viên thường xuyên cần xem danh sách bài tập, nộp bài làm và nhận kết quả chấm điểm kèm nhận xét. Nếu xử lý việc tiếp nhận bài nộp và việc chấm bài đồng bộ trong cùng một HTTP request, hệ thống sẽ gặp ba vấn đề lớn:

1. **Nghẽn cổ chai tại API tiếp nhận:** Khi nhiều sinh viên nộp bài cùng lúc (đặc biệt sát hạn nộp), tiến trình web phải giữ kết nối chờ chấm xong mới trả phản hồi.
2. **Khó mở rộng độc lập:** Tải chấm bài tăng đột biến không thể tăng riêng số lượng tiến trình chấm mà không kéo theo cả API web.
3. **Rủi ro mất yêu cầu khi thành phần chấm gián đoạn:** Nếu dịch vụ chấm tạm dừng hoặc quá tải, request nộp bài có thể bị timeout và làm mất bài nộp của sinh viên.

Bài toán đặt ra là xây dựng một hệ thống phân tán tách biệt rõ ràng giữa **khâu tiếp nhận bài nộp** (phản hồi nhanh qua REST API), **khâu hàng đợi thông điệp** (truyền tải bất đồng bộ và bền vững qua RabbitMQ), **khâu chấm tự động** (Worker chạy nền độc lập) và **khâu thông báo kết quả** (đẩy thông báo thời gian thực tới sinh viên).

### 1.2. Mục tiêu đề tài

Xây dựng **Hệ thống nộp bài và chấm bài tự động (`AutoGradingSystem`)** đáp ứng đầy đủ các mục tiêu sau:

- Cho phép sinh viên tra cứu danh sách bài tập, nộp bài làm cho một bài tập, nhận thông báo chấm xong theo thời gian thực và tra cứu lại kết quả/lịch sử bài nộp.
- Tổ chức hệ thống thành các dịch vụ độc lập giao tiếp bất đồng bộ qua **RabbitMQ** và lưu trữ dữ liệu nhất quán trong cơ sở dữ liệu quan hệ.
- Áp dụng thuật toán chấm tự động giả lập dựa trên từ khóa bắt buộc của từng bài tập (kế thừa và mở rộng từ bộ quy tắc đã thử nghiệm ở Giai đoạn 1.2).
- Đóng gói mỗi dịch vụ bằng Dockerfile riêng, vận hành toàn bộ hệ thống (6 container) thông qua `docker-compose.yml` và có cơ chế phục hồi hợp lý khi một thành phần tạm dừng.

### 1.3. Phạm vi đề tài và phạm vi Giai đoạn 1.3

#### Phạm vi toàn hệ thống (Đề tài 15)
- **4 ứng dụng .NET / Web chạy độc lập:** `Submission.Api` (Minimal API), `Grading.Worker` (.NET `BackgroundService`), `Notification.Service` (RabbitMQ Consumer + SignalR Hub), `Student.Web` (giao diện sinh viên HTML/CSS/JS), dùng chung mô hình và contract tại `Shared`.
- **2 thành phần hạ tầng:** `RabbitMQ` (Message Broker) và `PostgreSQL` (Database).
- **Chức năng chấm bài:** Chấm tự động giả lập theo danh sách từ khóa trọng số của từng bài tập (`RequiredKeywords`), chưa thực thi biên dịch/chạy mã nguồn người dùng trong sandbox.

#### Phạm vi của Giai đoạn 1.3
Giai đoạn 1.3 tập trung hoàn toàn vào **phân tích yêu cầu, thiết kế kiến trúc phân tán, thiết kế cơ sở dữ liệu (ERD), đặc tả API, thiết kế thông điệp RabbitMQ và vòng đời trạng thái bài nộp**. Việc cài đặt mã nguồn các service hoàn chỉnh được thực hiện ở các giai đoạn tiếp theo dựa trên bộ tài liệu này.

### 1.4. Các quyết định thiết kế đề xuất

Dựa trên tài liệu `HUONG-DAN-CHUNG.md`, đặc tả `15-he-thong-nop-bai-va-cham-bai-tu-dong.md`, ảnh kiến trúc hệ thống và kết quả thực hành Giai đoạn 1.2 (`practice/KeywordGrader`), các lựa chọn kỹ thuật được chốt như sau:

| Hạng mục còn mở | Phương án đề xuất | Lý do lựa chọn |
| --- | --- | --- |
| **Loại Student Client** | **Web App (`Student.Web` — HTML/CSS/JS)** | Phù hợp với sơ đồ kiến trúc chính thức của dự án (`Student.Web` + Trình duyệt); trực quan cho sinh viên chọn bài tập, nhập nội dung, nhận popup realtime qua SignalR client và tra cứu lịch sử. (Vẫn có thể bổ sung `.http` / test script để kiểm thử API nhanh). |
| **Cơ sở dữ liệu** | **PostgreSQL** | Hỗ trợ tốt mô hình quan hệ 1–N (`Students`, `Assignments`, `Submissions`), có kiểu `jsonb` lưu `RequiredKeywords` linh hoạt, `timestamptz` chuẩn múi giờ, tương thích tốt với EF Core (`Npgsql`) và chạy nhẹ trong Docker container. |
| **Công nghệ Realtime** | **ASP.NET Core SignalR** | Tích hợp trực tiếp trong `.NET 10`, hỗ trợ tự động chọn giao thức (WebSockets, SSE, Long Polling), dễ phân nhóm kết nối theo `submissionId` hoặc `studentId` trong `Notification.Service`. |
| **Định dạng `RequiredKeywords`** | **JSON array gồm cặp `keyword` và `points`** | Kế thừa mô hình `KeywordRule { Keyword, Points }` ở Giai đoạn 1.2 (`Submission`: 3, `RabbitMQ`: 4, `Worker`: 3). Lưu JSON giúp mỗi bài tập tùy biến bộ từ khóa và trọng số điểm mà không phải tạo thêm bảng phụ. |
| **Quy tắc chấm từ khóa** | **Kế thừa Giai đoạn 1.2** | So khớp `Contains(..., StringComparison.OrdinalIgnoreCase)`, mỗi từ khóa chỉ cộng điểm 1 lần dù xuất hiện nhiều lần; bài rỗng hoặc toàn khoảng trắng đạt `0` điểm kèm thông báo bài làm trống. |

---

## Chương 3 – Phân tích yêu cầu và thiết kế ban đầu

### 3.1. Yêu cầu chức năng (8 chức năng bắt buộc)

| STT | Chức năng bắt buộc | Thành phần phụ trách chính | Mô tả xử lý tóm tắt |
| --- | --- | --- | --- |
| 1 | Tra cứu danh sách bài tập | `Student.Web`, `Submission.Api`, `PostgreSQL` | Giao diện gọi `GET /assignments`; `Submission.Api` đọc bảng `Assignments` và trả danh sách đề bài. |
| 2 | Nộp bài cho một bài tập | `Student.Web`, `Submission.Api` | Sinh viên nhập thông tin và gửi `POST /assignments/{id}/submissions`; API kiểm tra hợp lệ đầu vào và sự tồn tại của bài tập/sinh viên. |
| 3 | Tạo bài nộp ở trạng thái `Submitted` | `Submission.Api`, `PostgreSQL` | `Submission.Api` tạo bản ghi mới trong `Submissions` với `Status = "Submitted"`, `SubmittedAt = UTC now`, các trường điểm/nhận xét để `NULL`. |
| 4 | Đưa yêu cầu chấm vào RabbitMQ | `Submission.Api`, `RabbitMQ` | Ngay sau khi lưu DB thành công, `Submission.Api` publish thông điệp `grading.requested` vào RabbitMQ. |
| 5 | Worker chấm tự động theo quy tắc giả lập | `Grading.Worker`, `RabbitMQ`, `PostgreSQL` | `Grading.Worker` nhận `grading.requested`, lấy `RequiredKeywords` của bài tập và tính điểm theo quy tắc so khớp từ khóa. |
| 6 | Lưu điểm, nhận xét và trạng thái chấm | `Grading.Worker`, `PostgreSQL` | `Grading.Worker` cập nhật `Score`, `Feedback`, `Status = "Graded"` (hoặc `"Failed"` nếu lỗi hệ thống) và `GradedAt` vào bảng `Submissions`. |
| 7 | Phát sự kiện khi chấm hoàn thành | `Grading.Worker`, `RabbitMQ` | Sau khi lưu kết quả vào DB thành công, `Grading.Worker` publish sự kiện `grading.completed` vào RabbitMQ. |
| 8 | Gửi thông báo realtime cho sinh viên và cho phép tra cứu kết quả | `Notification.Service`, `Student.Web`, `Submission.Api` | `Notification.Service` nhận `grading.completed` và đẩy qua SignalR tới `Student.Web`; đồng thời sinh viên tra cứu kết quả qua `GET /submissions/{id}` hoặc `GET /students/{studentId}/submissions`. |

### 3.2. Đặc tả 4 API tối thiểu (`Submission.Api`)

Các API được xây dựng theo phong cách **ASP.NET Core Minimal API** trên `.NET 10`, định dạng dữ liệu JSON (`application/json`):

#### 1) `GET /assignments`
- **Mục đích:** Lấy danh sách các bài tập hiện có để sinh viên lựa chọn và xem mô tả đề bài.
- **Dữ liệu vào:** Không yêu cầu tham số bắt buộc (có thể mở rộng phân trang tùy chọn sau này).
- **Dữ liệu trả về chính (`200 OK`):** Mảng JSON gồm các bài tập (`id`, `title`, `description`, `maxScore` hoặc danh sách từ khóa công khai nếu cần).
  ```json
  [
    {
      "id": "a1b2c3d4-0000-0000-0000-000000000001",
      "title": "Mô tả cách một bài nộp được chuyển đến Grading Worker",
      "description": "Trình bày luồng xử lý từ Submission API qua RabbitMQ tới Grading Worker.",
      "maxScore": 10
    }
  ]
  ```

#### 2) `POST /assignments/{id}/submissions`
- **Mục đích:** Tiếp nhận bài làm của sinh viên cho bài tập có mã `{id}`, lưu trạng thái `Submitted` và đưa yêu cầu chấm vào RabbitMQ.
- **Dữ liệu vào:**
  - Path parameter: `id` (`Guid` — mã bài tập `AssignmentId`).
  - JSON Body:
    ```json
    {
      "studentId": "s1111111-0000-0000-0000-000000000001",
      "content": "Submission API gửi yêu cầu qua RabbitMQ để Grading Worker nhận."
    }
    ```
    *(Lưu ý: Nếu cho phép truyền `studentCode` thay cho `studentId`, API có thể hỗ trợ tra cứu trước khi tạo bản ghi; ở mức tối thiểu chuẩn theo ERD là `studentId` và `content`.)*
- **Dữ liệu trả về chính:**
  - **`201 Created`** (kèm header `Location: /submissions/{submissionId}`): Trả mã bài nộp, trạng thái `Submitted` và thời điểm nộp `submittedAt`.
    ```json
    {
      "submissionId": "sub-9999-0001",
      "assignmentId": "a1b2c3d4-0000-0000-0000-000000000001",
      "studentId": "s1111111-0000-0000-0000-000000000001",
      "status": "Submitted",
      "submittedAt": "2026-11-30T00:30:00Z"
    }
    ```
  - **`400 Bad Request`:** Khi thiếu `studentId` hoặc `content` bị `null` (trường hợp chuỗi rỗng/khoảng trắng vẫn có thể chấp nhận nộp để Worker chấm `0/10` hoặc validate theo cấu hình; đề xuất cho phép chuỗi rỗng nếu đã nhấn nộp, hoặc quy ước nhất quán từ đầu).
  - **`404 Not Found`:** Khi `AssignmentId` (`{id}`) hoặc `StudentId` không tồn tại trong DB.

#### 3) `GET /submissions/{id}`
- **Mục đích:** Tra cứu chi tiết một bài nộp và kết quả chấm hiện tại của bài nộp đó.
- **Dữ liệu vào:** Path parameter `id` (`Guid` — mã bài nộp `SubmissionId`).
- **Dữ liệu trả về chính:**
  - **`200 OK`:** Thông tin bài nộp kèm `status`, `score`, `feedback`, `gradedAt` (các trường kết quả có giá trị `null` khi bài chưa chấm xong).
    ```json
    {
      "id": "sub-9999-0001",
      "studentId": "s1111111-0000-0000-0000-000000000001",
      "assignmentId": "a1b2c3d4-0000-0000-0000-000000000001",
      "content": "Submission API gửi yêu cầu qua RabbitMQ để Grading Worker nhận.",
      "submittedAt": "2026-11-30T00:30:00Z",
      "status": "Graded",
      "score": 10,
      "feedback": "Tìm thấy 3/3 từ khóa: Submission, RabbitMQ, Worker.",
      "gradedAt": "2026-11-30T00:30:02Z"
    }
    ```
  - **`404 Not Found`:** Không tìm thấy bài nộp có mã `{id}`.

#### 4) `GET /students/{studentId}/submissions`
- **Mục đích:** Tra cứu danh sách toàn bộ bài nộp (và kết quả chấm tương ứng) của một sinh viên, sắp xếp mới nhất trước.
- **Dữ liệu vào:** Path parameter `studentId` (`Guid` — mã sinh viên).
- **Dữ liệu trả về chính:**
  - **`200 OK`:** Mảng JSON các bài nộp thuộc về sinh viên đó (mỗi phần tử gồm `id`, `assignmentId`, `assignmentTitle`, `submittedAt`, `status`, `score`, `feedback`, `gradedAt`).
  - **`404 Not Found`:** Nếu `studentId` không tồn tại trong bảng `Students`.

### 3.3. Ràng buộc kỹ thuật và yêu cầu phi chức năng

#### Ràng buộc kỹ thuật bắt buộc
- **Ngôn ngữ & nền tảng:** C#, `.NET 10` (`net10.0`).
- **API Framework:** `ASP.NET Core Minimal API` cho `Submission.Api`.
- **Message Broker:** `RabbitMQ` (giao thức AMQP) cho giao tiếp bất đồng bộ giữa `Submission.Api`, `Grading.Worker` và `Notification.Service`.
- **Quản lý mã nguồn:** `Git` với lịch sử commit rõ ràng theo các nhánh (`main`, `develop`, nhánh tính năng `feat_*`).

#### Yêu cầu phi chức năng về triển khai, cấu hình, theo dõi và phục hồi

1. **Tổ chức service độc lập & Container hóa:**
   - 4 ứng dụng (`Submission.Api`, `Grading.Worker`, `Notification.Service`, `Student.Web`) chạy thành các tiến trình độc lập, không gộp chung vào một executable.
   - Mỗi service .NET (`Submission.Api`, `Grading.Worker`, `Notification.Service`) có **Dockerfile riêng** (multi-stage build với SDK 10.0 và runtime/aspnet 10.0). `Student.Web` có Dockerfile riêng phục vụ tĩnh (ví dụ Nginx).
   - Toàn bộ 6 container (`student-web`, `submission-api`, `grading-worker`, `notification-service`, `rabbitmq`, `postgres`) được định nghĩa trong `docker-compose.yml`.
   - Các container giao tiếp với nhau qua **Docker bridge network nội bộ** bằng **tên service** (ví dụ `Host=postgres`, `HostName=rabbitmq`), không hard-code `localhost` hay IP cục bộ giữa các container.

2. **Tách cấu hình khỏi mã nguồn:**
   - Connection string PostgreSQL, thông số RabbitMQ (host, port, username, password, tên queue/exchange), URL API/SignalR cho frontend và cổng lắng nghe phải được cấu hình qua **biến môi trường** (`.env`, `environment` trong `docker-compose.yml`) và đọc thông qua `IConfiguration`.

3. **Logging & Truy vết (Observability):**
   - Mỗi service ghi structured log ra `stdout` (để Docker thu thập qua `docker compose logs`).
   - Mọi log trên luồng xử lý bài nộp đều gắn **`SubmissionId`** (và `CorrelationId` nếu bổ sung) để theo dõi xuyên suốt từ lúc `Submission.Api` nhận request -> publish `grading.requested` -> `Grading.Worker` chấm và ghi DB -> `Notification.Service` đẩy SignalR.

4. **Khả năng phục hồi khi một thành phần tạm dừng:**
   - **Trường hợp 1 — Đã lưu bài nộp vào DB (`Submitted`) nhưng chưa đưa được yêu cầu chấm vào RabbitMQ** *(ví dụ RabbitMQ tạm dừng hoặc mất kết nối ngay sau lệnh `INSERT`)*:
     - `Submission.Api` **không** xóa bài nộp và cũng không để mất dữ liệu của sinh viên; bản ghi vẫn tồn tại trong PostgreSQL với `Status = "Submitted"`.
     - **Phương án phục hồi đề xuất (Outbox / Recovery Poller):** Khi `POST /assignments/{id}/submissions` lưu DB trong một transaction, đồng thời ghi cờ `DispatchStatus = Pending` (hoặc một bản ghi vào bảng `OutboxMessages` / cột đánh dấu trên `Submissions`). `Submission.Api` thử publish ngay lên RabbitMQ (kèm retry ngắn có backoff); nếu RabbitMQ đang tắt, API vẫn có thể trả `201 Created` (kèm trạng thái `Submitted`) hoặc ghi nhận lỗi publish vào log, sau đó một tác vụ nền nhẹ (Outbox Dispatcher / Recovery Poller chạy định kỳ mỗi 5–10 giây) sẽ quét các bài nộp `Submitted` chưa phát thành công vào queue để gửi bù ngay khi RabbitMQ hoạt động trở lại. Nhờ đó đảm bảo **không mất yêu cầu chấm**.
   - **Trường hợp 2 — `Grading.Worker` tạm dừng:**
     - Queue `grading.requested` được khai báo `durable: true`, thông điệp có `Persistent = true`. Worker chỉ gửi `BasicAck` sau khi đã cập nhật DB và phát `grading.completed`. Khi Worker dừng, message nằm an toàn trong RabbitMQ và tự động được xử lý tiếp khi Worker khởi động lại.
   - **Trường hợp 3 — `Notification.Service` tạm dừng:**
     - Queue `grading.completed` giữ các sự kiện hoàn thành chờ Notification Service khởi động lại để gửi thông báo. Ngoài ra, vì `Grading.Worker` luôn **lưu kết quả vào PostgreSQL trước khi phát sự kiện**, sinh viên vẫn có thể chủ động F5 hoặc gọi `GET /submissions/{id}` để xem điểm ngay lập tức.
   - **Trường hợp 4 — `PostgreSQL` tạm thời gián đoạn:**
     - `Grading.Worker` áp dụng retry tạm thời; nếu vẫn không kết nối được DB, không gửi `BasicAck` bừa bãi để tránh mất message (hoặc đẩy sang retry/DLQ nếu vượt ngưỡng).

---

### 3.4. Sơ đồ Use Case và Kiến trúc phân tán

#### 3.4.1. Sơ đồ Use Case

- **Nguồn có thể chỉnh sửa (PlantUML):** [use-case.puml](diagrams/use-case.puml)

```plantuml
@startuml
left to right direction
skinparam packageStyle rectangle

actor "Sinh viên" as Student
actor "Grading Worker\n(Hệ thống nền)" as Worker <<system>>

rectangle "Hệ thống nộp bài và chấm bài tự động (AutoGradingSystem)" {
  usecase "UC1: Tra cứu danh sách bài tập" as UC1
  usecase "UC2: Nộp bài làm cho bài tập" as UC2
  usecase "UC3: Nhận thông báo kết quả realtime" as UC3
  usecase "UC4: Tra cứu chi tiết bài nộp / kết quả" as UC4
  usecase "UC5: Tra cứu lịch sử bài nộp của sinh viên" as UC5
  usecase "UC6: Chấm bài tự động theo từ khóa" as UC6
}

Student --> UC1
Student --> UC2
Student --> UC3
Student --> UC4
Student --> UC5

UC2 ..> UC6 : <<triggers async>>
Worker --> UC6
UC6 ..> UC3 : <<notifies via RabbitMQ/SignalR>>
@enduml
```

*Bản xem trực tiếp tương đương bằng Mermaid (dành cho trình đọc Markdown không bật plugin PlantUML):*

```mermaid
flowchart LR
    Student(("Sinh viên\n(Tác nhân chính)"))
    Worker(("Grading Worker\n(Hệ thống nền)"))

    subgraph System["Hệ thống nộp bài và chấm bài tự động"]
        UC1(["UC1: Tra cứu danh sách bài tập"])
        UC2(["UC2: Nộp bài làm cho bài tập"])
        UC3(["UC3: Nhận thông báo kết quả realtime"])
        UC4(["UC4: Tra cứu chi tiết bài nộp / kết quả"])
        UC5(["UC5: Tra cứu lịch sử bài nộp của sinh viên"])
        UC6(["UC6: Chấm bài tự động theo từ khóa"])
    end

    Student --> UC1
    Student --> UC2
    Student --> UC3
    Student --> UC4
    Student --> UC5
    UC2 -.->|kích hoạt bất đồng bộ| UC6
    UC6 -.->|phát sự kiện thông báo| UC3
    Worker --> UC6
```

#### 3.4.2. Sơ đồ Kiến trúc phân tán

- **Nguồn có thể chỉnh sửa (Mermaid):** [distributed-architecture.mmd](diagrams/distributed-architecture.mmd)

```mermaid
flowchart LR
    Browser["Trình duyệt (Sinh viên)"]
    Web["Student.Web\n(HTML · CSS · JavaScript)"]
    Api["Submission.Api\n(ASP.NET Core Minimal API)"]
    Mq["RabbitMQ\n(Message Broker)"]
    Worker["Grading.Worker\n(.NET BackgroundService)"]
    Notif["Notification.Service\n(RabbitMQ Consumer · SignalR Hub)"]
    Db[("PostgreSQL\n(Students · Assignments · Submissions)")]

    Browser -->|"HTTP (tải giao diện)"| Web
    Browser -->|"REST API (HTTP/JSON)"| Api
    Api -->|"Đọc/Ghi (EF Core)"| Db
    Api -->|"Publish: grading.requested"| Mq
    Mq -->|"Consume: grading.requested"| Worker
    Worker -->|"Đọc đề & Lưu kết quả"| Db
    Worker -->|"Publish: grading.completed"| Mq
    Mq -->|"Consume: grading.completed"| Notif
    Notif -.->|"Realtime Push (SignalR)"| Browser
```

**Ghi chú các kênh giao tiếp chính:**
- **Kênh HTTP/REST:** `Trình duyệt` <-> `Student.Web` (tải UI) và `Trình duyệt` <-> `Submission.Api` (4 REST endpoint JSON).
- **2 luồng thông điệp qua RabbitMQ:**
  1. `Submission.Api` -> `RabbitMQ` -> `Grading.Worker`: thông điệp yêu cầu chấm `grading.requested`.
  2. `Grading.Worker` -> `RabbitMQ` -> `Notification.Service`: thông điệp hoàn thành chấm `grading.completed`.
- **Kênh Realtime:** `Notification.Service` -> `Trình duyệt` qua **SignalR** (WebSockets).
- **Truy cập Database (`PostgreSQL`):** Chỉ **`Submission.Api`** và **`Grading.Worker`** truy cập trực tiếp Database (`Notification.Service` và `Student.Web` không kết nối trực tiếp PostgreSQL).

---

### 3.5. Sơ đồ tuần tự (Sequence Diagram)

Để dễ theo dõi, sơ đồ tuần tự được chia thành hai phần nối tiếp nhau:

#### Phần 1: Nộp bài, chấm tự động và thông báo realtime
- **Nguồn có thể chỉnh sửa (Mermaid):** [sequence-submission-grading.mmd](diagrams/sequence-submission-grading.mmd)

```mermaid
sequenceDiagram
    autonumber
    actor Student as Sinh viên (Student.Web)
    participant Api as Submission.Api
    participant Db as PostgreSQL
    participant Mq as RabbitMQ
    participant Worker as Grading.Worker
    participant Notif as Notification.Service (SignalR)

    Student->>Api: POST /assignments/{id}/submissions (studentId, content)
    Api->>Db: Kiểm tra Student & Assignment tồn tại
    Api->>Db: INSERT Submissions (Status = "Submitted", SubmittedAt = now)
    Db-->>Api: Lưu thành công (SubmissionId)
    Api->>Mq: Publish "grading.requested" (SubmissionId, AssignmentId, StudentId, Content)
    Api-->>Student: 201 Created { submissionId, status: "Submitted" }

    Student->>Notif: Kết nối SignalR Hub & đăng ký nhận tin (submissionId / studentId)

    Mq->>Worker: Consume "grading.requested"
    Worker->>Db: UPDATE Submissions SET Status = "Grading"
    Worker->>Db: SELECT RequiredKeywords FROM Assignments WHERE Id = AssignmentId
    Worker->>Worker: Chấm từ khóa (OrdinalIgnoreCase, mỗi từ khóa tối đa 1 lần)
    Worker->>Db: UPDATE Submissions SET Score, Feedback, Status = "Graded", GradedAt = now
    Worker->>Mq: Publish "grading.completed" (SubmissionId, StudentId, Score, Status, GradedAt)

    Mq->>Notif: Consume "grading.completed"
    Notif-->>Student: SignalR Push "GradingCompleted" (SubmissionId, Score, Status)
```

#### Phần 2: Tra cứu danh sách bài tập và kết quả đã lưu
- **Nguồn có thể chỉnh sửa (Mermaid):** [sequence-query-results.mmd](diagrams/sequence-query-results.mmd)

```mermaid
sequenceDiagram
    autonumber
    actor Student as Sinh viên (Student.Web)
    participant Api as Submission.Api
    participant Db as PostgreSQL

    Note over Student,Db: Luồng 1 — Tra cứu danh sách bài tập
    Student->>Api: GET /assignments
    Api->>Db: SELECT Id, Title, Description, RequiredKeywords FROM Assignments
    Db-->>Api: Danh sách bài tập
    Api-->>Student: 200 OK (JSON danh sách bài tập)

    Note over Student,Db: Luồng 2 — Tra cứu kết quả chi tiết của một bài nộp
    Student->>Api: GET /submissions/{id}
    Api->>Db: SELECT * FROM Submissions WHERE Id = {id}
    Db-->>Api: Bản ghi bài nộp (Status, Score, Feedback, GradedAt)
    Api-->>Student: 200 OK (Chi tiết bài nộp và kết quả chấm)

    Note over Student,Db: Luồng 3 — Tra cứu danh sách bài nộp của sinh viên
    Student->>Api: GET /students/{studentId}/submissions
    Api->>Db: SELECT Submissions WHERE StudentId = {studentId} ORDER BY SubmittedAt DESC
    Db-->>Api: Danh sách bài nộp của sinh viên
    Api-->>Student: 200 OK (Lịch sử bài nộp và điểm số)
```

---

### 3.6. Bảng trách nhiệm các Service và đặc tả thông điệp RabbitMQ

#### 3.6.1. Bảng trách nhiệm từng thành phần

| Thành phần | Đầu vào (Input) | Đầu ra (Output) | Dữ liệu đọc / ghi (DB) | Thông điệp RabbitMQ phát / nhận |
| --- | --- | --- | --- | --- |
| **`Student.Web`** *(Web App)* | Thao tác người dùng trên trình duyệt; JSON từ `Submission.Api`; sự kiện SignalR từ `Notification.Service`. | Giao diện HTML/CSS/JS; các HTTP request REST API; hiển thị điểm và thông báo realtime. | Không truy cập DB trực tiếp. | Không kết nối trực tiếp RabbitMQ. |
| **`Submission.Api`** *(Minimal API)* | 4 HTTP request (`GET /assignments`, `POST /assignments/{id}/submissions`, `GET /submissions/{id}`, `GET /students/{studentId}/submissions`). | Phản hồi HTTP JSON (`200`, `201`, `400`, `404`). | **Đọc:** `Students`, `Assignments`, `Submissions`.<br>**Ghi:** `Submissions` (tạo mới với `Status = Submitted`). | **Phát:** `grading.requested`.<br>**Nhận:** Không. |
| **`RabbitMQ`** *(Message Broker)* | Message publish từ `Submission.Api` và `Grading.Worker`. | Phân phối message tới các consumer đang lắng nghe. | Lưu tạm message trong queue (durable/persistent). | Trung chuyển `grading.requested` và `grading.completed`. |
| **`Grading.Worker`** *(BackgroundService)* | Thông điệp `grading.requested` từ RabbitMQ. | Bản ghi kết quả chấm đã lưu trong DB và sự kiện hoàn thành. | **Đọc:** `Assignments` (`RequiredKeywords`), `Submissions`.<br>**Ghi:** `Submissions` (`Status`, `Score`, `Feedback`, `GradedAt`). | **Nhận:** `grading.requested`.<br>**Phát:** `grading.completed`. |
| **`Notification.Service`** *(SignalR Hub)* | Thông điệp `grading.completed` từ RabbitMQ; kết nối WebSocket/SignalR từ client. | Gói tin thông báo realtime (`GradingCompleted`) đẩy xuống trình duyệt. | Không cần truy cập DB trực tiếp (dùng payload từ `grading.completed`). | **Nhận:** `grading.completed`.<br>**Phát:** Không. |
| **`PostgreSQL`** *(Database)* | Truy vấn SQL/EF Core từ `Submission.Api` và `Grading.Worker`. | Tập kết quả bản ghi `Students`, `Assignments`, `Submissions`. | Lưu trữ bền vững 3 bảng chính. | Không kết nối RabbitMQ. |

#### 3.6.2. Đặc tả hai thông điệp RabbitMQ tối thiểu

| Thông điệp | Queue / Routing Key | Thời điểm phát | Dữ liệu tối thiểu cần truyền |
| --- | --- | --- | --- |
| **`grading.requested`** | `grading.requested` | Ngay sau khi `Submission.Api` lưu bản ghi `Submissions` với trạng thái `Submitted` vào PostgreSQL thành công. | `submissionId`, `assignmentId`, `studentId`, `content`, `submittedAt` |
| **`grading.completed`** | `grading.completed` | Ngay sau khi `Grading.Worker` chấm xong và lưu `Score`, `Feedback`, `Status` (`Graded` hoặc `Failed`), `GradedAt` vào PostgreSQL thành công. | `submissionId`, `assignmentId`, `studentId`, `status`, `score`, `feedback`, `gradedAt` |

**Ví dụ payload JSON tối thiểu của 2 thông điệp:**

- `grading.requested`:
  ```json
  {
    "submissionId": "sub-9999-0001",
    "assignmentId": "a1b2c3d4-0000-0000-0000-000000000001",
    "studentId": "s1111111-0000-0000-0000-000000000001",
    "content": "Submission API gửi yêu cầu qua RabbitMQ để Grading Worker nhận.",
    "submittedAt": "2026-11-30T00:30:00Z"
  }
  ```
- `grading.completed`:
  ```json
  {
    "submissionId": "sub-9999-0001",
    "assignmentId": "a1b2c3d4-0000-0000-0000-000000000001",
    "studentId": "s1111111-0000-0000-0000-000000000001",
    "status": "Graded",
    "score": 10,
    "feedback": "Tìm thấy 3/3 từ khóa: Submission, RabbitMQ, Worker.",
    "gradedAt": "2026-11-30T00:30:02Z"
  }
  ```

---

### 3.7. Thiết kế cơ sở dữ liệu (ERD)

- **Nguồn có thể chỉnh sửa (Mermaid):** [erd.mmd](diagrams/erd.mmd)

```mermaid
erDiagram
    STUDENTS {
        uuid Id PK
        varchar Name
        varchar StudentCode UK
    }

    ASSIGNMENTS {
        uuid Id PK
        varchar Title
        text Description
        jsonb RequiredKeywords
    }

    SUBMISSIONS {
        uuid Id PK
        uuid StudentId FK
        uuid AssignmentId FK
        text Content
        timestamptz SubmittedAt
        varchar Status
        numeric Score "Nullable trước khi chấm"
        text Feedback "Nullable trước khi chấm"
        timestamptz GradedAt "Nullable trước khi chấm"
    }

    STUDENTS ||--o{ SUBMISSIONS : "nộp (1-N)"
    ASSIGNMENTS ||--o{ SUBMISSIONS : "thuộc về (1-N)"
```

#### Mô tả chi tiết các bảng, quan hệ và kiểu dữ liệu dự kiến

1. **Quan hệ 1–N:**
   - `Students` (1) — (N) `Submissions` thông qua khóa ngoại `Submissions.StudentId` tham chiếu `Students.Id`. Một sinh viên có thể nộp nhiều bài.
   - `Assignments` (1) — (N) `Submissions` thông qua khóa ngoại `Submissions.AssignmentId` tham chiếu `Assignments.Id`. Một bài tập có thể nhận nhiều bài nộp.

2. **Bảng `Students`:**

| Cột | Ràng buộc | Kiểu PostgreSQL | Kiểu C# | Ghi chú |
| --- | --- | --- | --- | --- |
| `Id` | `PK`, `NOT NULL` | `uuid` | `Guid` | Khóa chính định danh sinh viên. |
| `Name` | `NOT NULL` | `varchar(150)` | `string` | Họ tên sinh viên. |
| `StudentCode` | `UNIQUE`, `NOT NULL` | `varchar(50)` | `string` | Mã số sinh viên (không trùng lặp). |

3. **Bảng `Assignments`:**

| Cột | Ràng buộc | Kiểu PostgreSQL | Kiểu C# | Ghi chú |
| --- | --- | --- | --- | --- |
| `Id` | `PK`, `NOT NULL` | `uuid` | `Guid` | Khóa chính bài tập. |
| `Title` | `NOT NULL` | `varchar(200)` | `string` | Tiêu đề bài tập. |
| `Description` | `NOT NULL` | `text` | `string` | Mô tả đề bài. |
| `RequiredKeywords` | `NOT NULL` | `jsonb` | `string` (JSON) | Lưu mảng JSON các quy tắc từ khóa & điểm, ví dụ: `[{"keyword":"Submission","points":3},{"keyword":"RabbitMQ","points":4},{"keyword":"Worker","points":3}]`. |

4. **Bảng `Submissions`:**

| Cột | Ràng buộc | Kiểu PostgreSQL | Kiểu C# | Ghi chú |
| --- | --- | --- | --- | --- |
| `Id` | `PK`, `NOT NULL` | `uuid` | `Guid` | Khóa chính bài nộp. |
| `StudentId` | `FK -> Students.Id`, `NOT NULL` | `uuid` | `Guid` | Sinh viên nộp bài. |
| `AssignmentId` | `FK -> Assignments.Id`, `NOT NULL` | `uuid` | `Guid` | Bài tập được nộp. |
| `Content` | `NOT NULL` | `text` | `string` | Nội dung bài làm sinh viên gửi lên. |
| `SubmittedAt` | `NOT NULL` | `timestamptz` | `DateTimeOffset` | Thời điểm API tiếp nhận bài nộp (UTC). |
| `Status` | `NOT NULL` | `varchar(30)` | `string` | Trạng thái: `Submitted`, `Grading`, `Graded`, `Failed`. |
| `Score` | `NULL` | `numeric(5,2)` | `decimal?` | **Để trống (`NULL`) trước khi chấm**, lưu điểm sau khi chấm (ví dụ `0`–`10`). |
| `Feedback` | `NULL` | `text` | `string?` | **Để trống (`NULL`) trước khi chấm**, lưu nhận xét từ khóa tìm thấy / thông báo bài trống / thông báo lỗi. |
| `GradedAt` | `NULL` | `timestamptz` | `DateTimeOffset?` | **Để trống (`NULL`) trước khi chấm**, lưu thời điểm hoàn tất chấm. |

---

### 3.8. Thiết kế trạng thái bài nộp và xử lý lỗi chấm

- **Nguồn có thể chỉnh sửa (Mermaid):** [submission-state.mmd](diagrams/submission-state.mmd)

```mermaid
stateDiagram-v2
    [*] --> Submitted : Submission.Api tạo bản ghi bài nộp

    Submitted --> Grading : Grading.Worker nhận grading.requested
    Grading --> Graded : Chấm hoàn tất và lưu Score, Feedback, GradedAt
    Grading --> Failed : Lỗi hệ thống / thiếu dữ liệu sau retry

    Failed --> Grading : Thử chấm lại (retry thủ công hoặc DLQ)

    Graded --> [*]
    Failed --> [*]
```

#### Bảng chi tiết chuyển trạng thái

| Chuyển đổi | Service thực hiện | Điều kiện chuyển | Các trường được cập nhật trong `Submissions` |
| --- | --- | --- | --- |
| `[*] -> Submitted` | `Submission.Api` | Request `POST /assignments/{id}/submissions` hợp lệ (`Student` và `Assignment` tồn tại). | Tạo mới `Id`, `StudentId`, `AssignmentId`, `Content`, `SubmittedAt`, `Status = "Submitted"`; `Score`, `Feedback`, `GradedAt` là `NULL`. |
| `Submitted -> Grading` | `Grading.Worker` | Worker nhận được message `grading.requested` từ RabbitMQ và tìm thấy bản ghi bài nộp (bỏ qua nếu đã `Graded` để đảm bảo idempotent). | `Status = "Grading"`. |
| `Grading -> Graded` | `Grading.Worker` | Đọc được `RequiredKeywords` của bài tập và thực thi chấm từ khóa xong (kể cả khi bài làm rỗng/toàn khoảng trắng cho kết quả `0/10`). | `Status = "Graded"`, `Score` (`0..10`), `Feedback` (danh sách từ khóa tìm thấy hoặc thông báo bài làm trống), `GradedAt = UTC now`. |
| `Grading -> Failed` | `Grading.Worker` | Xảy ra lỗi kỹ thuật hoặc dữ liệu bất thường không thể chấm (lỗi JSON `RequiredKeywords`, mất bản ghi `Assignment`, lỗi ngoại lệ lặp lại vượt ngưỡng retry). | `Status = "Failed"`, `Score = NULL` (hoặc giữ trống), `Feedback = "<lý do lỗi kỹ thuật>"`, `GradedAt = UTC now`. |
| `Failed -> Grading` | `Grading.Worker` | Quản trị viên/hệ thống phát lại message từ Dead-Letter Queue (DLQ) hoặc kích hoạt chấm lại sau khi sửa dữ liệu. | `Status = "Grading"`. |

#### Cách xử lý lỗi chấm

1. **Phân biệt rõ lỗi nội dung bài làm với lỗi hệ thống:**
   - Nếu sinh viên nộp chuỗi rỗng hoặc toàn khoảng trắng, đây **không phải** lỗi hệ thống: Worker chấm `Score = 0`, `Feedback = "Bài làm trống hoặc chỉ chứa khoảng trắng."`, `Status = "Graded"` và vẫn phát `grading.completed` như thường.
2. **Xử lý lỗi kỹ thuật / dữ liệu hỏng khi chấm:**
   - Nếu gặp lỗi tạm thời (mất kết nối DB nhất thời), Worker thử lại có giới hạn (ví dụ tối đa 3 lần với độ trễ tăng dần).
   - Nếu lỗi do dữ liệu không hợp lệ (ví dụ `RequiredKeywords` không parse được JSON) hoặc vượt quá số lần thử lại: Worker chuyển `Status = "Failed"`, ghi rõ nguyên nhân vào `Feedback`, lưu `GradedAt`, phát `grading.completed` kèm `status = "Failed"` để sinh viên/hệ thống biết, đồng thời đẩy message gốc sang Dead-Letter Queue (`grading.requested.dlq`) hoặc gửi `BasicNack(requeue: false)` để tránh vòng lặp lỗi vô tận làm treo Worker.
3. **Đảm bảo tính lũy đẳng (Idempotent Consumer):**
   - Nếu cùng một `submissionId` bị gửi trùng qua RabbitMQ, Worker kiểm tra trạng thái hiện tại trong DB: nếu đã là `Graded`, Worker bỏ qua bước chấm lại và chỉ `BasicAck` message để không ghi đè dữ liệu hoặc phát trùng thông báo không cần thiết.

---

## Phụ lục: Danh mục tệp nguồn sơ đồ (Giai đoạn 1.3)

- Use Case (PlantUML): [use-case.puml](diagrams/use-case.puml)
- Kiến trúc phân tán (Mermaid): [distributed-architecture.mmd](diagrams/distributed-architecture.mmd)
- Tuần tự Phần 1 — Nộp bài, chấm & realtime (Mermaid): [sequence-submission-grading.mmd](diagrams/sequence-submission-grading.mmd)
- Tuần tự Phần 2 — Tra cứu bài tập & kết quả (Mermaid): [sequence-query-results.mmd](diagrams/sequence-query-results.mmd)
- Mô hình thực thể quan hệ ERD (Mermaid): [erd.mmd](diagrams/erd.mmd)
- Vòng đời trạng thái bài nộp (Mermaid): [submission-state.mmd](diagrams/submission-state.mmd)
