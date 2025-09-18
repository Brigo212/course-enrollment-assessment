using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using Shared;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<AppDb>(opt => opt.UseInMemoryDatabase("CoursesDb"));
builder.Services.AddCors(opt =>
{
    opt.AddPolicy("dev", p =>
        p.AllowAnyHeader().AllowAnyMethod().AllowAnyOrigin());
});

//JWT
var jwtKey = builder.Configuration["Jwt:Key"] ?? "dev-super-secret-key-change";
var jwtIssuer = builder.Configuration["Jwt:Issuer"] ?? "CourseEnrollment";
var signingKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtKey));

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddJwtBearer(opt =>
    {
        opt.TokenValidationParameters = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = jwtIssuer,
            ValidateAudience = false,
            ValidateIssuerSigningKey = true,
            IssuerSigningKey = signingKey,
            ValidateLifetime = true
        };
    });

builder.Services.AddAuthorization();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "CourseEnrollment API", Version = "v1" });
});

var app = builder.Build();

app.UseCors("dev");
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "CourseEnrollment API v1");
});

app.UseAuthentication();
app.UseAuthorization();

//Auth
app.MapPost("/api/auth/register", async (RegisterRequest req, AppDb db) =>
{
    if (await db.Students.AnyAsync(s => s.Email == req.Email))
        return Results.BadRequest("Email already registered.");

    var student = new Student
    {
        FullName = req.FullName,
        Email = req.Email,
        PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password)
    };

    db.Students.Add(student);
    await db.SaveChangesAsync();

    return Results.Ok(new { Message = "Registered" });
});

app.MapPost("/api/auth/login", async (LoginRequest req, AppDb db) =>
{
    var student = await db.Students.FirstOrDefaultAsync(s => s.Email == req.Email);
    if (student is null || !BCrypt.Net.BCrypt.Verify(req.Password, student.PasswordHash))
        return Results.Unauthorized();

    var token = CreateJwtToken(student, jwtIssuer, signingKey);
    return Results.Ok(new AuthResponse(token, student.FullName, student.Email));
});

//Current user
app.MapGet("/api/me", async (ClaimsPrincipal user, AppDb db) =>
{
    var email = user.FindFirstValue(ClaimTypes.Email);
    if (email is null) return Results.Unauthorized();

    var student = await db.Students.FirstOrDefaultAsync(s => s.Email == email);
    if (student is null) return Results.Unauthorized();

    return Results.Ok(new StudentDto(student.Id, student.FullName, student.Email));
}).RequireAuthorization();

//Courses (CRUD)
app.MapGet("/api/courses", async (AppDb db) =>
    (await db.Courses.OrderBy(c => c.Code).Select(c =>
        new CourseDto(c.Id, c.Code, c.Title, c.Description)).ToListAsync()));

app.MapGet("/api/courses/{id:int}", async (int id, AppDb db) =>
{
    var c = await db.Courses.FindAsync(id);
    return c is null
        ? Results.NotFound()
        : Results.Ok(new CourseDto(c.Id, c.Code, c.Title, c.Description));
});

app.MapPost("/api/courses", async (CourseCreateRequest req, AppDb db) =>
{
    var c = new Course { Code = req.Code, Title = req.Title, Description = req.Description };
    db.Courses.Add(c);
    await db.SaveChangesAsync();
    return Results.Created($"/api/courses/{c.Id}",
        new CourseDto(c.Id, c.Code, c.Title, c.Description));
}).RequireAuthorization();

