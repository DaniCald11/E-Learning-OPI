namespace EduLearning.Domain.Commerce;

public sealed class LessonProgress
{
    public Guid EnrollmentId { get; set; }
    public Enrollment Enrollment { get; set; } = null!;
    public Guid CourseVersionId { get; set; }
    public Guid LessonId { get; set; }
    public Guid MediaId { get; set; }
    public double Position { get; set; }
    public DateTime? CompletedAt { get; set; }
}

public sealed class QuizAttempt
{
    public Guid Id { get; set; }
    public Guid EnrollmentId { get; set; }
    public Enrollment Enrollment { get; set; } = null!;
    public Guid CourseVersionId { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? SubmittedAt { get; set; }
    public decimal? Score { get; set; }
    public string? Responses { get; set; }
}
