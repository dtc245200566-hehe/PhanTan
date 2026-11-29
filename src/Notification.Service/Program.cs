var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSignalR();

var app = builder.Build();

app.MapGet("/health", () => Results.Ok(new { status = "ok", service = "Notification.Service" }));

app.Run();
