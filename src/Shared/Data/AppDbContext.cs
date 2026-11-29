using Microsoft.EntityFrameworkCore;
using Shared.Models;

namespace Shared.Data;

/// <summary>
/// DbContext dùng chung giữa Submission.Api và Grading.Worker cho PostgreSQL.
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
    {
    }

    public DbSet<Student> Students => Set<Student>();
    public DbSet<Assignment> Assignments => Set<Assignment>();
    public DbSet<Submission> Submissions => Set<Submission>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<Student>(entity =>
        {
            entity.ToTable("Students");
            entity.HasKey(s => s.Id);

            entity.Property(s => s.Name)
                .IsRequired()
                .HasMaxLength(150);

            entity.Property(s => s.StudentCode)
                .IsRequired()
                .HasMaxLength(50);

            entity.HasIndex(s => s.StudentCode)
                .IsUnique();
        });

        modelBuilder.Entity<Assignment>(entity =>
        {
            entity.ToTable("Assignments");
            entity.HasKey(a => a.Id);

            entity.Property(a => a.Title)
                .IsRequired()
                .HasMaxLength(200);

            entity.Property(a => a.Description)
                .IsRequired();

            entity.Property(a => a.RequiredKeywords)
                .IsRequired()
                .HasColumnType("jsonb");
        });

        modelBuilder.Entity<Submission>(entity =>
        {
            entity.ToTable("Submissions");
            entity.HasKey(sub => sub.Id);

            entity.Property(sub => sub.Content)
                .IsRequired();

            entity.Property(sub => sub.SubmittedAt)
                .IsRequired();

            entity.Property(sub => sub.Status)
                .IsRequired()
                .HasMaxLength(30)
                .HasDefaultValue(SubmissionStatus.Submitted);

            entity.Property(sub => sub.Score)
                .HasPrecision(5, 2)
                .IsRequired(false);

            entity.Property(sub => sub.Feedback)
                .IsRequired(false);

            entity.Property(sub => sub.GradedAt)
                .IsRequired(false);

            entity.HasOne(sub => sub.Student)
                .WithMany(st => st.Submissions)
                .HasForeignKey(sub => sub.StudentId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(sub => sub.Assignment)
                .WithMany(a => a.Submissions)
                .HasForeignKey(sub => sub.AssignmentId)
                .OnDelete(DeleteBehavior.Restrict);
        });
    }
}