app.MapPut("/api/courses/{id:int}", async (int id, CourseUpdateRequest req, AppDb db) =>
{
    var c = await db.Courses.FindAsync(id);
    if (c is null) return Results.NotFound();
    c.Code = req.Code; c.Title = req.Title; c.Description = req.Description;
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

app.MapDelete("/api/courses/{id:int}", async (int id, AppDb db) =>
{
    var c = await db.Courses.FindAsync(id);
    if (c is null) return Results.NotFound();
    db.Courses.Remove(c);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

//Enrollment
app.MapGet("/api/me/courses", async (ClaimsPrincipal user, AppDb db) =>
{
    var email = user.FindFirstValue(ClaimTypes.Email);
    if (email is null) return Results.Unauthorized();

    var student = await db.Students.Include(s => s.Enrollments).ThenInclude(e => e.Course)
        .FirstOrDefaultAsync(s => s.Email == email);
    if (student is null) return Results.Unauthorized();

    var myCourses = student.Enrollments.Select(e =>
        new CourseDto(e.CourseId, e.Course.Code, e.Course.Title, e.Course.Description));
    return Results.Ok(myCourses);
}).RequireAuthorization();

app.MapGet("/api/me/available-courses", async (ClaimsPrincipal user, AppDb db) =>
{
    var email = user.FindFirstValue(ClaimTypes.Email);
    if (email is null) return Results.Unauthorized();

    var student = await db.Students.Include(s => s.Enrollments)
        .FirstOrDefaultAsync(s => s.Email == email);
    if (student is null) return Results.Unauthorized();

    var enrolledIds = student.Enrollments.Select(e => e.CourseId).ToHashSet();
    var available = await db.Courses.Where(c => !enrolledIds.Contains(c.Id))
        .Select(c => new CourseDto(c.Id, c.Code, c.Title, c.Description))
        .ToListAsync();
    return Results.Ok(available);
}).RequireAuthorization();

app.MapPost("/api/me/enroll/{courseId:int}", async (int courseId, ClaimsPrincipal user, AppDb db) =>
{
    var email = user.FindFirstValue(ClaimTypes.Email);
    if (email is null) return Results.Unauthorized();

    var student = await db.Students.Include(s => s.Enrollments)
        .FirstOrDefaultAsync(s => s.Email == email);
    var course = await db.Courses.FindAsync(courseId);
    if (student is null || course is null) return Results.NotFound();

    if (!student.Enrollments.Any(e => e.CourseId == courseId))
        student.Enrollments.Add(new Enrollment { Student = student, Course = course });

    await db.SaveChangesAsync();
    return Results.Ok();
}).RequireAuthorization();

app.MapDelete("/api/me/enroll/{courseId:int}", async (int courseId, ClaimsPrincipal user, AppDb db) =>
{
    var email = user.FindFirstValue(ClaimTypes.Email);
    if (email is null) return Results.Unauthorized();

    var student = await db.Students.Include(s => s.Enrollments)
        .FirstOrDefaultAsync(s => s.Email == email);
    if (student is null) return Results.Unauthorized();

    var enr = student.Enrollments.FirstOrDefault(e => e.CourseId == courseId);
    if (enr is null) return Results.NotFound();

    student.Enrollments.Remove(enr);
    await db.SaveChangesAsync();
    return Results.NoContent();
}).RequireAuthorization();

Seed(app);

app.Run();

static string CreateJwtToken(Student s, string issuer, SymmetricSecurityKey signingKey)
{
    var creds = new SigningCredentials(signingKey, SecurityAlgorithms.HmacSha256);
    var claims = new[]
    {
        new Claim(JwtRegisteredClaimNames.Sub, s.Id.ToString()),
        new Claim(ClaimTypes.Name, s.FullName),
        new Claim(ClaimTypes.Email, s.Email)
    };
    var jwt = new JwtSecurityToken(
        issuer: issuer,
        audience: null,
        claims: claims,
        expires: DateTime.UtcNow.AddHours(8),
        signingCredentials: creds);
    return new JwtSecurityTokenHandler().WriteToken(jwt);
}

static void Seed(WebApplication app)
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<AppDb>();
    if (!db.Courses.Any())
    {
        db.Courses.AddRange(
            new Course { Code = "C#101", Title = "Intro to C#", Description = "Basics of C# and .NET" },
            new Course { Code = "SQL201", Title = "SQL Fundamentals", Description = "Queries and modeling" },
            new Course { Code = "WEB150", Title = "Web Essentials", Description = "HTML/CSS/JS basics" }
        );
        db.SaveChanges();
    }
}
