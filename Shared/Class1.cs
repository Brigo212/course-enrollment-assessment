namespace Shared;

public record RegisterRequest(string FullName, string Email, string Password);
public record LoginRequest(string Email, string Password);
public record AuthResponse(string Token, string FullName, string Email);

public record CourseDto(int Id, string Code, string Title, string? Description);
public record StudentDto(int Id, string FullName, string Email);
public record EnrollmentDto(int StudentId, int CourseId);

public record CourseCreateRequest(string Code, string Title, string? Description);
public record CourseUpdateRequest(string Code, string Title, string? Description);

